using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using RuneMathMage.AI;
using RuneMathMage.Art;
using RuneMathMage.Battle;
using RuneMathMage.Drawing;
using RuneMathMage.UI;
using RuneMathMage.World;
using RuneMathMage.Audio;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RuneMathMage.Core
{
    /// <summary>
    /// Màn chơi chính: thế giới 2.5D (khám phá bản đồ → vào đấu trường → đánh boss) + HUD kiểu nhập vai.
    /// Bố cục HUD theo ảnh tham khảo: chân dung + thanh máu (trái trên), tên & máu boss (giữa trên),
    /// minimap (phải trên), bảng vẽ (giữa dưới), thanh kỹ năng 1–7 (phải dưới).
    /// Logic trận đấu nằm trong BattleSession; màn này chỉ hiển thị và điều phối hoạt ảnh.
    /// </summary>
    public class BattleScreen : ScreenBase
    {
        static readonly Key[] DigitKeys = { Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
        static readonly Key[] NumpadKeys = { Key.Numpad0, Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9 };
        static readonly Color Magic = new Color(0.45f, 0.9f, 1f);
        const float MapPxPerMeter = 5.2f;

        readonly BattleSession _s;
        WorldController _world;
        bool _ready, _busy, _inBattle, _questionAnimating;
        float _time, _bannerTimer;

        // HUD trái trên
        Text _playerName, _hpText, _timeText, _levelText;
        Image _hpFill, _timeFill, _portrait;
        // HUD giữa trên
        RectTransform _bossHud, _objectiveHud;
        Text _bossName, _objective;
        Image _bossFill;
        RectTransform _bossTicks;
        Image _bossBadge;
        Text _bossBadgeText, _bossHpText;
        readonly List<(Image bg, Text label)> _bossChips = new List<(Image, Text)>();
        // Hàng trạng thái dưới thanh boss: gồng đòn · dấu hệ · khiên kép
        readonly List<(Image bg, Text label)> _statusChips = new List<(Image, Text)>();
        Text _comboText;
        int _shownCombo;
        float _comboPunch;
        bool _heavyShown;
        readonly List<Image> _overlayStars = new List<Image>();
        // Vùng chí mạng trên thanh thời gian
        Image _critZone, _critMarker;
        // Bố cục khung câu hỏi
        const float CardW = 1060f, CardX = 120f;
        RectTransform _questionCardRect;
        Image _levelPill;   // nhãn cấp độ câu hỏi (Nhận biết / Thông hiểu / Vận dụng) trên mép khung câu hỏi
        Text _levelPillText;
        Image _bannerFrame, _boardGlow, _boardFrame;
        // Thanh bước trên bảng vẽ: 1. Vẽ đáp án → 2. Vẽ ấn chú
        RectTransform _stepper;
        readonly List<(Image bg, Text label)> _steps = new List<(Image, Text)>();
        Text _timerLabel;
        // Minimap
        RectTransform _mapImage, _mapArrow;
        readonly List<Image> _mapBossDots = new List<Image>();
        Vector2 _mapOrigin;
        // Khiên câu hỏi
        RectTransform _questionPlate;
        Text _questionText, _questionSub;
        CanvasGroup _questionGroup, _questionCard;
        static readonly Color GlyphShield = new Color(1f, 0.28f, 0.82f);   // hồng tím: nổi trên khiên xanh, boss xanh lá, trời xanh
        Text _cardPrompt;
        readonly Text[] _cardOptions = new Text[4];
        bool _useCard;
        // Bảng vẽ
        RectTransform _boardPanel;
        DrawingBoard _board;
        Image _runeGhost;
        Text _boardHeader;
        Button _castBtn, _clearBtn;
        // Thanh kỹ năng
        readonly List<(RectTransform rt, Image frame, Image icon, SpellDef spell)> _slots = new List<(RectTransform, Image, Image, SpellDef)>();
        readonly List<Text> _slotTags = new List<Text>();   // nhãn khắc chế trên mỗi ô (×2, ×½, HÚT, PHẢN)
        SpellDef _lastSpell; float _lastSpellTime = -10f;
        Text _hotbarHint;
        // AI
        RectTransform _aiPanel;
        Button _modelBtn;
        Button _aiToggle;
        bool _aiVisible;
        // Điều khiển bằng tay (webcam)
        HandControl _hand;
        // Chế độ "Bấm chọn": bàn phím đáp án thay cho bảng vẽ (cùng vị trí)
        RectTransform _pad;
        GameObject _boardButtons;
        readonly GameObject[] _padGroups = new GameObject[3]; // 0 = A–D, 1 = 0–9, 2 = ấn chú
        readonly List<(Button b, Text t)> _padChoice = new List<(Button, Text)>();
        readonly List<Button> _padDigits = new List<Button>();
        readonly List<(Button b, Image bg, Text tag)> _padRunes = new List<(Button, Image, Text)>();
        ControlMode _lastControl;
        // Bảng cài đặt trong trận (tạm dừng game)
        GameObject _settingsRoot;
        readonly List<Button> _settingsModes = new List<Button>();
        Slider _sfxSlider, _musicSlider;
        bool _settingsOpen;
        Texture2D _previewTex;
        Text _aiPrediction, _aiTop3, _aiMeta, _simText;
        // Khác
        Text _banner, _controlsHint, _loading;
        Image _flash;
        RectTransform _overlay;
        Text _overlayTitle, _overlayBody;
        RectTransform _overlayPanel;
        Button _overlayBtn;
        System.Action _overlayAction;
        // Đồng hồ câu hỏi (ngay trên bảng vẽ, nơi học sinh đang nhìn)
        RectTransform _timerPanel;
        Image _timerFill;
        Text _timerText;
        int _lastTick = -1;
        // Khung thông báo bắt đầu / kết thúc + nền cho dòng thông báo ngắn
        RectTransform _notice;
        CanvasGroup _noticeGroup;
        Text _noticeTitle, _noticeSub;
        Image _bannerBg;
        // Câu đố ngoài trận: cổng phong ấn sau mỗi boss, rương buff ở hành lang
        Puzzle _puzzle;
        bool _puzzleIconHidden;
        Image _cardIcon;
        // Hình minh hoạ của câu hỏi (bảng số liệu, đồng hồ, hình học...): nằm bên phải khung câu hỏi, chạm để phóng to
        RectTransform _cardPictureBox;
        Image _cardPicture;
        GameObject _zoomRoot;
        Image _zoomPicture;
        int _gatePending = -1;
        GameObject _gateRune;
        readonly List<BuffOrb> _orbs = new List<BuffOrb>();
        // Rương vật phẩm: qua mỗi boss 1 rương, tổng số rương theo số câu (5 câu 1 rương, ít nhất 1);
        // câu đố trong rương không lặp lại và không lấy từ bộ đề
        int _orbsSpawned;
        int MaxOrbsPerMatch
        {
            get
            {
                int questions = 0;
                foreach (var b in _s.Bosses) questions += b.questionsToDefeat;
                return Mathf.Clamp(questions / 5, 1, Mathf.Max(1, _s.Bosses.Count - 1));
            }
        }
        readonly HashSet<string> _usedRiddles = new HashSet<string>();
        // Hiệu ứng buff hiện trên người pháp sư (tạo khi có buff, gỡ khi buff hết)
        GameObject _shieldFx, _critFx, _timeFx;
        readonly List<(Image bg, Text label)> _buffChips = new List<(Image, Text)>();
        Data.Question _hintQuestion;
        readonly HashSet<int> _hintHidden = new HashSet<int>();

        class Puzzle
        {
            public string title, prompt;
            public GlyphClass expected;
            public GlyphKind kind;
            public Sprite icon, ghost;      // hình ấn chú trên khung câu đố / nét mờ để tô theo
            public float hideIconAt = -1f;  // > 0: ẩn hình sau thời điểm này (câu đố nhớ hình)
            public bool singleTry;          // rương buff: chỉ một lần thử
            public RuneMathMage.Data.Question question; // rương hỏi câu trong bộ đề (trắc nghiệm A–D hoặc số 0–9)
            public int attempts;
            public System.Action onSuccess, onFail;
        }

        class BuffOrb { public GameObject go; public float z; public BuffKind kind; public Text label; }

        public BattleScreen(GameApp app, BattleSession session) : base(app, "BattleScreen")
        {
            _s = session;
            BuildHud();
            BuildQuestionPlate();
            BuildQuestionCard();
            BuildBoard();
            BuildTimer();
            BuildHotbar();
            BuildAiPanel();
            _aiToggle = UIKit.Button(Root, GameApp.Key("Góc nhìn AI", "Tab"), ToggleAi, new Color(0.2f, 0.32f, 0.7f, 0.9f), 18);
            UIKit.Place((RectTransform)_aiToggle.transform, new Vector2(0f, 0f), new Vector2(34, 72), new Vector2(230, 40), new Vector2(0f, 0f));
            _aiToggle.gameObject.SetActive(false);   // đã bỏ nút Góc nhìn AI (máy tính vẫn bấm Tab để xem)
            BuildMinimapFrame();
            _hand = new HandControl(App, Root, _board, Cast, CanActByHand);
            BuildBuffChips();
            BuildOverlay();
            BuildNotice();
            BuildSettings();
            _lastControl = App.Control;
            SetBattleUI(false);
            _loading = UIKit.Label(Root, "Đang dựng đảo bay...", 44, Palette.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(_loading.rectTransform);
            var bg = UIKit.Image(Root, "LoadingBg", Palette.Bg);
            UIKit.Stretch(bg.rectTransform);
            _loading.transform.SetParent(bg.transform, true);
            _loadingRoot = bg.gameObject;
            App.StartCoroutine(Init());
        }

        GameObject _loadingRoot;

        IEnumerator Init()
        {
            yield return null; // cho khung "đang tải" hiện ra trước khi sinh art
            yield return null;
            // Trận phòng học luôn chơi thường (không AR) để cả lớp chơi giống nhau; AR chỉ dùng khi chơi một mình
            _world = WorldController.Create(_s.Bosses, App.ArMode && !App.InRoomMatch ? Root : null);
            if (_world.Ar != null)
            {
                // AR không có bản đồ hầm ngục nên bỏ minimap
                Root.Find("MinimapRing")?.gameObject.SetActive(false);
                // Lời nhắc/nút AR nằm dưới bảng thông báo, cài đặt và con trỏ tay
                _overlay.SetAsLastSibling();
                _settingsRoot.transform.SetAsLastSibling();
                _hand.BringToFront();
            }
            _world.ActiveArena = 0;
            _world.ArenaEntered += OnArenaEntered;
            _bossShots.Clear();
            foreach (var bo in _world.Bosses) _bossShots.Add(bo.CapturePortrait(256));
            BuildMinimap();
            // Chân dung HUD: dùng đúng ảnh chân dung của sảnh (ô hồ sơ) → mặt nằm giữa khung tròn; không có thì chụp model trong trận
            Texture2D shot = null;
            var curChar = RuneMathMage.Data.CharacterCatalog.Current;
            if (curChar != null) shot = CharacterStage.Portrait(curChar);
            if (shot == null)
            {
                if (_world.Ar != null) _world.Ar.WithMageVisible(() => shot = _world.Mage.CapturePortrait(256)); // AR: nhân vật đang ẩn chờ đặt
                else shot = _world.Mage.CapturePortrait(256);
            }
            if (shot != null) _portrait.sprite = Sprite.Create(shot, new Rect(0, 0, shot.width, shot.height), new Vector2(0.5f, 0.5f));
            _board.StrokeBegan += uv => { if (_world != null) _world.Glyph.BeginStroke(uv); };
            _board.StrokeMoved += uv => { if (_world != null) _world.Glyph.AddPoint(uv); };
            _board.Cleared += () => { if (_world != null) _world.Glyph.Clear(); };
            _world.Glyph.aspect = _board.Aspect;
            Object.Destroy(_loadingRoot);
            _ready = true;
            UpdateObjective();
            App.StartCoroutine(StartSequence());
        }

        /// <summary>Khung "TRẬN ĐẤU BẮT ĐẦU" + đếm ngược 3-2-1; pháp sư đứng chờ rồi mới đi.</summary>
        IEnumerator StartSequence()
        {
            _world.Exploring = false;
            string sub = $"{App.QuestionSet.title} · {_s.Bosses.Count} boss · đánh hết máu boss để qua phòng";
            Sfx.Play("charge", 0.6f);
            yield return Notice("TRẬN ĐẤU BẮT ĐẦU", sub, Palette.Gold, 1.5f);
            foreach (var n in new[] { "3", "2", "1" })
            {
                Sfx.Play("whoosh_in", 0.5f, 1.3f);
                yield return Notice(n, "Chuẩn bị...", Color.white, 0.3f);
            }
            Sfx.Play("holy", 0.7f);
            if (!_inBattle && _puzzle == null) _world.Exploring = true;
            Banner($"Tiến vào đảo bay! Hạ cả {_s.Bosses.Count} boss để giải cứu vương quốc.", Palette.Accent);
        }

        // =================================================================
        //  DỰNG HUD
        // =================================================================
        static Image Bar(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color fill, out Image fillImg, Vector2? pivot = null)
        {
            var bg = UIKit.Image(parent, name, new Color(0.1f, 0.17f, 0.42f, 0.85f), UIKit.Rounded);
            UIKit.Place(bg.rectTransform, anchor, pos, size, pivot);
            UIKit.Frame(bg.transform, new Color(fill.r, fill.g, fill.b, 0.7f), 2f);
            fillImg = UIKit.Image(bg.transform, "Fill", fill, UIKit.Rounded);
            UIKit.Stretch(fillImg.rectTransform, 3, 3, 3, 3);
            // Dải sáng phía trên để thanh trông bóng bẩy
            var shine = UIKit.Image(fillImg.transform, "Shine", new Color(1, 1, 1, 0.22f), UIKit.Rounded);
            UIKit.Stretch(shine.rectTransform, 2, 2, 2, 0);
            shine.rectTransform.anchorMin = new Vector2(0, 0.55f);
            return bg;
        }

        static void SetFill(Image fill, float k)
        {
            fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(k), 1f);
        }

        static float GetFill(Image fill) => fill.rectTransform.anchorMax.x;

        void BuildHud()
        {
            _flash = UIKit.Image(Root, "Flash", new Color(1, 0, 0, 0));
            UIKit.Stretch(_flash.rectTransform);
            _flash.raycastTarget = false;

            // ---- Trái trên: chân dung + máu + thời gian (đóng khung) ----
            var playerFrame = KidUI.Block(Root, "PlayerFrame", new Color(0.12f, 0.1f, 0.34f, 0.72f), 30f, true);
            UIKit.Place(playerFrame.rectTransform, new Vector2(0, 1), new Vector2(20, -18), new Vector2(560, 166), new Vector2(0, 1));
            KidUI.Stroke(playerFrame.transform, new Color(1f, 0.82f, 0.4f, 0.9f), 2.5f);
            playerFrame.raycastTarget = false;
            var portraitRing = UIKit.Image(Root, "PortraitRing", Palette.Gold, UIKit.Circle);
            UIKit.Place(portraitRing.rectTransform, new Vector2(0, 1), new Vector2(34, -30), new Vector2(140, 140), new Vector2(0, 1));
            var mask = UIKit.Image(portraitRing.transform, "PortraitMask", new Color(0.62f, 0.8f, 1f), UIKit.Circle);
            UIKit.Stretch(mask.rectTransform, 6, 6, 6, 6);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var face = UIKit.Image(mask.transform, "Mage", Color.white, ArtLibrary.MagePortrait());
            UIKit.Stretch(face.rectTransform);
            _portrait = face;
            face.raycastTarget = false;

            _playerName = UIKit.Label(Root, App.PlayerName, 30, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(_playerName.rectTransform, new Vector2(0, 1), new Vector2(190, -36), new Vector2(260, 40), new Vector2(0, 1));
            _playerName.gameObject.AddComponent<Outline>().effectColor = Color.black;
            _levelText = UIKit.Label(Root, "", 24, Palette.Gold, TextAnchor.MiddleRight, FontStyle.Bold);
            UIKit.Place(_levelText.rectTransform, new Vector2(0, 1), new Vector2(380, -36), new Vector2(180, 40), new Vector2(0, 1));
            _levelText.gameObject.AddComponent<Outline>().effectColor = Color.black;

            Bar(Root, "HpBar", new Vector2(0, 1), new Vector2(180, -80), new Vector2(380, 36), new Color(0.9f, 0.15f, 0.2f), out _hpFill, new Vector2(0, 1));
            _hpText = UIKit.Label(_hpFill.transform.parent, "", 22, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(_hpText.rectTransform);
            _hpText.gameObject.AddComponent<Outline>().effectColor = Color.black;
            Bar(Root, "TimeBar", new Vector2(0, 1), new Vector2(180, -122), new Vector2(330, 28), new Color(0.2f, 0.55f, 1f), out _timeFill, new Vector2(0, 1));
            _timeText = UIKit.Label(_timeFill.transform.parent, "", 19, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(_timeText.rectTransform);
            _timeText.gameObject.AddComponent<Outline>().effectColor = Color.black;

            // ---- Giữa trên: boss ----
            _bossHud = UIKit.Node("BossHud", Root).GetComponent<RectTransform>();
            UIKit.Place(_bossHud, new Vector2(0.5f, 1f), new Vector2(110, -30), new Vector2(840, 90), new Vector2(0.5f, 1f));
            // Khung nền cho cụm boss (tên, máu, ô thuộc tính, trạng thái)
            var bossFrame = KidUI.Block(_bossHud, "BossFrame", new Color(0.12f, 0.1f, 0.34f, 0.72f), 30f, true);
            UIKit.Place(bossFrame.rectTransform, new Vector2(0, 1), new Vector2(-14, 10), new Vector2(868, 168), new Vector2(0, 1));
            KidUI.Stroke(bossFrame.transform, new Color(1f, 0.82f, 0.4f, 0.9f), 2.5f);
            bossFrame.raycastTarget = false;
            // Huy hiệu thuộc tính boss (vòng màu + tên hệ)
            var badgeRing = UIKit.Image(_bossHud, "AttributeRing", Palette.Gold, UIKit.Circle);
            UIKit.Place(badgeRing.rectTransform, new Vector2(0, 0.5f), new Vector2(0, -6), new Vector2(88, 88), new Vector2(0, 0.5f));
            badgeRing.raycastTarget = false;
            _bossBadge = UIKit.Image(badgeRing.transform, "Attribute", Color.white, UIKit.Circle);
            UIKit.Stretch(_bossBadge.rectTransform, 4, 4, 4, 4);
            _bossBadge.raycastTarget = false;
            _bossBadgeText = UIKit.Label(_bossBadge.transform, "", 18, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(_bossBadgeText.rectTransform, 2, 2, 2, 2);
            _bossBadgeText.resizeTextForBestFit = true; _bossBadgeText.resizeTextMinSize = 12; _bossBadgeText.resizeTextMaxSize = 20;
            _bossBadgeText.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            _bossName = UIKit.Label(_bossHud, "", 30, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(_bossName.rectTransform, new Vector2(0, 1), new Vector2(96, 0), new Vector2(740, 40), new Vector2(0, 1));
            _bossName.gameObject.AddComponent<Outline>().effectColor = Color.black;
            var bar = Bar(_bossHud, "BossBar", new Vector2(0, 1), new Vector2(92, -44), new Vector2(740, 30), new Color(0.85f, 0.1f, 0.15f), out _bossFill, new Vector2(0, 1));
            _bossTicks = UIKit.Node("Ticks", bar.transform).GetComponent<RectTransform>();
            UIKit.Stretch(_bossTicks);
            _bossHpText = UIKit.Label(bar.transform, "", 20, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(_bossHpText.rectTransform);
            _bossHpText.gameObject.AddComponent<Outline>().effectColor = Color.black;
            // Ô thuộc tính: Khắc chế ×1,5 · Kháng ×0,5 · Hấp thụ/Phản đòn
            for (int i = 0; i < 3; i++)
            {
                var chip = UIKit.Image(_bossHud, "BossChip", Color.white, UIKit.Rounded);
                UIKit.Place(chip.rectTransform, new Vector2(0, 1), new Vector2(92 + i * 248, -80), new Vector2(240, 30), new Vector2(0, 1));
                chip.raycastTarget = false;
                var t = UIKit.Label(chip.transform, "", 18, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIKit.Stretch(t.rectTransform, 6, 6, 1, 1);
                _bossChips.Add((chip, t));
            }
            float[] sx = { 92, 330, 518 }, sw = { 230, 180, 314 };
            for (int i = 0; i < 3; i++)
            {
                var chip = UIKit.Image(_bossHud, "StatusChip", Color.white, UIKit.Rounded);
                UIKit.Place(chip.rectTransform, new Vector2(0, 1), new Vector2(sx[i], -116), new Vector2(sw[i], 28), new Vector2(0, 1));
                chip.raycastTarget = false;
                var t = UIKit.Label(chip.transform, "", 17, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIKit.Stretch(t.rectTransform, 6, 6, 1, 1);
                t.resizeTextForBestFit = true; t.resizeTextMinSize = 12; t.resizeTextMaxSize = 17;
                chip.gameObject.SetActive(false);
                _statusChips.Add((chip, t));
            }

            // Chuỗi đúng liên tiếp (dưới các ô buff bên trái)
            _comboText = UIKit.Label(Root, "", 38, Palette.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(_comboText.rectTransform, new Vector2(0, 1), new Vector2(34, -384), new Vector2(330, 80), new Vector2(0, 1));
            _comboText.lineSpacing = 0.95f;
            var co = _comboText.gameObject.AddComponent<Outline>();
            co.effectColor = new Color(0.25f, 0.1f, 0f, 0.95f); co.effectDistance = new Vector2(2, -2);
            _comboText.gameObject.SetActive(false);

            // Bảng tên boss kế tiếp ở giữa phía trên (khi đang đi tới đấu trường)
            _plate = BossPlate.Build(Root);
            _objectiveHud = _plate.root;

            // Nút cài đặt (bánh răng) cạnh bản đồ nhỏ: mở bảng tạm dừng (điều khiển, âm thanh, về sảnh)
            var gear = UIKit.Button(Root, "", () => SetSettings(true), new Color(0.2f, 0.15f, 0.36f, 0.9f), 20);
            gear.name = "SettingsGear";
            UIKit.Place((RectTransform)gear.transform, new Vector2(1f, 1f), new Vector2(-262, -26), new Vector2(84, 84), new Vector2(1f, 1f));
            gear.GetComponent<Image>().sprite = UIKit.Circle;
            var gearRing = UIKit.Image(gear.transform, "Ring", new Color(1f, 0.84f, 0.45f, 0.95f), UIKit.Ring);
            UIKit.Stretch(gearRing.rectTransform);
            gearRing.raycastTarget = false;
            var gearIcon = UIKit.Image(gear.transform, "Icon", Color.white, UI.UiIcons.Gear);
            UIKit.Stretch(gearIcon.rectTransform, 16, 16, 16, 16);
            gearIcon.raycastTarget = false;

            // Dòng thông báo ngắn có khung bo góc phía sau, độ rộng theo nội dung
            _bannerBg = UIKit.Panel(Root, "BannerBg", new Color(0.06f, 0.07f, 0.13f, 0.88f));
            UIKit.Place(_bannerBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 186), new Vector2(800, 80), new Vector2(0.5f, 0f));
            _bannerBg.raycastTarget = false;
            _bannerFrame = UIKit.Frame(_bannerBg.transform, new Color(1f, 0.84f, 0.52f, 0.5f), 1.5f);
            _bannerBg.color = Color.clear;
            _bannerFrame.color = Color.clear;
            _banner = UIKit.Label(Root, "", 30, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(_banner.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 186), new Vector2(760, 80), new Vector2(0.5f, 0f));
            _banner.resizeTextForBestFit = true; _banner.resizeTextMinSize = 16; _banner.resizeTextMaxSize = 26;
            _banner.lineSpacing = 1.2f;
            _banner.verticalOverflow = VerticalWrapMode.Truncate;
            var bo = _banner.gameObject.AddComponent<Outline>();
            bo.effectColor = new Color(0, 0, 0, 0.9f); bo.effectDistance = new Vector2(2, -2);

            _controlsHint = UIKit.Label(Root, "Pháp sư đang tự tiến tới đấu trường…  ·  Khi gặp boss: tính nhẩm, vẽ đáp án rồi vẽ ấn kí", 22, Palette.Muted);
            UIKit.Place(_controlsHint.rectTransform, new Vector2(0.5f, 0f), new Vector2(-280, 200), new Vector2(1000, 34), new Vector2(0.5f, 0f));
            _controlsHint.gameObject.AddComponent<Outline>().effectColor = Color.black;
            _controlsHint.gameObject.SetActive(false); // nội dung đã gộp vào khung Mục tiêu ở trên
        }

        void BuildQuestionPlate()
        {
            var plate = UIKit.Image(Root, "QuestionShield", Color.white, ArtLibrary.HexShield(new Color(0.7f, 0.45f, 1f)));
            _questionPlate = plate.rectTransform;
            UIKit.Place(_questionPlate, new Vector2(0.5f, 0.5f), new Vector2(300, 150), new Vector2(360, 360));
            plate.raycastTarget = false;
            _questionGroup = plate.gameObject.AddComponent<CanvasGroup>();
            _questionGroup.blocksRaycasts = false;
            _questionGroup.alpha = 0f;
            var inner = UIKit.Image(plate.transform, "Inner", new Color(0.05f, 0.02f, 0.15f, 0.55f), UIKit.Circle);
            UIKit.Place(inner.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(290, 290));
            inner.raycastTarget = false;
            _questionText = UIKit.Label(plate.transform, "", 74, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(_questionText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 28), new Vector2(380, 110));
            _questionText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _questionText.verticalOverflow = VerticalWrapMode.Truncate;
            _questionText.resizeTextForBestFit = true;   // câu dài (vd "3 + 2 + ? = 10") tự thu nhỏ chữ
            _questionText.resizeTextMinSize = 34;
            _questionText.resizeTextMaxSize = 74;
            var qo = _questionText.gameObject.AddComponent<Outline>();
            qo.effectColor = new Color(0.6f, 0.3f, 1f, 0.9f); qo.effectDistance = new Vector2(3, -3);
            _questionSub = UIKit.Label(plate.transform, "", 22, new Color(0.85f, 0.8f, 1f), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(_questionSub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -58), new Vector2(320, 90));
            _questionSub.gameObject.AddComponent<Outline>().effectColor = Color.black;
        }

        /// <summary>Khung đọc câu hỏi dài và 4 đáp án, nằm phía trên boss. Khiên chỉ đủ chỗ cho phép tính ngắn.</summary>
        void BuildQuestionCard()
        {
            // Nằm DƯỚI hàng ô thuộc tính boss, giữa khoảng trống giữa cụm trái và bản đồ nhỏ; cao tự co theo nội dung
            var card = UIKit.Panel(Root, "QuestionCard", new Color(0.11f, 0.15f, 0.38f, 0.96f));
            _questionCardRect = card.rectTransform;
            UIKit.Place(_questionCardRect, new Vector2(0.5f, 1f), new Vector2(CardX, -206), new Vector2(CardW, 262), new Vector2(0.5f, 1f));   // dưới khung boss, không che ô trạng thái
            card.raycastTarget = false;
            UIKit.Frame(card.transform, Palette.Gold, 2.5f);
            _questionCard = card.gameObject.AddComponent<CanvasGroup>();
            _questionCard.blocksRaycasts = false;
            _questionCard.alpha = 0f;

            _cardPrompt = FitText(UIKit.Label(card.transform, "", 36, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold), 22, 36);
            UIKit.Place(_cardPrompt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -10), new Vector2(CardW - 50, 104), new Vector2(0.5f, 1f));
            _cardIcon = UIKit.Image(card.transform, "PuzzleIcon", Color.white);
            UIKit.Place(_cardIcon.rectTransform, new Vector2(1f, 0.5f), new Vector2(-30, 0), new Vector2(190, 190), new Vector2(1f, 0.5f));
            _cardIcon.raycastTarget = false;
            _cardIcon.gameObject.SetActive(false);

            // Ô hình minh hoạ: nền trắng để nét đen của hình luôn rõ trên khung xanh đậm
            var picBg = UIKit.Image(card.transform, "QuestionPicture", Color.white, UIKit.Rounded);
            _cardPictureBox = picBg.rectTransform;
            UIKit.Place(_cardPictureBox, new Vector2(1f, 1f), new Vector2(-16, -12), new Vector2(PictureW, 238), new Vector2(1f, 1f));
            picBg.gameObject.AddComponent<Button>().onClick.AddListener(OpenPictureZoom);
            _cardPicture = UIKit.Image(picBg.transform, "Picture", Color.white);
            _cardPicture.preserveAspect = true;
            _cardPicture.raycastTarget = false;
            UIKit.Stretch(_cardPicture.rectTransform, 8, 8, 8, 30);
            var zoomHint = UIKit.Label(picBg.transform, "Chạm để phóng to", 17, new Color(0.25f, 0.3f, 0.5f), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(zoomHint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 2), new Vector2(PictureW - 10, 26), new Vector2(0.5f, 0f));
            picBg.gameObject.SetActive(false);

            for (int i = 0; i < 4; i++)
            {
                var bg = UIKit.Image(card.transform, "Option", new Color(0.22f, 0.34f, 0.72f, 1f), UIKit.Rounded);
                bg.raycastTarget = false;
                float ow = (CardW - 52f) / 2f;
                UIKit.Place(bg.rectTransform, new Vector2(0f, 1f), new Vector2(20 + (i % 2) * (ow + 12f), -122 - (i / 2) * 66), new Vector2(ow, 60), new Vector2(0f, 1f));
                _cardOptions[i] = FitText(UIKit.Label(bg.transform, "", 28, Color.white, TextAnchor.MiddleLeft), 18, 28);
                UIKit.Stretch(_cardOptions[i].rectTransform, 14, 10, 3, 3);
            }

            // Nhãn cấp độ: viên thuốc nhỏ nằm vắt trên mép trên-trái, không che chữ đề hay hình
            _levelPill = KidUI.Block(card.transform, "LevelPill", GameConfig.LevelColor(1), 17f, true);
            UIKit.Place(_levelPill.rectTransform, new Vector2(0f, 1f), new Vector2(24, 8), new Vector2(156, 36), new Vector2(0f, 0.5f));
            KidUI.Stroke(_levelPill.transform, new Color(1f, 1f, 1f, 0.75f), 2f);
            _levelPillText = KidUI.Title(_levelPill.transform, "", 21, Color.white);
            UIKit.Stretch(_levelPillText.rectTransform, 6, 6, 0, 2);
            _levelPill.gameObject.SetActive(false);
        }

        const float PictureW = 250f;

        /// <summary>
        /// Sắp xếp khung câu hỏi theo nội dung: câu dài thì ô chữ cao hơn, có hình thì chữ và đáp án nhường bên phải cho hình.
        /// </summary>
        void LayoutQuestionCard(string prompt, bool hasOptions, Sprite picture)
        {
            bool hasPic = picture != null;
            float side = hasPic ? PictureW + 14f : 0f;
            int lines = prompt.Split('\n').Length;
            bool longPrompt = lines >= 3 || prompt.Length > (hasPic ? 90 : 130);
            float promptH = hasOptions ? (longPrompt ? 150f : 104f) : 130f;
            float cardH = hasOptions ? promptH + 18f + 2 * 66f + 8f : 150f;
            if (hasPic) cardH = Mathf.Max(cardH, 262f);
            _questionCardRect.sizeDelta = new Vector2(CardW, cardH);
            _cardPrompt.rectTransform.anchoredPosition = new Vector2(-side / 2f, -10f);
            _cardPrompt.rectTransform.sizeDelta = new Vector2(CardW - 50f - side, promptH);
            float ow = (CardW - 52f - side) / 2f;
            for (int i = 0; i < 4; i++)
            {
                var rt = (RectTransform)_cardOptions[i].transform.parent;
                rt.anchoredPosition = new Vector2(20 + (i % 2) * (ow + 12f), -(promptH + 18f) - (i / 2) * 66);
                rt.sizeDelta = new Vector2(ow, 60);
            }
            _cardPictureBox.gameObject.SetActive(hasPic);
            if (hasPic)
            {
                _cardPictureBox.sizeDelta = new Vector2(PictureW, cardH - 24f);
                if (_cardPicture.sprite != picture) _cardPicture.sprite = picture;
            }
        }

        void OpenPictureZoom()
        {
            if (_cardPicture.sprite == null || _questionCard.alpha < 0.5f) return;
            if (_zoomRoot == null)
            {
                var dim = UIKit.Image(Root, "PictureZoom", new Color(0f, 0f, 0f, 0.82f));
                UIKit.Stretch(dim.rectTransform, 0, 0, 0, 0);
                dim.gameObject.AddComponent<Button>().onClick.AddListener(() => _zoomRoot.SetActive(false));
                _zoomRoot = dim.gameObject;
                var paper = UIKit.Image(dim.transform, "Paper", Color.white, UIKit.Rounded);
                paper.raycastTarget = false;
                UIKit.Place(paper.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 24), new Vector2(1000, 760));
                _zoomPicture = UIKit.Image(paper.transform, "Picture", Color.white);
                _zoomPicture.preserveAspect = true;
                _zoomPicture.raycastTarget = false;
                UIKit.Stretch(_zoomPicture.rectTransform, 24, 24, 24, 24);
                var hint = UIKit.Label(dim.transform, "Chạm vào bất kì đâu để đóng", 26, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIKit.Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(800, 50), new Vector2(0.5f, 0f));
            }
            _zoomPicture.sprite = _cardPicture.sprite;
            _zoomRoot.transform.SetAsLastSibling();
            _zoomRoot.SetActive(true);
        }

        static Text FitText(Text t, int min, int max)
        {
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = min;
            t.resizeTextMaxSize = max;
            t.raycastTarget = false;
            return t;
        }

        void BuildBoard()
        {
            var panel = UIKit.Panel(Root, "BoardPanel", new Color(0.16f, 0.26f, 0.58f, 0.92f));
            _boardPanel = panel.rectTransform;
            UIKit.Place(_boardPanel, new Vector2(1f, 0f), new Vector2(-30, 24), new Vector2(520, 500), new Vector2(1f, 0f)); // góc phải dưới, cao gần vuông cho dễ vẽ
            _boardGlow = UIKit.Frame(panel.transform, new Color(0.5f, 0.6f, 1f, 0.8f), 3f, 2f); // viền phát sáng theo bước

            _boardHeader = UIKit.Label(panel.transform, "", 22, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(_boardHeader.rectTransform, new Vector2(0, 1), new Vector2(20, -6), new Vector2(485, 40), new Vector2(0, 1));
            _stepper = UIKit.Node("Stepper", panel.transform).GetComponent<RectTransform>();
            UIKit.Place(_stepper, new Vector2(0, 1), new Vector2(16, -6), new Vector2(488, 36), new Vector2(0, 1));
            for (int i = 0; i < 2; i++)
            {
                var pill = UIKit.Image(_stepper, "Step", Color.white, UIKit.Rounded);
                UIKit.Place(pill.rectTransform, new Vector2(i * 0.5f, 0.5f), new Vector2(i == 0 ? 0 : 6, 0), new Vector2(238, 34), new Vector2(0f, 0.5f));
                pill.raycastTarget = false;
                var t = UIKit.Label(pill.transform, "", 19, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIKit.Stretch(t.rectTransform, 6, 6, 1, 1);
                _steps.Add((pill, t));
            }

            var frame = UIKit.Image(panel.transform, "BoardFrame", new Color(0.35f, 0.5f, 1f, 0.9f), UIKit.Rounded);
            _boardFrame = frame;
            UIKit.Place(frame.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -46), new Vector2(488, 390), new Vector2(0.5f, 1f));
            var boardImg = UIKit.Node("DrawingBoard", frame.transform).AddComponent<RawImage>();
            UIKit.Stretch(boardImg.rectTransform, 3, 3, 3, 3);
            _board = boardImg.gameObject.AddComponent<DrawingBoard>();
            _board.background = new Color32(26, 44, 100, 255);
            _board.brushRadius = 12f;   // bảng to hơn → nét dày hơn để tỉ lệ nét/chữ giống dữ liệu huấn luyện
            _board.Init(320, 256);

            // Lưới mờ như giấy kẻ ô (chỉ trang trí, không ảnh hưởng ảnh đưa vào AI)
            var grid = UIKit.Node("Grid", frame.transform).AddComponent<RawImage>();
            UIKit.Stretch(grid.rectTransform, 3, 3, 3, 3);
            grid.texture = GridTexture();
            grid.uvRect = new Rect(0, 0, 482f / 40f, 384f / 40f);
            grid.raycastTarget = false;

            _runeGhost = UIKit.Image(frame.transform, "RuneGhost", new Color(1, 1, 1, 0.13f));
            UIKit.Place(_runeGhost.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300, 300));
            _runeGhost.raycastTarget = false;
            _runeGhost.gameObject.SetActive(false);   // hình mờ ấn chú chỉ bật khi cần; để mặc định sẽ thành ô trắng mờ (chưa có hình)

            var buttons = UIKit.Node("Buttons", panel.transform).GetComponent<RectTransform>();
            UIKit.Place(buttons, new Vector2(0.5f, 0f), new Vector2(0, 12), new Vector2(488, 46), new Vector2(0.5f, 0f));
            UIKit.HRow(buttons.gameObject, 12);
            _clearBtn = UIKit.Button(buttons, "Xoá (Backspace)", () => _board.Clear(), Palette.PanelLight, 18);
            UIKit.Layout(_clearBtn, flexW: 1);
            _castBtn = UIKit.Button(buttons, GameApp.Key("THI TRIỂN", "Enter"), Cast, new Color(0.35f, 0.2f, 0.8f), 22);
            UIKit.Layout(_castBtn, flexW: 1.6f);
            _boardButtons = buttons.gameObject;
            BuildPad(panel.transform);
        }

        /// <summary>
        /// Chế độ "Bấm chọn": nút đáp án đặt đúng chỗ bảng vẽ (A–D, 0–9 hoặc 7 ấn chú tuỳ bước).
        /// Kết quả bấm đi qua cùng luồng với nét vẽ (SubmitShield/SubmitRune) nên mọi cơ chế giữ nguyên.
        /// </summary>
        void BuildPad(Transform panel)
        {
            _pad = UIKit.Node("AnswerPad", panel).GetComponent<RectTransform>();
            UIKit.Place(_pad, new Vector2(0.5f, 1f), new Vector2(0, -50), new Vector2(488, 426), new Vector2(0.5f, 1f));
            for (int g = 0; g < 3; g++)
            {
                var go = UIKit.Node("Group" + g, _pad);
                UIKit.Stretch(go.GetComponent<RectTransform>());
                _padGroups[g] = go;
            }
            const float W = 488f, H = 426f, Gap = 12f;

            // A–D: lưới 2×2, chỉ ghi chữ cái
            for (int i = 0; i < 4; i++)
            {
                char letter = (char)('A' + i);
                var b = UIKit.Button(_padGroups[0].transform, letter.ToString(), () => Pick(Glyphs.FromLetter(letter)), new Color(0.22f, 0.34f, 0.72f, 1f), 30);
                float w = (W - Gap) / 2f, h = (H - Gap) / 2f;
                UIKit.Place((RectTransform)b.transform, new Vector2(0f, 1f), new Vector2((i % 2) * (w + Gap), -(i / 2) * (h + Gap)), new Vector2(w, h), new Vector2(0f, 1f));
                UIKit.Frame(b.transform, new Color(0.55f, 0.75f, 1f, 0.8f), 2f);
                var t = FitText(b.GetComponentInChildren<Text>(), 18, 30);
                t.resizeTextForBestFit = false; t.fontSize = 84;   // chỉ chữ cái to, đáp án đã có trên thẻ câu hỏi
                _padChoice.Add((b, t));
            }

            // 0–9: lưới 5×2
            for (int d = 0; d <= 9; d++)
            {
                int digit = d;
                var b = UIKit.Button(_padGroups[1].transform, d.ToString(), () => Pick(Glyphs.FromDigit(digit)), new Color(0.22f, 0.34f, 0.72f, 1f), 64);
                float w = (W - 4 * Gap) / 5f, h = 150f;
                UIKit.Place((RectTransform)b.transform, new Vector2(0f, 1f), new Vector2((d % 5) * (w + Gap), -50f - (d / 5) * (h + Gap)), new Vector2(w, h), new Vector2(0f, 1f));
                UIKit.Frame(b.transform, new Color(0.55f, 0.75f, 1f, 0.8f), 2f);
                _padDigits.Add(b);
            }

            // 7 ấn chú: hàng 4 + hàng 3, màu nền và nhãn khắc chế giống thanh kỹ năng
            for (int i = 0; i < GameConfig.Spells.Count; i++)
            {
                var spell = GameConfig.Spells[i];
                int row = i < 4 ? 0 : 1, col = i < 4 ? i : i - 4, perRow = row == 0 ? 4 : 3;
                float w = (W - 3 * Gap) / 4f, h = (H - Gap) / 2f;
                float x0 = (W - (perRow * w + (perRow - 1) * Gap)) / 2f;
                string name = spell.element != Element.None ? GameConfig.ElementName(spell.element) : spell.effect == SpellEffect.Heal ? "Hồi máu" : "Khiên";
                var b = UIKit.Button(_padGroups[2].transform, name, () => Pick(spell.rune), new Color(0.16f, 0.26f, 0.58f, 0.95f), 20);
                UIKit.Place((RectTransform)b.transform, new Vector2(0f, 1f), new Vector2(x0 + col * (w + Gap), -row * (h + Gap)), new Vector2(w, h), new Vector2(0f, 1f));
                var border = b.gameObject.AddComponent<Outline>();
                border.effectColor = new Color(spell.color.r, spell.color.g, spell.color.b, 0.9f);
                border.effectDistance = new Vector2(2, -2);
                var label = b.GetComponentInChildren<Text>();
                label.color = Color.Lerp(spell.color, Color.white, 0.3f);
                label.alignment = TextAnchor.LowerCenter;
                UIKit.Stretch(label.rectTransform, 4, 4, 4, 10);
                label.gameObject.AddComponent<Outline>().effectColor = Color.black;
                var icon = UIKit.Image(b.transform, "Icon", Color.white, ArtLibrary.RuneCircle(spell.rune, spell.color));
                UIKit.Place(icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 8), new Vector2(104, 104));
                icon.raycastTarget = false;
                var tag = UIKit.Label(b.transform, "", 17, Color.white, TextAnchor.UpperCenter, FontStyle.Bold);
                UIKit.Stretch(tag.rectTransform, 2, 2, 8, 4);
                tag.raycastTarget = false;
                tag.gameObject.AddComponent<Outline>().effectColor = Color.black;
                _padRunes.Add((b, b.GetComponent<Image>(), tag));
            }
            _pad.gameObject.SetActive(false);
        }

        bool ClickMode => App.Control == ControlMode.Click;

        /// <summary>Nhóm nút đang cần: 0 = A–D, 1 = 0–9, 2 = ấn chú, −1 = không có gì để chọn.</summary>
        int PadGroup()
        {
            if (_puzzle != null) return _puzzle.kind == GlyphKind.Rune ? 2 : _puzzle.kind == GlyphKind.Letter ? 0 : 1;
            if (!_inBattle) return -1;
            if (_s.Phase == BattlePhase.Shield && _s.CurrentQuestion != null) return _s.CurrentQuestion.IsChoice ? 0 : 1;
            if (_s.Phase == BattlePhase.Rune) return 2;
            return -1;
        }

        void UpdatePad()
        {
            if (App.Control != _lastControl)
            {
                // Vừa đổi cách điều khiển (cài đặt hoặc phím F): bỏ nét dở, dựng lại chữ trên bảng
                _lastControl = App.Control;
                _board.Clear();
                if (_puzzle != null) _boardHeader.text = PuzzleHeader(_puzzle);
                else Refresh();
            }
            bool click = ClickMode;
            if (_boardFrame.gameObject.activeSelf == click) _boardFrame.gameObject.SetActive(!click);
            if (_boardButtons.activeSelf == click) _boardButtons.SetActive(!click);
            if (_pad.gameObject.activeSelf != click) _pad.gameObject.SetActive(click);
            if (!click) return;

            int group = PadGroup();
            // Nút đáp án chỉ hiện khi khung câu hỏi đã hiện rõ (không hiện đáp án câu sau khi chiêu còn đang bay)
            if (_puzzle == null && (group == 0 || group == 1) && !QuestionShown) group = -1;
            for (int g = 0; g < 3; g++) if (_padGroups[g].activeSelf != (g == group)) _padGroups[g].SetActive(g == group);
            bool can = !_settingsOpen && (_puzzle != null ? !_busy : CanActByHand());
            if (group == 0)
            {
                var q = _puzzle != null ? _puzzle.question : _s.CurrentQuestion;
                for (int i = 0; i < 4; i++)
                {
                    var (b, t) = _padChoice[i];
                    bool removed = _puzzle == null && _hintHidden.Contains(i) && _hintQuestion == q;
                    t.text = ((char)('A' + i)).ToString();
                    b.interactable = can && !removed;
                }
            }
            else if (group == 1) foreach (var b in _padDigits) b.interactable = can;
            else if (group == 2)
            {
                for (int i = 0; i < _padRunes.Count; i++)
                {
                    var (b, bg, tag) = _padRunes[i];
                    b.interactable = can;
                    bg.color = _puzzle != null ? new Color(0.16f, 0.26f, 0.58f, 0.95f) : _slots[i].frame.color; // tô giống ô trên thanh kỹ năng
                    tag.text = _puzzle != null ? "" : _slotTags[i].text;
                }
            }
        }

        string PuzzleHeader(Puzzle p)
        {
            string hint = $"<size=19><color=#{UIKit.Hex(Palette.Muted)}>{(ClickMode ? "bấm để chọn" : "rồi bấm Thi triển")}</color></size>";
            string verb = ClickMode ? "Chọn" : "Vẽ";
            return p.kind == GlyphKind.Rune
                ? $"{UIKit.Colorize(verb + " ẤN CHÚ", Palette.Gold)}  {hint}"
                : p.kind == GlyphKind.Letter
                    ? $"{UIKit.Colorize(verb + " ĐÁP ÁN A–D", Palette.Gold)}  {hint}"
                    : $"{UIKit.Colorize(verb + " MỘT CHỮ SỐ", Palette.Gold)}  {hint}";
        }

        /// <summary>Kết quả "nhận diện" của một lần bấm: chắc chắn 100% vào đúng ký hiệu đã chọn.</summary>
        static RecognitionResult PickResult(GlyphClass g)
        {
            var kind = Glyphs.KindOf(g);
            var p = new float[Glyphs.ClassCount(kind)];
            p[Glyphs.ModelIndex(g)] = 1f;
            return new RecognitionResult { kind = kind, label = g, confidence = 1f, probabilities = p };
        }

        /// <summary>Bấm một nút đáp án / ấn chú (chế độ Bấm chọn).</summary>
        void Pick(GlyphClass g)
        {
            if (!ClickMode || _settingsOpen) return;
            var r = PickResult(g);
            if (_puzzle != null)
            {
                if (_busy || Glyphs.KindOf(g) != _puzzle.kind) return;
                App.StartCoroutine(ResolvePuzzle(g == _puzzle.expected, r));
                return;
            }
            if (!CanActByHand()) return;
            int group = PadGroup();
            if ((group == 0 || group == 1) && !QuestionShown) return;
            var kind = Glyphs.KindOf(g);
            if ((group == 0 && kind != GlyphKind.Letter) || (group == 1 && kind != GlyphKind.Digit) || (group == 2 && kind != GlyphKind.Rune)) return;
            var outcome = _s.Phase == BattlePhase.Shield ? _s.SubmitShield(r, false) : _s.SubmitRune(r, false);
            if (outcome.message != null) outcome.message = outcome.message.Replace("AI đọc được", "Bạn chọn");
            if (outcome.spell != null) { _lastSpell = outcome.spell; _lastSpellTime = _time; }
            App.StartCoroutine(Resolve(outcome, outcome.spell));
        }

        /// <summary>Phím tắt của chế độ Bấm chọn: A–D, 0–9, hoặc 1–7 cho ấn chú.</summary>
        void HandlePickKeys(Keyboard kb)
        {
            int group = PadGroup();
            if (group == 0)
            {
                var keys = new[] { Key.A, Key.B, Key.C, Key.D };
                for (int i = 0; i < 4; i++) if (kb[keys[i]].wasPressedThisFrame && _padChoice[i].b.interactable) Pick(Glyphs.FromLetter((char)('A' + i)));
                return;
            }
            for (int d = 0; d <= 9; d++)
            {
                if (!kb[DigitKeys[d]].wasPressedThisFrame && !kb[NumpadKeys[d]].wasPressedThisFrame) continue;
                if (group == 1) Pick(Glyphs.FromDigit(d));
                else if (group == 2 && d >= 1 && d <= GameConfig.Spells.Count) Pick(GameConfig.Spells[d - 1].rune);
            }
        }

        // =================================================================
        //  CÀI ĐẶT TRONG TRẬN (tạm dừng)
        // =================================================================
        void BuildSettings()
        {
            var dim = UIKit.Image(Root, "SettingsDim", new Color(0, 0, 0, 0.6f));
            UIKit.Stretch(dim.rectTransform);
            // Nền mờ cũng là một nút (không làm gì): con trỏ tay chỉ bấm được nút nằm trên cùng, không bấm xuyên xuống trận
            dim.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;
            _settingsRoot = dim.gameObject;
            var panel = UIKit.Panel(dim.transform, "SettingsPanel", new Color(0.06f, 0.07f, 0.13f, 0.97f));
            UIKit.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860, 640));
            UIKit.Frame(panel.transform, new Color(1f, 0.8f, 0.4f, 0.9f), 2.5f);
            var title = UIKit.Label(panel.transform, "CÀI ĐẶT · TẠM DỪNG", 44, Palette.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -24), new Vector2(800, 64), new Vector2(0.5f, 1f));

            var l1 = UIKit.Label(panel.transform, "Cách điều khiển", 26, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(l1.rectTransform, new Vector2(0f, 1f), new Vector2(50, -112), new Vector2(760, 40), new Vector2(0f, 1f));
            var modes = GameApp.AvailableModes;
            for (int i = 0; i < modes.Length; i++)
            {
                var m = modes[i];
                var b = UIKit.Button(panel.transform, GameApp.ControlName(m), () => { ApplyControl(App, _hand, m); if (!_inBattle && _puzzle == null) _boardPanel.gameObject.SetActive(_hand.Enabled); RefreshSettings(); _hand.BringToFront(); }, Palette.PanelLight, 24);
                UIKit.Place((RectTransform)b.transform, new Vector2(0f, 1f), new Vector2(50 + i * 260, -160), new Vector2(240, 70), new Vector2(0f, 1f));
                if (m == ControlMode.Hand && _world != null && _world.Ar != null) b.interactable = false;   // trận AR đang dùng camera sau
                _settingsModes.Add(b);
            }
            var note = UIKit.Label(panel.transform, (GameApp.IsMobile ? "Bấm chọn: chạm nút đáp án · Vẽ bằng ngón tay: vẽ lên bảng · Vẽ qua camera: giơ tay trước camera trước" : "Bấm chọn: bấm nút đáp án và ấn chú · Vẽ bằng chuột: vẽ lên bảng · Vẽ bằng tay: webcam (phím F)"), 18, Palette.Muted, TextAnchor.MiddleLeft);
            UIKit.Place(note.rectTransform, new Vector2(0f, 1f), new Vector2(50, -238), new Vector2(760, 30), new Vector2(0f, 1f));

            var l2 = UIKit.Label(panel.transform, "Âm thanh hiệu ứng", 26, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(l2.rectTransform, new Vector2(0f, 1f), new Vector2(50, -296), new Vector2(300, 60), new Vector2(0f, 1f));
            int lastStep = Mathf.RoundToInt(Sfx.MasterVolume * 10f);
            _sfxSlider = KidUI.Slider(panel.transform, Sfx.MasterVolume, KidUI.Orange, v =>
            {
                Sfx.MasterVolume = v;
                PlayerPrefs.SetFloat(MenuScreen.VolumeKey, v);
                int step = Mathf.RoundToInt(v * 10f);
                if (step != lastStep) Sfx.Play("whoosh_in", 0.5f, 1.3f, 0f, 0.15f);
                lastStep = step;
            }, out _, 470f, 60f);
            var sr = (RectTransform)_sfxSlider.transform.parent;
            UIKit.Place(sr, new Vector2(1f, 1f), new Vector2(-46, -296), new Vector2(470, 60), new Vector2(1f, 1f));

            var l3 = UIKit.Label(panel.transform, "Nhạc nền (ở sảnh)", 26, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(l3.rectTransform, new Vector2(0f, 1f), new Vector2(50, -378), new Vector2(300, 60), new Vector2(0f, 1f));
            _musicSlider = KidUI.Slider(panel.transform, Music.Volume, KidUI.Purple, v => Music.Volume = v, out _, 470f, 60f);
            var mr = (RectTransform)_musicSlider.transform.parent;
            UIKit.Place(mr, new Vector2(1f, 1f), new Vector2(-46, -378), new Vector2(470, 60), new Vector2(1f, 1f));

            var resume = UIKit.Button(panel.transform, GameApp.Key("TIẾP TỤC", "Esc"), () => SetSettings(false), new Color(1f, 0.76f, 0.3f), 30);
            resume.GetComponentInChildren<Text>().color = new Color(0.17f, 0.1f, 0.02f);
            UIKit.Place((RectTransform)resume.transform, new Vector2(0.5f, 0f), new Vector2(150, 40), new Vector2(400, 80), new Vector2(0.5f, 0f));
            var quit = UIKit.Button(panel.transform, "Về sảnh (bỏ trận)", ConfirmLeave, new Color(0.45f, 0.12f, 0.16f), 24);
            UIKit.Place((RectTransform)quit.transform, new Vector2(0.5f, 0f), new Vector2(-230, 40), new Vector2(300, 80), new Vector2(0.5f, 0f));
            _settingsRoot.SetActive(false);
        }

        /// <summary>Hỏi lại trước khi bỏ trận về sảnh (trẻ hay bấm nhầm).</summary>
        void ConfirmLeave()
        {
            string msg = App.InRoomMatch
                ? "Về sảnh?\nBạn sẽ bỏ trận này, chủ phòng sẽ thấy bạn đã bỏ trận."
                : "Về sảnh?\nTrận đang chơi sẽ không được lưu.";
            RoomUI.Confirm(Root, msg, "Về sảnh", KidUI.Red, () => { SetSettings(false); App.ShowMenu(); }, "Chơi tiếp");
            _hand.BringToFront();
        }

        void SetSettings(bool open)
        {
            if (open && (!_ready || _settingsOpen)) return;
            _settingsOpen = open;
            _settingsRoot.SetActive(open);
            Time.timeScale = open ? 0f : 1f; // dừng đồng hồ câu hỏi, boss và hiệu ứng
            if (open)
            {
                _settingsRoot.transform.SetAsLastSibling();
                _hand.BringToFront();
                RefreshSettings();
            }
        }

        void RefreshSettings()
        {
            for (int i = 0; i < _settingsModes.Count; i++)
            {
                bool on = (int)App.Control == i;
                _settingsModes[i].GetComponent<Image>().color = on ? new Color(1f, 0.76f, 0.3f) : Palette.PanelLight;
                _settingsModes[i].GetComponentInChildren<Text>().color = on ? new Color(0.17f, 0.1f, 0.02f) : Palette.Text;
            }
            _sfxSlider?.SetValueWithoutNotify(Sfx.MasterVolume);
            _musicSlider?.SetValueWithoutNotify(Music.Volume);
        }

        void BuildTimer()
        {
            var panel = UIKit.Panel(Root, "QuestionTimer", new Color(0.06f, 0.07f, 0.13f, 0.9f));
            _timerPanel = panel.rectTransform;
            UIKit.Place(_timerPanel, new Vector2(1f, 0f), new Vector2(-30, 534), new Vector2(520, 60), new Vector2(1f, 0f));
            UIKit.Frame(panel.transform, new Color(1f, 0.84f, 0.52f, 0.45f), 1.5f);
            _timerLabel = UIKit.Label(panel.transform, "THỜI GIAN", 18, Palette.Muted, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(_timerLabel.rectTransform, new Vector2(0f, 0.5f), new Vector2(16, 0), new Vector2(110, 40), new Vector2(0f, 0.5f));
            var bar = Bar(panel.transform, "TimerBar", new Vector2(0f, 0.5f), new Vector2(124, 0), new Vector2(250, 26), Palette.Good, out _timerFill, new Vector2(0f, 0.5f));
            // Vùng vàng = khoảng thời gian còn chí mạng (nằm sau phần tô; thanh rút khỏi vùng này là hết chí mạng)
            _critZone = UIKit.Image(bar.transform, "CritZone", new Color(1f, 0.8f, 0.3f, 0.35f), UIKit.Rounded);
            _critZone.raycastTarget = false;
            _critZone.transform.SetSiblingIndex(0);
            _critMarker = UIKit.Image(bar.transform, "CritMarker", new Color(1f, 0.9f, 0.5f, 0.95f));
            _critMarker.raycastTarget = false;
            _timerText = UIKit.Label(panel.transform, "", 32, Color.white, TextAnchor.MiddleRight, FontStyle.Bold);
            UIKit.Place(_timerText.rectTransform, new Vector2(1f, 0.5f), new Vector2(-16, 0), new Vector2(124, 54), new Vector2(1f, 0.5f));
            _timerPanel.gameObject.SetActive(false);
        }

        void BuildBuffChips()
        {
            for (int i = 0; i < 4; i++)
            {
                var bg = UIKit.Image(Root, "BuffChip", Color.white, UIKit.Rounded);
                UIKit.Place(bg.rectTransform, new Vector2(0f, 1f), new Vector2(34, -188 - i * 46), new Vector2(170, 38), new Vector2(0f, 1f));
                bg.raycastTarget = false;
                var t = UIKit.Label(bg.transform, "", 19, new Color(0.12f, 0.08f, 0.02f), TextAnchor.MiddleCenter, FontStyle.Bold);
                UIKit.Stretch(t.rectTransform, 4, 4, 2, 2);
                bg.gameObject.SetActive(false);
                _buffChips.Add((bg, t));
            }
        }

        NoticeView _nv;
        BossPlate _plate;
        BattleCard _card;
        readonly List<Texture2D> _bossShots = new List<Texture2D>();

        /// <summary>Thông báo lớn kiểu game phép thuật: ruy băng tím viền vàng, đuôi gấp, kiếm chéo, sao lấp lánh, chữ vàng chuyển sắc.</summary>
        void BuildNotice()
        {
            _nv = NoticeView.Build(Root);
            _notice = _nv.root; _noticeTitle = _nv.title; _noticeSub = _nv.sub; _noticeGroup = _nv.group;
            _notice.gameObject.SetActive(false);
        }

        /// <summary>Hiện khung thông báo: phóng to vào, giữ một lúc, mờ dần.</summary>
        IEnumerator Notice(string title, string sub, Color color, float hold)
        {
            _notice.gameObject.SetActive(true);
            _notice.SetAsLastSibling();
            _nv.Set(title, sub, color == Palette.Danger);
            for (float t = 0; t < 0.22f; t += Time.deltaTime)
            {
                float k = t / 0.22f;
                _noticeGroup.alpha = k;
                _notice.localScale = Vector3.one * Mathf.Lerp(0.75f, 1f, 1f - (1f - k) * (1f - k));
                yield return null;
            }
            _noticeGroup.alpha = 1f; _notice.localScale = Vector3.one;
            yield return new WaitForSeconds(hold);
            for (float t = 0; t < 0.25f; t += Time.deltaTime)
            {
                _noticeGroup.alpha = 1f - t / 0.25f;
                yield return null;
            }
            _notice.gameObject.SetActive(false);
        }

        static Texture2D _grid;
        static Texture2D GridTexture()
        {
            if (_grid != null) return _grid;
            const int S = 40;
            _grid = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                    px[y * S + x] = x == 0 || y == 0 ? new Color32(120, 150, 255, 40) : new Color32(0, 0, 0, 0);
            _grid.SetPixels32(px);
            _grid.Apply();
            return _grid;
        }

        void BuildHotbar()
        {
            var bar = UIKit.Node("Hotbar", Root).GetComponent<RectTransform>();
            UIKit.Place(bar, new Vector2(0.5f, 0f), new Vector2(0, 44), new Vector2(7 * 80, 120), new Vector2(0.5f, 0f)); // giữa đáy màn hình
            for (int i = 0; i < GameConfig.Spells.Count; i++)
            {
                var spell = GameConfig.Spells[i];
                int idx = i;
                float x = i * 80 + 40;
                var frame = UIKit.Image(bar, "Slot" + (i + 1), new Color(0.16f, 0.26f, 0.58f, 0.92f), UIKit.Rounded);
                UIKit.Place(frame.rectTransform, new Vector2(0f, 0.5f), new Vector2(x, 10), new Vector2(56, 56), new Vector2(0.5f, 0.5f));
                frame.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f); // ô kim cương như ảnh tham khảo
                var border = frame.gameObject.AddComponent<Outline>();
                border.effectColor = new Color(spell.color.r, spell.color.g, spell.color.b, 0.9f);
                border.effectDistance = new Vector2(2, -2);
                var btn = frame.gameObject.AddComponent<Button>();
                btn.onClick.AddListener(() =>
                {
                    // Bấm chọn: ô trên thanh kỹ năng cũng tung phép luôn ở bước ấn chú
                    if (ClickMode && PadGroup() == 2) Pick(GameConfig.Spells[idx].rune);
                    else ShowSpellInfo(idx);
                });

                var icon = UIKit.Image(frame.transform, "Icon", Color.white, ArtLibrary.RuneCircle(spell.rune, spell.color));
                UIKit.Place(icon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(74, 74));
                icon.rectTransform.localRotation = Quaternion.Euler(0, 0, -45f);
                icon.raycastTarget = false;

                // Tên hệ dưới mỗi ô (thay cho số 1–7) để đối chiếu nhanh với điểm yếu của boss
                string tagName = spell.element != Element.None ? GameConfig.ElementName(spell.element)
                               : spell.effect == SpellEffect.Heal ? "Hồi máu" : "Khiên";
                var num = UIKit.Label(bar, tagName, 18, Color.Lerp(spell.color, Color.white, 0.25f), TextAnchor.MiddleCenter, FontStyle.Bold);
                UIKit.Place(num.rectTransform, new Vector2(0f, 0.5f), new Vector2(x, -42), new Vector2(78, 30), new Vector2(0.5f, 0.5f));
                num.resizeTextForBestFit = true; num.resizeTextMinSize = 13; num.resizeTextMaxSize = 18;
                num.gameObject.AddComponent<Outline>().effectColor = Color.black;
                var tag = UIKit.Label(bar, "", 17, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIKit.Place(tag.rectTransform, new Vector2(0f, 0.5f), new Vector2(x, 56), new Vector2(76, 24), new Vector2(0.5f, 0.5f));
                tag.gameObject.AddComponent<Outline>().effectColor = Color.black;
                _slotTags.Add(tag);
                _slots.Add((frame.rectTransform, frame, icon, spell));
            }
            _hotbarHint = UIKit.Label(bar, "", 19, Palette.Gold, TextAnchor.LowerCenter, FontStyle.Bold);
            UIKit.Place(_hotbarHint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, 26), new Vector2(900, 40), new Vector2(0.5f, 0f)); // ngay trên thanh kỹ năng
            _hotbarHint.gameObject.AddComponent<Outline>().effectColor = Color.black;
            _hotbarHint.gameObject.SetActive(false); // thanh bước trên bảng vẽ đã thay cho dòng nhắc này
        }

        void BuildAiPanel()
        {
            var panel = UIKit.Panel(Root, "AIPanel", new Color(0.12f, 0.2f, 0.46f, 0.9f));
            _aiPanel = panel.rectTransform;
            UIKit.Place(_aiPanel, new Vector2(0f, 0f), new Vector2(30, 124), new Vector2(300, 470), new Vector2(0f, 0f)); // góc dưới trái, bật lên phía trên 2 nút

            var title = UIKit.Label(panel.transform, (GameApp.IsMobile ? "GÓC NHÌN AI" : "GÓC NHÌN AI  <size=16><color=#A6A1CC>(Tab ẩn/hiện)</color></size>"), 22, Palette.Accent, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(16, -12), new Vector2(280, 30), new Vector2(0f, 1f));
            var sub = UIKit.Label(panel.transform, "Tensor [1,1,28,28] đưa vào CNN", 16, Palette.Muted, TextAnchor.UpperLeft);
            UIKit.Place(sub.rectTransform, new Vector2(0f, 1f), new Vector2(16, -40), new Vector2(280, 22), new Vector2(0f, 1f));

            _previewTex = new Texture2D(28, 28, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            DrawingPreprocessor.WriteToTexture(new float[28 * 28], _previewTex);
            var preview = UIKit.Node("Preview", panel.transform).AddComponent<RawImage>();
            preview.texture = _previewTex;
            preview.raycastTarget = false;
            UIKit.Place(preview.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -66), new Vector2(140, 140), new Vector2(0.5f, 1f));

            _aiPrediction = UIKit.Label(panel.transform, "Chưa thi triển", 22, Palette.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(_aiPrediction.rectTransform, new Vector2(0f, 1f), new Vector2(16, -214), new Vector2(280, 30), new Vector2(0f, 1f));
            _aiTop3 = UIKit.Label(panel.transform, "", 17, Palette.Muted, TextAnchor.UpperLeft);
            UIKit.Place(_aiTop3.rectTransform, new Vector2(0f, 1f), new Vector2(16, -246), new Vector2(280, 66), new Vector2(0f, 1f));
            _aiMeta = UIKit.Label(panel.transform, "", 15, Palette.Muted, TextAnchor.UpperLeft);
            UIKit.Place(_aiMeta.rectTransform, new Vector2(0f, 1f), new Vector2(16, -312), new Vector2(280, 40), new Vector2(0f, 1f));

            _aiPanel.sizeDelta = new Vector2(300, 540);
            _modelBtn = UIKit.Button(panel.transform, "", () => { App.ToggleRecognizer(); RefreshSimText(); }, new Color(0.2f, 0.35f, 0.6f), 16);
            UIKit.Place((RectTransform)_modelBtn.transform, new Vector2(0.5f, 1f), new Vector2(0, -358), new Vector2(276, 34), new Vector2(0.5f, 1f));
            _simText = UIKit.Label(panel.transform, "", 15, Palette.Gold, TextAnchor.UpperLeft);
            UIKit.Place(_simText.rectTransform, new Vector2(0f, 1f), new Vector2(16, -398), new Vector2(276, 50), new Vector2(0f, 1f));
            var row = UIKit.Node("SimButtons", panel.transform).GetComponent<RectTransform>();
            UIKit.Place(row, new Vector2(0.5f, 0f), new Vector2(0, 10), new Vector2(276, 70), new Vector2(0.5f, 0f));
            var grid = row.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(134, 31);
            grid.spacing = new Vector2(8, 8);
            UIKit.Button(row, "Tự đúng/Thủ công", ToggleSimMode, Palette.PanelLight, 15);
            UIKit.Button(row, "Ẩu 35%", () => SetSimConfidence(0.35f), Palette.PanelLight, 16);
            UIKit.Button(row, "Thường 70%", () => SetSimConfidence(0.70f), Palette.PanelLight, 16);
            UIKit.Button(row, "Đẹp 95%", () => SetSimConfidence(0.95f), Palette.PanelLight, 16);
            RefreshSimText();
        }

        void ToggleAi()
        {
            _aiVisible = !_aiVisible;
            _aiPanel.gameObject.SetActive(_inBattle && _aiVisible);
            UIKit.SetButtonText(_aiToggle, GameApp.Key(_aiVisible ? "Ẩn góc nhìn AI" : "Góc nhìn AI", "Tab"));
        }

        void BuildMinimapFrame()
        {
            var ring = UIKit.Image(Root, "MinimapRing", new Color(0.8f, 0.65f, 0.35f), UIKit.Circle);
            UIKit.Place(ring.rectTransform, new Vector2(1f, 1f), new Vector2(-34, -30), new Vector2(220, 220), new Vector2(1f, 1f));
            ring.raycastTarget = false;
            var mask = UIKit.Image(ring.transform, "MinimapMask", new Color(0.1f, 0.17f, 0.4f, 0.92f), UIKit.Circle);
            UIKit.Stretch(mask.rectTransform, 6, 6, 6, 6);
            mask.raycastTarget = false;
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var map = UIKit.Node("Map", mask.transform).AddComponent<RawImage>();
            map.raycastTarget = false;
            map.color = new Color(1, 1, 1, 0);
            _mapImage = map.rectTransform;
            _mapImage.anchorMin = _mapImage.anchorMax = new Vector2(0.5f, 0.5f);
            var arrow = UIKit.Label(ring.transform, "▲", 30, Palette.Danger, TextAnchor.MiddleCenter, FontStyle.Bold);
            _mapArrow = arrow.rectTransform;
            UIKit.Place(_mapArrow, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 40));
            var n = UIKit.Label(ring.transform, "N", 24, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(n.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, 4), new Vector2(30, 30), new Vector2(0.5f, 1f));
            n.gameObject.AddComponent<Outline>().effectColor = Color.black;
        }

        void BuildMinimap()
        {
            var fp = _world.Layout.footprint;
            float minX = fp.Min(r => r.xMin) - 2f, maxX = fp.Max(r => r.xMax) + 2f;
            float minZ = fp.Min(r => r.yMin) - 2f, maxZ = fp.Max(r => r.yMax) + 2f;
            const float res = 4f; // pixel/m
            int w = Mathf.CeilToInt((maxX - minX) * res), h = Mathf.CeilToInt((maxZ - minZ) * res);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            var floor = new Color32(70, 64, 110, 255);
            var edge = new Color32(190, 170, 255, 255);
            foreach (var r in fp)
            {
                int x0 = Mathf.FloorToInt((r.xMin - minX) * res), x1 = Mathf.CeilToInt((r.xMax - minX) * res);
                int y0 = Mathf.FloorToInt((r.yMin - minZ) * res), y1 = Mathf.CeilToInt((r.yMax - minZ) * res);
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                        if (x >= 0 && x < w && y >= 0 && y < h) px[y * w + x] = floor;
            }
            // Viền: pixel sàn kề pixel trống
            var copy = (Color32[])px.Clone();
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                    if (copy[y * w + x].a > 0 && (copy[y * w + x - 1].a == 0 || copy[y * w + x + 1].a == 0 || copy[(y - 1) * w + x].a == 0 || copy[(y + 1) * w + x].a == 0))
                        px[y * w + x] = edge;
            tex.SetPixels32(px);
            tex.Apply();
            var raw = _mapImage.GetComponent<RawImage>();
            raw.texture = tex;
            raw.color = Color.white;
            _mapImage.pivot = Vector2.zero;
            _mapImage.sizeDelta = new Vector2((maxX - minX) * MapPxPerMeter, (maxZ - minZ) * MapPxPerMeter);
            _mapOrigin = new Vector2(minX, minZ);

            for (int i = 0; i < _world.Layout.arenas.Count; i++)
            {
                var a = _world.Layout.arenas[i];
                var dot = UIKit.Image(_mapImage, "BossDot" + i, a.theme, UIKit.Circle);
                dot.raycastTarget = false;
                var pos = (new Vector2(a.bossSpot.x, a.bossSpot.z) - _mapOrigin) * MapPxPerMeter;
                UIKit.Place(dot.rectTransform, Vector2.zero, pos, new Vector2(22, 22), new Vector2(0.5f, 0.5f));
                _mapBossDots.Add(dot);
            }
        }

        /// <summary>
        /// Thông báo khi vào phòng boss (giới thiệu boss) và khi hạ boss: nền tối mờ + khung bo góc viền vàng,
        /// cùng kiểu với khung "TRẬN ĐẤU BẮT ĐẦU / CHIẾN THẮNG".
        /// </summary>
        void BuildOverlay()
        {
            _card = BattleCard.Build(Root, () => _overlayAction?.Invoke());
            _overlay = _card.root; _overlayPanel = _card.panel; _overlayTitle = _card.title; _overlayBody = _card.body; _overlayBtn = _card.button;
            // Sao của phòng (chỉ hiện khi hạ boss)
            for (int i = 0; i < 3; i++)
            {
                var star = UIKit.Image(_overlayPanel, "Star", Palette.Gold, UiIcons.Star);
                UIKit.Place(star.rectTransform, new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 96, -95), new Vector2(84, 84));
                star.raycastTarget = false;
                star.gameObject.SetActive(false);
                _overlayStars.Add(star);
            }
            _overlay.gameObject.SetActive(false);
        }

        IEnumerator PopIn(RectTransform rt)
        {
            for (float t = 0; t < 0.22f; t += Time.deltaTime)
            {
                float k = t / 0.22f;
                rt.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, 1f - (1f - k) * (1f - k));
                yield return null;
            }
            rt.localScale = Vector3.one;
        }

        // =================================================================
        //  CHẾ ĐỘ KHÁM PHÁ ↔ CHIẾN ĐẤU
        // =================================================================
        void SetBattleUI(bool battle)
        {
            _inBattle = battle;
            // Bật điều khiển bằng tay: bảng vẽ + camera ở góc phải dưới ngay từ đầu (đang đi tới boss chỉ để thấy tay, chưa vẽ được)
            _boardPanel.gameObject.SetActive(battle || _hand.Enabled);
            if (!battle) _castBtn.interactable = _clearBtn.interactable = false;
            _bossHud.gameObject.SetActive(battle);
            _aiPanel.gameObject.SetActive(battle && _aiVisible);
            _aiToggle.gameObject.SetActive(false);
            _objectiveHud.gameObject.SetActive(!battle);
            _controlsHint.gameObject.SetActive(false);
            if (!battle) _questionGroup.alpha = 0f;
        }

        void UpdateObjective()
        {
            var b = _s.Boss;
            int bi = _s.BossIndex;
            _plate.Set($"BOSS {bi + 1}", b.name, "Đánh bại boss để qua phòng", bi < _bossShots.Count ? _bossShots[bi] : null, b.attributeColor);
        }

        void OnArenaEntered(int index)
        {
            if (index != _s.BossIndex || _s.Phase != BattlePhase.BossIntro) return;
            App.StartCoroutine(EnterArena());
        }

        IEnumerator EnterArena()
        {
            _busy = true;
            _objectiveHud.gameObject.SetActive(false);
            _controlsHint.gameObject.SetActive(false);
            yield return _world.EnterBattle(_s.BossIndex);
            _busy = false;
            ShowBossIntro();
        }

        void ShowBossIntro()
        {
            var b = _s.Boss;
            int bi = _s.BossIndex;
            string gold = UIKit.Hex(Palette.Gold);
            _card.ClearChips();
            // Thẻ ngắn gọn, chữ to: chỉ những gì cần để đánh
            BattleBanners.Chip(_card.row1, UIKit.Circle, $"Hệ {b.attribute}", Color.Lerp(b.attributeColor, new Color(0.2f, 0.11f, 0.45f), 0.3f), Color.white, 34);
            BattleBanners.Chip(_card.row1, BattleBanners.Heart, $"{b.maxHp} máu", new Color(0.8f, 0.22f, 0.36f), Color.white, 34);
            BattleBanners.Chip(_card.row1, BattleBanners.Clock, $"{b.secondsPerQuestion:0} giây", new Color(0.2f, 0.11f, 0.45f), Color.white, 34);
            BattleBanners.Chip(_card.row2, BattleBanners.Bolt(), $"Khắc chế: {GameConfig.ElementName(b.weakness)}", new Color(1f, 0.74f, 0.2f), new Color(0.3f, 0.15f, 0.02f), 34);
            bool special = b.absorb != Element.None || b.reflect != Element.None;
            if (special)
                BattleBanners.Chip(_card.row2, UiIcons.Star, GameConfig.SpecialText(b), b.absorb != Element.None ? new Color(0.28f, 0.48f, 0.95f) : new Color(0.86f, 0.26f, 0.32f), Color.white, 34);
            // Trận phân bậc: cấp độ câu hỏi của phòng (chỉ thêm chip khi hàng 2 còn chỗ; luôn có ở dòng phụ bên dưới)
            if (b.targetLevel > 0 && !special)
                BattleBanners.Chip(_card.row2, UiIcons.Question, $"Mức: {RuneMathMage.Data.Question.LevelName(b.targetLevel)}", GameConfig.LevelColor(b.targetLevel), Color.white, 34);
            _card.SetPortrait(bi < _bossShots.Count ? _bossShots[bi] : null, b.attributeColor, b.name);
            ShowOverlay($"{b.title.ToUpper()} · {b.name}",
                (b.targetLevel > 0 ? $"Câu hỏi mức <color=#{UIKit.Hex(GameConfig.LevelColor(b.targetLevel))}>{RuneMathMage.Data.Question.LevelName(b.targetLevel)}</color> · " : "")
                + $"Cần <color=#{gold}>{b.questionsToDefeat} câu đúng</color> để hạ boss",
                "Chiến đấu!",
                () =>
                {
                    HideOverlay();
                    _s.BeginFight();
                    SetupBossHud();
                    SetBattleUI(true);
                    _board.Clear();
                    Refresh();
                }, 1);
        }

        void SetupBossHud(bool resetFill = true)
        {
            for (int i = _bossTicks.childCount - 1; i >= 0; i--) Object.Destroy(_bossTicks.GetChild(i).gameObject);
            var b = _s.Boss;
            // Mỗi vạch = một câu đúng (sát thương chuẩn), nhìn là biết còn khoảng mấy câu; quá nhiều vạch thì gộp lại cho đỡ rối
            int step = b.hitDamage > 0 ? b.hitDamage : 100;
            while (b.maxHp / step > 20) step *= 2;
            for (int hp = step; hp < b.maxHp; hp += step)
            {
                var tick = UIKit.Image(_bossTicks, "Tick", new Color(0, 0, 0, 0.45f));
                tick.rectTransform.anchorMin = new Vector2((float)hp / b.maxHp, 0f);
                tick.rectTransform.anchorMax = new Vector2((float)hp / b.maxHp, 1f);
                tick.rectTransform.sizeDelta = new Vector2(2, 0);
                tick.rectTransform.anchoredPosition = Vector2.zero;
            }
            if (resetFill) SetFill(_bossFill, 1f);
            _bossBadge.color = b.attributeColor * 0.85f + new Color(0f, 0f, 0f, 0.15f);
            _bossBadgeText.text = b.attribute.ToUpperInvariant();
            var special = b.absorb != Element.None ? b.absorb : b.reflect;
            SetChip(0, $"Khắc chế: {GameConfig.ElementName(b.weakness)} ×1,5", new Color(1f, 0.8f, 0.3f), new Color(0.2f, 0.12f, 0.02f));
            SetChip(1, $"Bị kháng: {GameConfig.ElementName(b.resist)} ×0,5", new Color(0.45f, 0.48f, 0.58f), Color.white);
            SetChip(2, GameConfig.SpecialText(b), b.absorb != Element.None ? new Color(0.3f, 0.5f, 0.95f) : new Color(0.85f, 0.25f, 0.3f), Color.white);
            if (special == Element.None) _bossChips[2].bg.gameObject.SetActive(false);
        }

        void SetChip(int i, string text, Color bg, Color fg)
        {
            var (img, label) = _bossChips[i];
            img.gameObject.SetActive(true);
            img.color = bg; label.text = text; label.color = fg;
        }

        /// <param name="mode">0 = thẻ thường, 1 = giới thiệu boss, 2 = kết quả hạ boss.</param>
        void ShowOverlay(string title, string body, string button, System.Action action, int mode = 0)
        {
            if (mode == 2) _card.SetResultMode(); else _card.SetBossMode(mode == 1);
            foreach (var st in _overlayStars) st.rectTransform.anchoredPosition = new Vector2(st.rectTransform.anchoredPosition.x, mode == 2 ? -5f : -95f);
            _overlay.gameObject.SetActive(true);
            _overlay.SetAsLastSibling();
            _overlayTitle.text = title;
            _overlayBody.text = body;
            UIKit.SetButtonText(_overlayBtn, button);
            _overlayAction = action;
            foreach (var st in _overlayStars) st.gameObject.SetActive(false);
            App.StartCoroutine(PopIn(_overlayPanel));
            Sfx.Play("whoosh_in", 0.5f, 1.1f);
        }

        void HideOverlay() => _overlay.gameObject.SetActive(false);

        // =================================================================
        //  CẬP NHẬT MỖI KHUNG HÌNH
        // =================================================================
        public override void Update()
        {
            if (!_ready) return;
            float dt = Time.deltaTime;
            _time += dt;

            if (_bannerTimer > 0f)
            {
                _bannerTimer -= dt;
                float a = Mathf.Clamp01(_bannerTimer / 0.6f);
                var c = _banner.color; c.a = a; _banner.color = c;
                _bannerBg.color = new Color(0.06f, 0.07f, 0.13f, 0.9f * a);
                _bannerFrame.color = new Color(1f, 0.84f, 0.52f, 0.5f * a);
            }

            if (_inBattle && !_busy && !_overlay.gameObject.activeSelf && !_settingsOpen)
            {
                _s.Tick(dt, out var timeout);
                if (timeout != null) App.StartCoroutine(Resolve(timeout));
            }

            bool drawingPhase = _s.Phase == BattlePhase.Shield || _s.Phase == BattlePhase.Rune;
            _world.Mage.Channeling = ((_inBattle && drawingPhase) || _puzzle != null) && !_busy && (_board.IsDrawing || _world.Glyph.HasInk);
            // Tay cầm gậy đi theo đầu bút khi người chơi vẽ
            _world.Mage.HandTarget = _world.Mage.Channeling ? _world.Glyph.PenPosition : (Vector3?)null;

            HandleKeyboard();
            _hand.Update(Time.unscaledDeltaTime); // vẫn chạy khi tạm dừng để bấm được nút cài đặt bằng tay
            UpdatePad();
            UpdateHud();
            UpdateQuestionPlate();
            // Thẻ câu hỏi che phần trên → hạ bảng ấn kí xuống để thấy trọn nét
            _world.GlyphLower = _questionCard.alpha > 0.3f || _questionGroup.alpha > 0.3f ? 0.8f : 0f;
            UpdateMinimap();
            UpdateHotbar();
            UpdateBuffChips();
            UpdateBossStatus();
            UpdateCombo(dt);
            UpdateBuffFx();
            UpdateGuides();
            UpdateOrbLabels();
            UpdateExploreEvents();
        }

        void HandleKeyboard()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame) { SetSettings(!_settingsOpen); return; }
            if (_settingsOpen) return;
            if (!GameApp.IsMobile && kb.fKey.wasPressedThisFrame) ToggleHand();
            if (_overlay.gameObject.activeSelf)
            {
                if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) _overlayAction?.Invoke();
                return;
            }
            if (!_inBattle && _puzzle == null) return;
            if (ClickMode)
            {
                if (kb.tabKey.wasPressedThisFrame) ToggleAi();
                HandlePickKeys(kb);
                return;
            }
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) Cast();
            if (kb.backspaceKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame) _board.Clear();
            if (kb.tabKey.wasPressedThisFrame) ToggleAi();

            bool picking = _s.Phase == BattlePhase.Rune;
            var sim = App.Simulated;
            bool choice = _s.Phase == BattlePhase.Shield && _s.CurrentQuestion != null && _s.CurrentQuestion.IsChoice;
            for (int d = 0; d <= 9; d++)
            {
                if (!kb[DigitKeys[d]].wasPressedThisFrame && !kb[NumpadKeys[d]].wasPressedThisFrame) continue;
                if (picking && d >= 1 && d <= GameConfig.Spells.Count) { if (sim != null) SetSimLabel(GameConfig.Spells[d - 1].rune); } // giả lập: 1–7 = ấn của ô
                else if (sim != null && _s.Phase == BattlePhase.Shield) SetSimLabel(Glyphs.FromDigit(d)); // pha phá khiên: nhãn giả lập
            }
            if (sim == null) return;
            if (choice)
            {
                // Câu trắc nghiệm: phím A–D chọn nhãn giả lập (các phím ấn kí không dùng trong pha này)
                if (kb.aKey.wasPressedThisFrame) SetSimLabel(GlyphClass.LetterA);
                if (kb.bKey.wasPressedThisFrame) SetSimLabel(GlyphClass.LetterB);
                if (kb.cKey.wasPressedThisFrame) SetSimLabel(GlyphClass.LetterC);
                if (kb.dKey.wasPressedThisFrame) SetSimLabel(GlyphClass.LetterD);
            }
            if (kb.tKey.wasPressedThisFrame) SetSimLabel(GlyphClass.Triangle);
            if (kb.lKey.wasPressedThisFrame) SetSimLabel(GlyphClass.Lightning);
            if (kb.sKey.wasPressedThisFrame) SetSimLabel(GlyphClass.Spiral);
            if (kb.qKey.wasPressedThisFrame) SetSimLabel(GlyphClass.Square);
            if (kb.oKey.wasPressedThisFrame) SetSimLabel(GlyphClass.Circle);
            if (kb.rKey.wasPressedThisFrame) SetSimLabel(GlyphClass.Star);
            if (kb.hKey.wasPressedThisFrame) SetSimLabel(GlyphClass.Heart);
            if (kb.minusKey.wasPressedThisFrame) SetSimConfidence(sim.confidence - 0.05f);
            if (kb.equalsKey.wasPressedThisFrame) SetSimConfidence(sim.confidence + 0.05f);
        }

        void UpdateHud()
        {
            _playerName.text = App.PlayerName;
            _levelText.text = $"Boss {_s.BossIndex + 1}/{_s.Bosses.Count}";
            SetFill(_hpFill, Mathf.Lerp(GetFill(_hpFill), (float)_s.PlayerHp / _s.MaxHp, Time.deltaTime * 8f));
            _hpText.text = $"{_s.PlayerHp} / {_s.MaxHp}" + (_s.ShieldActive ? "   [Khiên]" : "");

            SetFill(_timeFill, 1f);
            _timeFill.color = new Color(0.2f, 0.55f, 1f);
            _timeText.text = $"Điểm {_s.Score}";
            UpdateTimer();

            var b = _s.Boss;
            _bossName.text = $"{b.name}  <size=22><color=#{UIKit.Hex(Palette.Muted)}>{b.title} · hệ {b.attribute}</color></size>";
            // Giữ số máu cũ trong lúc chiêu đang bay; chiêu trúng (hiện số sát thương) mới trừ trên thanh máu
            if (!_holdBossHp || _shownBossHp < 0) _shownBossHp = _s.BossHp;
            _bossHpText.text = $"{_shownBossHp} / {b.maxHp}";
            float alive = (float)_shownBossHp / b.maxHp;
            if (_s.Phase == BattlePhase.Victory || _s.Phase == BattlePhase.BossDefeated) alive = 0f;
            SetFill(_bossFill, Mathf.Lerp(GetFill(_bossFill), alive, Time.deltaTime * 6f));
        }

        /// <summary>Đồng hồ câu hỏi: xanh → vàng → đỏ, 5 giây cuối nhấp nháy, rung và kêu tích tắc.</summary>
        void UpdateTimer()
        {
            bool timing = _inBattle && _s.IsTimerRunning && _puzzle == null;
            _timerPanel.gameObject.SetActive(timing);
            if (!timing) { _lastTick = -1; return; }
            float t = Mathf.Max(0f, _s.TimeLeft), k = t / Mathf.Max(1f, _s.QuestionSeconds);
            SetFill(_timerFill, k);
            bool crit = _s.CritAvailable;
            var gold = new Color(1f, 0.78f, 0.25f);
            _timerFill.color = crit ? gold : k > 0.5f ? Palette.Good : k > 0.25f ? new Color(1f, 0.6f, 0.2f) : Palette.Danger;
            // Ranh giới vùng chí mạng: phần thanh còn lại khi hết 40% thời gian đầu (có buff thì cả thanh là vùng vàng)
            bool buffCrit = _s.CritNext && _s.Phase == BattlePhase.Shield;
            float edge = buffCrit ? 0f : 1f - _s.CritWindowSeconds / Mathf.Max(1f, _s.QuestionSeconds);
            bool showZone = _s.Phase == BattlePhase.Shield;
            _critZone.gameObject.SetActive(showZone);
            _critMarker.gameObject.SetActive(showZone && !buffCrit);
            if (showZone)
            {
                _critZone.rectTransform.anchorMin = new Vector2(edge, 0f); _critZone.rectTransform.anchorMax = new Vector2(1f, 1f);
                _critZone.rectTransform.offsetMin = new Vector2(2, 2); _critZone.rectTransform.offsetMax = new Vector2(-2, -2);
                _critMarker.rectTransform.anchorMin = new Vector2(edge, 0f); _critMarker.rectTransform.anchorMax = new Vector2(edge, 1f);
                _critMarker.rectTransform.offsetMin = new Vector2(-1.5f, -4); _critMarker.rectTransform.offsetMax = new Vector2(1.5f, 4);
            }
            _timerLabel.text = crit ? (_s.Phase == BattlePhase.Rune ? "CHÍ MẠNG!" : _s.HeavyPending ? "CHẶN ĐÒN" : "CHÍ MẠNG") : "THỜI GIAN";
            _timerLabel.color = crit ? Color.Lerp(gold, Color.white, Mathf.PingPong(_time * 2.5f, 0.6f)) : Palette.Muted;
            int sec = Mathf.CeilToInt(t);
            _timerText.text = sec + " giây";
            bool urgent = t <= 5f && !_busy;
            _timerText.color = urgent ? Color.Lerp(Color.white, Palette.Danger, Mathf.PingPong(_time * 4f, 1f)) : Color.white;
            _timerPanel.anchoredPosition = new Vector2(-30f + (urgent ? Mathf.Sin(_time * 40f) * 3f : 0f), 534f);
            if (urgent && sec != _lastTick && sec > 0) { _lastTick = sec; Sfx.Play("swing", 0.25f, 2.2f, 0f, 0.15f); }
        }

        /// <summary>Ô buff đang có (dưới thanh máu).</summary>
        void UpdateBuffChips()
        {
            int n = 0;
            void Chip(bool on, string text, Color c)
            {
                if (!on || n >= _buffChips.Count) return;
                var (bg, label) = _buffChips[n++];
                bg.gameObject.SetActive(true); bg.color = c; label.text = text;
            }
            Chip(_s.ShieldActive, "Khiên", new Color(0.55f, 0.8f, 1f));
            Chip(_s.BonusSeconds > 0f, $"+{_s.BonusSeconds:0} giây", new Color(1f, 0.82f, 0.35f));
            Chip(_s.CritNext, "Chí mạng", new Color(1f, 0.8f, 0.3f));
            Chip(_s.HintCharges > 0, $"Gợi ý ×{_s.HintCharges}", new Color(0.6f, 1f, 0.6f));
            for (int i = n; i < _buffChips.Count; i++) _buffChips[i].bg.gameObject.SetActive(false);
        }

        /// <summary>Hàng trạng thái dưới thanh boss: thanh gồng đòn, dấu hệ đang bám, khiên kép.</summary>
        void UpdateBossStatus()
        {
            if (!_inBattle) { _heavyShown = false; return; }
            var b = _s.Boss;
            bool shieldPhase = _s.Phase == BattlePhase.Shield;
            // 1) Gồng đòn
            var (cBg, cText) = _statusChips[0];
            cBg.gameObject.SetActive(true);
            if (_s.BossStunned) { cBg.color = new Color(0.35f, 0.5f, 0.95f); cText.text = "CHOÁNG: bỏ lỡ đòn kế"; }
            else if (_s.HeavyPending && shieldPhase)
            {
                cBg.color = Color.Lerp(new Color(0.55f, 0.08f, 0.1f), new Color(1f, 0.3f, 0.3f), 0.5f + 0.5f * Mathf.Sin(_time * 8f));
                cText.text = $"ĐÒN GỒNG! Phá khiên trong {_s.CritWindowSeconds:0} giây";
            }
            else { cBg.color = new Color(0.3f, 0.12f, 0.16f, 0.92f); cText.text = $"Gồng đòn {Mathf.Clamp(_s.HeavyCharge, 0, GameConfig.HeavyEvery)}/{GameConfig.HeavyEvery}"; }
            // Báo trước một lần khi boss bắt đầu gồng
            bool heavyNow = _s.HeavyPending && shieldPhase && !_busy;
            if (heavyNow && !_heavyShown)
            {
                var boss = _world.Bosses[_s.BossIndex];
                Sfx.Play("charge", 0.9f, 0.8f);
                App.StartCoroutine(WarnPopup($"BOSS ĐANG GỒNG ĐÒN!\n<size=30>phá khiên trong {_s.CritWindowSeconds:0} giây để chặn</size>", new Color(1f, 0.45f, 0.4f), 56));
                _world.FlashLight(boss.CenterPosition, new Color(1f, 0.25f, 0.2f), 9f, 14f, 0.8f);
                _world.StartCoroutine(boss.Roar());
                _heavyShown = true;
            }
            if (!_s.HeavyPending) _heavyShown = false;
            // 2) Dấu hệ (+ Bỏng)
            var (mBg, mText) = _statusChips[1];
            bool showMark = _s.Mark != Element.None || _s.BossBurning;
            mBg.gameObject.SetActive(showMark);
            if (showMark)
            {
                var mc = _s.Mark != Element.None ? GameConfig.ElementColor(_s.Mark) : GameConfig.ReactionColor(Reaction.Firestorm);
                mBg.color = new Color(mc.r * 0.45f, mc.g * 0.45f, mc.b * 0.45f, 0.95f);
                string mark = _s.Mark != Element.None ? "Dấu: " + UIKit.Colorize(GameConfig.ElementName(_s.Mark), Color.Lerp(mc, Color.white, 0.3f)) : "";
                mText.text = mark + (_s.BossBurning ? (mark != "" ? " · " : "") + UIKit.Colorize("Bỏng +50", new Color(1f, 0.7f, 0.4f)) : "");
            }
            // 3) Khiên kép
            var (dBg, dText) = _statusChips[2];
            dBg.gameObject.SetActive(b.HasDualShield);
            if (b.HasDualShield)
            {
                string Layer(int i)
                {
                    var e = b.dualShield[i];
                    bool broken = _s.Phase == BattlePhase.Rune && _s.LayersBroken > i;
                    return broken ? UIKit.Colorize("đã vỡ", new Color(0.6f, 0.6f, 0.7f)) : UIKit.Colorize(GameConfig.ElementName(e), Color.Lerp(GameConfig.ElementColor(e), Color.white, 0.2f));
                }
                bool waiting = _s.Phase == BattlePhase.Rune;
                dBg.color = waiting ? Color.Lerp(new Color(0.3f, 0.2f, 0.5f, 0.95f), new Color(0.55f, 0.4f, 0.9f, 0.95f), 0.5f + 0.5f * Mathf.Sin(_time * 5f))
                                    : new Color(0.25f, 0.18f, 0.42f, 0.92f);
                dText.text = $"Khiên kép: {Layer(0)} → {Layer(1)}";
            }
        }

        /// <summary>Chữ "CHUỖI ×n" bên trái: nảy lên mỗi khi chuỗi tăng.</summary>
        void UpdateCombo(float dt)
        {
            int combo = _inBattle ? _s.Combo : 0;
            if (combo != _shownCombo)
            {
                if (combo > _shownCombo && combo >= 2) { _comboPunch = 1f; Sfx.Play("whoosh_in", 0.5f, 1.2f + 0.1f * Mathf.Min(combo, 6)); }
                _shownCombo = combo;
                float m = GameConfig.ComboMultiplier(combo);
                _comboText.text = $"CHUỖI ×{combo}\n<size=22><color=#FFE7B0>điểm ×{m:0.0#}</color></size>".Replace('.', ',');
            }
            _comboText.gameObject.SetActive(combo >= 2);
            _comboPunch = Mathf.MoveTowards(_comboPunch, 0f, dt * 3f);
            _comboText.rectTransform.localScale = Vector3.one * (1f + 0.35f * _comboPunch * _comboPunch);
            _comboText.color = Color.Lerp(Palette.Gold, Color.white, _comboPunch);
        }

        /// <summary>
        /// Buff có hình trên nhân vật: Khiên = bong bóng lục giác xanh bao quanh người, Chí mạng = hạt vàng lấp lánh quanh người,
        /// Đồng hồ cát = vòng ấn vàng xoay dưới chân. Khiên từ phép Khiên Ma Thuật cũng hiện y như vậy.
        /// </summary>
        void UpdateBuffFx()
        {
            var mage = _world.Mage.transform;
            SetFx(ref _shieldFx, _s.ShieldActive, () =>
            {
                var c = new Color(0.55f, 0.82f, 1f);
                var root = FxRoot("ShieldFx", mage, new Vector3(0f, 1.05f, 0f));
                var bubble = WorldKit.Sprite("Bubble", root, ArtLibrary.Bubble(), Vector3.zero, 2.5f, new Color(c.r, c.g, c.b, 0.55f), 36);
                bubble.gameObject.AddComponent<Billboard>().upright = false;
                var hex = WorldKit.Sprite("Hex", root, ArtLibrary.HexShieldWorld(c), Vector3.zero, 2.3f, new Color(1f, 1f, 1f, 0.28f), 37);
                hex.gameObject.AddComponent<Billboard>().upright = false;
                WorldKit.Particles("Motes", root, Vector3.zero, new ParticleSpec
                {
                    color = c, colorB = Color.white, rate = 10, lifetime = 1.4f, speed = 0.25f, size = 0.06f,
                    shape = ParticleSystemShapeType.Sphere, radius = 1.1f
                });
                WorldKit.PointLight(root, Vector3.zero, c, 2f, 4f);
                root.gameObject.AddComponent<Pulse>().Init(0.06f, 2.2f);
                return root.gameObject;
            });
            SetFx(ref _critFx, _s.CritNext, () =>
            {
                var c = new Color(1f, 0.82f, 0.3f);
                var root = FxRoot("CritFx", mage, new Vector3(0f, 0.05f, 0f));
                WorldKit.Sprite("Glow", root, ArtLibrary.SoftDot(), Vector3.zero, 2.4f, new Color(c.r, c.g, c.b, 0.5f), 2, true);
                WorldKit.Particles("Sparkles", root, new Vector3(0f, 1f, 0f), new ParticleSpec
                {
                    color = c, colorB = Color.white, rate = 26, lifetime = 1.3f, speed = 0.5f, size = 0.08f,
                    shape = ParticleSystemShapeType.Sphere, radius = 0.8f
                });
                WorldKit.PointLight(root, Vector3.up, c, 2.5f, 5f, true);
                return root.gameObject;
            });
            SetFx(ref _timeFx, _s.BonusSeconds > 0f, () =>
            {
                var root = FxRoot("TimeFx", mage, new Vector3(0f, 0.06f, 0f));
                var ring = WorldKit.Sprite("Ring", root, ArtLibrary.ArcaneCircle(), Vector3.zero, 1.9f, new Color(1f, 0.82f, 0.35f, 0.85f), 3, true);
                ring.gameObject.AddComponent<Spin>().degreesPerSecond = 40f;
                return root.gameObject;
            });
        }

        /// <summary>Tạo hiệu ứng khi buff bắt đầu (kèm loé sáng), gỡ khi buff hết.</summary>
        void SetFx(ref GameObject fx, bool active, System.Func<GameObject> make)
        {
            if (active && fx == null)
            {
                fx = make();
                _world.Burst(fx.transform.position, Color.white, 30, 3f, 0.15f);
            }
            else if (!active && fx != null)
            {
                _world.Burst(fx.transform.position, new Color(0.8f, 0.9f, 1f), 40, 4f, 0.18f);
                Object.Destroy(fx);
                fx = null;
            }
        }

        static Transform FxRoot(string name, Transform parent, Vector3 local)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = local;
            return t;
        }

        /// <summary>
        /// Hướng dẫn trực quan: thanh bước sáng ở bước đang làm, viền bảng vẽ phát sáng nhịp nhàng
        /// (xanh lơ khi trả lời, vàng khi vẽ ấn chú, xanh lá khi giải câu đố).
        /// </summary>
        void UpdateGuides()
        {
            var phase = _s.Phase;
            bool battle = _inBattle && _puzzle == null && (phase == BattlePhase.Shield || phase == BattlePhase.Rune);
            _stepper.gameObject.SetActive(battle);
            _boardHeader.gameObject.SetActive(!battle);
            if (!_inBattle && _puzzle == null)
                _boardHeader.text = $"{UIKit.Colorize("Đang đi tới boss", Palette.Gold)}  <size=18><color=#{UIKit.Hex(Palette.Muted)}>chụm 2 ngón để bấm nút</color></size>";
            var cyan = new Color(0.45f, 0.9f, 1f); var gold = new Color(1f, 0.78f, 0.3f);
            if (battle)
            {
                var q = _s.CurrentQuestion;
                string verb = ClickMode ? "Chọn" : "Vẽ";
                string first = q != null && q.IsChoice ? $"1. {verb} chữ cái A–D" : $"1. {verb} chữ số 0–9";
                for (int i = 0; i < 2; i++)
                {
                    bool on = (i == 0) == (phase == BattlePhase.Shield);
                    var (bg, label) = _steps[i];
                    label.text = i == 0 ? first : _s.Boss.HasDualShield ? $"2. {verb} 2 ấn ({_s.LayersBroken + (phase == BattlePhase.Rune ? 1 : 0)}/2)" : $"2. {verb} ấn chú";
                    bg.color = on ? (i == 0 ? cyan : gold) : new Color(1f, 1f, 1f, 0.08f);
                    label.color = on ? new Color(0.08f, 0.08f, 0.16f) : new Color(1f, 1f, 1f, 0.45f);
                    bg.rectTransform.localScale = Vector3.one * (on ? 1f + Mathf.Sin(_time * 4f) * 0.03f : 0.94f);
                }
            }
            // Viền bảng vẽ phát sáng theo bước
            bool active = battle || _puzzle != null;
            var c = _puzzle != null ? new Color(0.55f, 1f, 0.7f) : phase == BattlePhase.Rune ? gold : cyan;
            float pulse = 0.55f + 0.45f * Mathf.Sin(_time * 4f);
            _boardGlow.color = active ? new Color(c.r, c.g, c.b, 0.5f + 0.5f * pulse) : new Color(0.5f, 0.6f, 1f, 0.6f);
            _boardFrame.color = active ? Color.Lerp(new Color(0.3f, 0.42f, 0.9f, 0.9f), c, 0.35f * pulse) : new Color(0.35f, 0.5f, 1f, 0.9f);
        }

        /// <summary>Tên buff lơ lửng phía trên quả cầu ở hành lang.</summary>
        void UpdateOrbLabels()
        {
            foreach (var orb in _orbs)
            {
                if (orb.label == null) continue;
                bool show = orb.go != null && _puzzle == null && WorldToCanvas(orb.go.transform.position + Vector3.up * 1.1f, out var local);
                orb.label.gameObject.SetActive(show);
                if (show && WorldToCanvas(orb.go.transform.position + Vector3.up * 1.1f, out var p)) orb.label.rectTransform.anchoredPosition = p;
            }
        }

        bool WorldToCanvas(Vector3 world, out Vector2 local)
        {
            local = default;
            var cam = _world.Cam;
            var sp = cam.WorldToScreenPoint(world);
            if (sp.z < 0f) return false;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, sp, null, out local);
        }

        void UpdateQuestionPlate()
        {
            if (_puzzle != null)
            {
                _questionGroup.alpha = 0f;
                _questionCard.alpha = Mathf.MoveTowards(_questionCard.alpha, 1f, Time.deltaTime * 4f);
                _questionCard.blocksRaycasts = false;
                _cardPictureBox.gameObject.SetActive(false);
                if (_puzzle.hideIconAt > 0f && !_puzzleIconHidden && Time.time > _puzzle.hideIconAt)
                {
                    _puzzleIconHidden = true;
                    _cardIcon.gameObject.SetActive(false);
                    _cardPrompt.rectTransform.anchoredPosition = new Vector2(0f, -12f);
                    _cardPrompt.rectTransform.sizeDelta = new Vector2(CardW - 50f, 236f);
                    _cardPrompt.text = $"<color=#FFE08A>{_puzzle.title}</color>\nVẽ lại ấn chú vừa thấy!\n<size=24>Chỉ có 1 lần thử!</size>";
                }
                return;
            }
            bool show = _inBattle && _s.Phase == BattlePhase.Shield && _s.CurrentQuestion != null && !_busy;
            if (!_questionAnimating) _questionGroup.alpha = Mathf.MoveTowards(_questionGroup.alpha, show ? 1f : 0f, Time.deltaTime * 3f);
            _questionCard.alpha = _useCard ? _questionGroup.alpha : 0f;
            // Chỉ nhận chạm (ô hình minh hoạ) khi khung đang hiện và có hình; mọi phần khác của khung không bắt chạm
            _questionCard.blocksRaycasts = _questionCard.alpha > 0.5f && _cardPictureBox.gameObject.activeSelf;
            if (_zoomRoot != null && _zoomRoot.activeSelf && _questionCard.alpha < 0.5f) _zoomRoot.SetActive(false);
            if (!_inBattle) return;
            var boss = _world.Bosses[_s.BossIndex];
            var anchor = boss.transform.position + Vector3.up * boss.Height * 0.55f + _world.Cam.transform.right * (boss.Height * 0.6f + 1.2f);
            if (WorldToCanvas(anchor, out var local))
            {
                // không đè lên bảng vẽ ở góc phải dưới; khi có khung câu hỏi thì khiên nhỏ lại và nằm dưới khung
                local.x = Mathf.Clamp(local.x, 60f, _useCard ? 280f : 470f);
                local.y = Mathf.Clamp(local.y, _useCard ? 0f : 95f, _useCard ? 40f : 260f);
                _questionPlate.anchoredPosition = Vector2.Lerp(_questionPlate.anchoredPosition, local, Time.deltaTime * 8f);
            }
            _questionPlate.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(_time * 0.9f) * 3f - 6f);
            if (!_questionAnimating) _questionPlate.localScale = Vector3.one * (_useCard ? 0f : 1f); // có khung câu hỏi thì khỏi cần khiên dấu "?"
            var cq = _s.CurrentQuestion;
            if (cq == null) return;
            bool hasOptions = cq.IsChoice && cq.options != null && cq.options.Length == 4;
            _useCard = hasOptions || cq.prompt.Length > 18 || cq.HasImage;
            string progress = $"Câu {_s.BossQuestionNumber} · boss còn {_s.BossHp} máu";
            _questionText.text = _useCard ? "?" : cq.prompt;
            _questionSub.text = ClickMode ? "Chọn đáp án để phá khiên!" : "Vẽ đáp án để phá khiên!";
            if (!_useCard) return;
            _cardPrompt.text = cq.prompt;
            int lv = _s.CurrentLevel;
            if (_levelPill.gameObject.activeSelf != lv > 0) _levelPill.gameObject.SetActive(lv > 0);
            if (lv > 0 && _levelPillText.text != RuneMathMage.Data.Question.LevelName(lv))
            {
                _levelPillText.text = RuneMathMage.Data.Question.LevelName(lv);
                _levelPill.color = GameConfig.LevelColor(lv);
            }
            // Khung tự co theo nội dung (không có đáp án thì thấp lại, câu dài thì cao hơn, có hình thì hình nằm bên phải)
            LayoutQuestionCard(cq.prompt, hasOptions, cq.HasImage ? RuneMathMage.Data.QuestionBank.LoadImage(cq.image) : null);
            for (int i = 0; i < 4; i++)
            {
                _cardOptions[i].transform.parent.gameObject.SetActive(hasOptions);
                if (hasOptions) _cardOptions[i].text = $"<color=#FFE08A><b>{(char)('A' + i)}.</b></color> {cq.options[i]}";
            }
            // Gợi ý (buff): loại 2 đáp án sai của câu trắc nghiệm đang hỏi
            if (hasOptions && _hintQuestion != cq && _s.Phase == BattlePhase.Shield && _s.HintCharges > 0 && _s.UseHint())
            {
                _hintQuestion = cq;
                _hintHidden.Clear();
                var wrong = Enumerable.Range(0, 4).Where(i => i != cq.answer).OrderBy(_ => Random.value).Take(2);
                foreach (var i in wrong) _hintHidden.Add(i);
                Banner("Gợi ý: đã loại 2 đáp án sai!", new Color(0.6f, 1f, 0.6f));
            }
            if (hasOptions && _hintQuestion == cq)
                foreach (var i in _hintHidden) _cardOptions[i].text = $"<color=#6B7088>{(char)('A' + i)}. {cq.options[i]}  (đã loại)</color>";
        }

        void UpdateMinimap()
        {
            if (_mapImage == null) return;
            var p = _world.Mage.transform.position;
            var mp = (new Vector2(p.x, p.z) - _mapOrigin) * MapPxPerMeter;
            _mapImage.anchoredPosition = -mp;
            var f = _world.Mage.Facing;
            _mapArrow.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg);
            for (int i = 0; i < _mapBossDots.Count; i++)
            {
                bool alive = _world.Bosses[i].Alive;
                float pulse = i == _s.BossIndex ? 1f + Mathf.Sin(_time * 5f) * 0.25f : 1f;
                _mapBossDots[i].rectTransform.localScale = Vector3.one * pulse;
                _mapBossDots[i].color = alive ? _world.Layout.arenas[i].theme : new Color(0.4f, 0.4f, 0.4f, 0.6f);
            }
        }

        void UpdateHotbar()
        {
            var phase = _s.Phase;
            bool rune = _inBattle && phase == BattlePhase.Rune;
            for (int i = 0; i < _slots.Count; i++)
            {
                var (rt, frame, icon, spell) = _slots[i];
                var aff = GameConfig.AffinityOf(_s.Boss, spell.element);
                bool known = _s.IsKnown(_s.BossIndex, spell.element);
                bool just = spell == _lastSpell && _time - _lastSpellTime < 1.2f;
                var layer = _s.NextLayer;
                bool isLayer = rune && layer != Element.None && spell.element == layer;
                // Ô cần vẽ nhấp nháy ở bước vẽ ấn chú: lớp khiên kép (nếu có), không thì ô khắc chế boss
                bool counter = rune && (layer != Element.None ? isLayer : aff == Affinity.Weak);
                var react = _inBattle ? GameConfig.ReactionOf(_s.Mark, spell.element) : Reaction.None;
                float scale = just ? 1.3f - (_time - _lastSpellTime) * 0.25f
                            : counter ? 1.14f + Mathf.Sin(_time * 7f) * 0.08f
                            : rune ? 1f + Mathf.Sin(_time * 6f + i) * 0.05f : 1f;
                rt.localScale = Vector3.one * scale;
                icon.color = rune ? Color.white : new Color(0.55f, 0.55f, 0.65f, 0.75f);
                Color bg = new Color(0.16f, 0.26f, 0.58f, 0.92f);
                if (_inBattle && known)
                {
                    if (aff == Affinity.Weak) bg = new Color(0.4f, 0.3f, 0.05f, 0.95f);
                    else if (aff == Affinity.Reflect) bg = new Color(0.45f, 0.05f, 0.08f, 0.95f);
                    else if (aff == Affinity.Absorb) bg = new Color(0.05f, 0.18f, 0.45f, 0.95f);
                    else if (aff == Affinity.Resist) bg = new Color(0.2f, 0.2f, 0.24f, 0.95f);
                }
                if (counter) bg = Color.Lerp(new Color(0.45f, 0.32f, 0.05f, 0.95f), new Color(1f, 0.8f, 0.3f, 1f), 0.5f + 0.5f * Mathf.Sin(_time * 7f));
                if (just) bg = new Color(spell.color.r * 0.5f, spell.color.g * 0.5f, spell.color.b * 0.5f, 0.95f);
                frame.color = bg;
                var tag = _slotTags[i];
                bool danger = aff == Affinity.Reflect || aff == Affinity.Absorb;
                if (_inBattle && isLayer && !danger) tag.text = UIKit.Colorize($"LỚP {_s.LayersBroken + 1}", Palette.Gold);
                else if (_inBattle && react != Reaction.None && !danger && aff != Affinity.Weak && layer == Element.None)
                    tag.text = UIKit.Colorize(GameConfig.ReactionName(react), GameConfig.ReactionColor(react));
                else if (!_inBattle || !known || aff == Affinity.Neutral) tag.text = "";
                else switch (aff)
                {
                    case Affinity.Weak: tag.text = UIKit.Colorize(rune ? "KHẮC CHẾ!" : "×1,5", Palette.Gold); break;
                    case Affinity.Resist: tag.text = UIKit.Colorize("×0,5", Palette.Muted); break;
                    case Affinity.Absorb: tag.text = UIKit.Colorize("HÚT", new Color(0.45f, 0.7f, 1f)); break;
                    case Affinity.Reflect: tag.text = UIKit.Colorize("PHẢN", Palette.Danger); break;
                }
            }
            if (!_inBattle) _hotbarHint.text = "";
            else if (rune) _hotbarHint.text = $"Vẽ ấn chú bất kỳ — AI nhận ra ấn nào sẽ tung phép đó · Khắc chế: {UIKit.Colorize(GameConfig.ElementName(_s.Boss.weakness), Color.white)}";
            // (dòng nhắc này đang ẩn; thanh bước + ô nhấp nháy đã chỉ rõ ô cần vẽ)
            else _hotbarHint.text = UIKit.Colorize("Phá khiên toán học rồi vẽ ấn chú để tấn công", Palette.Muted);
        }

        /// <summary>Đồng bộ trạng thái bảng vẽ / màu phép theo pha hiện tại.</summary>
        void Refresh()
        {
            var phase = _s.Phase;
            bool drawing = phase == BattlePhase.Shield || phase == BattlePhase.Rune;
            _board.Interactable = drawing && !_busy;
            _castBtn.interactable = drawing && !_busy;
            _clearBtn.interactable = drawing && !_busy;

            _runeGhost.gameObject.SetActive(false);
            var col = phase == BattlePhase.Rune ? new Color(1f, 0.75f, 0.35f) : Magic;
            if (_world != null)
            {
                _world.Mage.ChannelColor = col;
                // Nét vẽ: màu tương phản với khiên xanh / boss / trời (hồng tím khi phá khiên, cam khi vẽ ấn chú)
                _world.Glyph.SetColor(phase == BattlePhase.Rune ? new Color(1f, 0.6f, 0.15f) : GlyphShield);
            }

            switch (phase)
            {
                case BattlePhase.Shield:
                    _boardHeader.text = _s.CurrentQuestion != null && _s.CurrentQuestion.IsChoice
                        ? $"✎  Vẽ CHỮ CÁI đáp án...  <size=19><color=#{UIKit.Hex(Palette.Muted)}>(A, B, C hoặc D)</color></size>"
                        : $"✎  Hãy vẽ đáp án của bạn...  <size=19><color=#{UIKit.Hex(Palette.Muted)}>(một chữ số 0–9)</color></size>";
                    break;
                case BattlePhase.Rune:
                    _boardHeader.text = $"{UIKit.Colorize("Vẽ ẤN CHÚ", Palette.Gold)}  <size=19><color=#{UIKit.Hex(Palette.Muted)}>(1 trong 7 hình ở thanh dưới)</color></size>";
                    break;
                default:
                    _boardHeader.text = "";
                    break;
            }
            RefreshSimText();
        }

        // =================================================================
        //  THAO TÁC
        // =================================================================
        /// <summary>Bấm vào ô nguyên tố: xem thông tin phép + quan hệ khắc chế đã biết với boss hiện tại.</summary>
        void ShowSpellInfo(int index)
        {
            var spell = GameConfig.Spells[index];
            string rel = "";
            if (_inBattle && spell.element != Element.None)
            {
                rel = _s.IsKnown(_s.BossIndex, spell.element)
                    ? " · với boss này: " + GameConfig.AffinityName(GameConfig.AffinityOf(_s.Boss, spell.element))
                    : " · với boss này: chưa rõ";
            }
            Banner($"{spell.name} — vẽ {Glyphs.DisplayName(spell.rune)} {spell.runeHint} · {spell.description}{rel}", spell.color);
        }

        bool CanActByHand()
        {
            if (_settingsOpen) return false;
            if (_puzzle != null) return !_busy;
            var phase = _s.Phase;
            return _inBattle && !_busy && !_overlay.gameObject.activeSelf && (phase == BattlePhase.Shield || phase == BattlePhase.Rune);
        }

        void ToggleHand()
        {
            _hand.Toggle();
            if (!_inBattle && _puzzle == null) _boardPanel.gameObject.SetActive(_hand.Enabled);
            _overlay.SetAsLastSibling();
            _settingsRoot.transform.SetAsLastSibling();
            _hand.BringToFront();
        }

        void Cast()
        {
            if (ClickMode || _settingsOpen) return; // chế độ Bấm chọn không dùng bảng vẽ
            if (_puzzle != null) { PuzzleCast(); return; }
            if (_busy || !_inBattle || _overlay.gameObject.activeSelf) return;
            var phase = _s.Phase;
            if (phase != BattlePhase.Shield && phase != BattlePhase.Rune) return;

            var tensor = DrawingPreprocessor.Process(_board.GetInk(), _board.Width, _board.Height, out var info);
            bool empty = _board.IsEmpty || info.empty;
            DrawingPreprocessor.WriteToTexture(tensor, _previewTex);

            RecognizerFactory.Simulated.Expected = _s.ExpectedGlyph;

            var sw = Stopwatch.StartNew();
            var r = App.Recognizer.Recognize(tensor, _s.ExpectedKind); // chọn mô hình theo loại ký hiệu đang chờ
            if (phase == BattlePhase.Shield && _s.CurrentQuestion != null && _s.CurrentQuestion.IsChoice)
                r = Glyphs.Restrict(r, 4); // trắc nghiệm: chỉ xét A–D
            if (!(App.Recognizer is SimulatedRecognizer)) r = Glyphs.FixBD(r, tensor);   // mô hình hay đọc D thành B: kiểm tra lại bằng hình dạng (2 bụng hay 1 bụng)
            sw.Stop();
            r.inferenceMs = (float)sw.Elapsed.TotalMilliseconds;
            if (!empty) ShowRecognition(r, info);

            var outcome = phase == BattlePhase.Shield ? _s.SubmitShield(r, empty) : _s.SubmitRune(r, empty);
            if (outcome.spell != null) { _lastSpell = outcome.spell; _lastSpellTime = _time; }
            App.StartCoroutine(Resolve(outcome, outcome.spell));
        }

        void ShowRecognition(RecognitionResult r, DrawingPreprocessor.Info info)
        {
            Color c = r.confidence < GameConfig.FizzleThreshold ? Palette.Danger : Palette.Good;
            _aiPrediction.text = $"{Glyphs.DisplayName(r.label)} · {UIKit.Colorize(r.ConfidencePercent + "%", c)}";
            if (r.probabilities != null)
            {
                var top = r.probabilities.Select((p, i) => (p, i)).OrderByDescending(x => x.p).Take(3);
                _aiTop3.text = string.Join("\n", top.Select(x => $"{Glyphs.DisplayName(Glyphs.FromModelIndex(r.kind, x.i))}: {x.p * 100f:0.0}%"));
            }
            string model = r.kind == GlyphKind.Digit ? "digits (10 lớp)" : r.kind == GlyphKind.Letter ? "letters (26 lớp)" : "runes (7 lớp)";
            _aiMeta.text = $"Mô hình: {model}\nBBox {info.boundingBox.width}×{info.boundingBox.height}px · {r.inferenceMs:0.00} ms";
        }

        void ToggleSimMode()
        {
            var sim = App.Simulated;
            if (sim == null) return;
            sim.mode = sim.mode == SimulatedRecognizer.Mode.AutoCorrect ? SimulatedRecognizer.Mode.Manual : SimulatedRecognizer.Mode.AutoCorrect;
            RefreshSimText();
        }

        void SetSimLabel(GlyphClass g)
        {
            var sim = App.Simulated;
            sim.manualLabel = g;
            sim.mode = SimulatedRecognizer.Mode.Manual;
            RefreshSimText();
        }

        void SetSimConfidence(float c)
        {
            var sim = App.Simulated;
            if (sim == null) return;
            sim.confidence = Mathf.Clamp(c, 0.05f, 1f);
            RefreshSimText();
        }

        void RefreshSimText()
        {
            if (_simText == null) return;
            if (_modelBtn != null)
            {
                UIKit.SetButtonText(_modelBtn, App.UsingCnn ? "Đang dùng: CNN thật ⇄ Giả lập" : App.HasCnn ? "Đang dùng: Giả lập ⇄ CNN thật" : "Chưa có mô hình .onnx (giả lập)");
                _modelBtn.interactable = App.HasCnn;
            }
            var sim = App.Simulated;
            if (sim == null)
            {
                _simText.text = "<color=#7CF29A>CNN THẬT · Unity Inference Engine</color>\n<color=#A6A1CC>3 mô hình: digits · letters · runes</color>";
                return;
            }
            string mode = sim.mode == SimulatedRecognizer.Mode.AutoCorrect ? "Tự đúng" : $"Thủ công: {Glyphs.DisplayName(sim.manualLabel)}";
            _simText.text = $"GIẢ LẬP AI · {mode} · {Mathf.RoundToInt(sim.confidence * 100)}%\n" +
                            "<color=#A6A1CC>0–9 / A–D (pha khiên), T L S Q O R H · −/=</color>";
        }

        /// <summary>
        /// Dòng thông báo ngắn: ưu tiên nằm gọn MỘT dòng (rộng hơn khi đang đi bộ vì bảng vẽ ẩn, chữ thu nhỏ một chút nếu cần).
        /// Quá dài mới tách hai dòng, tách ở khoảng trắng gần giữa để hai dòng dài bằng nhau (không để lẻ một chữ).
        /// </summary>
        void Banner(string text, Color c)
        {
            const int maxSize = 26, minSize = 20;
            float maxW = _inBattle || _puzzle != null ? 760f : 1120f;
            _banner.resizeTextForBestFit = false;
            _banner.horizontalOverflow = HorizontalWrapMode.Overflow;
            _banner.verticalOverflow = VerticalWrapMode.Overflow;
            _banner.fontSize = maxSize;
            _banner.text = text;
            float w = _banner.preferredWidth;
            if (w > maxW)
            {
                _banner.fontSize = Mathf.Max(minSize, Mathf.FloorToInt(maxSize * maxW / w));
                w = _banner.preferredWidth;
            }
            bool twoLines = false;
            if (w > maxW)
            {
                _banner.fontSize = maxSize - 2;
                _banner.text = SplitBalanced(text);
                w = _banner.preferredWidth;
                twoLines = true;
            }
            _banner.color = c;
            _bannerTimer = 3.4f;
            float h = twoLines ? 84f : 56f;
            _bannerBg.rectTransform.sizeDelta = new Vector2(Mathf.Clamp(w + 64f, 360f, maxW + 60f), h);
            _banner.rectTransform.sizeDelta = new Vector2(maxW + 40f, h);
        }

        /// <summary>Tách câu thành hai dòng ở khoảng trắng gần giữa nhất.</summary>
        static string SplitBalanced(string text)
        {
            int mid = text.Length / 2, best = -1;
            for (int d = 0; d < mid; d++)
            {
                if (mid + d < text.Length && text[mid + d] == ' ') { best = mid + d; break; }
                if (mid - d > 0 && text[mid - d] == ' ') { best = mid - d; break; }
            }
            return best < 0 ? text : text.Substring(0, best) + "\n" + text.Substring(best + 1);
        }

        // =================================================================
        //  XỬ LÝ KẾT QUẢ + HOẠT ẢNH TRONG THẾ GIỚI 3D
        // =================================================================
        bool _holdBossHp;
        int _shownBossHp = -1;

        /// <summary>Khung câu hỏi đang hiện rõ (không bận tung chiêu, không đang chạy hiệu ứng hiện câu).</summary>
        bool QuestionShown => !_busy && !_questionAnimating && _questionGroup.alpha > 0.7f;

        IEnumerator Resolve(CastOutcome o, SpellDef spell = null)
        {
            _busy = true;
            if (o.kind == OutcomeKind.Hit) _holdBossHp = true; // thanh máu chỉ tụt khi chiêu chạm boss
            Refresh();
            var world = _world;
            var mage = world.Mage;
            var boss = world.Bosses[_s.BossIndex];

            switch (o.kind)
            {
                case OutcomeKind.EmptyDrawing:
                    Banner(o.message, Palette.Muted);
                    break;

                case OutcomeKind.ShieldBroken:
                {
                    Banner(o.message, o.critical ? Palette.Gold : Palette.Accent);
                    if (o.heavyInterrupted)
                    {
                        App.StartCoroutine(TextPopup("CHẶN ĐÒN GỒNG!\n<size=30>chí mạng sẵn sàng</size>", new Color(0.6f, 0.9f, 1f), 62, boss.CenterPosition + Vector3.up * boss.Height * 0.25f));
                        Sfx.Play("shield", 0.9f, 1.1f);
                    }
                    else if (o.critical) App.StartCoroutine(TextPopup("CHÍ MẠNG SẴN SÀNG!\n<size=30>vẽ ấn chú để tung đòn ×1,5</size>", Palette.Gold, 60, boss.CenterPosition + Vector3.up * boss.Height * 0.25f));
                    world.StartCoroutine(mage.PlayCast());
                    yield return world.Glyph.Collapse();
                    _board.Clear();
                    App.StartCoroutine(ShatterPlate());
                    yield return world.Projectile(mage.OrbPosition, boss.CenterPosition - Vector3.forward * 0.8f, ArtLibrary.SoftDot(), Magic, 0.7f, 0.42f, 0.8f);
                    world.StartCoroutine(boss.BreakShield());
                    Sfx.Play("ice_impact2", 1f, 0.75f);
                    Sfx.Play("elec_hit1", 0.6f, 1.3f);
                    world.Burst(boss.CenterPosition - Vector3.forward, new Color(0.7f, 0.5f, 1f), 90, 8f, 0.3f);
                    world.FlashLight(boss.CenterPosition - Vector3.forward * 2f, Magic, 10f, 18f, 0.5f);
                    world.Rig.Shake(0.35f);
                    yield return new WaitForSeconds(0.3f);
                    break;
                }

                case OutcomeKind.Hit:
                {
                    Banner(o.message, o.critical ? Palette.Gold : Palette.Good);
                    spell = spell ?? GameConfig.Spells.First(s => s.rune == o.recognition.label);
                    var fx = Fx;
                    yield return fx.Activate(spell, o.critical);          // 1) kích hoạt ấn chú
                    _board.Clear();
                    var popAt = boss.CenterPosition + Vector3.up * boss.Height * 0.2f;
                    yield return fx.Unleash(spell, boss, o.critical,     // 2) tung chiêu riêng từng hệ
                        () =>
                        {
                            _holdBossHp = false;
                            App.StartCoroutine(DamagePopup(o, spell.effect == SpellEffect.Damage ? popAt : mage.ChestPosition + Vector3.up));
                            if (o.critical || o.reaction != Reaction.None) App.StartCoroutine(HitStop(o.reaction != Reaction.None ? 0.12f : 0.08f));
                        });
                    if (o.reaction != Reaction.None)
                    {
                        // 3) phản ứng nguyên tố: chữ tên phản ứng + vụ nổ màu riêng
                        var rc = GameConfig.ReactionColor(o.reaction);
                        world.Burst(boss.CenterPosition, rc, 140, 10f, 0.4f, 1.2f);
                        world.FlashLight(boss.CenterPosition, rc, 12f, 18f, 0.6f);
                        world.Rig.Shake(0.6f);
                        Sfx.Play(o.reaction == Reaction.Superconduct || o.reaction == Reaction.ChainLightning ? "thunder" : o.reaction == Reaction.Holy ? "holy" : "fire_explosion", 0.8f, 1.15f);
                        App.StartCoroutine(TextPopup($"{GameConfig.ReactionName(o.reaction).ToUpper()}!\n<size=30>{GameConfig.ReactionEffect(o.reaction)}</size>", rc, 66,
                            boss.CenterPosition + Vector3.up * boss.Height * 0.55f));
                        if (o.reaction == Reaction.Superconduct) world.StartCoroutine(boss.Electrocute(0.8f));
                    }
                    else if (o.critical) world.Rig.Shake(0.5f);
                    _holdBossHp = false; // phòng khi chiêu không gọi lúc chạm
                    yield return new WaitForSeconds(0.35f);
                    if (o.transformed)
                    {
                        // Hoá hình: boss gầm lên, đổi màu thuộc tính, thanh boss cập nhật hệ mới
                        var b = _s.Boss;
                        world.StartCoroutine(boss.Roar());
                        world.Burst(boss.CenterPosition, b.attributeColor, 180, 11f, 0.5f, 1.4f);
                        world.FlashLight(boss.CenterPosition, b.attributeColor, 14f, 20f, 0.9f);
                        world.Rig.Shake(0.8f);
                        Sfx.Play("earth_slam", 0.9f, 0.9f);
                        SetupBossHud(false);
                        yield return Notice("HOÁ HÌNH!", $"{b.name} chuyển sang hệ {b.attribute} · Khắc chế mới: {GameConfig.ElementName(b.weakness)} · {GameConfig.SpecialText(b)}", b.attributeColor, 1.6f);
                    }
                    if (o.bossDefeated)
                    {
                        world.Rig.Shake(0.9f);
                        world.Burst(boss.CenterPosition, Color.white, 200, 12f, 0.5f, 1.4f);
                        Sfx.Play("earth_slam", 1f, 0.8f);
                        Sfx.Play("fire_explosion", 0.7f, 0.7f);
                        yield return boss.PlayDeath();
                        if (_s.Phase == BattlePhase.Victory) yield return mage.PlayVictory();
                    }
                    else
                    {
                        boss.SetShield(true); // lớp khiên tiếp theo
                    }
                    break;
                }

                case OutcomeKind.LayerBroken:
                {
                    Banner(o.message, Palette.Gold);
                    yield return Fx.Activate(spell, false);
                    _board.Clear();
                    yield return world.Projectile(mage.OrbPosition, boss.CenterPosition - Vector3.forward * 0.8f, ArtLibrary.RuneWorld(spell.rune, spell.color), spell.color, 1.0f, 0.42f, 1.1f);
                    world.Burst(boss.CenterPosition - Vector3.forward, spell.color, 90, 7f, 0.3f);
                    world.FlashLight(boss.CenterPosition, spell.color, 9f, 15f, 0.5f);
                    Sfx.Play("ice_shatter", 0.9f, 1.2f);
                    world.Rig.Shake(0.3f);
                    var next = _s.NextLayer;
                    App.StartCoroutine(TextPopup($"VỠ LỚP 1!\n<size=30>vẽ tiếp {GameConfig.ElementName(next)}</size>", Color.Lerp(GameConfig.ElementColor(next), Color.white, 0.3f), 62,
                        boss.CenterPosition + Vector3.up * boss.Height * 0.25f));
                    yield return new WaitForSeconds(0.25f);
                    break;
                }

                case OutcomeKind.LayerBlocked:
                {
                    Banner(o.message, Palette.Danger);
                    if (world.Glyph.HasInk) yield return world.Glyph.Fizzle();
                    _board.Clear();
                    Sfx.Play("shield", 0.9f, 0.8f);
                    world.Burst(boss.CenterPosition - Vector3.forward, new Color(0.6f, 0.45f, 1f), 60, 4f, 0.3f);
                    App.StartCoroutine(TextPopup("KHIÊN KÉP CHẶN!", new Color(0.75f, 0.6f, 1f), 64, boss.CenterPosition + Vector3.up * boss.Height * 0.25f));
                    yield return new WaitForSeconds(0.5f);
                    break;
                }

                case OutcomeKind.HeavyAttack:
                {
                    // Đòn gồng giữa câu: không xoá bảng vẽ để người chơi vẽ tiếp
                    Banner(o.message, Palette.Danger);
                    App.StartCoroutine(TextPopup("ĐÒN GỒNG!", new Color(1f, 0.35f, 0.3f), 84, boss.CenterPosition + Vector3.up * boss.Height * 0.3f));
                    world.FlashLight(boss.CenterPosition, new Color(1f, 0.2f, 0.15f), 14f, 18f, 0.7f);
                    world.Rig.Shake(0.5f);
                    yield return BossAttack(o, boss, mage);
                    break;
                }

                case OutcomeKind.Absorbed:
                {
                    Banner(o.message, new Color(0.45f, 0.7f, 1f));
                    yield return Fx.Activate(spell, false);
                    _board.Clear();
                    yield return world.Projectile(mage.OrbPosition, boss.CenterPosition, ArtLibrary.RuneWorld(spell.rune, spell.color), spell.color, 1.0f, 0.5f, 1.2f);
                    // Boss "nuốt" phép: hạt bay vào tâm, khiên toán học mọc lại
                    world.Burst(boss.CenterPosition, spell.color, 70, -4f, 0.3f);
                    Sfx.Play("drain_start", 1f);
                    boss.SetShield(true);
                    world.FlashLight(boss.CenterPosition, spell.color, 8f, 16f, 0.6f);
                    App.StartCoroutine(TextPopup($"HẤP THỤ!\n<size=30>boss hồi {o.bossHealed} máu</size>", new Color(0.55f, 0.8f, 1f), 70, boss.CenterPosition + Vector3.up * boss.Height * 0.2f));
                    yield return new WaitForSeconds(0.6f);
                    break;
                }

                case OutcomeKind.Reflected:
                {
                    Banner(o.message, Palette.Danger);
                    yield return Fx.Activate(spell, false);
                    _board.Clear();
                    yield return world.Projectile(mage.OrbPosition, boss.CenterPosition, ArtLibrary.RuneWorld(spell.rune, spell.color), spell.color, 1.0f, 0.5f, 1.2f);
                    Sfx.Play("hit_heavy", 1f, 0.8f);
                    Sfx.Play("whoosh_out", 0.8f, 0.9f);
                    App.StartCoroutine(TextPopup("PHẢN ĐÒN!", Palette.Danger, 76, boss.CenterPosition + Vector3.up * boss.Height * 0.2f));
                    world.Burst(boss.CenterPosition - Vector3.forward, spell.color, 50, 5f, 0.3f);
                    yield return world.Projectile(boss.CenterPosition, mage.ChestPosition, ArtLibrary.RuneWorld(spell.rune, spell.color), spell.color, 1.0f, 0.45f, 1.2f);
                    yield return MageTakesHit(o, mage);
                    break;
                }

                default: // sai đáp án, vẽ ẩu, sai ấn kí, hết giờ → boss phản đòn
                {
                    Banner(o.message, Palette.Danger);
                    if (world.Glyph.HasInk)
                    {
                        world.Burst(world.Glyph.transform.position, new Color(0.5f, 0.5f, 0.55f), 30, 2f, 0.3f);
                        Sfx.Play("drain_end", 0.8f, 1.2f);
                        yield return world.Glyph.Fizzle();
                    }
                    _board.Clear();
                    if (o.comboBroken) App.StartCoroutine(TextPopup("MẤT CHUỖI", Palette.Muted, 44, mage.ChestPosition + Vector3.up * 1.6f));
                    yield return BossAttack(o, boss, mage);
                    break;
                }
            }

            _busy = false;

            if (_s.Phase == BattlePhase.Defeat || _s.Phase == BattlePhase.Victory)
            {
                bool win = _s.Phase == BattlePhase.Victory;
                Sfx.Play(win ? "holy" : "drain_end", 0.9f, win ? 1f : 0.7f);
                yield return Notice(win ? "CHIẾN THẮNG!" : "THẤT BẠI",
                    win ? $"Hạ cả {_s.Bosses.Count} boss · {_s.Score} điểm · {MenuScreen.FormatTime(_s.TotalSeconds)}"
                        : $"Gục ngã trước {_s.Boss.name}. Luyện thêm rồi thử lại nhé!",
                    win ? Palette.Gold : Palette.Danger, 2.2f);
                App.ShowResult(_s);
                yield break;
            }
            if (_s.Phase == BattlePhase.BossDefeated)
            {
                SetBattleUI(false);
                var b = _s.Boss;
                int stars = _s.BossStars.Count > 0 ? _s.BossStars[_s.BossStars.Count - 1] : 1;
                // Gọn: 3 chip số liệu + 3 sao + 1 dòng ngắn
                _card.ClearChips();
                var chipBg = new Color(0.2f, 0.11f, 0.45f);
                BattleBanners.Chip(_card.row1, BattleBanners.Clock, MenuScreen.FormatTime(_s.TotalSeconds), chipBg, Color.white, 34);
                BattleBanners.Chip(_card.row1, BattleBanners.Heart, $"{_s.PlayerHp}/{_s.MaxHp}", new Color(0.8f, 0.22f, 0.36f), Color.white, 34);
                BattleBanners.Chip(_card.row1, UiIcons.Star, $"{_s.Score} điểm", new Color(1f, 0.74f, 0.2f), new Color(0.3f, 0.15f, 0.02f), 34);
                bool sealedGate = _world.Layout.arenas[_s.BossIndex].exitGate != null;
                ShowOverlay($"ĐÃ HẠ {b.name.ToUpper()}!",
                    sealedGate ? "Vẽ ấn chú để mở cổng phía trước!" : (_s.BossIndex + 1 < _s.Bosses.Count ? "Tiến tới boss tiếp theo!" : ""),
                    "Tiếp tục",
                    ContinueJourney, 2);
                App.StartCoroutine(ShowStars(stars));
            }
            Refresh();
        }

        IEnumerator BossAttack(CastOutcome o, BossActor boss, MageActor mage)
        {
            var world = _world;
            if (o.attackStunned) { yield return StunnedPopup(boss); yield break; }
            Coroutine shot = null;
            var c = new Color(1f, 0.25f, 0.3f);
            Sfx.Play("swing", 0.8f, 0.8f);
            yield return boss.PlayAttack(mage.transform.position, () =>
                shot = world.StartCoroutine(world.Projectile(boss.MouthPosition, mage.ChestPosition, ArtLibrary.SoftDot(), c, 1.1f, 0.38f, 0.6f)));
            if (shot != null) yield return shot;
            yield return MageTakesHit(o, mage);
        }

        IEnumerator MageTakesHit(CastOutcome o, MageActor mage)
        {
            var world = _world;
            var c = new Color(1f, 0.25f, 0.3f);
            if (o.attackStunned) { yield return StunnedPopup(world.Bosses[_s.BossIndex]); yield break; }
            if (o.attackBlocked)
            {
                Sfx.Play("shield", 0.8f, 1.2f, 0f, 1.2f);
                Banner("Khiên Ma Thuật đã chặn đòn!", Palette.Accent);
                yield return world.MageBubble(Palette.Accent);
                yield break;
            }
            world.Burst(mage.ChestPosition, c, 60, 6f, 0.3f);
            Sfx.Play("hit_heavy", 1f, 0.9f);
            world.Rig.Shake(0.55f);
            App.StartCoroutine(ScreenFlash(new Color(1f, 0.1f, 0.15f), 0.4f, 0.45f));
            if (o.playerDefeated) yield return mage.PlayDefeat();
            else yield return mage.PlayHurt();
        }

        IEnumerator StunnedPopup(BossActor boss)
        {
            Sfx.Play("elec_hit2", 0.7f, 1.4f);
            _world.Burst(boss.CenterPosition, new Color(0.6f, 0.75f, 1f), 50, 3f, 0.25f);
            App.StartCoroutine(TextPopup("CHOÁNG!\n<size=30>boss không đánh được</size>", new Color(0.6f, 0.78f, 1f), 64, boss.CenterPosition + Vector3.up * boss.Height * 0.3f));
            yield return new WaitForSeconds(0.6f);
        }

        /// <summary>Khựng hình ngắn khi đòn mạnh trúng (dùng thời gian thực, luôn trả lại tốc độ 1).</summary>
        IEnumerator HitStop(float seconds)
        {
            Time.timeScale = 0.05f;
            yield return new WaitForSecondsRealtime(seconds);
            Time.timeScale = _settingsOpen ? 0f : 1f;
        }

        /// <summary>Sao của phòng hiện lần lượt trong khung "Đã hạ boss".</summary>
        IEnumerator ShowStars(int count)
        {
            for (int i = 0; i < _overlayStars.Count; i++)
            {
                var st = _overlayStars[i];
                st.gameObject.SetActive(true);
                st.color = i < count ? Palette.Gold : new Color(1f, 1f, 1f, 0.15f);
                st.rectTransform.localScale = Vector3.zero;
            }
            for (int i = 0; i < _overlayStars.Count; i++)
            {
                yield return new WaitForSeconds(0.28f);
                if (i < count) Sfx.Play("holy", 0.45f, 1.3f + i * 0.15f);
                var rt = _overlayStars[i].rectTransform;
                for (float t = 0; t < 0.2f; t += Time.deltaTime)
                {
                    float k = t / 0.2f;
                    rt.localScale = Vector3.one * (k < 0.7f ? Mathf.Lerp(0f, 1.3f, k / 0.7f) : Mathf.Lerp(1.3f, 1f, (k - 0.7f) / 0.3f));
                    yield return null;
                }
                rt.localScale = Vector3.one;
            }
        }

        SpellFx _fx;
        SpellFx Fx => _fx ?? (_fx = new SpellFx(_world, (c, a, d) => App.StartCoroutine(ScreenFlash(c, a, d))));

        void ContinueJourney()
        {
            HideOverlay();
            int defeated = _s.BossIndex;
            _s.NextBoss();
            SetBattleUI(false);
            _world.ExitBattle();
            _world.ActiveArena = _s.BossIndex;
            _world.ResetArenaTrigger();
            var gate = _world.Layout.arenas[defeated].exitGate;
            if (gate != null && !gate.IsOpen)
            {
                _gatePending = defeated;
                var spell = GateSpell();
                _gateRune = new GameObject("GateRune");
                _gateRune.transform.SetParent(_world.transform, false);
                _gateRune.transform.position = gate.transform.position + new Vector3(0f, 2.2f, -0.9f);
                WorldKit.Sprite("Rune", _gateRune.transform, ArtLibrary.RuneWorld(spell.rune, spell.color), Vector3.zero, 2.2f, Color.white, 30);
                WorldKit.Sprite("Glow", _gateRune.transform, ArtLibrary.SoftDot(), Vector3.forward * 0.05f, 4f, new Color(spell.color.r, spell.color.g, spell.color.b, 0.45f), 29);
                _gateRune.AddComponent<Bob>().Init(0.1f, 1.4f);
                Banner("Cổng phía trước bị phong ấn! Tới gần và vẽ đúng ấn chú để mở.", Palette.Accent);
            }
            else SpawnCorridorOrbs(defeated);
            UpdateObjective();
        }

        // =================================================================
        //  CÂU ĐỐ NGOÀI TRẬN: CỔNG PHONG ẤN + RƯƠNG BUFF Ở HÀNH LANG
        // =================================================================
        /// <summary>Ấn chú mở cổng = ấn khắc chế boss kế tiếp (vừa đố vừa gợi ý cách đánh).</summary>
        SpellDef GateSpell() => GameConfig.Spells.Find(sp => sp.element == _s.Boss.weakness) ?? GameConfig.Spells[0];

        void UpdateExploreEvents()
        {
            if (_puzzle != null || _busy || _inBattle || !_world.Exploring || _overlay.gameObject.activeSelf) return;
            float z = _world.Mage.transform.position.z;
            if (_gatePending >= 0)
            {
                var gate = _world.Layout.arenas[_gatePending].exitGate;
                if (z > gate.transform.position.z - 3.2f) StartGatePuzzle();
                return;
            }
            foreach (var orb in _orbs)
                if (orb.go != null && z > orb.z - 1.8f) { StartBuffPuzzle(orb); break; }
        }

        void StartGatePuzzle()
        {
            int arena = _gatePending;
            var spell = GateSpell();
            StartPuzzle(new Puzzle
            {
                title = "CỔNG BỊ PHONG ẤN",
                prompt = $"Vẽ ấn {Glyphs.DisplayName(spell.rune)} để phá phong ấn.\n<size=24>Gợi ý: đây cũng là điểm yếu của {_s.Boss.name}!</size>",
                expected = spell.rune, kind = GlyphKind.Rune,
                icon = ArtLibrary.RuneCircle(spell.rune, spell.color), ghost = ArtLibrary.RuneWorld(spell.rune, Color.white),
                onSuccess = () =>
                {
                    _gatePending = -1;
                    if (_gateRune != null) Object.Destroy(_gateRune);
                    var gate = _world.Layout.arenas[arena].exitGate;
                    _world.StartCoroutine(gate.Open(_world));
                    Sfx.Play("ice_shatter", 0.9f, 0.9f);
                    _world.Rig.Shake(0.4f);
                    Banner("Phong ấn đã vỡ! Cổng mở ra.", Palette.Accent);
                    SpawnCorridorOrbs(arena);
                    App.StartCoroutine(ResumeAfter(1.7f));
                }
            });
        }

        static (string name, Color color) BuffInfo(BuffKind k) => k switch
        {
            BuffKind.Potion => ("Bình máu", new Color(1f, 0.35f, 0.42f)),
            BuffKind.Shield => ("Khiên", new Color(0.55f, 0.8f, 1f)),
            BuffKind.Hourglass => ("Đồng hồ cát", new Color(1f, 0.82f, 0.35f)),
            BuffKind.Crit => ("Chí mạng", new Color(1f, 0.82f, 0.3f)),
            _ => ("Gợi ý", new Color(0.6f, 1f, 0.6f)),
        };

        /// <summary>Hành lang sau mỗi boss: đúng 1 quả cầu buff, tới khi đủ MaxOrbsPerMatch quả (vd. 10 câu/3 boss = 2 quả).</summary>
        void SpawnCorridorOrbs(int arena)
        {
            if (arena + 1 >= _world.Layout.arenas.Count || _orbsSpawned >= MaxOrbsPerMatch) return;
            float start = _world.Layout.arenas[arena].maxZ, end = _world.Layout.arenas[arena + 1].minZ;
            int n = 1;
            _orbsSpawned += n;
            for (int i = 0; i < n; i++)
            {
                float z = (start + end) * 0.5f;
                var kind = (BuffKind)Random.Range(0, 5);
                var (bname, bcolor) = BuffInfo(kind);
                var label = UIKit.Label(Root, bname, 26, bcolor, TextAnchor.MiddleCenter, FontStyle.Bold);
                label.rectTransform.sizeDelta = new Vector2(320, 44);
                label.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
                label.gameObject.SetActive(false);
                _orbs.Add(new BuffOrb { go = MakeOrb(_world.Layout.PointAt(z) + Vector3.up * 1.4f, kind), z = z, kind = kind, label = label });
            }
        }

        GameObject MakeOrb(Vector3 pos, BuffKind kind)
        {
            var (_, color) = BuffInfo(kind);
            var go = new GameObject("BuffOrb_" + kind);
            go.transform.SetParent(_world.transform, false);
            go.transform.position = pos;
            var glow = WorldKit.Sprite("Glow", go.transform, ArtLibrary.SoftDot(), Vector3.zero, 2.4f, new Color(color.r, color.g, color.b, 0.75f), 40);
            glow.gameObject.AddComponent<Billboard>().upright = false;
            WorldKit.Prim(PrimitiveType.Sphere, "Core", go.transform, Vector3.zero, Vector3.one * 0.5f,
                WorldKit.Lit(color * 0.4f, emission: color * 1.6f, smoothness: 0.9f), false);
            WorldKit.PointLight(go.transform, Vector3.zero, color, 3f, 6f, true);
            WorldKit.Particles("Sparkle", go.transform, Vector3.zero, new ParticleSpec
            {
                color = color, colorB = Color.white, rate = 12, lifetime = 1.2f, speed = 0.4f, size = 0.06f,
                shape = ParticleSystemShapeType.Sphere, radius = 0.4f
            });
            go.AddComponent<Bob>().Init(0.15f, 1.6f);
            return go;
        }

        void StartBuffPuzzle(BuffOrb orb)
        {
            var (name, color) = BuffInfo(orb.kind);
            // Không lấy câu trong bộ đề (tránh trùng câu đánh boss: bộ 10 câu đã chia hết cho các boss).
            // Rương dùng câu đố mẹo dân gian riêng (trắc nghiệm A–D), trong một trận không câu nào lặp lại.
            var p = MakeUniqueRiddle();
            p.title = "RƯƠNG PHÉP: " + name.ToUpperInvariant();
            p.singleTry = true;
            p.onSuccess = () =>
            {
                string msg = _s.GrantBuff(orb.kind);
                Banner(msg, color);
                Sfx.Play("heal", 0.8f);
                if (orb.go != null) { _world.Burst(orb.go.transform.position, color, 70, 5f, 0.25f); Object.Destroy(orb.go); }
                if (orb.label != null) Object.Destroy(orb.label.gameObject);
                _orbs.Remove(orb);
                App.StartCoroutine(ResumeAfter(0.6f));
            };
            p.onFail = () =>
            {
                if (orb.go != null) { _world.Burst(orb.go.transform.position, new Color(0.5f, 0.5f, 0.55f), 40, 3f, 0.2f); Object.Destroy(orb.go); }
                if (orb.label != null) Object.Destroy(orb.label.gameObject);
                _orbs.Remove(orb);
                App.StartCoroutine(ResumeAfter(0.6f));
            };
            StartPuzzle(p);
        }

        // Câu đố mẹo dân gian cho rương vật phẩm: (câu hỏi, đáp án đúng, 3 đáp án sai). Phương án được xáo mỗi lần hỏi.
        static readonly (string q, string right, string w1, string w2, string w3)[] FolkRiddles =
        {
            ("Trong một cuộc đua, bạn vượt qua người đang đứng thứ hai. Bạn đang đứng thứ mấy?", "Thứ hai", "Thứ nhất", "Thứ ba", "Về cuối"),
            ("Cái gì càng lấy đi lại càng to ra?", "Cái lỗ", "Quả bóng", "Đống cát", "Cái bánh"),
            ("Con gì đầu dê mình ốc?", "Con dốc", "Con dê", "Con ốc sên", "Con cừu"),
            ("Cái gì là của bạn nhưng người khác dùng nhiều hơn bạn?", "Cái tên", "Cái bút", "Đôi giày", "Cái cặp"),
            ("Tháng nào trong năm có 28 ngày?", "Tháng nào cũng có", "Tháng 2", "Tháng 12", "Không tháng nào"),
            ("Bố của Nam có ba người con: Tý, Sửu và ai?", "Nam", "Dần", "Mão", "Thìn"),
            ("Cái gì có cổ mà không có đầu?", "Cái áo", "Con hươu", "Con ngỗng", "Con rùa"),
            ("Một con vịt đi trước hai con vịt, một con đi sau hai con, một con đi giữa hai con. Có ít nhất mấy con vịt?", "3 con", "5 con", "6 con", "9 con"),
            ("Cái gì luôn đi lên mà không bao giờ đi xuống?", "Tuổi của bạn", "Thang máy", "Quả bóng bay", "Con diều"),
            ("Có 10 con chim đậu trên cành, người thợ săn bắn trúng 1 con. Trên cành còn mấy con?", "Không còn con nào", "9 con", "1 con", "10 con"),
            ("Cái gì có nhiều răng nhưng không bao giờ cắn?", "Cái lược", "Con cá mập", "Con chó", "Con cá sấu"),
            ("Đi cũng nằm, đứng cũng nằm, nằm cũng nằm. Đó là gì?", "Bàn chân", "Con rắn", "Cái giường", "Con mèo"),
            ("Sở thú bị cháy, con gì chạy ra đầu tiên?", "Con người", "Con hổ", "Con khỉ", "Con ngựa"),
            ("Cái gì có mắt mà không nhìn thấy gì?", "Quả dứa", "Con cú mèo", "Con đại bàng", "Con mèo"),
            ("Con gì đập thì sống, không đập thì chết?", "Con tim", "Con muỗi", "Con ruồi", "Con cá"),
            ("Nhà Nam có bốn anh em: anh cả tên Xuân, anh hai tên Hạ, anh ba tên Thu. Em út tên gì?", "Nam", "Đông", "Mùa", "Tết"),
            ("Cái gì càng lau người khác càng khô, còn chính nó lại càng ướt?", "Cái khăn", "Cái quạt", "Cái ô", "Cái nón"),
            ("1 ký sắt và 1 ký bông, cái nào nặng hơn?", "Bằng nhau", "Sắt", "Bông", "Không biết được"),
            ("Con gì buổi sáng đi bốn chân, buổi trưa đi hai chân, buổi chiều đi ba chân?", "Con người", "Con chó", "Con gà", "Con nhện"),
            ("Cái gì bạn vừa gọi tên là nó biến mất ngay?", "Sự im lặng", "Bóng tối", "Cơn gió", "Giấc mơ"),
            ("Cái gì bằng cái vung, vùng xuống ao, đào chẳng thấy, lấy chẳng được?", "Bóng mặt trăng", "Cái nồi", "Con cá", "Hòn đá"),
            ("Con gì chở được cả khúc gỗ lớn nhưng không chở nổi một hòn sỏi?", "Dòng sông", "Con voi", "Con kiến", "Con trâu"),
            ("Cái gì người ta hay nói ra mà không bao giờ nhìn thấy, cầm được?", "Lời nói", "Cái miệng", "Cái loa", "Quyển sách"),
            ("Có 3 quả táo, bạn lấy đi 2 quả. Bạn đang có mấy quả táo?", "2 quả", "1 quả", "3 quả", "Không quả nào"),
            ("Cái gì của con gà mà gà không ăn được?", "Quả trứng gà đẻ ra", "Hạt thóc", "Con giun", "Hạt ngô"),
        };

        /// <summary>Rương vật phẩm: một câu đố mẹo dân gian (trắc nghiệm A–D, phương án xáo ngẫu nhiên), không lặp trong trận.
        /// Hết câu mới dùng câu đố tính nhẩm / dãy số / nhớ ấn chú.</summary>
        Puzzle MakeUniqueRiddle()
        {
            var fresh = new List<int>();
            for (int i = 0; i < FolkRiddles.Length; i++) if (!_usedRiddles.Contains("folk:" + i)) fresh.Add(i);
            if (fresh.Count > 0)
            {
                int k = fresh[Random.Range(0, fresh.Count)];
                _usedRiddles.Add("folk:" + k);
                var r = FolkRiddles[k];
                var opts = new List<string> { r.right, r.w1, r.w2, r.w3 };
                for (int i = opts.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (opts[i], opts[j]) = (opts[j], opts[i]); }
                int correct = opts.IndexOf(r.right);
                var q = Data.Question.Choice(r.q, correct, opts.ToArray());
                return new Puzzle
                {
                    prompt = r.q + "\n<size=24>Câu đố mẹo! Trả lời đúng để nhận phần thưởng. Chỉ có 1 lần thử!</size>",
                    question = q,
                    expected = Glyphs.FromLetter((char)('A' + correct)),
                    kind = GlyphKind.Letter
                };
            }
            Puzzle p = null;
            for (int i = 0; i < 40; i++)
            {
                p = MakeRiddle();
                string key = p.kind == GlyphKind.Rune ? "rune:" + p.expected : p.prompt;
                if (_usedRiddles.Add(key)) return p;
            }
            return p;
        }

        /// <summary>Câu đố trả lời bằng nét vẽ: tính nhẩm, dãy số quy luật, hoặc nhớ và vẽ lại một ấn chú.</summary>
        static Puzzle MakeRiddle()
        {
            int type = Random.Range(0, 3);
            if (type == 0)
            {
                int a = Random.Range(1, 9), b = Random.Range(0, 10 - a);
                bool minus = Random.value < 0.5f;
                int answer = minus ? a : a + b;
                string text = minus ? $"Tính nhanh:  {a + b} - {b} = ?" : $"Tính nhanh:  {a} + {b} = ?";
                return new Puzzle { prompt = text + "\n<size=24>Vẽ một chữ số. Chỉ có 1 lần thử!</size>", expected = Glyphs.FromDigit(answer), kind = GlyphKind.Digit };
            }
            if (type == 1)
            {
                int step = Random.Range(1, 4), start = Random.Range(0, 10 - step * 3);
                return new Puzzle
                {
                    prompt = $"Số tiếp theo là gì?  {start}, {start + step}, {start + 2 * step}, ?\n<size=24>Vẽ một chữ số. Chỉ có 1 lần thử!</size>",
                    expected = Glyphs.FromDigit(start + 3 * step), kind = GlyphKind.Digit
                };
            }
            var spell = GameConfig.Spells[Random.Range(0, GameConfig.Spells.Count)];
            return new Puzzle
            {
                prompt = $"Nhớ kĩ ấn chú này! Hình sẽ biến mất sau 3 giây.\n<size=24>Rồi vẽ lại. Chỉ có 1 lần thử!</size>",
                expected = spell.rune, kind = GlyphKind.Rune, icon = ArtLibrary.RuneCircle(spell.rune, spell.color), hideIconAt = Time.time + 3f
            };
        }

        void StartPuzzle(Puzzle p)
        {
            _puzzle = p;
            _puzzleIconHidden = false;
            _world.Exploring = false;
            _board.Clear();
            _board.Interactable = true;
            _castBtn.interactable = _clearBtn.interactable = true;
            _boardPanel.gameObject.SetActive(true);
            _objectiveHud.gameObject.SetActive(false);
            _controlsHint.gameObject.SetActive(false);
            _boardHeader.text = PuzzleHeader(p);
            if (p.hideIconAt > 0f) p.hideIconAt = Time.time + 3f; // tính từ lúc câu đố hiện ra
            _cardPrompt.text = $"<color=#FFE08A>{p.title}</color>\n{p.prompt}";
            _questionCardRect.sizeDelta = new Vector2(CardW, 262f);
            _cardPrompt.rectTransform.sizeDelta = new Vector2(p.icon != null ? CardW - 270f : CardW - 50f, 236f);
            _cardPrompt.rectTransform.anchoredPosition = new Vector2(p.icon != null ? -110f : 0f, -12f);
            for (int i = 0; i < 4; i++) _cardOptions[i].transform.parent.gameObject.SetActive(false);
            _cardPictureBox.gameObject.SetActive(false);
            if (_zoomRoot != null) _zoomRoot.SetActive(false);
            _cardIcon.gameObject.SetActive(p.icon != null);
            if (p.icon != null) _cardIcon.sprite = p.icon;
            if (p.question != null && p.question.IsChoice)
            {
                // câu trắc nghiệm của rương: hiện 4 đáp án như khi đánh boss
                LayoutQuestionCard(_cardPrompt.text, true, null);
                for (int i = 0; i < 4; i++)
                {
                    _cardOptions[i].transform.parent.gameObject.SetActive(true);
                    _cardOptions[i].text = $"<color=#FFE08A><b>{(char)('A' + i)}.</b></color> {p.question.options[i]}";
                }
            }
            _runeGhost.gameObject.SetActive(false);
            var col = new Color(0.55f, 1f, 0.75f);
            _world.Mage.ChannelColor = col;
            _world.Glyph.SetColor(GlyphShield);
            Sfx.Play("charge", 0.5f, 1.3f);
        }

        void PuzzleCast()
        {
            if (_busy || _puzzle == null) return;
            var tensor = DrawingPreprocessor.Process(_board.GetInk(), _board.Width, _board.Height, out var info);
            if (_board.IsEmpty || info.empty) { Banner("Bảng đang trống, hãy vẽ câu trả lời!", Palette.Muted); return; }
            DrawingPreprocessor.WriteToTexture(tensor, _previewTex);
            RecognizerFactory.Simulated.Expected = _puzzle.expected;
            var r = App.Recognizer.Recognize(tensor, _puzzle.kind);
            if (_puzzle.question != null && _puzzle.question.IsChoice)
            {
                r = Glyphs.Restrict(r, 4);   // câu đố mẹo trắc nghiệm: chỉ xét A–D
                if (!(App.Recognizer is SimulatedRecognizer)) r = Glyphs.FixBD(r, tensor);
            }
            ShowRecognition(r, info);
            bool ok = r.label == _puzzle.expected && r.confidence >= GameConfig.FizzleThreshold;
            App.StartCoroutine(ResolvePuzzle(ok, r));
        }

        IEnumerator ResolvePuzzle(bool ok, RecognitionResult r)
        {
            _busy = true;
            var p = _puzzle;
            p.attempts++;
            if (ok)
            {
                _world.StartCoroutine(_world.Mage.PlayCast());
                yield return _world.Glyph.Collapse();
                _board.Clear();
                Sfx.Play("holy", 0.8f, 1.1f);
                EndPuzzle();
                p.onSuccess?.Invoke();
            }
            else
            {
                Sfx.Play("drain_end", 0.8f, 1.2f);
                if (_world.Glyph.HasInk) yield return _world.Glyph.Fizzle();
                _board.Clear();
                App.StartCoroutine(ScreenFlash(Palette.Danger, 0.25f, 0.3f));
                string seen = ClickMode ? $"Bạn chọn {Glyphs.DisplayName(r.label)}" : $"AI thấy {Glyphs.DisplayName(r.label)} ({r.ConfidencePercent}%)";
                if (p.singleTry)
                {
                    Banner(seen + ", chưa đúng. Phần thưởng đã biến mất!", Palette.Danger);
                    EndPuzzle();
                    p.onFail?.Invoke();
                }
                else if (p.attempts >= 2 && p.ghost != null)
                {
                    _runeGhost.sprite = p.ghost;
                    _runeGhost.color = new Color(1f, 1f, 1f, 0.3f);
                    _runeGhost.gameObject.SetActive(true);
                    Banner(seen + ", chưa đúng. Tô theo nét mờ trên bảng nhé!", Palette.Gold);
                }
                else Banner(seen + ", chưa đúng. Thử lại nhé!", Palette.Danger);
            }
            _busy = false;
        }

        void EndPuzzle()
        {
            _puzzle = null;
            _runeGhost.gameObject.SetActive(false);
            _cardIcon.gameObject.SetActive(false);
            _cardPrompt.rectTransform.sizeDelta = new Vector2(CardW - 50f, 104f);
            _cardPrompt.rectTransform.anchoredPosition = new Vector2(0f, -10f);
            _questionCard.alpha = 0f;
            if (!_inBattle)
            {
                _boardPanel.gameObject.SetActive(_hand.Enabled);
                _castBtn.interactable = _clearBtn.interactable = false;
                _objectiveHud.gameObject.SetActive(true);
                _controlsHint.gameObject.SetActive(false);
            }
        }

        IEnumerator ResumeAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (_puzzle == null && !_inBattle) _world.Exploring = true;
        }

        IEnumerator ShatterPlate()
        {
            _questionAnimating = true;
            for (float t = 0; t < 0.45f; t += Time.deltaTime)
            {
                float k = t / 0.45f;
                _questionPlate.localScale = Vector3.one * ((_useCard ? 0f : 1f) * (1f + k * 0.5f));
                _questionGroup.alpha = 1f - k;
                yield return null;
            }
            _questionPlate.localScale = Vector3.one;
            _questionGroup.alpha = 0f;
            _questionAnimating = false;
        }

        IEnumerator ScreenFlash(Color c, float alpha, float duration)
        {
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                _flash.color = new Color(c.r, c.g, c.b, alpha * (1f - t / duration));
                yield return null;
            }
            _flash.color = Color.clear;
        }

        IEnumerator DamagePopup(CastOutcome o, Vector3 world)
        {
            string extra = o.weakness ? "\n<size=34>KHẮC CHẾ ×1,5</size>" : o.affinity == Affinity.Resist ? "\n<size=30><color=#A6A1CC>bị kháng ×0,5</color></size>" : "";
            yield return TextPopup((o.critical ? "CHÍ MẠNG!\n" : "") + o.damage + extra, o.critical ? Palette.Gold : Color.white, o.critical ? 84 : 64, world);
        }

        /// <summary>Cảnh báo lớn đặt cố định giữa màn hình, DƯỚI bảng câu hỏi (không đè lên câu hỏi / đáp án).</summary>
        IEnumerator WarnPopup(string text, Color color, int size)
        {
            var label = UIKit.Label(Root, text, size, color, TextAnchor.MiddleCenter, FontStyle.Bold);
            var ol = label.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0.4f, 0f, 0.1f, 0.95f); ol.effectDistance = new Vector2(3, -3);
            label.raycastTarget = false;
            UIKit.Place(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-140f, -60f), new Vector2(900, 170));
            for (float t = 0; t < 1.6f; t += Time.deltaTime)
            {
                float k = t / 1.6f;
                if (label == null) yield break;
                label.rectTransform.localScale = Vector3.one * (k < 0.08f ? Mathf.Lerp(0.5f, 1.15f, k / 0.08f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((k - 0.08f) * 4f)));
                var col = label.color; col.a = k < 0.75f ? 1f : 1f - (k - 0.75f) / 0.25f; label.color = col;
                yield return null;
            }
            if (label != null) Object.Destroy(label.gameObject);
        }

        IEnumerator TextPopup(string text, Color color, int size, Vector3 world)
        {
            var label = UIKit.Label(Root, text, size, color, TextAnchor.MiddleCenter, FontStyle.Bold);
            var ol = label.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0.4f, 0f, 0.1f, 0.95f); ol.effectDistance = new Vector2(3, -3);
            label.rectTransform.sizeDelta = new Vector2(600, 260);
            var jitter = new Vector2(Random.Range(-80f, 80f), 0);
            for (float t = 0; t < 1.1f; t += Time.deltaTime)
            {
                float k = t / 1.1f;
                if (label == null) yield break;
                if (WorldToCanvas(world, out var local)) label.rectTransform.anchoredPosition = local + jitter + Vector2.up * 140f * k;
                label.rectTransform.localScale = Vector3.one * (k < 0.12f ? Mathf.Lerp(0.5f, 1.25f, k / 0.12f) : Mathf.Lerp(1.25f, 1f, Mathf.Clamp01((k - 0.12f) * 3f)));
                var col = label.color; col.a = 1f - k * k; label.color = col;
                yield return null;
            }
            if (label != null) Object.Destroy(label.gameObject);
        }

        public override void Dispose()
        {
            App.StopAllCoroutines();
            Time.timeScale = 1f; // phòng khi đang khựng hình
            _hand?.Dispose();
            if (_world != null) Object.Destroy(_world.gameObject);
            if (_previewTex != null) Object.Destroy(_previewTex);
            base.Dispose();
        }
    }
}
