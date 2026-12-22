using System;
using System.Collections.Generic;
using Fallaball.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Fallaball.Game
{
    /// <summary>Leaderboard, player profile and daily-rewards screens (second half of UiManager).</summary>
    public sealed partial class UiManager
    {
        public event Action RanksClicked, DailyClicked, ProfileClicked, ClaimDailyClicked, ProfileAccountClicked, CopyIdClicked;
        public event Action<int> ClaimMissionClicked;
        public event Action<bool> BoardSelected, ScopeSelected;   // weekly? / friends only?
        public event Action CopyFriendCodeClicked;
        public event Action<string> PlayerClicked, RenameSubmitted, AddFriendSubmitted, RemoveFriendClicked;

        private readonly Dictionary<string, Texture2D> _skinTextures = new Dictionary<string, Texture2D>();

        private Texture2D SkinTexture(BallDefinition d)
        {
            if (!_skinTextures.TryGetValue(d.id, out var t)) { t = ProceduralTextures.BallSkin(d); _skinTextures[d.id] = t; }
            return t;
        }

        private RectTransform BallDisc(Transform parent, BallDefinition def, float size, bool dim = false)
        {
            var disc = _kit.Panel(parent, "Ball_" + (def != null ? def.id : "none"), dim ? new Color(0.75f, 0.77f, 0.9f, 1f) : Color.white);
            disc.sprite = _kit.Disc; disc.type = Image.Type.Simple;
            disc.rectTransform.sizeDelta = new Vector2(size, size);
            if (def == null) return disc.rectTransform;
            disc.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var rr = _kit.Rect("Skin", disc.rectTransform); UiKit.Stretch(rr);
            var raw = rr.gameObject.AddComponent<RawImage>();
            raw.texture = SkinTexture(def); raw.uvRect = new Rect(0.25f, 0.02f, 0.5f, 0.96f); raw.raycastTarget = false;
            raw.color = dim ? new Color(1, 1, 1, 0.3f) : Color.white;
            return disc.rectTransform;
        }

        private RectTransform ScrollList(Transform parent, string name, float l, float b, float r, float t, float spacing, out ScrollRect scroll, bool grid = false)
        {
            var root = _kit.Rect(name, parent); UiKit.Stretch(root, l, b, r, t);
            scroll = root.gameObject.AddComponent<ScrollRect>();
            var vp = _kit.Rect("Viewport", root); UiKit.Stretch(vp);
            vp.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.01f);
            vp.gameObject.AddComponent<RectMask2D>();
            var content = _kit.Rect("Content", vp);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(.5f, 1); content.sizeDelta = Vector2.zero;
            if (grid) content.gameObject.AddComponent<GridLayoutGroup>();
            else
            {
                var vl = content.gameObject.AddComponent<VerticalLayoutGroup>();
                vl.spacing = spacing; vl.childControlWidth = true; vl.childControlHeight = false; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
                vl.padding = new RectOffset(0, 0, 6, 30);
            }
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = vp; scroll.content = content; scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Elastic; scroll.scrollSensitivity = 40f;
            return content;
        }

        private static void ClearChildren(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject); }

        private RectTransform ScreenHeader(RectTransform s, string title)
        {
            var bg = _kit.Panel(s, "Bg", new Color(0.93f, 0.92f, 1f, 0.98f), false); UiKit.FullBleed(bg.rectTransform); bg.raycastTarget = true;
            var t = _kit.Text(s, title, 72, Pal.Ink);
            UiKit.Place(t.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -60), new Vector2(800, 120));
            var back = _kit.RoundIconButton(s, IconKind.Back, 110, Lilac, LilacDark, () => BackClicked?.Invoke());
            UiKit.Place((RectTransform)back.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -50), new Vector2(110, 110));
            return s;
        }

        // ------------------------------------------------------------------ leaderboard

        private TextMeshProUGUI _ranksStatus, _ranksReset, _myRankText;
        private RectTransform _ranksContent;
        private PressableButton _tabWeekly, _tabAll;
        private bool _weeklyBoard = true, _friendsOnly;
        private PressableButton _tabGlobal, _tabFriends, _rewardsButton;
        private RectTransform _ranksList, _friendTools;
        private TextMeshProUGUI _friendCodeText;
        private TMP_InputField _friendInput;
        private const float ListTop = 555f, FriendsListTop = 790f;

        private void BuildRanks()
        {
            var s = NewScreen("Ranks");
            ScreenHeader(s, "LEADERBOARD");
            _tabGlobal = TabButton(s, "GLOBAL", new Vector2(-200, -200), () => SelectScope(false));
            _tabFriends = TabButton(s, "FRIENDS", new Vector2(200, -200), () => SelectScope(true));
            _tabWeekly = TabButton(s, "WEEKLY", new Vector2(-200, -310), () => SelectBoard(true));
            _tabAll = TabButton(s, "ALL-TIME", new Vector2(200, -310), () => SelectBoard(false));
            _ranksReset = _kit.Text(s, "", 34, Pal.InkSoft, TextAlignmentOptions.Center, false);
            UiKit.Place(_ranksReset.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -410), new Vector2(1000, 50));
            _rewardsButton = _kit.Button(s, "SEASON REWARDS  >", new Vector2(480, 72), Pal.Orange, MaterialLibrary.Hex("#D9741A"), Color.white, () => SeasonInfoClicked?.Invoke(), 36, IconKind.Trophy);
            UiKit.Place((RectTransform)_rewardsButton.transform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -462), new Vector2(480, 72));
            Stylize(_rewardsButton.GetComponentInChildren<TextMeshProUGUI>(), Color.white, 0.2f);
            BuildFriendTools(s);
            _ranksContent = ScrollList(s, "List", 30, 190, 30, ListTop, 14, out var ranksScroll);
            _ranksList = (RectTransform)ranksScroll.transform;
            _ranksStatus = _kit.Text(s, "", 40, Pal.InkSoft, TextAlignmentOptions.Center, false);
            _ranksStatus.textWrappingMode = TextWrappingModes.Normal;
            UiKit.Place(_ranksStatus.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -80), new Vector2(900, 200));
            var me = _kit.Panel(s, "MyRank", Pal.Ink);
            UiKit.Place(me.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 40), new Vector2(1000, 120));
            _myRankText = _kit.Text(me.rectTransform, "", 42, Color.white); UiKit.Stretch(_myRankText.rectTransform);
        }

        private PressableButton TabButton(Transform s, string label, Vector2 pos, Action onClick)
        {
            var b = _kit.Button(s, label, new Vector2(380, 90), Lilac, LilacDark, Color.white, onClick, 42);
            UiKit.Place((RectTransform)b.transform, new Vector2(.5f, 1), new Vector2(.5f, 1), pos, new Vector2(380, 90));
            return b;
        }

        private void BuildFriendTools(Transform s)
        {
            _friendTools = _kit.Rect("FriendTools", s);
            UiKit.Place(_friendTools, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -550), new Vector2(1000, 230));
            _friendCodeText = _kit.Text(_friendTools, "", 42, Pal.Ink, TextAlignmentOptions.MidlineLeft);
            UiKit.Place(_friendCodeText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -5), new Vector2(660, 90));
            var copy = _kit.Button(_friendTools, "COPY", new Vector2(290, 90), Lilac, LilacDark, Color.white, () => CopyFriendCodeClicked?.Invoke(), 38);
            UiKit.Place((RectTransform)copy.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-10, -5), new Vector2(290, 90));
            _friendInput = BuildInput(_friendTools, Vector2.zero);
            _friendInput.characterLimit = 8;
            ((TextMeshProUGUI)_friendInput.placeholder).text = "Friend's code";
            UiKit.Place((RectTransform)_friendInput.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(10, 15), new Vector2(660, 100));
            var add = _kit.Button(_friendTools, "ADD", new Vector2(290, 100), Pal.Teal, Pal.TealDark, Color.white, () => AddFriendSubmitted?.Invoke(_friendInput.text), 42);
            UiKit.Place((RectTransform)add.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-10, 15), new Vector2(290, 100));
        }

        public void SetFriendCode(string code) => _friendCodeText.text = "Your code:  " + (string.IsNullOrEmpty(code) ? "…" : code);
        public void ClearFriendInput() => _friendInput.text = "";

        private void SelectScope(bool friends)
        {
            _friendsOnly = friends;
            ScopeSelected?.Invoke(friends);
        }

        private void SelectBoard(bool weekly)
        {
            _weeklyBoard = weekly;
            SetTabColors();
            BoardSelected?.Invoke(weekly);
        }

        private void SetTabColors()
        {
            SetFace(_tabWeekly, _weeklyBoard ? Pal.Coral : Lilac, _weeklyBoard ? Pal.CoralDark : LilacDark);
            SetFace(_tabAll, !_weeklyBoard ? Pal.Coral : Lilac, !_weeklyBoard ? Pal.CoralDark : LilacDark);
            SetFace(_tabGlobal, !_friendsOnly ? Pal.Teal : Lilac, !_friendsOnly ? Pal.TealDark : LilacDark);
            SetFace(_tabFriends, _friendsOnly ? Pal.Teal : Lilac, _friendsOnly ? Pal.TealDark : LilacDark);
        }

        private static void SetFace(PressableButton b, Color face, Color shadow)
        {
            b.GetComponent<Image>().color = shadow;
            b.transform.Find("Face").GetComponent<Image>().color = face;
        }

        public bool WeeklyBoardSelected => _weeklyBoard;

        public bool FriendsBoardSelected => _friendsOnly;

        public void OpenRanks(bool weekly, bool friends = false)
        {
            _weeklyBoard = weekly; _friendsOnly = friends; SetTabColors();
            _friendTools.gameObject.SetActive(friends);
            _rewardsButton.gameObject.SetActive(!friends);   // season prizes are decided on the global board
            _ranksList.offsetMax = new Vector2(_ranksList.offsetMax.x, -(friends ? FriendsListTop : ListTop));
            var next = NextWeekStartUtc() - DateTime.UtcNow;
            _ranksReset.text = weekly ? $"Season resets in {(int)next.TotalDays}d {next.Hours}h" : "Best score ever";
            ClearChildren(_ranksContent); _ranksStatus.text = "Loading…"; _myRankText.text = "";
            Show("Ranks");
        }

        public static DateTime NextWeekStartUtc()
        {
            var now = DateTime.UtcNow.Date;
            int add = ((int)DayOfWeek.Monday - (int)now.DayOfWeek + 7) % 7; if (add == 0) add = 7;
            return now.AddDays(add);
        }

        /// <param name="entries">null = could not reach the server</param>
        public void PopulateRanks(LeaderboardEntry[] entries, string myId, string unavailableMessage, string myLine)
        {
            ClearChildren(_ranksContent);
            _myRankText.text = myLine;
            if (entries == null) { _ranksStatus.text = unavailableMessage; return; }
            if (entries.Length == 0) { _ranksStatus.text = "No scores yet this season.\nBe the first!"; return; }
            _ranksStatus.text = "";
            foreach (var e in entries)
            {
                var entry = e;
                bool me = entry.id == myId;
                var row = _kit.Panel(_ranksContent, "Row" + entry.rank, me ? MaterialLibrary.Hex("#FFF2CC") : Color.white);
                row.rectTransform.sizeDelta = new Vector2(0, 120);
                row.raycastTarget = true;
                var pb = row.gameObject.AddComponent<PressableButton>(); pb.OnClick = () => PlayerClicked?.Invoke(entry.id); pb.OnClickSound = () => _kit.ClickSound?.Invoke();
                Color medal = entry.rank == 1 ? Pal.Sun : entry.rank == 2 ? MaterialLibrary.Hex("#C0C6D6") : entry.rank == 3 ? MaterialLibrary.Hex("#E0955A") : Pal.InkSoft;
                var rk = _kit.Text(row.rectTransform, "#" + entry.rank, 46, medal, TextAlignmentOptions.MidlineLeft);
                UiKit.Place(rk.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(26, 0), new Vector2(130, 80));
                var disc = BallDisc(row.rectTransform, _cfg.FindBall(entry.equipped_ball), 84);
                UiKit.Place(disc, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(180, 0), new Vector2(84, 84));
                var nm = _kit.Text(row.rectTransform, entry.name, 40, Pal.Ink, TextAlignmentOptions.MidlineLeft);
                UiKit.Place(nm.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(290, 16), new Vector2(420, 56));
                var tier = _kit.Text(row.rectTransform, Ranks.NameOf(entry.score) + " · Lv " + entry.level, 28, Pal.InkSoft, TextAlignmentOptions.MidlineLeft, false);
                UiKit.Place(tier.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(290, -26), new Vector2(420, 40));
                var sc = _kit.Text(row.rectTransform, entry.score.ToString("N0"), 46, Pal.Coral, TextAlignmentOptions.MidlineRight);
                UiKit.Place(sc.rectTransform, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-26, 0), new Vector2(260, 80));
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(_ranksContent);
        }

        // ------------------------------------------------------------------ profile

        private TextMeshProUGUI _profName, _profTier, _profStats, _profLibTitle;
        private RectTransform _profDiscHolder, _profLibrary, _profSelfTools;
        private TMP_InputField _nameInput;
        private PressableButton _profRemove;
        private string _profShownId;
        private Image _profTierFill;

        private void BuildProfile()
        {
            var s = NewScreen("Profile");
            ScreenHeader(s, "PROFILE");
            _profDiscHolder = _kit.Rect("Disc", s);
            UiKit.Place(_profDiscHolder, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -190), new Vector2(240, 240));
            _profName = _kit.Text(s, "", 64, Pal.Ink);
            UiKit.Place(_profName.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -440), new Vector2(900, 90));
            _profTier = _kit.Text(s, "", 40, Pal.Coral);
            UiKit.Place(_profTier.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -520), new Vector2(900, 60));
            var bar = _kit.Panel(s, "TierBar", new Color(0.35f, 0.38f, 0.65f, 0.2f)); bar.sprite = _kit.Circle;
            UiKit.Place(bar.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -588), new Vector2(520, 24));
            _profTierFill = _kit.Panel(bar.rectTransform, "Fill", Pal.Coral); _profTierFill.sprite = _kit.Circle; UiKit.Stretch(_profTierFill.rectTransform);
            _profStats = _kit.Text(s, "", 38, Pal.InkSoft, TextAlignmentOptions.Center, false);
            _profStats.textWrappingMode = TextWrappingModes.Normal;
            UiKit.Place(_profStats.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -625), new Vector2(980, 110));
            _profLibTitle = _kit.Text(s, "SKIN LIBRARY", 44, Pal.Ink, TextAlignmentOptions.MidlineLeft);
            UiKit.Place(_profLibTitle.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(50, -760), new Vector2(900, 60));
            _profLibrary = ScrollList(s, "Library", 40, 390, 40, 830, 0, out _, true);
            var grid = _profLibrary.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(150, 190); grid.spacing = new Vector2(18, 14); grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 5; grid.padding = new RectOffset(4, 4, 6, 20);

            _profRemove = _kit.Button(s, "REMOVE FRIEND", new Vector2(500, 100), Pal.Coral, Pal.CoralDark, Color.white, () => RemoveFriendClicked?.Invoke(_profShownId), 38);
            UiKit.Place((RectTransform)_profRemove.transform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 120), new Vector2(500, 100));

            _profSelfTools = _kit.Rect("SelfTools", s);
            UiKit.Place(_profSelfTools, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 40), new Vector2(1000, 330));
            _nameInput = BuildInput(_profSelfTools, new Vector2(0, 230));
            var save = _kit.Button(_profSelfTools, "SAVE NAME", new Vector2(460, 100), Pal.Teal, Pal.TealDark, Color.white, () => RenameSubmitted?.Invoke(_nameInput.text), 40);
            UiKit.Place((RectTransform)save.transform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(-245, 100), new Vector2(460, 100));
            var copy = _kit.Button(_profSelfTools, "COPY PLAYER ID", new Vector2(460, 100), Lilac, LilacDark, Color.white, () => ProfileAccountClicked?.Invoke(), 34);
            _profAccountButton = copy;
            _profAccountLabel = copy.GetComponentInChildren<TextMeshProUGUI>();
            UiKit.Place((RectTransform)copy.transform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(245, 100), new Vector2(460, 100));
            _profHint = _kit.Text(_profSelfTools, "", 28, Pal.InkSoft, TextAlignmentOptions.Center, false);
            UiKit.Place(_profHint.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 5), new Vector2(1000, 80));
            _profHint.raycastTarget = true; // tapping the ID copies it
            var tap = _profHint.gameObject.AddComponent<PressableButton>(); tap.OnClick = () => CopyIdClicked?.Invoke(); tap.OnClickSound = () => _kit.ClickSound?.Invoke();
        }

        private TMP_InputField BuildInput(Transform parent, Vector2 pos)
        {
            var root = _kit.Panel(parent, "NameInput", Color.white);
            UiKit.Place(root.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), pos, new Vector2(760, 100));
            root.raycastTarget = true;
            var area = _kit.Rect("Text Area", root.rectTransform); UiKit.Stretch(area, 30, 10, 30, 10);
            area.gameObject.AddComponent<RectMask2D>();
            var text = _kit.Text(area, "", 46, Pal.Ink, TextAlignmentOptions.MidlineLeft); UiKit.Stretch(text.rectTransform);
            var ph = _kit.Text(area, "Your name", 46, new Color(0.5f, 0.52f, 0.7f, 0.7f), TextAlignmentOptions.MidlineLeft); UiKit.Stretch(ph.rectTransform);
            var input = root.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area; input.textComponent = text; input.placeholder = ph; input.characterLimit = 16;
            input.contentType = TMP_InputField.ContentType.Alphanumeric;
            input.targetGraphic = root;
            return input;
        }

        private TextMeshProUGUI _profAccountLabel, _profHint;
        private PressableButton _profAccountButton;

        public void SetProfileAccount(string code, bool offerGoogle, bool signedIn)
        {
            _profAccountLabel.text = signedIn ? "LOG OUT" : offerGoogle ? "SIGN IN WITH GOOGLE" : "COPY PLAYER ID";
            SetFace(_profAccountButton, signedIn ? Pal.Coral : Lilac, signedIn ? Pal.CoralDark : LilacDark);
            string id = string.IsNullOrEmpty(code) ? "" : "Player ID " + code + "  (tap to copy)\n";
            _profHint.text = id + (signedIn ? "Signed in with Google" : "Guest: progress is lost if you uninstall");
        }

        public void ShowProfile(PublicProfile p, bool isMe, string statusLine, bool isFriend = false)
        {
            _profRemove.gameObject.SetActive(!isMe && isFriend);
            _profShownId = p.id;
            _profName.text = p.name;
            int tier = Ranks.TierOf(p.best_score);
            _profTier.text = Ranks.Names[tier].ToUpper() + (tier < Ranks.Names.Length - 1 ? "  ·  next at " + Ranks.NextThreshold(p.best_score).ToString("N0") : "  ·  top tier");
            _profTierFill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.04f, Ranks.Progress(p.best_score)), 1f);
            _profStats.text = $"Best score {p.best_score:N0}   ·   Best depth {p.best_depth:N0} m\nLevel {p.level}   ·   {p.total_runs} runs" + (string.IsNullOrEmpty(statusLine) ? "" : "\n" + statusLine);
            ClearChildren(_profDiscHolder);
            var disc = BallDisc(_profDiscHolder, _cfg.FindBall(p.equipped_ball), 240); UiKit.Stretch(disc);
            var owned = new HashSet<string>(p.owned_balls ?? new string[0]);
            _profLibTitle.text = "SKIN LIBRARY  " + owned.Count + "/" + _cfg.balls.Length;
            ClearChildren(_profLibrary);
            foreach (var def in _cfg.balls)
            {
                bool has = owned.Contains(def.id);
                var cell = _kit.Rect("Cell_" + def.id, _profLibrary);
                var d = BallDisc(cell, def, 120, !has); UiKit.Place(d, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -10), new Vector2(120, 120));
                if (def.id == p.equipped_ball) { var ring = _kit.Panel(cell, "Equipped", Pal.Coral); ring.sprite = _kit.Circle; UiKit.Place(ring.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -150), new Vector2(110, 12)); }
                var n = _kit.Text(cell, def.displayName, 24, has ? Pal.Ink : Pal.InkSoft, TextAlignmentOptions.Center, false);
                UiKit.Place(n.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -165), new Vector2(150, 34));
                if (!has) { var lk = _kit.Icon(cell, IconKind.Lock, 44, new Color(0.3f, 0.33f, 0.6f, 0.9f)); UiKit.Place(lk.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -70), new Vector2(44, 44)); }
            }
            _profSelfTools.gameObject.SetActive(isMe);
            if (isMe) _nameInput.text = p.name;
            Show("Profile");
        }

        // ------------------------------------------------------------------ daily rewards + missions

        private TextMeshProUGUI _dailyInfo;
        private RectTransform _dailyDays, _dailyMissions;
        private PressableButton _dailyClaim;

        private void BuildDaily()
        {
            var s = NewScreen("Daily");
            ScreenHeader(s, "DAILY");
            var t = _kit.Text(s, "LOGIN STREAK", 44, Pal.Ink, TextAlignmentOptions.MidlineLeft);
            UiKit.Place(t.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(50, -230), new Vector2(700, 60));
            _dailyInfo = _kit.Text(s, "", 34, Pal.InkSoft, TextAlignmentOptions.MidlineRight, false);
            UiKit.Place(_dailyInfo.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-50, -230), new Vector2(500, 60));
            _dailyDays = _kit.Rect("Days", s);
            UiKit.Place(_dailyDays, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -310), new Vector2(1000, 200));
            var g = _dailyDays.gameObject.AddComponent<HorizontalLayoutGroup>(); g.spacing = 10; g.childControlWidth = g.childControlHeight = true; g.childForceExpandWidth = g.childForceExpandHeight = true;
            _dailyClaim = _kit.Button(s, "CLAIM", new Vector2(520, 130), Pal.Coral, Pal.CoralDark, Color.white, () => ClaimDailyClicked?.Invoke(), 58);
            UiKit.Place((RectTransform)_dailyClaim.transform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -540), new Vector2(520, 130));
            var mt = _kit.Text(s, "TODAY'S MISSIONS", 44, Pal.Ink, TextAlignmentOptions.MidlineLeft);
            UiKit.Place(mt.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(50, -700), new Vector2(700, 60));
            _dailyMissions = _kit.Rect("Missions", s);
            UiKit.Place(_dailyMissions, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -770), new Vector2(1000, 760));
            var v = _dailyMissions.gameObject.AddComponent<VerticalLayoutGroup>(); v.spacing = 16; v.childControlWidth = true; v.childControlHeight = false; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            _dailyMissions.pivot = new Vector2(.5f, 1);
        }

        public void ShowDaily(SaveData save, int today)
        {
            bool can = DailyRewards.CanClaim(save, today);
            int idx = DailyRewards.PendingDayIndex(save, today);
            _dailyInfo.text = "Streak: " + save.loginStreak + (save.loginStreak == 1 ? " day" : " days");
            ClearChildren(_dailyDays);
            for (int i = 0; i < DailyRewards.Coins.Length; i++)
            {
                bool done = can ? i < idx : i <= idx;
                bool current = can && i == idx;
                var cell = _kit.Panel(_dailyDays, "Day" + (i + 1), current ? MaterialLibrary.Hex("#FFE49A") : done ? new Color(0.7f, 0.9f, 0.85f, 1f) : Color.white);
                var d = _kit.Text(cell.rectTransform, "DAY " + (i + 1), 22, Pal.InkSoft, TextAlignmentOptions.Center, false);
                UiKit.Place(d.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -28), new Vector2(130, 34));
                var ic = _kit.Icon(cell.rectTransform, done ? IconKind.Check : IconKind.Coin, 56, done ? Pal.TealDark : Pal.Sun);
                UiKit.Place(ic.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 0), new Vector2(56, 56));
                var c = _kit.Text(cell.rectTransform, DailyRewards.Coins[i].ToString(), 34, Pal.Ink);
                UiKit.Place(c.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 32), new Vector2(130, 44));
            }
            _dailyClaim.Interactable = can;
            var label = _dailyClaim.GetComponentInChildren<TextMeshProUGUI>();
            label.text = can ? "CLAIM +" + DailyRewards.Coins[idx] : "COME BACK TOMORROW";
            label.fontSize = can ? 58 : 36;
            SetFace(_dailyClaim, can ? Pal.Coral : MaterialLibrary.Hex("#A5ABD6"), can ? Pal.CoralDark : MaterialLibrary.Hex("#848BB8"));

            ClearChildren(_dailyMissions);
            var missions = Missions.ForDay(today);
            for (int i = 0; i < 3; i++)
            {
                int index = i; var m = missions[i];
                int prog = Mathf.Min(save.missionProgress[i], m.Target);
                bool complete = prog >= m.Target, claimed = save.missionClaimed[i];
                var row = _kit.Panel(_dailyMissions, "Mission" + i, Color.white); row.rectTransform.sizeDelta = new Vector2(0, 190);
                var desc = _kit.Text(row.rectTransform, m.Describe(), 40, Pal.Ink, TextAlignmentOptions.MidlineLeft);
                UiKit.Place(desc.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -42), new Vector2(620, 56));
                var bar = _kit.Panel(row.rectTransform, "Bar", new Color(0.35f, 0.38f, 0.65f, 0.2f)); bar.sprite = _kit.Circle;
                UiKit.Place(bar.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(36, 40), new Vector2(470, 26));
                bar.rectTransform.pivot = new Vector2(0, 0); bar.rectTransform.anchoredPosition = new Vector2(36, 40);
                var fill = _kit.Panel(bar.rectTransform, "Fill", Pal.Teal); fill.sprite = _kit.Circle; UiKit.Stretch(fill.rectTransform);
                fill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.03f, (float)prog / m.Target), 1);
                var pt = _kit.Text(row.rectTransform, prog + "/" + m.Target, 28, Pal.InkSoft, TextAlignmentOptions.MidlineLeft, false);
                UiKit.Place(pt.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(520, 40), new Vector2(180, 40)); pt.rectTransform.pivot = new Vector2(0, 0); pt.rectTransform.anchoredPosition = new Vector2(522, 27);
                string lbl = claimed ? "DONE" : complete ? "+" + m.RewardCoins : m.RewardCoins.ToString();
                var btn = _kit.Button(row.rectTransform, lbl, new Vector2(230, 110), complete && !claimed ? Pal.Coral : MaterialLibrary.Hex("#A5ABD6"), complete && !claimed ? Pal.CoralDark : MaterialLibrary.Hex("#848BB8"), Color.white, () => ClaimMissionClicked?.Invoke(index), 40, claimed ? (IconKind?)null : IconKind.Coin);
                btn.Interactable = complete && !claimed;
                UiKit.Place((RectTransform)btn.transform, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-30, 0), new Vector2(230, 110));
            }
        }
    }
}
