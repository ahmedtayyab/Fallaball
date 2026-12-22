using System.Collections;
using Fallaball.Core;
using UnityEngine;

namespace Fallaball.Game
{
    /// <summary>Who the player is (name, guest or Google) and the "what's new" note after an update.</summary>
    public sealed partial class GameBootstrap
    {
        private string _accountReturn = "Menu";
        private bool _accountPostponed; // offline: ask again next launch

        private void WireAccount()
        {
            _ui.GuestChosen += name => SubmitName(name, FinishAccount);
            _ui.GoogleChosen += name =>
            {
                name = (name ?? "").Trim();
                if (name.Length == 0) { _online.StartGoogleSignIn(); return; } // a returning player gets their old name back
                SubmitName(name, () => _online.StartGoogleSignIn());
            };
            if (_save.totalRuns == 0) _save.lastSeenVersion = Application.version; // nothing is "new" to a new player
            _online.CheckGoogle();
            Application.deepLinkActivated += OnDeepLink;
            if (!string.IsNullOrEmpty(Application.absoluteURL)) OnDeepLink(Application.absoluteURL); // the game was closed meanwhile
            StartCoroutine(AccountWhenIdle());
        }

        private void SubmitName(string name, System.Action then)
        {
            name = (name ?? "").Trim();
            if (name.Length < 3 || name.Length > 16) { _ui.Toast("Name: 3-16 letters/numbers", Pal.Coral); return; }
            _online.ClaimName(name, (ok, error) =>
            {
                if (ok) { _saveService.Save(); then(); return; }
                if (error != "offline") { _ui.Toast(error == "name_taken" ? "That name is taken" : "Could not save name", Pal.Coral); return; }
                _accountPostponed = true;
                _ui.Toast("No connection. We'll ask again.", Pal.Coral);
                LeaveAccount();
            });
        }

        private void FinishAccount()
        {
            _save.profileDone = true; _saveService.Save();
            _online.UploadSave();
            _ui.Toast("Welcome, " + _save.playerName + "!", Pal.Teal);
            LeaveAccount();
        }

        private void LeaveAccount()
        {
            if (_ui.Current != "Account") return;
            if (_accountReturn == "Menu") { _ui.RefreshMenu(_run.Progression); _ui.Show("Menu"); }
            else if (_accountReturn == "Profile") ShowMyProfile();
            else _ui.Show(_accountReturn);
        }

        private void OpenAccount()
        {
            _accountReturn = _ui.Current;
            string name = _save.playerName;
            bool automatic = System.Text.RegularExpressions.Regex.IsMatch(name, "^Player[0-9]{4}$");
            _ui.ShowAccount(_save.totalRuns > 1 ? "CHOOSE YOUR NAME" : "SAVE YOUR PLAYER", automatic ? "" : name, _online.GoogleAvailable, _save.googleLinked);
            _ui.SetAccountId(_friendCode);
            if (string.IsNullOrEmpty(_friendCode)) _online.FetchFriendCode(code => { _friendCode = code; _ui.SetAccountId(code); });
        }

        /// <summary>
        /// Asked once, at the first calm moment after the player has finished a run: new players after their first fall,
        /// existing players as soon as they open the updated game.
        /// </summary>
        private IEnumerator AccountWhenIdle()
        {
            if (Application.isBatchMode || !_online.Configured || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-fbshots") >= 0) yield break;
            var wait = new WaitForSecondsRealtime(1.2f);
            while (true)
            {
                yield return wait;
                string screen = _ui.Current;
                if (_ui.PopupVisible || (screen != "Menu" && screen != "Daily" && screen != "Results")) continue;
                if (!_save.profileDone)
                {
                    if (_save.totalRuns >= 1 && !_accountPostponed) OpenAccount();
                }
                else if (_save.lastSeenVersion != Application.version && screen != "Results") ShowWhatsNew();
            }
        }

        private void ShowWhatsNew()
        {
            _save.lastSeenVersion = Application.version; _saveService.Save();
            var notes = Resources.Load<TextAsset>("WhatsNew");
            if (notes == null || _save.totalRuns == 0) return;
            _ui.ShowPopup(new PopupSpec { Badge = "VERSION " + Application.version, Title = "WHAT'S NEW", Accent = Pal.Teal, Celebrate = true, Body = notes.text.Trim(), PrimaryLabel = "GOT IT" });
        }

        private void AskLogOut() => _ui.ShowPopup(new PopupSpec
        {
            Title = "LOG OUT?", Accent = Pal.Coral, PrimaryLabel = "LOG OUT", Primary = LogOut, SecondaryLabel = "CANCEL",
            Body = "Your progress stays saved in your Google account.\nThis phone starts fresh as a guest until you sign in again."
        });

        /// <summary>Only goes ahead once the progress is safely online.</summary>
        private void LogOut() => _online.UploadSave(saved =>
        {
            if (!saved) { _ui.Toast("No connection. Still signed in.", Pal.Coral); return; }
            AccountRestore.SignOut(_save);
            _online.StartNewGuest();
            _friendCode = null; _friendIds.Clear();
            _saveService.Save();
            _run.SetBallSkin(_cfg.FindBall(_save.equippedBall));
            Notifications.Sync(_save, _online, Today);
            GoToMenu();
            _ui.Toast("Logged out", Pal.Teal);
        });

        private void OnDeepLink(string url) => _online.CompleteGoogleSignIn(url, result =>
        {
            if (result == null) { _ui.Toast("Google sign-in did not finish", Pal.Coral); return; }
            if (result.Restored)
            {
                AccountRestore.Apply(_save, result.Id, result.Name, result.CloudSave);
                _online.OnIdentityChanged();
                _friendCode = null; _friendIds.Clear();
                _saveService.Save();
                _run.SetBallSkin(_cfg.FindBall(_save.equippedBall));
                Notifications.Sync(_save, _online, Today);
                GoToMenu();
                _ui.Toast("Welcome back, " + _save.playerName + "!", Pal.Teal);
                return;
            }
            _save.googleLinked = true; _save.signedOut = false; _saveService.Save();
            _online.UploadSave();
            if (_ui.Current == "Profile") ShowMyProfile(); // drop the sign-in button straight away
            bool named = !System.Text.RegularExpressions.Regex.IsMatch(_save.playerName, "^Player[0-9]{4}$");
            if (named) { if (_ui.Current == "Account") FinishAccount(); else _ui.Toast("Signed in with Google", Pal.Teal); }
            else _ui.ShowAccount("CHOOSE YOUR NAME", "", _online.GoogleAvailable, true);
        });
    }
}
