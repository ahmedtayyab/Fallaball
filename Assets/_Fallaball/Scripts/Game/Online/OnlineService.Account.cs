using System;
using System.Collections;
using System.Security.Cryptography;
using System.Text;
using Fallaball.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace Fallaball.Game
{
    [Serializable] internal sealed class LinkResult { public bool ok; public string error; public bool restored; public string id; public string name; public string save; }
    [Serializable] internal sealed class AuthSettings { public AuthProviders external; }
    [Serializable] internal sealed class AuthProviders { public bool google; }
    [Serializable] internal sealed class TokenResult { public string access_token; }

    /// <summary>Player names and the optional Google sign-in (Supabase Auth, browser + PKCE, no SDK).</summary>
    public sealed partial class OnlineService
    {
        public const string RedirectUrl = "fallaball://auth";
        private const string VerifierKey = "fb_pkce";

        /// <summary>True once the server says Google sign-in is switched on. Android only: it returns through a deep link.</summary>
        public bool GoogleAvailable { get; private set; }

        public void CheckGoogle()
        {
            if (Configured && Application.platform == RuntimePlatform.Android) StartCoroutine(SettingsRoutine());
        }

        private IEnumerator SettingsRoutine()
        {
            using (var req = UnityWebRequest.Get(_cfg.url.TrimEnd('/') + "/auth/v1/settings"))
            {
                req.SetRequestHeader("apikey", _cfg.key);
                req.timeout = 8;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) yield break;
                var s = JsonUtility.FromJson<AuthSettings>(req.downloadHandler.text);
                GoogleAvailable = s != null && s.external != null && s.external.google;
            }
        }

        /// <summary>Claims a unique name. error: "name_taken", "invalid_name" or "offline".</summary>
        public void ClaimName(string name, Action<bool, string> done) => StartCoroutine(FriendCall("fb_rename", ",\"p_name\":\"" + Escape(name) + "\"", r =>
        {
            if (r != null && r.ok) _save.playerName = name;
            done(r != null && r.ok, r == null ? "offline" : r.error);
        }));

        public void StartGoogleSignIn()
        {
            string verifier = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
            PlayerPrefs.SetString(VerifierKey, verifier); PlayerPrefs.Save(); // the game may be closed while the browser is open
            string challenge;
            using (var sha = SHA256.Create())
                challenge = Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            Application.OpenURL(_cfg.url.TrimEnd('/') + "/auth/v1/authorize?provider=google&redirect_to=" + UnityWebRequest.EscapeURL(RedirectUrl) +
                                "&prompt=select_account&code_challenge=" + challenge + "&code_challenge_method=s256");
        }

        /// <summary>Handles the deep link coming back from the browser. Ignores links that are not a sign-in we started.</summary>
        public void CompleteGoogleSignIn(string link, Action<LinkResultInfo> done)
        {
            if (!Configured || string.IsNullOrEmpty(link) || !link.StartsWith(RedirectUrl, StringComparison.Ordinal)) return;
            string verifier = PlayerPrefs.GetString(VerifierKey, "");
            int at = link.IndexOf("code=", StringComparison.Ordinal);
            if (verifier.Length == 0) return;
            PlayerPrefs.DeleteKey(VerifierKey);
            if (at < 0) { done(null); return; }
            string code = link.Substring(at + 5).Split('&', '#')[0];
            StartCoroutine(LinkRoutine(code, verifier, done));
        }

        private IEnumerator LinkRoutine(string code, string verifier, Action<LinkResultInfo> done)
        {
            string token = null;
            using (var req = new UnityWebRequest(_cfg.url.TrimEnd('/') + "/auth/v1/token?grant_type=pkce", "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes("{\"auth_code\":\"" + Escape(code) + "\",\"code_verifier\":\"" + verifier + "\"}"));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("apikey", _cfg.key);
                req.timeout = 12;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success) token = JsonUtility.FromJson<TokenResult>(req.downloadHandler.text)?.access_token;
            }
            if (string.IsNullOrEmpty(token)) { done(null); yield break; }
            bool ok = false; yield return EnsureRegistered(v => ok = v);
            if (!ok) { done(null); yield break; }
            string text = null;
            yield return Rpc("fb_google_link", "{" + Auth + "}", t => text = t, token);
            var r = text == null ? null : JsonUtility.FromJson<LinkResult>(text);
            done(r == null || !r.ok ? null : new LinkResultInfo { Restored = r.restored, Id = r.id, Name = r.name, CloudSave = r.save });
        }

        /// <summary>Keeps a copy of the progress online for players signed in with Google. The device secret is never included.</summary>
        public void UploadSave(Action<bool> done = null)
        {
            if (!Configured || !_save.googleLinked) { done?.Invoke(false); return; }
            var copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(_save));
            copy.playerSecret = ""; copy.playerId = "";
            string json = JsonUtility.ToJson(copy).Replace("\\", "\\\\").Replace("\"", "\\\"");
            StartCoroutine(AuthedRpc("fb_cloud_save", ",\"p_save\":\"" + json + "\"", text =>
                done?.Invoke(text != null && JsonUtility.FromJson<OkResult>(text).ok)));
        }
    }

    public sealed class LinkResultInfo
    {
        public bool Restored;
        public string Id, Name, CloudSave;
    }
}
