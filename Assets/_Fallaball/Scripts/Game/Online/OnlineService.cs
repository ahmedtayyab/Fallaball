using System;
using System.Collections;
using System.Text;
using Fallaball.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace Fallaball.Game
{
    [Serializable] public sealed class OnlineConfig { public string url; public string key; }
    [Serializable] internal sealed class EntryList { public LeaderboardEntry[] items; }
    [Serializable] internal sealed class OkResult { public bool ok; public string error; public string code; public string name; }

    /// <summary>
    /// Talks to the Supabase backend (backend/supabase_schema.sql) through its RPC functions. Offline-first: when no
    /// Resources/OnlineConfig.json exists, or the network fails, every call reports "unavailable" and the game keeps working.
    /// Identity is an anonymous device-bound (id, secret) pair, shown to the player as a recovery code.
    /// </summary>
    public sealed partial class OnlineService : MonoBehaviour
    {
        private OnlineConfig _cfg;
        private SaveData _save;
        private bool _registered;

        public bool Configured => _cfg != null && !string.IsNullOrEmpty(_cfg.url) && !string.IsNullOrEmpty(_cfg.key);
        public string LastError { get; private set; }

        public void Initialize(SaveData save)
        {
            _save = save;
            var ta = Resources.Load<TextAsset>("OnlineConfig");
            if (ta != null) { try { _cfg = JsonUtility.FromJson<OnlineConfig>(ta.text); } catch (Exception) { _cfg = null; } }
            EnsureIdentity();
        }

        private void EnsureIdentity()
        {
            if (string.IsNullOrEmpty(_save.playerId)) { _save.playerId = Guid.NewGuid().ToString(); _save.playerSecret = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"); }
            if (string.IsNullOrEmpty(_save.playerName)) _save.playerName = "Player" + UnityEngine.Random.Range(1000, 9999);
        }

        /// <summary>After a log out: this device becomes a new, not yet registered guest.</summary>
        public void StartNewGuest()
        {
            EnsureIdentity();
            _registered = false;
        }

        /// <summary>This device now plays as another, already registered player (Google restore).</summary>
        public void OnIdentityChanged() => _registered = true;

        private IEnumerator Rpc(string fn, string jsonBody, Action<string> done, string userToken = null)
        {
            if (!Configured) { LastError = "offline"; done(null); yield break; }
            using (var req = new UnityWebRequest(_cfg.url.TrimEnd('/') + "/rest/v1/rpc/" + fn, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonBody));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("apikey", _cfg.key);
                req.SetRequestHeader("Authorization", "Bearer " + (userToken ?? _cfg.key));
                req.timeout = 8;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { LastError = req.error; done(null); yield break; }
                LastError = null; done(req.downloadHandler.text);
            }
        }

        private static string Escape(string s) => (s ?? "").Replace("\\", "").Replace("\"", "");

        private IEnumerator EnsureRegistered(Action<bool> done)
        {
            if (_registered) { done(true); yield break; }
            for (int attempt = 0; attempt < 3 && !_registered; attempt++)
            {
                string text = null;
                string body = "{\"p_id\":\"" + _save.playerId + "\",\"p_secret\":\"" + _save.playerSecret + "\",\"p_name\":\"" + Escape(_save.playerName) + "\"}";
                yield return Rpc("fb_register", body, t => text = t);
                if (text == null) { done(false); yield break; }
                var r = JsonUtility.FromJson<OkResult>(text);
                if (r != null && r.ok) { _registered = true; break; }
                if (r != null && r.error == "name_or_id_taken")
                {
                    string prof = null;
                    yield return Rpc("fb_profile", "{\"p_id\":\"" + _save.playerId + "\"}", t => prof = t);
                    if (!string.IsNullOrEmpty(prof) && prof != "null") { _registered = true; break; } // this device is already registered
                    _save.playerName = "Player" + UnityEngine.Random.Range(1000, 9999);              // name collision: pick another
                    continue;
                }
                LastError = r?.error; done(false); yield break;
            }
            done(_registered);
        }

        public void SubmitRun(RunResult r, float runSeconds, int level, Action<bool> done = null) => StartCoroutine(SubmitRoutine(r, runSeconds, level, done));

        private IEnumerator SubmitRoutine(RunResult r, float seconds, int level, Action<bool> done)
        {
            bool ok = false;
            yield return EnsureRegistered(v => ok = v);
            if (!ok) { done?.Invoke(false); yield break; }
            var owned = OwnedJson();
            string body = "{\"p_id\":\"" + _save.playerId + "\",\"p_secret\":\"" + _save.playerSecret + "\",\"p_score\":" + r.Score + ",\"p_depth\":" + r.DepthMeters +
                          ",\"p_coins\":" + r.CoinsCollected + ",\"p_seconds\":" + seconds.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) +
                          ",\"p_ball\":\"" + Escape(_save.equippedBall) + "\",\"p_level\":" + level + ",\"p_owned\":" + owned + ",\"p_runs\":" + _save.totalRuns + "}";
            string text = null;
            yield return Rpc("fb_submit", body, t => text = t);
            var res = text == null ? null : JsonUtility.FromJson<OkResult>(text);
            done?.Invoke(res != null && res.ok);
        }

        private string OwnedJson()
        {
            var owned = new StringBuilder("[");
            for (int i = 0; i < _save.ownedBalls.Count; i++) { if (i > 0) owned.Append(','); owned.Append('"').Append(Escape(_save.ownedBalls[i])).Append('"'); }
            return owned.Append(']').ToString();
        }

        /// <summary>Sends the best this player had before going online, once. A failure is retried on the next launch.</summary>
        public void SyncBest(Action<bool> done)
        {
            if (!Configured || _save.bestSynced || _save.totalRuns < 1) return;
            string extra = ",\"p_score\":" + _save.bestScore + ",\"p_depth\":" + _save.bestDepth + ",\"p_level\":" + _save.level +
                           ",\"p_ball\":\"" + Escape(_save.equippedBall) + "\",\"p_owned\":" + OwnedJson() + ",\"p_runs\":" + _save.totalRuns;
            StartCoroutine(FriendCall("fb_sync_best", extra, r => done(r != null && r.ok)));
        }

        public void FetchTop(bool weekly, int count, Action<LeaderboardEntry[]> done) => StartCoroutine(TopRoutine(weekly, count, done));

        private IEnumerator TopRoutine(bool weekly, int count, Action<LeaderboardEntry[]> done)
        {
            string text = null;
            yield return Rpc("fb_top", "{\"p_board\":\"" + (weekly ? "weekly" : "alltime") + "\",\"p_limit\":" + count + "}", t => text = t);
            if (text == null) { done(null); yield break; }
            var list = JsonUtility.FromJson<EntryList>("{\"items\":" + text + "}");
            done(list?.items ?? new LeaderboardEntry[0]);
        }

        public void FetchProfile(string playerId, Action<PublicProfile> done) => StartCoroutine(ProfileRoutine(playerId, done));

        private IEnumerator ProfileRoutine(string id, Action<PublicProfile> done)
        {
            string text = null;
            yield return Rpc("fb_profile", "{\"p_id\":\"" + id + "\"}", t => text = t);
            done(string.IsNullOrEmpty(text) || text == "null" ? null : JsonUtility.FromJson<PublicProfile>(text));
        }

        public void FetchMyRank(bool weekly, Action<int> done) => StartCoroutine(RankRoutine(weekly, done));

        private IEnumerator RankRoutine(bool weekly, Action<int> done)
        {
            string text = null;
            yield return Rpc("fb_my_rank", "{\"p_id\":\"" + _save.playerId + "\",\"p_board\":\"" + (weekly ? "weekly" : "alltime") + "\"}", t => text = t);
            int rank = -1;
            done(text != null && int.TryParse(text.Trim(), out rank) ? rank : -1);
        }

        /// <summary>Season reward check: last week's final rank. Rank 0 = did not play, -1 = unavailable.</summary>
        public void FetchLastWeek(Action<string, int> done) => StartCoroutine(LastWeekRoutine(done));

        private IEnumerator LastWeekRoutine(Action<string, int> done)
        {
            string key = null, rankText = null;
            yield return Rpc("fb_last_week_key", "{}", t => key = t);
            if (key == null) { done(null, -1); yield break; }
            yield return Rpc("fb_last_week_rank", "{\"p_id\":\"" + _save.playerId + "\"}", t => rankText = t);
            int rank = -1;
            done(key.Trim('"'), rankText != null && int.TryParse(rankText.Trim(), out rank) ? rank : -1);
        }

        // ------------------------------------------------------------------ friends

        private string Auth => "\"p_id\":\"" + _save.playerId + "\",\"p_secret\":\"" + _save.playerSecret + "\"";

        /// <summary>Calls a friend function after making sure this player exists on the server. null = unreachable.</summary>
        private IEnumerator AuthedRpc(string fn, string extraJson, Action<string> done)
        {
            bool ok = false; yield return EnsureRegistered(v => ok = v);
            if (!ok) { done(null); yield break; }
            yield return Rpc(fn, "{" + Auth + extraJson + "}", done);
        }

        private IEnumerator FriendCall(string fn, string extraJson, Action<OkResult> done)
        {
            string text = null;
            yield return AuthedRpc(fn, extraJson, t => text = t);
            done(text == null ? null : JsonUtility.FromJson<OkResult>(text));
        }

        public void FetchFriendCode(Action<string> done) =>
            StartCoroutine(FriendCall("fb_friend_code", "", r => done(r != null && r.ok ? r.code : null)));

        /// <param name="done">(success, friend's name or error code; null error = unreachable)</param>
        public void AddFriend(string code, Action<bool, string> done) =>
            StartCoroutine(FriendCall("fb_add_friend", ",\"p_code\":\"" + Escape(code) + "\"", r => done(r != null && r.ok, r == null ? null : r.ok ? r.name : r.error)));

        public void RemoveFriend(string friendId, Action<bool> done) =>
            StartCoroutine(FriendCall("fb_remove_friend", ",\"p_friend\":\"" + Escape(friendId) + "\"", r => done(r != null && r.ok)));

        public void FetchFriendsTop(bool weekly, Action<LeaderboardEntry[]> done) =>
            StartCoroutine(AuthedRpc("fb_friends_top", ",\"p_board\":\"" + (weekly ? "weekly" : "alltime") + "\"", text =>
            {
                if (text == null) { done(null); return; }
                var list = JsonUtility.FromJson<EntryList>("{\"items\":" + text + "}");
                done(list?.items ?? new LeaderboardEntry[0]);
            }));

        // ------------------------------------------------------------------ updates

        /// <param name="done">null when unreachable or nothing has been announced for this platform.</param>
        public void FetchRelease(string platform, Action<ReleaseInfo> done) => StartCoroutine(Rpc("fb_latest", "{\"p_platform\":\"" + platform + "\"}", text =>
        {
            var r = string.IsNullOrEmpty(text) ? null : JsonUtility.FromJson<ReleaseInfo>(text);
            done(r == null || string.IsNullOrEmpty(r.latest) ? null : r);
        }));

        /// <summary>Connection details the background notification job needs; null until the backend is configured.</summary>
        public (string url, string key)? Endpoint => Configured ? (_cfg.url.TrimEnd('/'), _cfg.key) : ((string, string)?)null;

        public void Rename(string newName, Action<bool, string> done) => StartCoroutine(RenameRoutine(newName, done));

        private IEnumerator RenameRoutine(string name, Action<bool, string> done)
        {
            if (!Configured) { _save.playerName = name; done(true, null); yield break; }
            bool ok = false; yield return EnsureRegistered(v => ok = v);
            if (!ok) { _save.playerName = name; done(true, null); yield break; }
            string text = null;
            yield return Rpc("fb_rename", "{\"p_id\":\"" + _save.playerId + "\",\"p_secret\":\"" + _save.playerSecret + "\",\"p_name\":\"" + Escape(name) + "\"}", t => text = t);
            var r = text == null ? null : JsonUtility.FromJson<OkResult>(text);
            if (r == null || r.ok) { _save.playerName = name; done(true, null); } else done(false, r.error);
        }
    }
}
