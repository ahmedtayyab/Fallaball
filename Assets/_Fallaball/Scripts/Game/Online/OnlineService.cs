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
    [Serializable] internal sealed class OkResult { public bool ok; public string error; }

    /// <summary>
    /// Talks to the Supabase backend (backend/supabase_schema.sql) through its RPC functions. Offline-first: when no
    /// Resources/OnlineConfig.json exists, or the network fails, every call reports "unavailable" and the game keeps working.
    /// Identity is an anonymous device-bound (id, secret) pair, shown to the player as a recovery code.
    /// </summary>
    public sealed class OnlineService : MonoBehaviour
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
            if (string.IsNullOrEmpty(_save.playerId)) { _save.playerId = Guid.NewGuid().ToString(); _save.playerSecret = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"); }
            if (string.IsNullOrEmpty(_save.playerName)) _save.playerName = "Player" + UnityEngine.Random.Range(1000, 9999);
        }

        public string RecoveryCode => _save.playerId + ":" + _save.playerSecret;

        private IEnumerator Rpc(string fn, string jsonBody, Action<string> done)
        {
            if (!Configured) { LastError = "offline"; done(null); yield break; }
            using (var req = new UnityWebRequest(_cfg.url.TrimEnd('/') + "/rest/v1/rpc/" + fn, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonBody));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("apikey", _cfg.key);
                req.SetRequestHeader("Authorization", "Bearer " + _cfg.key);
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
            var owned = new StringBuilder("[");
            for (int i = 0; i < _save.ownedBalls.Count; i++) { if (i > 0) owned.Append(','); owned.Append('"').Append(Escape(_save.ownedBalls[i])).Append('"'); }
            owned.Append(']');
            string body = "{\"p_id\":\"" + _save.playerId + "\",\"p_secret\":\"" + _save.playerSecret + "\",\"p_score\":" + r.Score + ",\"p_depth\":" + r.DepthMeters +
                          ",\"p_coins\":" + r.CoinsCollected + ",\"p_seconds\":" + seconds.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) +
                          ",\"p_ball\":\"" + Escape(_save.equippedBall) + "\",\"p_level\":" + level + ",\"p_owned\":" + owned + ",\"p_runs\":" + _save.totalRuns + "}";
            string text = null;
            yield return Rpc("fb_submit", body, t => text = t);
            var res = text == null ? null : JsonUtility.FromJson<OkResult>(text);
            done?.Invoke(res != null && res.ok);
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
