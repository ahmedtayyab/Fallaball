using System;
using TMPro;
using UnityEngine;

namespace Fallaball.Game
{
    /// <summary>One-time "who are you" screen: pick a name, then stay a guest or sign in with Google.</summary>
    public sealed partial class UiManager
    {
        public event Action<string> GuestChosen, GoogleChosen;

        private TextMeshProUGUI _accTitle, _accId, _accWarn;
        private TMP_InputField _accName;
        private PressableButton _accGoogle, _accGuest;

        private void BuildAccount()
        {
            var s = NewScreen("Account");
            var back = _kit.Panel(s, "Back", new Color(0.93f, 0.93f, 1f, 1f), false); UiKit.FullBleed(back.rectTransform); back.raycastTarget = true;
            _accTitle = _kit.Text(s, "", 72, Pal.Ink);
            UiKit.Place(_accTitle.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -230), new Vector2(1000, 100));
            _accId = _kit.Text(s, "", 38, Pal.InkSoft, TextAlignmentOptions.Center, false);
            UiKit.Place(_accId.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -350), new Vector2(1000, 60));
            _accName = BuildInput(s, Vector2.zero);
            UiKit.Place((RectTransform)_accName.transform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -470), new Vector2(760, 110));
            var rule = _kit.Text(s, "3-16 letters or numbers", 30, Pal.InkSoft, TextAlignmentOptions.Center, false);
            UiKit.Place(rule.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -595), new Vector2(900, 44));
            _accGoogle = _kit.Button(s, "SIGN IN WITH GOOGLE", new Vector2(760, 130), Pal.Coral, Pal.CoralDark, Color.white, () => GoogleChosen?.Invoke(_accName.text), 46);
            _accGuest = _kit.Button(s, "PLAY AS GUEST", new Vector2(760, 130), Pal.Teal, Pal.TealDark, Color.white, () => GuestChosen?.Invoke(_accName.text), 46);
            _accWarn = _kit.Text(s, "", 34, Pal.InkSoft, TextAlignmentOptions.Top, false);
            _accWarn.textWrappingMode = TextWrappingModes.Normal;
            UiKit.Place(_accWarn.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -1010), new Vector2(880, 220));
        }

        /// <param name="suggestion">Name already chosen by the player, or empty for an automatic "Player1234" one.</param>
        public void ShowAccount(string title, string suggestion, bool google, bool signedIn)
        {
            _accTitle.text = title;
            _accName.text = suggestion;
            _accGoogle.gameObject.SetActive(google && !signedIn);
            UiKit.Place((RectTransform)_accGoogle.transform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -680), new Vector2(760, 130));
            UiKit.Place((RectTransform)_accGuest.transform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, google && !signedIn ? -840 : -680), new Vector2(760, 130));
            _accGuest.GetComponentInChildren<TextMeshProUGUI>().text = signedIn ? "SAVE NAME" : "PLAY AS GUEST";
            _accWarn.text = signedIn ? "Signed in with Google. Your progress is saved online."
                : "A guest's progress is lost if you uninstall the game, clear its data or lose the phone." +
                  (google ? "\nSign in with Google to keep it." : "");
            Show("Account");
        }

        public void SetAccountId(string code) => _accId.text = string.IsNullOrEmpty(code) ? "" : "Player ID:  " + code;
    }
}
