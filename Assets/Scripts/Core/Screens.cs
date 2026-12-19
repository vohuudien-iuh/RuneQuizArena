using System.Collections.Generic;
using System.Text;
using RuneMathMage.AI;
using RuneMathMage.Art;
using RuneMathMage.Battle;
using RuneMathMage.Data;
using RuneMathMage.Room;
using RuneMathMage.UI;
using RuneMathMage.World;
using UnityEngine;
using UnityEngine.UI;

namespace RuneMathMage.Core
{
    // =====================================================================
    //  TRANG CHỦ (SẢNH GAME)
    //  Trái: logo + các mục · Giữa: nhân vật 3D + nút CHƠI · Phải: nội dung mục đang chọn.
    //  Mục Nhân vật dùng bảng hẹp bên phải. Các mục khác ẩn nhân vật, bảng mở rộng ra cả phần giữa cho dễ đọc.
    // =====================================================================
    public class MenuScreen : ScreenBase
    {
        // Bảng màu hợp với đại sảnh đá ánh đuốc: kính tối trung tính + vàng đồng làm điểm nhấn
        static readonly Color PanelCol = new Color(0.06f, 0.07f, 0.13f, 0.92f);
        static readonly Color CardCol = new Color(0.13f, 0.15f, 0.25f, 1f);
        static readonly Color CardOn = new Color(0.24f, 0.2f, 0.13f, 1f);
        static readonly Color NavCol = new Color(0.07f, 0.08f, 0.15f, 0.9f);
        static readonly Color NavOn = new Color(1f, 0.76f, 0.3f, 1f);
        static readonly Color OnText = new Color(0.17f, 0.1f, 0.02f);
        static readonly Color Soft = new Color(0.78f, 0.8f, 0.9f);
        static readonly Color Soon = new Color(0.16f, 0.17f, 0.24f, 0.9f);
        static readonly Color Hair = new Color(1f, 0.84f, 0.52f, 0.2f);
        internal const string VolumeKey = "rmm_volume";

        // Bảng nội dung neo dưới-phải: [vị trí, kích thước] ở chế độ hẹp (mục Nhân vật) và rộng (các mục khác)
        static readonly Vector2 NarrowPos = new Vector2(-36, 40), NarrowSize = new Vector2(660, 900);
        static readonly Vector2 WidePos = new Vector2(-36, 168), WideSize = new Vector2(1512, 772);
        static readonly Vector2 PlayNarrow = new Vector2(-185, 44), PlayWide = new Vector2(168, 44);

        const int RoomTab = 2;
        static readonly string[] TabNames = { "Nhân vật", "Câu hỏi", "Phòng học", "Hướng dẫn", "Cài đặt", "Trang chủ" };
        // Trang chủ thêm sau (chỉ số 5) để giữ nguyên chỉ số các mục cũ; trên menu nó đứng đầu
        const int HomeTab = 5;
        static readonly int[] NavOrder = { HomeTab, 0, 1, 2, 3, 4 };
        /// <summary>Mục có nhân vật đứng giữa sảnh (Trang chủ: nhân vật đang dùng · Nhân vật: xem và chọn).</summary>
        bool StageTab => _tab == 0 || _tab == HomeTab;
        static Sprite TabIcon(int i) => i switch
        {
            0 => UiIcons.Character, 1 => UiIcons.Question, 2 => UiIcons.Group, 3 => UiIcons.Book, 5 => UiIcons.Crown, _ => UiIcons.Gear,
        };

        readonly CharacterStage _stage;
        readonly RawImage _stageImg, _chipPortrait, _bg;
        readonly Image _feetShadow;
        // Tâm bục ma thuật trong ảnh nền (tỉ lệ 0..1 tính từ góc dưới trái) và chiều cao nhân vật so với chiều cao ảnh
        static readonly Vector2 Podium = new Vector2(0.517f, 0.105f);
        const float HeroHeight = 0.62f; // nhân vật to rõ so với sảnh
        /// <summary>Lề phải: điện thoại có góc bo tròn + thanh cạnh màn hình → chừa rộng hơn.</summary>
        static float Edge => GameApp.IsMobile ? 64f : 30f;
        /// <summary>Ô hồ sơ góc trên phải: cao, rộng (thanh tên rút ngắn cho khỏi đụng vương miện khung), rộng vòng chân dung.</summary>
        const float ChipH = 180f, ChipW = 560f, RingW = 194f;
        readonly CanvasGroup _plateGroup;
        readonly RectTransform _plate;
        readonly RectTransform _panel, _playBtn;
        Image _panelIcon;
        Text _panelTitle;
        readonly Text _heroName, _heroRole;
        readonly List<KidButton> _navKids = new List<KidButton>();
        static readonly Color[] TabColors = { KidUI.Teal, KidUI.Yellow, KidUI.Orange, KidUI.Blue, KidUI.Pink, KidUI.Red };
        static readonly Color NavPill = new Color(0.38f, 0.31f, 0.83f);
        // Mục Nhân vật: bảng tên, mũi tên, thẻ mô tả; bảng giữa và ruy băng tiêu đề
        readonly RectTransform _plateLip, _heroCard;
        readonly KidButton _arrowL, _arrowR, _playKid;
        readonly Text _cardTitle, _cardDesc, _chipStars;
        readonly Image _heroOrb, _plateEmblem;
        readonly CanvasGroup _panelGroup;
        RectTransform _titleRibbon;
        Image _crown;
        Image _frameArt;
        static float _paperDrop;   // khung vàng: giấy kem hạ 54 px cho ruy băng của khung nằm trọn phía trên
        Sprite _frameRibbon;
        readonly List<GameObject> _titleStars = new List<GameObject>();
        Vector2 _heroPlay;
        readonly List<GameObject> _tabs = new List<GameObject>();
        readonly List<CanvasGroup> _tabGroups = new List<CanvasGroup>();
        readonly List<Image> _cards = new List<Image>();
        readonly List<GameObject> _cardFrames = new List<GameObject>();
        Text _charName, _charRole, _charDesc, _volumeText, _aiText;
        Button _aiBtn, _teacherSetBtn;
        // Tab Câu hỏi dạng 5 bước
        readonly List<RectTransform> _pages = new List<RectTransform>();
        readonly List<(Image node, Image ring, Text num, Image tick, Text label)> _stepNodes = new List<(Image, Image, Text, Image, Text)>();
        readonly List<KidButton> _gradeCards = new List<KidButton>(), _subjectCards = new List<KidButton>();
        readonly List<KidButton> _presetCards = new List<KidButton>(), _bossCards = new List<KidButton>();
        readonly List<Text> _summaryValues = new List<Text>();
        KidButton _teacherCard, _qMinus, _qPlus, _backBtn;
        Image _stepFill, _stepStar, _playIcon;
        Text _ribbonText, _qNumber, _bossInfo, _lengthTip, _subjectEmpty, _chapterEmpty, _playText;
        RectTransform _chapterContent;
        readonly List<Button> _controlButtons = new List<Button>();
        readonly string[] _subjectKeys = new string[12];
        int _tab;
        /// <summary>Lần mở sảnh kế tiếp vào thẳng mục này (vd. quay về từ màn Vào phòng → mục Phòng học).</summary>
        public static void OpenTab(int i) => _lastTab = i;
        static int _lastTab = HomeTab; // mở lại đúng mục cũ khi quay về từ màn khác (vd soạn đề)
        bool _wide;
        float _t, _tabFade;

        public MenuScreen(GameApp app) : base(app, "MenuScreen")
        {
            Audio.Sfx.MasterVolume = PlayerPrefs.GetFloat(VolumeKey, 1f);

            // --- Nền: ảnh lâu đài phủ kín màn (neo mép dưới để bục ma thuật luôn trong khung) ---
            _bg = UIKit.Node("LobbyBackground", Root).AddComponent<RawImage>();
            _bg.texture = Resources.Load<Texture2D>("UI/LobbyBackground");
            _bg.raycastTarget = false;
            var bgRt = _bg.rectTransform;
            bgRt.anchorMin = bgRt.anchorMax = bgRt.pivot = new Vector2(0.5f, 0f);
            // --- Nhân vật 3D vẽ trên nền trong suốt, chân đặt đúng giữa bục của ảnh nền, có bóng mờ dưới chân ---
            _stage = new CharacterStage(1024, 1024, false, true);
            _feetShadow = UIKit.Image(Root, "FeetShadow", new Color(0.05f, 0.03f, 0.2f, 0.38f), UIKit.Circle);
            _feetShadow.raycastTarget = false;
            _stageImg = UIKit.Node("LobbyCharacter", Root).AddComponent<RawImage>();
            _stageImg.texture = _stage.Texture;
            _stageImg.raycastTarget = true;   // bấm giữ nhân vật rồi kéo ngang để xoay (kiểu sảnh Free Fire)
            _stageImg.rectTransform.anchorMin = _stageImg.rectTransform.anchorMax = Vector2.zero;
            var drag = _stageImg.gameObject.AddComponent<DragArea>();
            drag.onBegin = () => { if (StageTab) _stage.BeginDrag(); };
            drag.onDrag = dx => { if (StageTab) _stage.Drag(-dx * 420f, Time.unscaledDeltaTime); };
            drag.onEnd = () => _stage.EndDrag();
            // --- Cụm nhân vật (chỉ hiện ở mục Nhân vật): bảng tên trên đầu, mũi tên đổi nhân vật, thẻ mô tả ---
            var heroUi = UIKit.Node("HeroUI", Root).GetComponent<RectTransform>();
            UIKit.Stretch(heroUi);
            _plateGroup = heroUi.gameObject.AddComponent<CanvasGroup>();
            var plateLip = KidUI.Block(heroUi, "HeroPlateLip", new Color(0.2f, 0.14f, 0.5f), 30f);
            _plateLip = plateLip.rectTransform;
            var plate = KidUI.Block(heroUi, "HeroPlate", new Color(0.38f, 0.3f, 0.84f), 30f, true);
            _plate = plate.rectTransform;
            _plate.anchorMin = _plate.anchorMax = Vector2.zero; _plate.pivot = new Vector2(0.5f, 0f);
            _plate.sizeDelta = new Vector2(460, 96);
            _plateLip.anchorMin = _plateLip.anchorMax = Vector2.zero; _plateLip.pivot = new Vector2(0.5f, 0f);
            _plateLip.sizeDelta = new Vector2(460, 96);
            KidUI.Stroke(plate.transform, new Color(1f, 0.82f, 0.4f), 3f);
            KidUI.Stroke(plate.transform, new Color(1f, 1f, 1f, 0.3f), 2f, -6f);
            // huy hiệu hệ của nhân vật (Resources/UI/Emblem_<id>.png), đổi theo nhân vật trong RefreshCharacter
            _plateEmblem = UIKit.Image(plate.transform, "Emblem", Color.white, UiIcons.Book);
            UIKit.Place(_plateEmblem.rectTransform, new Vector2(0f, 0.5f), new Vector2(48, 0), new Vector2(80, 80)); _plateEmblem.raycastTarget = false;
            _plateEmblem.preserveAspect = true;
            _heroName = KidUI.Title(plate.transform, "", 40);
            UIKit.Place(_heroName.rectTransform, new Vector2(0.5f, 1f), new Vector2(26, -4), new Vector2(360, 54), new Vector2(0.5f, 1f));
            // tên dài không xuống dòng đè lên dòng mô tả: một dòng, tự thu nhỏ chữ
            _heroName.horizontalOverflow = HorizontalWrapMode.Overflow;
            _heroName.resizeTextForBestFit = false;
            _heroRole = UIKit.Label(plate.transform, "", 21, new Color(0.9f, 0.88f, 1f), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(_heroRole.rectTransform, new Vector2(0.5f, 0f), new Vector2(26, 8), new Vector2(360, 28), new Vector2(0.5f, 0f));

            // Mũi tên đổi nhân vật: ảnh vẽ sẵn (Resources/UI/ArrowLeft|Right.png); thiếu ảnh thì dùng nút vẽ bằng code
            var artL = LoadArt("ArrowLeft"); var artR = LoadArt("ArrowRight");
            if (artL != null && artR != null)
            {
                _arrowL = ArtButton(heroUi, artL, new Vector2(124, 132), () => BrowseCharacter(-1));
                _arrowR = ArtButton(heroUi, artR, new Vector2(124, 132), () => BrowseCharacter(1));
                foreach (var arrow in new[] { _arrowL, _arrowR }) { arrow.Rect.anchorMin = arrow.Rect.anchorMax = Vector2.zero; arrow.Rect.pivot = new Vector2(0.5f, 0.5f); }
            }
            else
            {
                _arrowL = KidUI.Button(heroUi, "", KidUI.Yellow, () => BrowseCharacter(-1), 10, 52f);
                _arrowR = KidUI.Button(heroUi, "", KidUI.Yellow, () => BrowseCharacter(1), 10, 52f);
                foreach (var (arrow, icon) in new[] { (_arrowL, UiIcons.ChevronLeft), (_arrowR, UiIcons.ChevronRight) })
                {
                    arrow.Rect.anchorMin = arrow.Rect.anchorMax = Vector2.zero; arrow.Rect.pivot = new Vector2(0.5f, 0.5f);
                    arrow.Rect.sizeDelta = new Vector2(104, 104);
                    var ai = UIKit.Image(arrow.Body.transform, "Icon", Color.white, icon);
                    UIKit.Place(ai.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(54, 54)); ai.raycastTarget = false;
                    var ao = ai.gameObject.AddComponent<Outline>(); ao.effectColor = new Color(0.6f, 0.32f, 0f, 0.9f); ao.effectDistance = new Vector2(2, -2);
                }
            }

            var card = KidUI.Block(heroUi, "HeroCard", new Color(0.26f, 0.2f, 0.6f, 0.96f), 44f, true);
            _heroCard = card.rectTransform;
            _heroCard.anchorMin = _heroCard.anchorMax = Vector2.zero; _heroCard.pivot = new Vector2(0f, 0.5f);
            _heroCard.sizeDelta = new Vector2(RightW, 176);
            KidUI.Stroke(card.transform, new Color(0.78f, 0.72f, 1f), 3f);
            _heroOrb = UIKit.Image(card.transform, "Emblem", Color.white, UiIcons.Star);
            UIKit.Place(_heroOrb.rectTransform, new Vector2(0f, 0.5f), new Vector2(6, 0), new Vector2(160, 160), new Vector2(0f, 0.5f));
            _heroOrb.raycastTarget = false; _heroOrb.preserveAspect = true;
            _cardTitle = KidUI.Title(card.transform, "", 30, KidUI.Gold, new Color(0.35f, 0.18f, 0f, 0.9f), TextAnchor.MiddleLeft);
            UIKit.Place(_cardTitle.rectTransform, new Vector2(0f, 1f), new Vector2(166, -14), new Vector2(350, 44), new Vector2(0f, 1f));
            var sep = UIKit.Image(card.transform, "Sep", new Color(1f, 1f, 1f, 0.25f));
            UIKit.Place(sep.rectTransform, new Vector2(0f, 1f), new Vector2(166, -62), new Vector2(420, 2), new Vector2(0f, 1f)); sep.raycastTarget = false;
            _cardDesc = UIKit.Label(card.transform, "", 23, Color.white, TextAnchor.UpperLeft);
            UIKit.Place(_cardDesc.rectTransform, new Vector2(0f, 1f), new Vector2(166, -70), new Vector2(350, 96), new Vector2(0f, 1f));
            _cardDesc.resizeTextForBestFit = true; _cardDesc.resizeTextMinSize = 16; _cardDesc.resizeTextMaxSize = 23;
            _cardDesc.verticalOverflow = VerticalWrapMode.Truncate;
            _cardDesc.lineSpacing = 1.1f;
            BuildRoster();

            // Nút lớn kiểu kẹo vàng: "CHƠI" → mở bảng thông tin trận (tab Câu hỏi: "TIẾP THEO" ở bước 1–4, "BẮT ĐẦU" ở bước 5)
            var play = KidUI.Button(Root, "CHƠI", KidUI.Yellow, OnPlayPressed, 46, 52f);
            _playBtn = play.Rect;
            _playKid = play;
            UIKit.Place(_playBtn, new Vector2(0.5f, 0f), PlayNarrow, new Vector2(450, 122), new Vector2(0.5f, 0f));
            _playText = play.Label;
            _playText.color = Color.white;
            UIKit.Stretch(_playText.rectTransform, 64, 24, 4, 4);
            _playIcon = Icon((RectTransform)play.Body.transform, UiIcons.Play, Color.white, new Vector2(0f, 0.5f), new Vector2(48, 0), 44);
            _playIcon.gameObject.AddComponent<Shadow>().effectColor = new Color(0.5f, 0.28f, 0f, 0.8f);
            GoldSkin.Apply(play);   // ảnh nút vàng: CHƠI NGAY / TIẾP THEO / QUAY LẠI có sẵn chữ; BẮT ĐẦU, CẦN … SAO dùng nút trơn + chữ

            // --- Logo game (ảnh Resources/UI/GameLogo.png): góc trên trái, rộng bằng cột menu, nhịp thở nhẹ ---
            var logoTex = Resources.Load<Texture2D>("UI/GameLogo");
            if (logoTex != null)
            {
                var logo = UIKit.Node("GameLogo", Root).AddComponent<RawImage>();
                logo.texture = logoTex; logo.raycastTarget = false;
                float lw = 360f, lh = lw * logoTex.height / logoTex.width;   // nhỏ vừa, không chạm nút Trang chủ
                UIKit.Place(logo.rectTransform, new Vector2(0f, 1f), new Vector2(NavX + NavArtW / 2f, -6f - lh / 2f), new Vector2(lw, lh), new Vector2(0.5f, 0.5f));
                logo.gameObject.AddComponent<LogoBreath>();
            }

            // --- Hồ sơ người chơi (góc phải trên, to; cài đặt nằm ở mục Cài đặt bên trái) ---
            // Vòng vàng có vương miện (ProfileRing) ôm chân dung + thanh tím có cánh (ProfileBar): dòng trên là tên, khe tối là số sao.
            // Bấm vào chân dung: mở hộp Tài khoản. Nút tròn ở chỗ vương miện mờ: Tài khoản (chưa đăng nhập) / Đăng xuất (đã đăng nhập).
            // To hơn bản đầu; thanh lùi sát vào vòng: mép tím của thanh (7% bề rộng) chạm mép vòng (78% bề rộng vòng)
            const float BarW = (ChipW - 0.78f * RingW) / 0.93f, BarX = ChipW - BarW;
            var chip = UIKit.Image(Root, "ProfileChip", new Color(1f, 1f, 1f, 0f));
            chip.raycastTarget = true;
            UIKit.Place(chip.rectTransform, new Vector2(1f, 1f), new Vector2(-Edge, -4), new Vector2(ChipW, ChipH), new Vector2(1f, 1f));
            float barW = BarW, barH = 131f, ringCy = ChipH * 0.553f;   // thanh rút ngắn nhưng giữ cao 131 (như lúc rộng 690) cho dòng tên và khe sao thoáng   // tâm lòng vòng = 55% chiều cao ảnh
            var bar = UIKit.Image(chip.transform, "Bar", Color.white, LoadArt("ProfileBar"));
            UIKit.Place(bar.rectTransform, new Vector2(0f, 1f), new Vector2(BarX, -ringCy), new Vector2(barW, barH), new Vector2(0f, 0.5f));
            bar.raycastTarget = false;
            var avatarBg = UIKit.Image(chip.transform, "AvatarBg", new Color(0.62f, 0.8f, 1f), UIKit.Circle);
            UIKit.Place(avatarBg.rectTransform, new Vector2(0f, 1f), new Vector2(RingW / 2f, -ringCy), new Vector2(ChipH * 0.62f, ChipH * 0.62f), new Vector2(0.5f, 0.5f));
            avatarBg.gameObject.AddComponent<Mask>().showMaskGraphic = true;   // chân dung cắt tròn vừa lòng vòng
            _chipPortrait = UIKit.Node("Avatar", avatarBg.transform).AddComponent<RawImage>();
            UIKit.Stretch(_chipPortrait.rectTransform, 0, 0, 0, 0);
            _chipPortrait.raycastTarget = false;
            var ring = UIKit.Image(chip.transform, "Ring", Color.white, LoadArt("ProfileRing"));
            UIKit.Place(ring.rectTransform, new Vector2(0f, 1f), new Vector2(0, 0), new Vector2(RingW, ChipH), new Vector2(0f, 1f));
            ring.raycastTarget = true;
            ring.gameObject.AddComponent<Button>().onClick.AddListener(() => AccountUI.Show(Root, App, App.ShowMenu));

            var nameInput = UIKit.Input(bar.transform, "Nhập tên của bạn...", 38, InputField.ContentType.Standard, 20);
            nameInput.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
            var nrt = (RectTransform)nameInput.transform;
            nrt.anchorMin = new Vector2(0.21f, 0.42f);   // lùi phải cho khỏi đụng cánh vòng chân dung
            nrt.anchorMax = new Vector2(0.74f, 0.92f); nrt.offsetMin = nrt.offsetMax = Vector2.zero;
            foreach (var t in new[] { nameInput.textComponent, (Text)nameInput.placeholder }) UIKit.Stretch(t.rectTransform, 2, 2, 0, 2);
            nameInput.textComponent.fontStyle = FontStyle.Bold; nameInput.textComponent.color = Color.white;
            nameInput.textComponent.gameObject.AddComponent<Shadow>().effectColor = new Color(0.2f, 0.05f, 0.4f, 0.8f);
            ((Text)nameInput.placeholder).color = new Color(0.85f, 0.8f, 1f, 0.6f);
            nameInput.caretColor = KidUI.Gold;
            nameInput.text = App.PlayerName;
            nameInput.gameObject.AddComponent<NameSync>().Init(App, nameInput);   // tên đổi từ tài khoản (máy chủ) → ô tên tự cập nhật
            // Đổi tên: gõ xong (Enter hoặc bấm ra ngoài) mới hỏi xác nhận; Huỷ thì trả lại tên cũ
            nameInput.onEndEdit.AddListener(v =>
            {
                string old = App.PlayerName, name = (v ?? "").Trim();
                nameInput.SetTextWithoutNotify(old);
                if (name.Length == 0 || name == old) return;
                RoomUI.Confirm(Root, $"Đổi tên thành \"{name}\"?", "Đổi tên", RoomUI.PrimaryCol, () =>
                {
                    App.PlayerName = name;
                    nameInput.SetTextWithoutNotify(name);
                    RoomUI.Toast(Root, "Đã đổi tên: " + name);
                });
            });
            var starSlot = UIKit.Node("Stars", bar.transform).GetComponent<RectTransform>();
            starSlot.anchorMin = new Vector2(0.2f, 0.12f); starSlot.anchorMax = new Vector2(0.71f, 0.38f); starSlot.offsetMin = starSlot.offsetMax = Vector2.zero;
            var chipStar = UIKit.Image(starSlot, "Star", KidUI.Gold, UiIcons.Star);
            UIKit.Place(chipStar.rectTransform, new Vector2(0f, 0.5f), new Vector2(2, 0), new Vector2(30, 30), new Vector2(0f, 0.5f)); chipStar.raycastTarget = false;
            _chipStars = KidUI.Title(starSlot, "", 28, KidUI.Gold, new Color(0.3f, 0.15f, 0f), TextAnchor.MiddleLeft);
            UIKit.Stretch(_chipStars.rectTransform, 40, 4, 0, 0);
            _chipStars.resizeTextForBestFit = true; _chipStars.resizeTextMinSize = 12; _chipStars.resizeTextMaxSize = 28;

            // (Đã bỏ nút tròn Tài khoản/Đăng xuất trên thanh: bấm vào chân dung để mở hộp Tài khoản, đăng xuất ở trong đó)

            // --- Các mục bên trái: hạ xuống dưới logo, nút kẹo to; mục đang chọn màu vàng ---
            var navs = new KidButton[TabNames.Length];
            for (int pos = 0; pos < NavOrder.Length; pos++)
            {
                int i = NavOrder[pos], idx = i;   // i = chỉ số mục, pos = thứ tự trên menu
                // Mục "Phòng học" mở màn riêng (bảng xếp hạng nằm trong phòng), các mục khác đổi bảng nội dung
                UnityEngine.Events.UnityAction act = idx == RoomTab ? (UnityEngine.Events.UnityAction)(() => { SelectTab(idx); App.AutoFindServer(); }) : () => SelectTab(idx);
                var art = NavArt(i);
                if (art != null) { navs[i] = ArtNavButton(art, act, i, pos); continue; }
                var kb = KidUI.Button(Root, TabNames[i], NavPill, act, 34, 50f);
                UIKit.Place(kb.Rect, new Vector2(0f, 1f), new Vector2(NavX, NavTop - pos * NavStep), new Vector2(NavW, NavH), new Vector2(0f, 1f));
                kb.Label.alignment = TextAnchor.MiddleLeft;
                UIKit.Stretch(kb.Label.rectTransform, 116, 16, 4, 6);
                var badge = UIKit.Image(kb.Body.transform, "Badge", Color.white, UIKit.Circle);
                UIKit.Place(badge.rectTransform, new Vector2(0f, 0.5f), new Vector2(12, 0), new Vector2(84, 84), new Vector2(0f, 0.5f));
                badge.raycastTarget = false;
                var inner = UIKit.Image(badge.transform, "Inner", TabColors[i], UIKit.Circle);
                UIKit.Stretch(inner.rectTransform, 5, 5, 5, 5); inner.raycastTarget = false;
                var shine = UIKit.Image(inner.transform, "Shine", new Color(1f, 1f, 1f, 0.25f), UIKit.Circle);
                UIKit.Place(shine.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -4), new Vector2(50, 30), new Vector2(0.5f, 1f)); shine.raycastTarget = false;
                var ic = UIKit.Image(inner.transform, "Icon", Color.white, TabIcon(i));
                UIKit.Stretch(ic.rectTransform, 14, 14, 14, 14); ic.raycastTarget = false;
                ic.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.35f);
                badge.transform.SetSiblingIndex(kb.Label.transform.GetSiblingIndex());
                navs[i] = kb;
            }
            _navKids.AddRange(navs);   // theo chỉ số mục
            // (Nút Thoát game đã chuyển vào Cài đặt)

            // --- Bảng giữa: khung tím viền sáng, gọn ở giữa (không kéo sát hai mép), ruy băng tiêu đề trên đỉnh ---
            _panel = UIKit.Node("ContentPanel", Root).GetComponent<RectTransform>();
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(0.5f, 0f);
            _panel.sizeDelta = new Vector2(PanelW, PanelH);
            _panelGroup = _panel.gameObject.AddComponent<CanvasGroup>();
            var frameShadow = KidUI.Block(_panel, "Shadow", new Color(0.08f, 0.04f, 0.25f, 0.4f), 58f);
            UIKit.Stretch(frameShadow.rectTransform, -4, -4, 12, -20);
            var frameLip = KidUI.Block(_panel, "Lip", new Color(0.26f, 0.18f, 0.6f), 54f);
            UIKit.Stretch(frameLip.rectTransform, 0, 0, 8, -10);
            var frame = KidUI.Block(_panel, "Frame", new Color(0.44f, 0.35f, 0.88f), 54f, true);
            UIKit.Stretch(frame.rectTransform);
            frame.raycastTarget = true;
            KidUI.Stroke(frame.transform, new Color(0.88f, 0.84f, 1f), 4f);
            KidUI.Stroke(frame.transform, new Color(0.3f, 0.21f, 0.66f, 0.7f), 3f, -14f);
            // Khung vàng vẽ sẵn (Resources/UI/PanelFrame*.png, kéo dài từ khung hộp Đăng nhập cho đồng bộ): thay khung tím vẽ bằng code.
            // Ảnh to hơn bảng: viền trong (nền xanh) ôm sát vùng nội dung, vương miện + ruy băng nhô lên trên, lá vàng thò xuống dưới.
            _frameRibbon = LoadArt("PanelFrame");
            if (_frameRibbon != null)
            {
                frameShadow.gameObject.SetActive(false); frameLip.gameObject.SetActive(false);
                for (int i = frame.transform.childCount - 1; i >= 0; i--) Object.Destroy(frame.transform.GetChild(i).gameObject);
                frame.color = new Color(0f, 0f, 0f, 0f);   // vẫn chặn bấm xuyên xuống sảnh
                _frameArt = UIKit.Image(_panel, "FrameArt", Color.white, _frameRibbon);
                var fr = _frameArt.rectTransform;
                fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one;
                fr.offsetMin = new Vector2(-32f, -52f); fr.offsetMax = new Vector2(37f, 118f);
                _frameArt.raycastTarget = false;
            }
            _paperDrop = _frameArt != null ? 54f : 0f;

            NewTab();                    // Nhân vật: không dùng bảng (nhân vật đứng giữa sảnh)
            var qTab = NewTab();
            if (_paperDrop > 0f) UIKit.Stretch(qTab, 26, 26, 26 + _paperDrop, 26);   // khung vàng: thanh 5 bước hạ xuống dưới ruy băng "Câu hỏi"
            BuildQuestionTab(qTab);
            BuildRoomTab(Paper(NewTab()));   // Phòng học: hai thẻ Vào phòng / Tạo phòng ngay trong khung
            BuildHelpTab(Paper(NewTab()));
            BuildSettingsTab(Paper(NewTab()));
            NewTab();   // Trang chủ: không dùng bảng (nhân vật đang dùng đứng giữa sảnh)
            if (_frameArt != null)
            {
                // Viền vàng (lòng trong suốt) vẽ đè lên giấy kem / nội dung → giấy không che viền và lá vàng ở góc
                var topArt = LoadArt("PanelFrameTop");
                if (topArt != null)
                {
                    var over = UIKit.Image(_panel, "FrameOver", Color.white, topArt);
                    var ov = over.rectTransform;
                    ov.anchorMin = Vector2.zero; ov.anchorMax = Vector2.one;
                    ov.offsetMin = _frameArt.rectTransform.offsetMin; ov.offsetMax = _frameArt.rectTransform.offsetMax;
                    over.raycastTarget = false;
                    foreach (var a in _helpArrows) a.transform.SetAsLastSibling();   // mũi tên trang Hướng dẫn nằm trên viền vàng
                }
            }
            BuildTitleRibbon();
            if (_frameArt != null)
            {
                // Nút X vẽ sẵn ở góc trên phải khung → về Trang chủ
                // Nút X tách thành ảnh riêng vẽ trên cùng (không bị giấy / thanh 5 bước che)
                var closeArt = LoadArt("PanelClose");
                var close = UIKit.Image(_panel, "FrameClose", closeArt != null ? Color.white : new Color(1f, 1f, 1f, 0f), closeArt);
                UIKit.Place(close.rectTransform, new Vector2(0f, 1f), new Vector2(1391f, -31f), new Vector2(116f, 116f), new Vector2(0.5f, 0.5f));
                close.raycastTarget = true;
                close.gameObject.AddComponent<Button>().onClick.AddListener(() => { Audio.Sfx.Play("whoosh_in", 0.3f, 1.5f); SelectTab(HomeTab); });
            }

            RefreshCharacter();
            // Nút lớn + nút Quay lại vẽ trên bảng giữa (trước đây nút lớn tạo trước bảng nên bị mép bảng/bóng bảng đè)
            _playBtn.SetAsLastSibling();
            if (_backBtn != null) _backBtn.Rect.SetAsLastSibling();
            SelectTab(_lastTab);
            _tabFade = 1f;
            Canvas.ForceUpdateCanvases();
            ApplyLayout(1f);
            _plateGroup.alpha = StageTab ? 1f : 0f;
            _panelGroup.alpha = StageTab ? 0f : 1f;
            _stage.ShowCharacter = StageTab;
            _stage.SnapFocus();

            // --- Điều khiển bằng tay (bật/tắt trong mục Cài đặt hoặc phím F): khung camera góc trên-phải dưới thẻ người chơi ---
            AddHandCursor(new Vector2(-Edge, -196), new Vector2(1f, 1f));

            // Lần đầu mở game: mời đăng nhập / đăng ký một lần (bấm "Chơi không cần tài khoản" là thôi)
            if (!Account.LoggedIn && PlayerPrefs.GetInt(Account.PromptedKey, 0) == 0)
            {
                PlayerPrefs.SetInt(Account.PromptedKey, 1); PlayerPrefs.Save();
                AccountUI.Show(Root, App, App.ShowMenu);
            }
        }

        // ---------------------------- Bố cục chung ----------------------------
        const float PanelW = 1440f, PanelH = 760f, PanelBottom = 162f;
        const float NavX = 36f, NavW = 450f, NavH = 100f, NavTop = -236f, NavStep = 116f;
        static readonly string[] NavArtNames = { "NavCharacter", "NavQuestion", "NavRoom", "NavGuide", "NavSettings", "NavHome" };
        const float NavArtScale = 0.43f, NavArtW = 415f; // ảnh nút vẽ sẵn (Resources/UI/Nav*.png) → kích thước trên màn hình, cùng tỉ lệ cho cả 5 nút

        static Sprite NavArt(int i) => LoadArt(NavArtNames[i]);

        /// <summary>Ảnh nút vẽ sẵn trong Resources/UI (nền trong suốt) → Sprite; null nếu chưa có.</summary>
        static Sprite LoadArt(string name)
        {
            var t = Resources.Load<Texture2D>("UI/" + name);
            return t == null ? null : Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Nút chỉ là một ảnh vẽ sẵn: rê chuột sáng lên, bấm tối xuống.</summary>
        static KidButton ArtButton(Transform parent, Sprite art, Vector2 size, UnityEngine.Events.UnityAction onClick)
        {
            var root = UIKit.Node("Art_" + art.texture.name, parent).GetComponent<RectTransform>();
            root.sizeDelta = size;
            var kb = new KidButton { Rect = root, Base = Color.white };
            kb.Body = UIKit.Image(root, "Body", Color.white, art);
            UIKit.Stretch(kb.Body.rectTransform);
            kb.Btn = kb.Body.gameObject.AddComponent<Button>();
            var cols = kb.Btn.colors;
            cols.highlightedColor = new Color(1.12f, 1.12f, 1.12f); cols.pressedColor = new Color(0.82f, 0.82f, 0.82f);
            cols.selectedColor = Color.white;
            kb.Btn.colors = cols;
            kb.Btn.onClick.AddListener(onClick);
            return kb;
        }

        /// <summary>Nút menu bằng ảnh vẽ sẵn (chữ có sẵn trong ảnh). Đang chọn: hào quang vàng theo đúng hình nút + phóng nhẹ.</summary>
        /// <summary>Ảnh nút Nhân vật có cuốn sách thò trái → dời trái cho thẳng hàng các nút khác.</summary>
        static float NavNudge(int i) => i < NavArtNames.Length && NavArtNames[i] == "NavCharacter" ? -16f : 0f;

        KidButton ArtNavButton(Sprite art, UnityEngine.Events.UnityAction onClick, int i, int pos)
        {
            var root = UIKit.Node("Nav_" + NavArtNames[i], Root).GetComponent<RectTransform>();
            var size = new Vector2(NavArtW, NavArtW * art.rect.height / art.rect.width);   // cùng độ rộng cho mọi nút
            UIKit.Place(root, new Vector2(0f, 1f), new Vector2(NavX + NavNudge(i), NavTop - NavH * 0.5f - 14f - pos * NavStep), size, new Vector2(0f, 0.5f));
            var kb = new KidButton { Rect = root, Base = Color.white };
            kb.Glow = UIKit.Image(root, "Glow", new Color(1f, 0.85f, 0.35f, 0.75f), art);
            UIKit.Stretch(kb.Glow.rectTransform, -10, -10, -10, -10); kb.Glow.raycastTarget = false;
            kb.Glow.gameObject.SetActive(false);
            kb.Body = UIKit.Image(root, "Body", Color.white, art);
            UIKit.Stretch(kb.Body.rectTransform);
            kb.Btn = kb.Body.gameObject.AddComponent<Button>();
            var cols = kb.Btn.colors;
            cols.highlightedColor = new Color(1.12f, 1.12f, 1.12f); cols.pressedColor = new Color(0.82f, 0.82f, 0.82f);
            cols.selectedColor = Color.white;
            kb.Btn.colors = cols;
            kb.Btn.onClick.AddListener(onClick);
            kb.Check = UIKit.Image(root, "Check", Color.clear, null);
            kb.Check.raycastTarget = false; kb.Check.gameObject.SetActive(false);
            return kb;
        }

        /// <summary>Vùng nội dung của một mục: lọt trong khung tím của bảng.</summary>
        /// <summary>Mục Phòng học: hai thẻ Học sinh / Giáo viên (thu nhỏ từ màn Phòng học cũ) nằm gọn trong khung giấy.</summary>
        void BuildRoomTab(RectTransform c)
        {
            const float s = 0.85f, cw = 760f * s, gap = 24f;
            float x0 = (1328f - 2f * cw - gap) / 2f;
            var student = RoomHubScreen.RoleCard(c, x0, -40f, "RoleStudent", new Color(0.18f, 0.74f, 0.7f), new Color(0.55f, 0.93f, 0.85f), "VÀO PHÒNG",
                "Nhập mã 6 số của thầy cô\nhoặc bạn bè để chơi cùng nhau!", "VÀO PHÒNG", 0f, () => App.ShowJoinRoom());
            var teacher = RoomHubScreen.RoleCard(c, x0 + cw + gap, -40f, "RoleTeacher", new Color(0.97f, 0.47f, 0.58f), new Color(1f, 0.78f, 0.7f), "TẠO PHÒNG",
                "Mở phòng cho lớp học hoặc nhóm ôn bài:\nchọn câu hỏi, gửi mã, xem bảng xếp hạng.", "TẠO PHÒNG", 1.7f,
                () => { MyRoomsScreen.FromRoomHub = true; App.ShowMyRooms(); });
            student.localScale = teacher.localScale = Vector3.one * s;
        }

        RectTransform NewTab()
        {
            var rt = UIKit.Node("Tab", _panel).GetComponent<RectTransform>();
            UIKit.Stretch(rt, 26, 26, 26, 26);
            _tabs.Add(rt.gameObject);
            _tabGroups.Add(rt.gameObject.AddComponent<CanvasGroup>());
            return rt;
        }

        /// <summary>Tấm giấy kem viền vàng nâu, sao ở 4 góc; trả về vùng đặt nội dung (chừa chỗ cho ruy băng tiêu đề).</summary>
        static RectTransform Paper(RectTransform tab)
        {
            var paper = KidUI.Block(tab, "Paper", new Color(1f, 0.96f, 0.88f), 40f, true);
            // Khung vàng: giấy hạ xuống ngay dưới ruy băng vẽ sẵn (vùng nội dung giữ nguyên chỗ cũ vì không còn phải chừa ruy băng code)
            UIKit.Stretch(paper.rectTransform, 0, 0, _paperDrop, 0);
            KidUI.Stroke(paper.transform, new Color(0.86f, 0.72f, 0.5f), 3.5f);
            KidUI.Stroke(paper.transform, new Color(0.9f, 0.8f, 0.62f, 0.85f), 2f, -12f);
            foreach (var corner in _paperDrop > 0f ? new Vector2[0] : new[] { new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f) })   // khung vàng đã có hoa văn góc
            {
                var st = UIKit.Image(paper.transform, "CornerStar", new Color(1f, 0.8f, 0.25f), UiIcons.Star);
                UIKit.Place(st.rectTransform, corner, new Vector2(corner.x < 0.5f ? 10 : -10, corner.y > 0.5f ? -10 : 10), new Vector2(50, 50), new Vector2(0.5f, 0.5f));
                st.raycastTarget = false;
                var so = st.gameObject.AddComponent<Outline>(); so.effectColor = new Color(0.75f, 0.45f, 0.05f); so.effectDistance = new Vector2(1.5f, -1.5f);
            }
            var content = UIKit.Node("Content", paper.transform).GetComponent<RectTransform>();
            UIKit.Stretch(content, 30, 30, 68 - _paperDrop, 24);
            return content;
        }

        /// <summary>Ruy băng tiêu đề lớn trên đỉnh bảng (icon + tên mục), có vương miện ở Bảng xếp hạng và sao hai bên.</summary>
        void BuildTitleRibbon()
        {
            var rib = KidUI.Block(_panel, "TitleRibbon", new Color(0.48f, 0.36f, 0.93f), 30f, true);
            _titleRibbon = rib.rectTransform;
            UIKit.Place(_titleRibbon, new Vector2(0.5f, 1f), new Vector2(0, 26), new Vector2(660, 104), new Vector2(0.5f, 0.5f));
            var lip = KidUI.Block(rib.transform, "Lip", new Color(0.28f, 0.19f, 0.64f), 30f);
            UIKit.Stretch(lip.rectTransform, 0, 0, 7, -8); lip.transform.SetAsFirstSibling();
            foreach (var side in new[] { -1, 1 })
            {
                var tail = UIKit.Image(rib.transform, "Tail", new Color(0.34f, 0.24f, 0.74f), KidUI.RibbonTail);
                UIKit.Place(tail.rectTransform, new Vector2(side < 0 ? 0f : 1f, 0.5f), new Vector2(side * 44, -16), new Vector2(120, 78), new Vector2(0.5f, 0.5f));
                tail.rectTransform.localScale = new Vector3(side < 0 ? 1f : -1f, 1f, 1f);
                tail.raycastTarget = false;
                tail.transform.SetAsFirstSibling();
            }
            KidUI.Stroke(rib.transform, new Color(1f, 0.82f, 0.4f), 3.5f);
            KidUI.Stroke(rib.transform, new Color(1f, 1f, 1f, 0.3f), 2f, -6f);
            _panelIcon = UIKit.Image(rib.transform, "Icon", new Color(1f, 0.85f, 0.35f), UiIcons.Trophy);
            UIKit.Place(_panelIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(84, 2), new Vector2(68, 68));
            _panelIcon.raycastTarget = false;
            var io = _panelIcon.gameObject.AddComponent<Outline>(); io.effectColor = new Color(0.45f, 0.22f, 0f); io.effectDistance = new Vector2(2, -2);
            _panelTitle = KidUI.Title(rib.transform, "", 50);
            UIKit.Stretch(_panelTitle.rectTransform, 120, 50, 2, 10);
            _panelTitle.GetComponent<Outline>().effectDistance = new Vector2(3f, -3f);
            _crown = UIKit.Image(rib.transform, "Crown", new Color(1f, 0.82f, 0.22f), UiIcons.Crown);
            UIKit.Place(_crown.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, 46), new Vector2(124, 100));
            _crown.raycastTarget = false;
            var co = _crown.gameObject.AddComponent<Outline>(); co.effectColor = new Color(0.6f, 0.32f, 0f); co.effectDistance = new Vector2(2.5f, -2.5f);
            var gem = UIKit.Image(_crown.transform, "Gem", new Color(0.6f, 0.35f, 1f), UIKit.Circle);
            UIKit.Place(gem.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 26), new Vector2(26, 26)); gem.raycastTarget = false;
            foreach (var (x, y, size) in new[] { (-410f, 30f, 54f), (-460f, -12f, 36f), (410f, 30f, 54f), (460f, -12f, 36f) })
            {
                var st = UIKit.Image(rib.transform, "Star", new Color(1f, 0.84f, 0.25f), UiIcons.Star);
                UIKit.Place(st.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(size, size)); st.raycastTarget = false;
                var so = st.gameObject.AddComponent<Outline>(); so.effectColor = new Color(0.7f, 0.4f, 0f); so.effectDistance = new Vector2(1.5f, -1.5f);
                _titleStars.Add(st.gameObject);
            }
            if (_frameArt != null)
            {
                // Có khung vàng: chữ tiêu đề nằm trên ruy băng tím vẽ sẵn, bỏ ruy băng vẽ bằng code
                rib.color = new Color(0f, 0f, 0f, 0f);
                foreach (Transform c in rib.transform) if (c != _panelTitle.transform) c.gameObject.SetActive(false);
                UIKit.Place(_titleRibbon, new Vector2(0.5f, 1f), new Vector2(0, -19), new Vector2(430, 74), new Vector2(0.5f, 0.5f));
                UIKit.Stretch(_panelTitle.rectTransform, 12, 12, 2, 8);
                _panelTitle.resizeTextForBestFit = true; _panelTitle.resizeTextMinSize = 26; _panelTitle.resizeTextMaxSize = 44;
            }
        }

        // Phần khung vàng nhô lên trên mép bảng: (x từ, x đến so với tâm bảng, cao nhô lên) — đo từ PanelFrame.png (tỉ lệ 1:1)
        static readonly Vector3[] FrameTop =
        {
            new Vector3(-332, -272, 58), new Vector3(-272, -152, 30), new Vector3(-152, -92, 49), new Vector3(-92, -32, 94),
            new Vector3(-32, 28, 112), new Vector3(28, 88, 94), new Vector3(88, 148, 53), new Vector3(148, 268, 31),
            new Vector3(268, 328, 58), new Vector3(328, 628, 14), new Vector3(628, 688, 25), new Vector3(688, 760, 46),
        };

        /// <summary>Thu nhỏ bảng (neo đáy) vừa đủ để vương miện / ruy băng / góc khung không chui dưới ô hồ sơ góc phải.</summary>
        float FitUnderChip(float s, float centerX, float cw)
        {
            float ch = Root.rect.height > 10f ? Root.rect.height : 1080f;
            float chipL = cw - Edge - ChipW - 8f, chipR = cw - Edge;
            float roomY = ch - (4f + ChipH + 6f) - PanelBottom;   // từ đáy bảng tới mép dưới ô hồ sơ
            for (int it = 0; it < 3; it++)
                foreach (var seg in FrameTop)
                {
                    float xa = centerX + seg.x * s, xb = centerX + seg.y * s;
                    if (xb > chipL && xa < chipR) s = Mathf.Min(s, roomY / (PanelH + seg.z));
                }
            return Mathf.Max(0.6f, s);
        }

        /// <summary>Xếp bảng giữa và nút lớn bên dưới theo bề rộng màn; k = độ mượt (1 = đặt ngay).</summary>
        void ApplyLayout(float k)
        {
            float cw = Root.rect.width > 10f ? Root.rect.width : 1920f;
            float left = NavX + NavW + 40f, right = 30f;
            float avail = cw - left - right;
            float s = Mathf.Min(1f, avail / (PanelW + 20f));
            float cx = left + avail / 2f - cw / 2f;
            if (_frameArt != null) s = FitUnderChip(s, left + avail / 2f, cw);
            bool show = !StageTab;
            _panel.anchoredPosition = new Vector2(cx, PanelBottom);
            float targetScale = show ? s : s * 0.92f;
            _panel.localScale = Vector3.one * Mathf.Lerp(_panel.localScale.x, targetScale, k);
            _panelGroup.alpha = Mathf.Lerp(_panelGroup.alpha, show ? 1f : 0f, k);
            _panelGroup.blocksRaycasts = _panelGroup.interactable = show;
            // Mục bảng giữa: nút nhỏ gọn, hạ sát đáy; có nút Quay lại thì cả cặp căn giữa dưới bảng
            const float WideBtnW = 380f, WideGap = 24f;
            bool pair = show && _backBtn != null && _backBtn.Rect.gameObject.activeSelf;
            float half = (WideBtnW + WideGap) / 2f;
            var play = show ? new Vector2(cx + (pair ? half : 0f), 12f) : _heroPlay;
            // Trang chủ / Nhân vật: nút rộng bằng cột phải (ảnh nút tỉ lệ 3.69:1); các mục bảng giữa: cỡ chuẩn
            var psize = show ? new Vector2(WideBtnW, WideBtnW / 3.69f) : new Vector2(RightW, RightW / 3.69f);
            _playBtn.sizeDelta = Vector2.Lerp(_playBtn.sizeDelta, psize, k);
            _playBtn.anchoredPosition = Vector2.Lerp(_playBtn.anchoredPosition, play, k);
            if (_backBtn != null)
            {
                _backBtn.Rect.sizeDelta = new Vector2(WideBtnW, WideBtnW / 3.69f);
                _backBtn.Rect.anchoredPosition = new Vector2(cx - half, 12f);
            }   // cùng cỡ, cùng hàng với nút lớn
        }

        /// <summary>
        /// Ảnh nền phủ kín màn (neo mép dưới để bục luôn trong khung), nhân vật đứng giữa bục, bảng tên trên đầu,
        /// hai mũi tên hai bên, thẻ mô tả bên phải và nút CHƠI NGAY dưới thẻ.
        /// </summary>
        void LayoutBackdrop()
        {
            float cw = Root.rect.width > 10f ? Root.rect.width : 1920f, ch = Root.rect.height > 10f ? Root.rect.height : 1080f;
            var tex = _bg.texture;
            float aspect = tex != null ? (float)tex.width / tex.height : 16f / 9f;
            float imgW = Mathf.Max(cw, ch * aspect), imgH = imgW / aspect;
            _bg.rectTransform.sizeDelta = new Vector2(imgW, imgH);
            _bg.rectTransform.anchoredPosition = Vector2.zero;

            var feet = new Vector2(cw / 2f + (Podium.x - 0.5f) * imgW, Podium.y * imgH);
            // Chiều cao nhân vật theo phần màn hình thật sự thấy được (màn dài của điện thoại cắt bớt ảnh nền phía trên → imgH > ch)
            float heroH = HeroHeight * Mathf.Min(imgH, ch) * (GameApp.IsMobile ? 0.92f : 1f);
            var f = _stage.FeetViewport; var h = _stage.HeadViewport;
            float size = heroH / Mathf.Max(0.05f, h.y - f.y);
            var rt = _stageImg.rectTransform;
            rt.pivot = new Vector2(f.x, f.y);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = feet;
            var sh = _feetShadow.rectTransform;
            sh.anchorMin = sh.anchorMax = Vector2.zero; sh.pivot = new Vector2(0.5f, 0.5f);
            sh.sizeDelta = new Vector2(heroH * 0.55f, heroH * 0.12f);
            sh.anchoredPosition = feet + new Vector2(0f, 4f);

            _plate.anchoredPosition = feet + new Vector2(0f, heroH * 0.94f);
            _plateLip.anchoredPosition = _plate.anchoredPosition + new Vector2(0f, -8f);
            // Thẻ mô tả sát mép phải; mũi tên phải luôn nằm trước thẻ (không bị thẻ che)
            float cardX = cw - Edge - _heroCard.sizeDelta.x;
            float half = Mathf.Min(heroH * 0.42f + 40f, cardX - feet.x - 70f);
            _arrowL.Rect.anchoredPosition = feet + new Vector2(-half, heroH * 0.5f);
            _arrowR.Rect.anchoredPosition = feet + new Vector2(half, heroH * 0.5f);
            _heroCard.anchoredPosition = new Vector2(cardX, feet.y + heroH * 0.33f);   // thấp xuống, chừa góc trên phải cho lưới nhân vật
            _heroPlay = new Vector2(cardX + _heroCard.sizeDelta.x / 2f - cw / 2f, PlayWide.y);

            float a = _plateGroup.alpha; // nhân vật hiện/ẩn cùng cụm bảng tên
            _stageImg.color = new Color(1f, 1f, 1f, a);
            _feetShadow.color = new Color(0.05f, 0.03f, 0.2f, 0.38f * a);
        }

        /// <summary>Mở một mục: nút trái chuyển vàng; mục Nhân vật ẩn bảng giữa; ruy băng đổi tên và icon.</summary>
        void SelectTab(int index)
        {
            if (index != _tab) _tabFade = -0.4f;
            bool refreshHero = (index == HomeTab) != (_tab == HomeTab) || index == 0;
            _tab = index;
            _lastTab = index;
            _wide = !StageTab;
            if (index == 0) _browse = -1;   // vào mục Nhân vật: bắt đầu từ nhân vật đang dùng
            for (int i = 0; i < _tabs.Count; i++)
            {
                bool on = i == index;
                _tabs[i].SetActive(on);
                if (_navKids[i].Label != null)   // nút vẽ bằng code (khi thiếu ảnh nút)
                {
                    _navKids[i].SetColor(on ? KidUI.Yellow : NavPill);
                    _navKids[i].Label.color = Color.white;
                }
                _navKids[i].SetSelected(on, false);
            }
            if (_titleRibbon != null)
            {
                _titleRibbon.gameObject.SetActive(index >= (_frameArt != null ? 1 : 2) && index != HomeTab); // khung code: Câu hỏi đã có thanh 5 bước riêng
                _panelTitle.text = index == 3 ? "Hướng dẫn chơi" : TabNames[index];
                _panelIcon.sprite = TabIcon(index);
                _crown.gameObject.SetActive(false);   // vương miện che dấu chữ "Phòng học" → bỏ
                foreach (var st in _titleStars) st.SetActive(_frameArt == null);
            }
            if (refreshHero && _heroName != null) RefreshCharacter();
            if (_playText != null) RefreshPlayButton();
        }

        // ---------------------------- NHÂN VẬT: danh sách bên trái ----------------------------
        class RosterItem { public CharacterDef def; public Image frame, glow, check, emblem; public RawImage pic; public GameObject lockGo; public Text name; }
        readonly List<RosterItem> _roster = new List<RosterItem>();
        CanvasGroup _rosterGroup;
        Text _rosterHead;
        bool _rosterPics;
        const float RosterTop = -(4f + ChipH + 10f);   // ngay dưới ô hồ sơ
        /// <summary>Cột bên phải (thẻ người chơi, lưới nhân vật, thẻ mô tả, nút CHỌN/CHƠI NGAY) cùng một độ rộng, thẳng mép phải.</summary>
        const float RightW = 540f;

        /// <summary>Lưới thẻ nhân vật góc phải (mục Nhân vật), 3 thẻ một hàng: chân dung trên nền màu hệ, huy hiệu hệ góc trái,
        /// tên ở dải dưới. Đã có thì sáng; chưa mở khoá thì xám + ổ khoá + số sao cần. Viền vàng sáng = đang xem, ✔ xanh = đang dùng.</summary>
        void BuildRoster()
        {
            var all = CharacterCatalog.All;
            const float gap = 12f, pad = 12f, head = 42f, cw = (RightW - 2 * pad - 2 * gap) / 3f, ch = cw + 20f;   // thẻ thấp bớt vì lưới hạ xuống dưới ô hồ sơ
            int rows = (all.Count + 2) / 3;
            float w = RightW, h = head + rows * ch + (rows - 1) * gap + pad;
            var panel = KidUI.Block(Root, "Roster", new Color(0.2f, 0.15f, 0.5f, 0.85f), 26f, true);
            UIKit.Place(panel.rectTransform, new Vector2(1f, 1f), new Vector2(-Edge, RosterTop), new Vector2(w, h), new Vector2(1f, 1f));
            KidUI.Stroke(panel.transform, new Color(0.86f, 0.8f, 1f, 0.9f), 2.5f);
            _rosterGroup = panel.gameObject.AddComponent<CanvasGroup>();
            _rosterHead = KidUI.Title(panel.transform, "", 24, KidUI.Gold, new Color(0.3f, 0.15f, 0f, 0.9f), TextAnchor.MiddleLeft);
            UIKit.Place(_rosterHead.rectTransform, new Vector2(0f, 1f), new Vector2(pad + 4, -2), new Vector2(w - 2 * pad, head), new Vector2(0f, 1f));
            for (int i = 0; i < all.Count; i++)
            {
                var def = all[i]; int idx = i;
                var it = new RosterItem { def = def };
                float x = pad + (i % 3) * (cw + gap), y = -head - (i / 3) * (ch + gap);
                var holder = UIKit.Node("Hero_" + def.id, panel.transform).GetComponent<RectTransform>();
                UIKit.Place(holder, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(cw, ch), new Vector2(0f, 1f));
                // quầng vàng phía sau (thẻ đang xem)
                it.glow = KidUI.Block(holder, "Glow", new Color(1f, 0.85f, 0.3f, 0.95f), 20f);
                UIKit.Stretch(it.glow.rectTransform, -5, -5, -5, -5); it.glow.raycastTarget = false;
                // khung thẻ (bấm được)
                it.frame = KidUI.Block(holder, "Card", new Color(1f, 0.97f, 0.9f), 16f, true);
                UIKit.Stretch(it.frame.rectTransform);
                it.frame.raycastTarget = true;
                var btn = it.frame.gameObject.AddComponent<Button>();
                var cols = btn.colors; cols.highlightedColor = new Color(1.12f, 1.12f, 1.12f); cols.pressedColor = new Color(0.8f, 0.8f, 0.8f); btn.colors = cols;
                btn.onClick.AddListener(() =>
                {
                    _browse = idx;
                    Audio.Sfx.Play(def.Unlocked ? "whoosh_in" : "drain_end", 0.5f, 1.25f);
                    RefreshCharacter();
                });
                // vùng ảnh: nền chuyển màu theo hệ nhân vật, chân dung bị cắt theo góc bo
                var art = KidUI.Block(it.frame.transform, "Art", Color.Lerp(def.accent, new Color(0.75f, 0.55f, 0.25f), 0.45f), 14f, true);
                UIKit.Place(art.rectTransform, new Vector2(0f, 1f), new Vector2(4, -4), new Vector2(cw - 8, ch - 50), new Vector2(0f, 1f));
                art.raycastTarget = false;
                art.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                it.pic = UIKit.Node("Pic", art.transform).AddComponent<RawImage>();
                UIKit.Place(it.pic.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, 4), new Vector2(cw + 6, cw + 6), new Vector2(0.5f, 1f));   // neo trên: luôn thấy đầu, cắt bớt phần thân dưới
                it.pic.raycastTarget = false;
                // tên ở dải kem phía dưới
                it.name = UIKit.Label(it.frame.transform, def.name, 22, new Color(0.3f, 0.2f, 0.36f), TextAnchor.MiddleCenter, FontStyle.Bold);   // chữ trơn, không viền/bóng → không nhoè
                UIKit.Place(it.name.rectTransform, new Vector2(0f, 0f), new Vector2(4, 2), new Vector2(cw - 8, 44), new Vector2(0f, 0f));
                it.name.resizeTextForBestFit = true; it.name.resizeTextMinSize = 14; it.name.resizeTextMaxSize = 22;
                it.name.horizontalOverflow = HorizontalWrapMode.Wrap;
                // huy hiệu hệ góc trên trái
                it.emblem = UIKit.Image(holder, "Emblem", Color.white, GoldSkin.Load("Emblem_" + def.id));
                UIKit.Place(it.emblem.rectTransform, new Vector2(0f, 1f), new Vector2(-6, 8), new Vector2(50, 50), new Vector2(0f, 1f));
                it.emblem.preserveAspect = true; it.emblem.raycastTarget = false;
                if (it.emblem.sprite == null) it.emblem.enabled = false;
                // chưa mở khoá: phủ tối + ổ khoá + số sao cần
                var lockGo = UIKit.Node("Lock", holder);
                UIKit.Place(lockGo.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(4, -4), new Vector2(cw - 8, ch - 50), new Vector2(0f, 1f));
                var shade = KidUI.Block(lockGo.transform, "Shade", new Color(0.08f, 0.05f, 0.2f, 0.55f), 14f);
                UIKit.Stretch(shade.rectTransform); shade.raycastTarget = false;
                var lk = UIKit.Image(lockGo.transform, "Icon", Color.white, UiIcons.Lock);
                UIKit.Place(lk.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(46, 46)); lk.raycastTarget = false;
                var need = KidUI.Title(lockGo.transform, $"{def.starsRequired} ★", 24, KidUI.Gold, new Color(0.25f, 0.12f, 0f));
                UIKit.Place(need.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 6), new Vector2(cw, 32), new Vector2(0.5f, 0f));
                it.lockGo = lockGo;
                // đang dùng
                it.check = UIKit.Image(holder, "InUse", new Color(0.3f, 0.85f, 0.45f), UIKit.Circle);
                UIKit.Place(it.check.rectTransform, new Vector2(1f, 1f), new Vector2(6, 6), new Vector2(38, 38), new Vector2(1f, 1f)); it.check.raycastTarget = false;
                var tick = UIKit.Image(it.check.transform, "Tick", Color.white, UiIcons.Check);
                UIKit.Stretch(tick.rectTransform, 8, 8, 8, 8); tick.raycastTarget = false;
                _roster.Add(it);
            }
        }

        void RefreshRoster()
        {
            if (_roster.Count == 0) return;
            var browsed = Browsed; var cur = CharacterCatalog.Current;
            int have = 0;
            foreach (var it in _roster)
            {
                bool open = it.def.Unlocked; if (open) have++;
                bool on = it.def == browsed;
                it.glow.enabled = on;
                it.frame.rectTransform.parent.localScale = Vector3.one * (on ? 1.05f : 1f);
                it.pic.color = open ? Color.white : new Color(0.5f, 0.5f, 0.55f);
                it.emblem.color = open ? Color.white : new Color(0.55f, 0.55f, 0.6f);
                it.name.color = open ? new Color(0.35f, 0.25f, 0.4f) : new Color(0.55f, 0.53f, 0.6f);
                it.lockGo.SetActive(!open);
                it.check.gameObject.SetActive(it.def == cur);
            }
            _rosterHead.text = $"Nhân vật   <size=20><color=#E8E4FF>Đã có {have}/{_roster.Count}</color></size>";
        }

        void UpdateRoster(float dt)
        {
            if (_rosterGroup == null) return;
            bool show = _tab == 0;
            _rosterGroup.alpha = Mathf.MoveTowards(_rosterGroup.alpha, show ? 1f : 0f, dt * 6f);
            _rosterGroup.blocksRaycasts = _rosterGroup.interactable = show;
            if (show && !_rosterPics)
            {
                // chân dung chụp lần đầu mở mục Nhân vật (đỡ tốn lúc vào sảnh)
                _rosterPics = true;
                foreach (var it in _roster) it.pic.texture = CharacterStage.Portrait(it.def);
            }
        }

        // ---------------------------- NHÂN VẬT: đổi bằng mũi tên ----------------------------
        static int _browse = -1;

        CharacterDef Browsed
        {
            get
            {
                var all = CharacterCatalog.All;
                if (_browse < 0 || _browse >= all.Count) _browse = Mathf.Max(0, all.IndexOf(CharacterCatalog.Current));
                return all[_browse];
            }
        }

        void BrowseCharacter(int dir)
        {
            var all = CharacterCatalog.All;
            _browse = (all.IndexOf(Browsed) + dir + all.Count) % all.Count;
            var def = all[_browse];
            Audio.Sfx.Play(def.Unlocked ? "whoosh_in" : "drain_end", 0.5f, 1.25f);   // chỉ xem; bấm CHỌN mới đổi nhân vật
            RefreshCharacter();
        }

        /// <summary>Nhân vật đang đứng giữa sảnh: Trang chủ = nhân vật đang dùng, mục Nhân vật = nhân vật đang xem.</summary>
        CharacterDef Shown => _tab == 0 ? Browsed : CharacterCatalog.Current;

        void RefreshCharacter()
        {
            var def = Shown;
            var cur = CharacterCatalog.Current;
            _stage.Show(def);
            _heroName.text = def.name;
            _heroName.fontSize = def.name.Length > 12 ? 30 : 40;   // tên dài thu nhỏ cho vừa một dòng trên bảng
            _heroRole.text = !def.Unlocked ? $"Cần {def.starsRequired} sao để mở khoá" : def.role;
            _heroRole.color = def.Unlocked ? new Color(0.9f, 0.88f, 1f) : new Color(1f, 0.75f, 0.85f);
            _chipPortrait.texture = CharacterStage.Portrait(cur);
            _chipStars.text = $"{Progress.TotalStars} sao";
            _cardTitle.text = def.role;
            _cardDesc.text = def.Unlocked ? def.description
                : $"{def.description}\n<color=#FFB8D2><b>Chưa mở khoá:</b> cần {def.starsRequired} sao, bạn đang có {Progress.TotalStars} sao.</color>";
            var emblem = GoldSkin.Load("Emblem_" + def.id);   // có bộ nhớ đệm, đổi nhân vật không tạo sprite mới
            if (emblem == null)
            {
                var runes = new[] { GlyphClass.Star, GlyphClass.Triangle, GlyphClass.Heart, GlyphClass.Spiral, GlyphClass.Circle, GlyphClass.Lightning };
                int idx = Mathf.Max(0, CharacterCatalog.All.IndexOf(def));
                emblem = ArtLibrary.RuneCircle(runes[idx % runes.Length], Color.white);
            }
            _heroOrb.sprite = emblem;
            _plateEmblem.sprite = emblem;
            var dim = def.Unlocked ? Color.white : new Color(0.55f, 0.55f, 0.62f);   // chưa mở khoá: huy hiệu xám
            _heroOrb.color = _plateEmblem.color = dim;
            RefreshRoster();
            if (_playText != null) RefreshPlayButton();
        }

        // ---------------------------- Khối giao diện dùng chung ----------------------------
        Button SideButton(string label, Sprite icon, UnityEngine.Events.UnityAction onClick, Vector2 anchor, Vector2 pos, Color bg, Color fg)
        {
            var b = UIKit.Button(Root, label, onClick, bg, 25);
            var rt = (RectTransform)b.transform;
            UIKit.Place(rt, anchor, pos, new Vector2(300, anchor.y > 0.5f ? 72 : 60), anchor);
            Hairline(b.gameObject);
            var txt = b.GetComponentInChildren<Text>();
            txt.alignment = TextAnchor.MiddleLeft;
            txt.color = fg;
            UIKit.Stretch(txt.rectTransform, 66, 12, 4, 4);
            Icon(rt, icon, fg, new Vector2(0f, 0.5f), new Vector2(36, 0), 30).name = "Icon";
            return b;
        }

        /// <summary>Dải chuyển từ tối (trái) sang trong suốt (phải).</summary>
        static Sprite LeftShade()
        {
            const int w = 256;
            var tex = new Texture2D(w, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * 4];
            for (int x = 0; x < w; x++)
            {
                float t = x / (w - 1f);
                byte a = (byte)(Mathf.Pow(1f - t, 1.6f) * 0.4f * 255);
                for (int y = 0; y < 4; y++) px[y * w + x] = new Color32(6, 6, 14, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, 4), new Vector2(0.5f, 0.5f), 100f);
        }

        static Image Icon(RectTransform parent, Sprite sprite, Color color, Vector2 anchor, Vector2 pos, float size)
        {
            var img = UIKit.Image(parent, "Icon", color, sprite);
            UIKit.Place(img.rectTransform, anchor, pos, new Vector2(size, size));
            img.raycastTarget = false;
            return img;
        }

        static void Hairline(GameObject go) => UIKit.Frame(go.transform, Hair, 1.5f);

        static void TextShadow(Text t, float distance)
        {
            var s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0.06f, 0.05f, 0.2f, 0.65f); s.effectDistance = new Vector2(0, -distance);
        }

        /// <summary>Đường kẻ ngang giãn theo bề rộng cha, cách lề hai bên một khoảng.</summary>
        static void HLine(Transform parent, float y, float inset, Color color)
        {
            var line = UIKit.Image(parent, "Line", color);
            var rt = line.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(inset, y - 2); rt.offsetMax = new Vector2(-inset, y);
            line.raycastTarget = false;
        }

        static Text SectionLabel(RectTransform tab, string text, float x, float y, float w = 400)
        {
            var l = UIKit.Label(tab, text, 23, Soft, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(l.rectTransform, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, 34), new Vector2(0f, 1f));
            return l;
        }

        static Button Choice(RectTransform tab, string label, UnityEngine.Events.UnityAction onClick, float x, float y, float w, float h, int size)
        {
            var b = UIKit.Button(tab, label, onClick, CardCol, size);
            UIKit.Place((RectTransform)b.transform, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, h), new Vector2(0f, 1f));
            Hairline(b.gameObject);
            return b;
        }

        static Image Card(RectTransform tab, string name, float x, float y, float w, float h)
        {
            var card = UIKit.Image(tab, name, CardCol, UIKit.Rounded);
            UIKit.Place(card.rectTransform, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, h), new Vector2(0f, 1f));
            card.raycastTarget = false;
            Hairline(card.gameObject);
            return card;
        }

        static void PaintChoice(Button b, bool on)
        {
            b.GetComponent<Image>().color = on ? NavOn : CardCol;
            b.GetComponentInChildren<Text>().color = on ? OnText : Palette.Text;
        }

        // ---------------------------- CÂU HỎI: 5 BƯỚC (giao diện thiếu nhi) ----------------------------
        // 1 Chọn lớp → 2 Chọn môn → 3 Chọn chương → 4 Độ dài trận (số câu, số boss) → 5 Bắt đầu.
        // Nút vàng lớn bên dưới thành "TIẾP THEO" ở bước 1–4 và "BẮT ĐẦU" ở bước 5. Vùng nội dung rộng 1448 × 644.
        static readonly string[] StepNames = { "Chọn lớp", "Chọn môn", "Chọn chương", "Độ dài trận", "Bắt đầu" };
        static readonly Color[] GradeColors = { KidUI.Teal, KidUI.Yellow, KidUI.Blue, KidUI.Purple, KidUI.Pink };
        static int _step; // nhớ bước đang làm khi quay lại sảnh
        const float TabW = 1448f, BodyX = 40f, BodyY = -206f, BodyW = 1368f, BodyH = 420f;
        static readonly Color WizInk = new Color(0.24f, 0.18f, 0.45f);

        void BuildQuestionTab(RectTransform tab)
        {
            // --- Thanh 5 bước ---
            // Thanh bước và tấm giấy giãn theo bề rộng bảng; các nút bước đặt theo tỉ lệ 10% → 90%
            var bar = KidUI.Block(tab, "StepBar", new Color(0.33f, 0.27f, 0.72f), 36f, true);
            HStretch(bar.rectTransform, 0f, 118f);
            KidUI.Stroke(bar.transform, new Color(1f, 1f, 1f, 0.18f), 2f, -4f);
            var track = KidUI.Block(bar.transform, "Track", new Color(0.2f, 0.15f, 0.48f), 8f);
            SpanX(track.rectTransform, StepX(0), StepX(4), -36f, 14f);
            _stepFill = KidUI.Block(bar.transform, "TrackFill", KidUI.Gold, 8f);
            SpanX(_stepFill.rectTransform, StepX(0), StepX(0), -36f, 14f);
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                var node = UIKit.Image(bar.transform, "Node" + i, Color.white, UIKit.Circle);
                UIKit.Place(node.rectTransform, new Vector2(StepX(i), 1f), new Vector2(0, -36), new Vector2(64, 64), new Vector2(0.5f, 0.5f));
                node.gameObject.AddComponent<Button>().onClick.AddListener(() => GoStep(idx));
                var ring = UIKit.Image(node.transform, "Ring", new Color(1f, 1f, 1f, 0.85f), UiIcons.RoundedFrame);
                UIKit.Stretch(ring.rectTransform, -5, -5, -5, -5);
                ring.pixelsPerUnitMultiplier = 0.25f; ring.raycastTarget = false;
                var num = KidUI.Title(node.transform, (i + 1).ToString(), 32);
                UIKit.Stretch(num.rectTransform);
                var tick = UIKit.Image(node.transform, "Tick", new Color(0.35f, 0.2f, 0.02f), UiIcons.Check);
                UIKit.Stretch(tick.rectTransform, 14, 14, 14, 14); tick.raycastTarget = false;
                var label = KidUI.Title(bar.transform, StepNames[i], 23);
                UIKit.Place(label.rectTransform, new Vector2(StepX(i), 1f), new Vector2(0, -90), new Vector2(240, 34), new Vector2(0.5f, 0.5f));
                _stepNodes.Add((node, ring, num, tick, label));
            }
            _stepStar = UIKit.Image(bar.transform, "Star", KidUI.Gold, UiIcons.Star);
            UIKit.Place(_stepStar.rectTransform, new Vector2(StepX(0), 1f), new Vector2(0, 4), new Vector2(40, 40), new Vector2(0.5f, 0.5f));
            _stepStar.raycastTarget = false;

            // --- Tấm giấy kem chứa nội dung từng bước ---
            var paperShadow = KidUI.Block(tab, "PaperShadow", new Color(0.06f, 0.03f, 0.2f, 0.45f), 36f);
            HStretch(paperShadow.rectTransform, -140f, 512f);
            var paper = KidUI.Block(tab, "Paper", KidUI.Cream, 34f, true);
            HStretch(paper.rectTransform, -132f, 512f);
            KidUI.Stroke(paper.transform, new Color(0.78f, 0.6f, 0.36f), 4f);
            KidUI.Stroke(paper.transform, new Color(0.86f, 0.72f, 0.5f, 0.7f), 2f, -12f); // đường viền trang trí bên trong
            foreach (var corner in new[] { new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f) })
            {
                var st = UIKit.Image(paper.transform, "CornerStar", new Color(0.93f, 0.7f, 0.3f, 0.85f), UiIcons.Star);
                UIKit.Place(st.rectTransform, corner, new Vector2(corner.x < 0.5f ? 28 : -28, corner.y > 0.5f ? -28 : 28), new Vector2(30, 30), new Vector2(0.5f, 0.5f));
                st.raycastTarget = false;
            }
            // Ruy băng tiêu đề bước
            var ribbon = KidUI.Block(tab, "Ribbon", new Color(0.4f, 0.3f, 0.82f), 24f, true);
            UIKit.Place(ribbon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -112), new Vector2(560, 72), new Vector2(0.5f, 1f));
            var ribLip = KidUI.Block(ribbon.transform, "Lip", new Color(0.26f, 0.18f, 0.58f), 24f);
            UIKit.Stretch(ribLip.rectTransform, 0, 0, 6, -6); ribLip.transform.SetAsFirstSibling();
            foreach (var side in new[] { -1, 1 })
            {
                var tail = UIKit.Image(ribbon.transform, "Tail", new Color(0.3f, 0.21f, 0.66f), KidUI.RibbonTail);
                UIKit.Place(tail.rectTransform, new Vector2(side < 0 ? 0f : 1f, 0.5f), new Vector2(side * 34, -12), new Vector2(84, 56), new Vector2(0.5f, 0.5f));
                tail.rectTransform.localScale = new Vector3(side < 0 ? 1f : -1f, 1f, 1f);
                tail.raycastTarget = false;
                tail.transform.SetAsFirstSibling();
            }
            KidUI.Stroke(ribbon.transform, new Color(1f, 1f, 1f, 0.35f), 2f, -3f);
            _ribbonText = KidUI.Title(ribbon.transform, "", 34);
            UIKit.Stretch(_ribbonText.rectTransform, 20, 20, 2, 6);

            for (int i = 0; i < 5; i++)
            {
                var page = UIKit.Node("Page" + (i + 1), tab).GetComponent<RectTransform>();
                UIKit.Place(page, new Vector2(0.5f, 1f), new Vector2(0, BodyY), new Vector2(BodyW, BodyH), new Vector2(0.5f, 1f));
                _pages.Add(page);
            }
            BuildGradePage(_pages[0]);
            BuildSubjectPage(_pages[1]);
            BuildChapterPage(_pages[2]);
            BuildLengthPage(_pages[3]);
            BuildStartPage(_pages[4]);

            // Nút Quay lại cạnh nút lớn
            _backBtn = KidUI.Button(Root, "Quay lại", KidUI.Purple, () => GoStep(_step - 1), 30, 36f);
            UIKit.Place(_backBtn.Rect, new Vector2(0.5f, 0f), new Vector2(PlayWide.x - 474, 44), new Vector2(450, 122), new Vector2(0.5f, 0f));
            UIKit.Stretch(_backBtn.Label.rectTransform, 56, 14, 4, 6);
            var bi = UIKit.Image(_backBtn.Body.transform, "Icon", Color.white, UiIcons.ChevronLeft);
            UIKit.Place(bi.rectTransform, new Vector2(0f, 0.5f), new Vector2(34, 0), new Vector2(40, 40)); bi.raycastTarget = false;
            _backBtn.Label.text = "QUAY LẠI";
            GoldSkin.Apply(_backBtn);

            GoStep(_step);
        }

        static float StepX(int i) => Mathf.Lerp(0.1f, 0.9f, i / 4f);

        /// <summary>Giãn ngang theo cha, neo trên: y là mép trên, h là chiều cao.</summary>
        static void HStretch(RectTransform rt, float y, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(0f, y - h); rt.offsetMax = new Vector2(0f, y);
        }

        /// <summary>Thanh ngang trải từ tỉ lệ a đến b của bề rộng cha, tâm ở độ cao y.</summary>
        static void SpanX(RectTransform rt, float a, float b, float y, float h)
        {
            rt.anchorMin = new Vector2(a, 1f); rt.anchorMax = new Vector2(b, 1f); rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(0f, y - h / 2f); rt.offsetMax = new Vector2(0f, y + h / 2f);
        }

        static Text Ink(Transform parent, string text, int size, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var t = UIKit.Label(parent, text, size, WizInk, align, FontStyle.Bold);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 14; t.resizeTextMaxSize = size;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        // ---- Bước 1: thẻ lớp to, mỗi lớp một màu + chân dung nhân vật ----
        void BuildGradePage(RectTransform page)
        {
            const float w = 240f, h = 282f, g = (BodyW - 5 * w) / 4f;
            for (int i = 0; i < 5; i++)
            {
                int grade = i + 1;
                var col = GradeColors[i];
                var kb = KidUI.Button(page, "", col, () => { SelectGrade(grade); }, 40, 34f);
                kb.Place(i * (w + g), -8, w, h);
                var halo = UIKit.Image(kb.Body.transform, "Halo", KidUI.Lighter(col, 0.55f), UIKit.Circle);
                UIKit.Place(halo.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -16), new Vector2(160, 160), new Vector2(0.5f, 1f));
                halo.raycastTarget = false;
                var all = CharacterCatalog.All;
                var portrait = UIKit.Node("Portrait", halo.transform).AddComponent<RawImage>();
                UIKit.Stretch(portrait.rectTransform, 4, 4, 4, 4);
                portrait.texture = CharacterStage.Portrait(all[i % all.Count]);
                portrait.raycastTarget = false;
                var band = KidUI.Block(kb.Body.transform, "Band", KidUI.Darker(col, 0.78f), 22f, true);
                UIKit.Place(band.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 12), new Vector2(w - 24, 78), new Vector2(0.5f, 0f));
                kb.Label.transform.SetAsLastSibling();
                kb.Label.text = "Lớp " + grade;
                UIKit.Place(kb.Label.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 14), new Vector2(w - 30, 74), new Vector2(0.5f, 0f));
                _gradeCards.Add(kb);
            }
            // Bộ đề giáo viên: chọn thì bỏ qua bước Môn và Chương
            // (Đã bỏ nút "Bộ đề tự soạn"; nút Tạo phòng nằm giữa)
            var edit = KidUI.Button(page, "Tạo phòng", KidUI.Green, () => { MyRoomsScreen.FromRoomHub = false; App.ShowMyRooms(); }, 28, 30f);
            edit.Place(BodyW / 2f - 170f, -326, 340, 76);
        }

        // ---- Bước 2: môn học, chỉ môn có câu hỏi, kèm số câu ----
        void BuildSubjectPage(RectTransform page)
        {
            const float w = (BodyW - 3 * 26f) / 4f, h = 96f;
            for (int i = 0; i < _subjectKeys.Length; i++)
            {
                int slot = i;
                var kb = KidUI.Button(page, "", KidUI.Rainbow[i % KidUI.Rainbow.Length], () => { App.SelectBank(App.BankGrade, _subjectKeys[slot]); RefreshBank(); }, 32, 28f);
                kb.Place((i % 4) * (w + 26f), -14 - (i / 4) * (h + 22f), w, h);
                _subjectCards.Add(kb);
            }
            _subjectEmpty = Ink(page, "", 30, TextAnchor.MiddleCenter);
            UIKit.Stretch(_subjectEmpty.rectTransform, 40, 40, 40, 40);
        }

        // ---- Bước 3: danh sách chương cuộn được, mỗi chương một dòng to ----
        void BuildChapterPage(RectTransform page)
        {
            var view = UIKit.Node("Viewport", page).GetComponent<RectTransform>();
            UIKit.Stretch(view, 0, 0, 0, 0);
            view.gameObject.AddComponent<RectMask2D>();
            var hit = view.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0);
            _chapterContent = UIKit.Node("Content", view).GetComponent<RectTransform>();
            _chapterContent.anchorMin = new Vector2(0f, 1f); _chapterContent.anchorMax = new Vector2(1f, 1f); _chapterContent.pivot = new Vector2(0.5f, 1f);
            _chapterContent.offsetMin = _chapterContent.offsetMax = Vector2.zero;
            var layout = _chapterContent.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 14; layout.childForceExpandHeight = false; layout.childControlHeight = true; layout.childControlWidth = true;
            layout.padding = new RectOffset(14, 26, 12, 16);
            _chapterContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = page.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = view; scroll.content = _chapterContent; scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 40f;
            _chapterEmpty = Ink(page, "", 30, TextAnchor.MiddleCenter);
            UIKit.Stretch(_chapterEmpty.rectTransform, 60, 60, 60, 60);
        }

        string _chapterBuiltFor;

        void RebuildChapterRows()
        {
            int grade = App.BankGrade;
            string key = grade + "|" + App.BankSubject + "|" + App.BankChapter;
            if (key == _chapterBuiltFor) return;
            _chapterBuiltFor = key;
            for (int i = _chapterContent.childCount - 1; i >= 0; i--) Object.Destroy(_chapterContent.GetChild(i).gameObject);
            var chapters = grade > 0 ? QuestionBank.ChaptersOf(grade, App.BankSubject) : new List<string>();
            _chapterEmpty.gameObject.SetActive(chapters.Count == 0);
            _chapterEmpty.text = grade == 0 ? "Đang dùng bộ đề tự soạn: không cần chọn chương.\nBấm TIẾP THEO nhé!"
                : "Đã chọn \"Tất cả môn\": câu hỏi lấy từ mọi môn, không cần chọn chương.\nBấm TIẾP THEO nhé!";
            if (chapters.Count == 0) return;

            void Row(string chapter, string label, int count, int index)
            {
                bool on = chapter == App.BankChapter;
                var col = on ? KidUI.Yellow : Color.white;
                var kb = KidUI.Button(_chapterContent, "", col, () => { App.SetBankChapter(chapter); RefreshBank(); }, 28, 24f);
                kb.Rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 84;
                kb.Label.text = label;
                kb.Label.alignment = TextAnchor.MiddleLeft;
                kb.Label.color = on ? new Color(0.35f, 0.2f, 0.02f) : WizInk;
                Object.Destroy(kb.Label.GetComponent<Outline>()); Object.Destroy(kb.Label.GetComponent<Shadow>());
                UIKit.Stretch(kb.Label.rectTransform, 92, 200, 4, 6);
                var dot = UIKit.Image(kb.Body.transform, "Num", KidUI.Rainbow[index % KidUI.Rainbow.Length], UIKit.Circle);
                UIKit.Place(dot.rectTransform, new Vector2(0f, 0.5f), new Vector2(18, 0), new Vector2(56, 56), new Vector2(0f, 0.5f));
                dot.raycastTarget = false;
                var n = KidUI.Title(dot.transform, index == 0 ? "★" : index.ToString(), 26);
                UIKit.Stretch(n.rectTransform);
                if (index == 0) { n.text = ""; var st = UIKit.Image(dot.transform, "Star", Color.white, UiIcons.Star); UIKit.Stretch(st.rectTransform, 10, 10, 10, 10); st.raycastTarget = false; }
                var pill = KidUI.Block(kb.Body.transform, "Count", KidUI.Lighter(KidUI.Purple, on ? 0.2f : 0.55f), 22f);
                UIKit.Place(pill.rectTransform, new Vector2(1f, 0.5f), new Vector2(-16, 0), new Vector2(170, 54), new Vector2(1f, 0.5f));
                var c = KidUI.Title(pill.transform, $"{count} câu", 24);
                UIKit.Stretch(c.rectTransform);
                if (on) kb.SetSelected(true, false);
            }
            Row(QuestionBank.AllChapters, $"Tất cả chương ({chapters.Count} chương)", QuestionBank.Count(grade, App.BankSubject), 0);
            for (int i = 0; i < chapters.Count; i++) Row(chapters[i], chapters[i], QuestionBank.Count(grade, App.BankSubject, chapters[i]), i + 1);
        }

        // ---- Bước 4: số câu đúng để thắng + số boss ----
        void BuildLengthPage(RectTransform page)
        {
            var left = KidUI.Block(page, "QuestionsBox", new Color(1f, 1f, 1f, 0.7f), 28f);
            UIKit.Place(left.rectTransform, new Vector2(0f, 1f), new Vector2(0, 0), new Vector2(664, 300), new Vector2(0f, 1f));
            var lt = Ink(left.transform, "Số câu đúng để thắng", 30, TextAnchor.MiddleCenter);
            UIKit.Place(lt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -12), new Vector2(620, 44), new Vector2(0.5f, 1f));
            _qMinus = KidUI.Button(left.transform, "−", KidUI.Red, () => StepQuestions(-1), 64, 50f);
            _qMinus.Place(36, -66, 112, 112);
            var numBox = KidUI.Block(left.transform, "Number", Color.white, 30f);
            UIKit.Place(numBox.rectTransform, new Vector2(0f, 1f), new Vector2(172, -66), new Vector2(320, 112), new Vector2(0f, 1f));
            _qNumber = KidUI.Title(numBox.transform, "", 70, KidUI.Purple, new Color(0.25f, 0.15f, 0.5f, 0.6f));
            UIKit.Stretch(_qNumber.rectTransform, 4, 4, 0, 26);
            var unit = Ink(numBox.transform, "câu", 22, TextAnchor.LowerCenter);
            UIKit.Stretch(unit.rectTransform, 4, 4, 4, 6);
            _qPlus = KidUI.Button(left.transform, "+", KidUI.Green, () => StepQuestions(1), 64, 50f);
            _qPlus.Place(516, -66, 112, 112);
            var presets = GameConfig.QuestionPresets;
            float pw = (600f - (presets.Length - 1) * 14f) / presets.Length;
            for (int i = 0; i < presets.Length; i++)
            {
                int q = presets[i];
                var kb = KidUI.Button(left.transform, q.ToString(), KidUI.Blue, () => { App.SetQuestionGoal(q); RefreshBank(); }, 32, 30f);
                kb.Place(32 + i * (pw + 14f), -206, pw, 72);
                _presetCards.Add(kb);
            }

            var right = KidUI.Block(page, "BossBox", new Color(1f, 1f, 1f, 0.7f), 28f);
            UIKit.Place(right.rectTransform, new Vector2(0f, 1f), new Vector2(704, 0), new Vector2(664, 300), new Vector2(0f, 1f));
            var rt = Ink(right.transform, "Số boss", 30, TextAnchor.MiddleCenter);
            UIKit.Place(rt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -12), new Vector2(620, 44), new Vector2(0.5f, 1f));
            float bw = (612f - (GameConfig.MaxBosses - 1) * 12f) / GameConfig.MaxBosses;
            for (int i = 0; i < GameConfig.MaxBosses; i++)
            {
                int n = i + 1;
                var kb = KidUI.Button(right.transform, n.ToString(), KidUI.Purple, () => { App.SetBossCount(n); RefreshBank(); }, 40, 40f);
                kb.Place(26 + i * (bw + 12f), -74, bw, bw);
                _bossCards.Add(kb);
            }
            _bossInfo = Ink(right.transform, "", 23, TextAnchor.UpperCenter);
            UIKit.Place(_bossInfo.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -176), new Vector2(612, 110), new Vector2(0.5f, 1f));
            _bossInfo.fontStyle = FontStyle.Normal;
            _bossInfo.lineSpacing = 1.15f;

            var tipBg = KidUI.Block(page, "Tip", new Color(1f, 0.85f, 0.45f, 0.55f), 24f);
            UIKit.Place(tipBg.rectTransform, new Vector2(0f, 1f), new Vector2(0, -318), new Vector2(BodyW, 90), new Vector2(0f, 1f));
            var star = UIKit.Image(tipBg.transform, "Star", KidUI.Orange, UiIcons.Star);
            UIKit.Place(star.rectTransform, new Vector2(0f, 0.5f), new Vector2(22, 0), new Vector2(52, 52), new Vector2(0f, 0.5f)); star.raycastTarget = false;
            _lengthTip = Ink(tipBg.transform, "", 23);
            UIKit.Stretch(_lengthTip.rectTransform, 92, 24, 6, 6);
            _lengthTip.fontStyle = FontStyle.Normal;
        }

        // ---- Bước 5: tóm tắt trước khi vào trận ----
        void BuildStartPage(RectTransform page)
        {
            var card = KidUI.Block(page, "Summary", Color.white, 30f);
            UIKit.Place(card.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -4), new Vector2(1060, 330), new Vector2(0.5f, 1f));
            string[] labels = { "Lớp", "Môn", "Chương", "Độ dài", "Câu từng boss", "Máu pháp sư" };
            Color[] cols = { KidUI.Teal, KidUI.Blue, KidUI.Purple, KidUI.Pink, KidUI.Orange, KidUI.Red };
            for (int i = 0; i < labels.Length; i++)
            {
                float y = -18 - i * 50;
                var tag = KidUI.Block(card.transform, "Tag", cols[i], 18f, true);
                UIKit.Place(tag.rectTransform, new Vector2(0f, 1f), new Vector2(26, y), new Vector2(230, 42), new Vector2(0f, 1f));
                var tl = KidUI.Title(tag.transform, labels[i], 22, Color.white, KidUI.Darker(cols[i], 0.45f));
                UIKit.Stretch(tl.rectTransform);
                var v = Ink(card.transform, "", 27);
                UIKit.Place(v.rectTransform, new Vector2(0f, 1f), new Vector2(276, y), new Vector2(760, 42), new Vector2(0f, 1f));
                _summaryValues.Add(v);
            }
            var go = KidUI.Title(page, "Sẵn sàng chưa? Bấm BẮT ĐẦU để vào trận!", 32, KidUI.Purple, new Color(1f, 1f, 1f, 0.9f));
            UIKit.Place(go.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -350), new Vector2(1100, 52), new Vector2(0.5f, 1f));
        }

        /// <summary>Chuyển bước. Bộ đề giáo viên bỏ qua bước Môn và Chương.</summary>
        void GoStep(int step)
        {
            step = Mathf.Clamp(step, 0, 4);
            if (App.BankGrade == 0 && (step == 1 || step == 2)) step = step > _step ? 3 : 0;
            _step = step;
            for (int i = 0; i < _pages.Count; i++) _pages[i].gameObject.SetActive(i == step);
            Audio.Sfx.Play("whoosh_in", 0.35f, 1.2f + step * 0.05f);
            RefreshBank();
        }

        void OnPlayPressed()
        {
            if (_tab == 1 && _step < 4) { GoStep(_step + 1); return; }
            if (_tab == 3 && _helpPage < _helpPages.Count - 1) { ShowHelpPage(_helpPage + 1); return; }
            if (_tab == 4 || _tab == RoomTab) { SelectTab(HomeTab); return; }
            if (_tab == 0)
            {
                // CHỌN: đổi nhân vật, ở lại mục Nhân vật (thẻ hiện ✔, nút thành ĐANG DÙNG)
                var def = Browsed;
                if (!def.Unlocked || def == CharacterCatalog.Current) return;
                CharacterCatalog.Select(def);
                Audio.Sfx.Play("whoosh_in", 0.5f, 1.4f);
                RoomUI.Toast(Root, "Đã chọn " + def.name);
                RefreshCharacter();
                return;
            }
            if (_tab == 1) { App.StartBattle(); return; }   // bước 5 đã có bảng tóm tắt → vào trận luôn
            ShowMatchInfo();
        }

        /// <summary>Thông tin trận theo lựa chọn hiện tại: Lớp, Môn, Chương, Độ dài, Câu từng boss, Máu pháp sư (+ mức câu hỏi nếu đề có phân bậc).</summary>
        string[] MatchSummary(out string tiers)
        {
            var set = App.QuestionSet;
            int grade = App.BankGrade, goal = App.QuestionGoal, bosses = App.BossCount, pool = set.questions.Count;
            var list = GameConfig.CreateBosses(bosses, goal);
            tiers = GameConfig.ApplyTiers(list, set.questions)
                ? string.Join(" → ", list.ConvertAll(b => Question.LevelName(b.targetLevel)))
                : null;
            return new[]
            {
                grade == 0 ? "Bộ đề tự soạn" : $"Lớp {grade}",
                grade == 0 ? set.title : QuestionBank.SubjectName(App.BankSubject),
                grade == 0 ? $"{pool} câu tự soạn" : App.BankChapter == QuestionBank.AllChapters ? "Tất cả chương" : App.BankChapter,
                $"{goal} câu đúng · {bosses} boss",
                string.Join(" → ", list.ConvertAll(b => b.questionsToDefeat.ToString())),
                $"{BattleSession.PlayerHpFor(list)} máu",
            };
        }

        /// <summary>Bấm CHƠI ở Trang chủ: bảng "Trận sắp chơi" với nút SOẠN ĐỀ (sang mục Câu hỏi) và CHƠI NGAY.</summary>
        void ShowMatchInfo()
        {
            var values = MatchSummary(out var tiers);
            var overlay = UIKit.Image(Root, "MatchInfoOverlay", new Color(0.06f, 0.03f, 0.2f, 0.6f));
            UIKit.Stretch(overlay.rectTransform);
            overlay.raycastTarget = true;   // chặn bấm xuyên xuống sảnh
            var go = overlay.gameObject;
            int rows = tiers != null ? 7 : 6;
            float h = (tiers != null ? 720f : 660f) + 60f;   // + hàng Chế độ AR
            var box = RoomUI.Frame(overlay.transform, "MatchInfo", new Vector2(1040, h), Vector2.zero);
            RoomUI.Txt(box.transform, "TRẬN SẮP CHƠI", 44, KidUI.Gold, TextAnchor.MiddleCenter, 0, -26, 1040, 64, true)
                .gameObject.AddComponent<Outline>().effectColor = new Color(0.25f, 0.12f, 0.45f);
            RoomUI.Btn(box.transform, "X", RoomUI.SecondaryCol, () => Object.Destroy(go), 1040 - 92, -22, 70, 70, 32);   // đóng, ở lại sảnh

            string[] labels = { "Lớp", "Môn", "Chương", "Độ dài", "Câu từng boss", "Máu pháp sư", "Mức câu hỏi" };
            Color[] cols = { KidUI.Teal, KidUI.Blue, KidUI.Purple, KidUI.Pink, KidUI.Orange, KidUI.Red, KidUI.Yellow };
            for (int i = 0; i < rows; i++)
            {
                float y = -112 - i * 60;
                var tag = KidUI.Block(box.transform, "Tag", cols[i], 18f, true);
                UIKit.Place(tag.rectTransform, new Vector2(0f, 1f), new Vector2(60, y), new Vector2(240, 48), new Vector2(0f, 1f));
                var tl = KidUI.Title(tag.transform, labels[i], 23, Color.white, KidUI.Darker(cols[i], 0.45f));
                UIKit.Stretch(tl.rectTransform);
                var v = RoomUI.Txt(box.transform, i < 6 ? values[i] : tiers, 27, Color.white, TextAnchor.MiddleLeft, 324, y, 660, 48, true);
                v.resizeTextForBestFit = true; v.resizeTextMinSize = 18; v.resizeTextMaxSize = 27;
            }
            // Chế độ AR cho trận này: lấy theo Cài đặt (mặc định tắt), bật / tắt ngay tại đây (đổi luôn trong Cài đặt)
            {
                float y = -112 - rows * 60;
                var tag = KidUI.Block(box.transform, "Tag", KidUI.Pink, 18f, true);
                UIKit.Place(tag.rectTransform, new Vector2(0f, 1f), new Vector2(60, y), new Vector2(240, 48), new Vector2(0f, 1f));
                UIKit.Stretch(KidUI.Title(tag.transform, "Chế độ AR", 23, Color.white, KidUI.Darker(KidUI.Pink, 0.45f)).rectTransform);
                KidToggle arT = null;
                Text arNote = null;
                bool checking = false;
                void Show(string status)
                {
                    arT.Set(App.ArMode);
                    arNote.text = status ?? (!GameApp.IsMobile ? "Chỉ có trên điện thoại" : App.ArMode ? "Boss hiện ra ngay trên bàn, sàn nhà qua camera" : "Chơi bình thường trên đảo bay");
                    if (_arToggle != null && _arNote != null) RefreshArButton(null);   // khớp hàng AR trong Cài đặt
                }
                arT = KidToggle.Create(box.transform, () =>
                {
                    if (checking || !GameApp.IsMobile) return;
                    if (App.ArMode) { App.ArMode = false; Show(null); return; }
                    if (App.Control == ControlMode.Hand) { ApplyControl(App, Hand, ControlMode.Mouse); RefreshControlButtons(); }   // AR và vẽ qua camera không chạy cùng lúc
                    checking = true;
                    Show("Đang kiểm tra máy có hỗ trợ AR…");
                    App.StartCoroutine(World.ArStage.CheckSupport(ok =>
                    {
                        checking = false;
                        if (go == null) return;
                        if (ok) App.ArMode = true;
                        Show(ok ? null : "Máy không hỗ trợ AR");
                    }));
                });
                arT.Rect.anchorMin = arT.Rect.anchorMax = arT.Rect.pivot = new Vector2(0f, 1f);
                arT.Rect.sizeDelta = new Vector2(150, 54);
                arT.Rect.anchoredPosition = new Vector2(324, y + 3);
                if (!GameApp.IsMobile) arT.Btn.interactable = false;
                arNote = RoomUI.Txt(box.transform, "", 22, new Color(0.85f, 0.82f, 1f), TextAnchor.MiddleLeft, 494, y, 500, 48, true);
                Show(null);
            }
            float by = -h + 128;
            RoomUI.Secondary(box.transform, "SOẠN ĐỀ", () => { Object.Destroy(go); SelectTab(1); GoStep(0); }, 90, by, 400, 100, 30);
            RoomUI.Primary(box.transform, "CHƠI NGAY", () => { Object.Destroy(go); App.StartBattle(); }, 550, by, 400, 100, 34);
            Audio.Sfx.Play("whoosh_in", 0.4f, 1.3f);
        }

        /// <summary>Nút vàng lớn đổi theo mục: CHƠI · TIẾP THEO (5 bước, trang hướng dẫn) · BẮT ĐẦU · QUAY LẠI (cài đặt).</summary>
        void RefreshPlayButton()
        {
            bool next = (_tab == 1 && _step < 4) || (_tab == 3 && _helpPage < _helpPages.Count - 1);
            bool back = _tab == 4 || _tab == RoomTab;
            bool locked = _tab == 0 && !Browsed.Unlocked;
            bool inUse = _tab == 0 && !locked && Browsed == CharacterCatalog.Current;
            _playText.text = locked ? $"CẦN {Browsed.starsRequired} SAO" : inUse ? "ĐANG DÙNG" : _tab == 0 ? "CHỌN" : next ? "TIẾP THEO" : back ? "QUAY LẠI" : _tab == 1 ? "BẮT ĐẦU" : "CHƠI";
            _playKid.Interactable = !locked && !inUse;
            _playIcon.sprite = next ? UiIcons.ChevronRight : back ? UiIcons.ChevronLeft : locked ? UiIcons.Lock : inUse ? UiIcons.Check : UiIcons.Play;
            var irt = _playIcon.rectTransform;
            irt.anchorMin = irt.anchorMax = new Vector2(next ? 1f : 0f, 0.5f);
            irt.anchoredPosition = new Vector2(next ? -52 : 50, 0);
            UIKit.Stretch(_playText.rectTransform, next ? 24 : 70, next ? 70 : 24, 4, 4);
            if (_backBtn != null) _backBtn.Rect.gameObject.SetActive(_tab == 1 && _step > 0);
            foreach (var a in _helpArrows) a.SetActive(_tab == 3);
        }

        void StepQuestions(int dir)
        {
            // Nhấn +/−: dưới 20 đổi từng câu, từ 20 trở lên đổi 5 câu một lần cho nhanh
            int q = App.QuestionGoal;
            int step = (dir > 0 ? q >= 20 : q > 20) ? 5 : 1;
            if (step == 5) q = dir > 0 ? (q / 5 + 1) * 5 : ((q - 1) / 5) * 5;
            else q += dir;
            App.SetQuestionGoal(q);
            RefreshBank();
        }

        void SelectGrade(int grade)
        {
            string subject = App.BankSubject;
            if (subject != QuestionBank.AllSubjects && !QuestionBank.SubjectsOf(grade).Contains(subject)) subject = QuestionBank.AllSubjects;
            App.SelectBank(grade, subject);
            Audio.Sfx.Play("charge", 0.3f, 1.4f);
            RefreshBank();
        }

        void RefreshBank()
        {
            if (_pages.Count == 0) return;
            var set = App.QuestionSet;
            int grade = App.BankGrade;

            // Thanh bước
            for (int i = 0; i < _stepNodes.Count; i++)
            {
                var (node, ring, num, tick, label) = _stepNodes[i];
                bool skipped = grade == 0 && (i == 1 || i == 2);
                bool done = i < _step && !skipped, cur = i == _step;
                node.color = cur || done ? KidUI.Gold : skipped ? new Color(0.36f, 0.32f, 0.6f) : new Color(0.45f, 0.38f, 0.9f);
                node.rectTransform.sizeDelta = Vector2.one * (cur ? 76 : 62);
                ring.color = cur ? Color.white : new Color(1f, 1f, 1f, 0.5f);
                num.gameObject.SetActive(!done);
                num.color = cur ? new Color(0.4f, 0.22f, 0.02f) : Color.white;
                tick.gameObject.SetActive(done);
                label.color = cur ? KidUI.Gold : skipped ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
            }
            SpanX(_stepFill.rectTransform, StepX(0), StepX(_step), -36f, 14f);
            var sa = _stepStar.rectTransform;
            sa.anchorMin = sa.anchorMax = new Vector2(StepX(_step), 1f);
            sa.anchoredPosition = new Vector2(0, 8);
            _ribbonText.text = StepNames[_step];

            // Bước 1
            for (int i = 0; i < _gradeCards.Count; i++) _gradeCards[i].SetSelected(i + 1 == grade);
            _teacherCard?.SetSelected(grade == 0);

            // Bước 2
            var subjects = grade > 0 ? QuestionBank.SubjectsOf(grade) : new List<string>();
            for (int i = 0; i < _subjectCards.Count; i++)
            {
                bool used = grade > 0 && i <= subjects.Count;
                _subjectCards[i].Rect.gameObject.SetActive(used);
                if (!used) continue;
                _subjectKeys[i] = i == 0 ? QuestionBank.AllSubjects : subjects[i - 1];
                _subjectCards[i].Label.text = $"{QuestionBank.SubjectName(_subjectKeys[i])}\n<size=22>{QuestionBank.Count(grade, _subjectKeys[i])} câu</size>";
                _subjectCards[i].SetSelected(_subjectKeys[i] == App.BankSubject);
            }
            _subjectEmpty.gameObject.SetActive(grade == 0);
            _subjectEmpty.text = "Đang dùng bộ đề tự soạn.\nQuay lại bước 1 và chọn một lớp để dùng ngân hàng câu hỏi.";

            // Bước 3
            if (_step == 2) RebuildChapterRows();

            // Bước 4
            int goal = App.QuestionGoal, bosses = App.BossCount;
            _qNumber.text = goal.ToString();
            _qMinus.Interactable = goal > GameConfig.MinQuestionsFor(bosses);
            _qPlus.Interactable = goal < GameConfig.MaxQuestions;
            for (int i = 0; i < _presetCards.Count; i++)
            {
                int q = GameConfig.QuestionPresets[i];
                _presetCards[i].SetSelected(q == goal, false);
                _presetCards[i].Interactable = q >= GameConfig.MinQuestionsFor(bosses);
            }
            for (int i = 0; i < _bossCards.Count; i++) _bossCards[i].SetSelected(i + 1 == bosses, false);
            var list = GameConfig.CreateBosses(bosses, goal);
            var split = string.Join(" → ", list.ConvertAll(b => b.questionsToDefeat.ToString()));
            int hp = BattleSession.PlayerHpFor(list);
            _bossInfo.text = $"Câu đúng cho từng boss: <b>{split}</b>\nTrùm cuối: <b>{list[list.Count - 1].name}</b> · Máu pháp sư: <b>{hp}</b>";
            int pool = set.questions.Count;
            _lengthTip.text = $"Trả lời đúng trong <b>10 giây đầu</b> được <b>CHÍ MẠNG ×1,5</b>: boss gục nhanh hơn, có thể thắng trước khi đủ {goal} câu!" +
                (pool < goal ? $" (Đề có {pool} câu nên sẽ có câu hỏi lại.)" : "");

            // Bước 5
            var summary = MatchSummary(out _);
            for (int i = 0; i < _summaryValues.Count; i++) _summaryValues[i].text = summary[i];

            RefreshPlayButton();
        }

        // ---------------------------- BẢNG XẾP HẠNG: bục top 3 + danh sách cuộn ----------------------------
        static readonly Color Ink2 = new Color(0.27f, 0.19f, 0.55f);
        static readonly Color RowLav = new Color(0.91f, 0.89f, 1f);
        static readonly Color RankPurple = new Color(0.42f, 0.32f, 0.84f);
        static readonly Color ScoreBrown = new Color(0.55f, 0.26f, 0.08f);
        static readonly Color[] Medal = { new Color(1f, 0.78f, 0.22f), new Color(0.76f, 0.81f, 0.95f), new Color(0.95f, 0.6f, 0.4f) };
        static readonly Color[] MedalRibbon = { new Color(0.86f, 0.24f, 0.3f), new Color(0.36f, 0.5f, 0.93f), new Color(0.88f, 0.4f, 0.28f) };

        /// <summary>Chân dung đại diện cho một người chơi (chọn theo tên để luôn giống nhau giữa các lần mở).</summary>
        static Texture PortraitFor(string name)
        {
            int h = 7;
            foreach (char c in name ?? "") h = h * 31 + c;
            var all = CharacterCatalog.All;
            return CharacterStage.Portrait(all[(h & 0x7fffffff) % all.Count]);
        }

        static RawImage Avatar(Transform parent, string name, float size, Color ring, Vector2 anchor, Vector2 pos, Vector2 pivot)
        {
            var bg = UIKit.Image(parent, "Avatar", ring, UIKit.Circle);
            UIKit.Place(bg.rectTransform, anchor, pos, new Vector2(size, size), pivot);
            bg.raycastTarget = false;
            var sky = UIKit.Image(bg.transform, "Sky", new Color(0.72f, 0.84f, 1f), UIKit.Circle);
            UIKit.Stretch(sky.rectTransform, size * 0.06f, size * 0.06f, size * 0.06f, size * 0.06f); sky.raycastTarget = false;
            var img = UIKit.Node("Portrait", sky.transform).AddComponent<RawImage>();
            UIKit.Stretch(img.rectTransform, 2, 2, 2, 2);
            img.texture = PortraitFor(name);
            img.raycastTarget = false;
            return img;
        }

        void BuildRankingTab(RectTransform c)
        {
            var records = Leaderboard.Load();
            int[] order = { 1, 0, 2 };
            float[] xs = { -390f, 0f, 390f };
            for (int k = 0; k < 3; k++) PodiumSlot(c, order[k], xs[k], order[k] < records.Count ? records[order[k]] : null);

            // Hàng tiêu đề cột
            var head = KidUI.Block(c, "Header", RankPurple, 24f, true);
            HStretch(head.rectTransform, -286f, 54f);
            KidUI.Stroke(head.transform, new Color(1f, 1f, 1f, 0.3f), 2f, -3f);
            void HeadCell(string text, Sprite icon, Vector2 anchor, float x, float w)
            {
                var ic = UIKit.Image(head.transform, "Icon", KidUI.Gold, icon);
                UIKit.Place(ic.rectTransform, anchor, new Vector2(x, 0), new Vector2(34, 34), new Vector2(0f, 0.5f)); ic.raycastTarget = false;
                var t = KidUI.Title(head.transform, text, 26, Color.white, null, TextAnchor.MiddleLeft);
                UIKit.Place(t.rectTransform, anchor, new Vector2(x + 44, 0), new Vector2(w, 50), new Vector2(0f, 0.5f));
            }
            HeadCell("Hạng", UiIcons.Crown, new Vector2(0f, 0.5f), 34, 120);
            HeadCell("Người chơi", UiIcons.Character, new Vector2(0f, 0.5f), 200, 300);
            HeadCell("Thời gian", UiIcons.Gear, new Vector2(1f, 0.5f), -470, 160);
            HeadCell("Điểm", UiIcons.Star, new Vector2(1f, 0.5f), -230, 160);

            // Danh sách từ hạng 4
            var view = UIKit.Node("RankView", c).GetComponent<RectTransform>();
            view.anchorMin = new Vector2(0f, 0f); view.anchorMax = new Vector2(1f, 1f);
            view.offsetMin = new Vector2(0f, 0f); view.offsetMax = new Vector2(0f, -350f);
            view.gameObject.AddComponent<RectMask2D>();
            var hit = view.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0);
            var content = UIKit.Node("Content", view).GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = content.offsetMax = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 10; layout.childForceExpandHeight = false; layout.childControlHeight = true; layout.childControlWidth = true;
            layout.padding = new RectOffset(8, 8, 2, 8);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = view; scroll.content = content; scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 40f;

            for (int i = 3; i < Mathf.Min(records.Count, 50); i++) RankRow(content, i, records[i]);
            if (records.Count <= 3)
            {
                var msg = UIKit.Label(view, records.Count == 0 ? "Chưa có lượt chơi nào. Bấm CHƠI để ghi tên lên bảng!" : "Chơi thêm để có thêm tên trong bảng nhé!",
                    28, Ink2, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIKit.Stretch(msg.rectTransform, 20, 20, 10, 10);
            }
        }

        /// <summary>Một bục trong top 3: chân dung trong vòng huy chương, số hạng, dải tên, khối bục có điểm.</summary>
        static void PodiumSlot(RectTransform c, int rank, float x, RunRecord r)
        {
            bool first = rank == 0;
            var medal = Medal[rank];
            float blockW = first ? 330f : 280f, blockH = first ? 96f : 72f, av = first ? 150f : 124f;
            const float baseY = -274f;
            if (first)
            {
                var glow = UIKit.Image(c, "Glow", new Color(1f, 0.85f, 0.4f, 0.35f), UIKit.Circle);
                UIKit.Place(glow.rectTransform, new Vector2(0.5f, 1f), new Vector2(x, baseY + blockH + 30 + av / 2f + 8), new Vector2(av + 90, av + 90), new Vector2(0.5f, 0.5f));
                glow.raycastTarget = false;
            }
            var lip = KidUI.Block(c, "PodiumLip", KidUI.Darker(medal, 0.7f), 22f);
            UIKit.Place(lip.rectTransform, new Vector2(0.5f, 1f), new Vector2(x, baseY - 10), new Vector2(blockW, blockH), new Vector2(0.5f, 0f));
            var block = KidUI.Block(c, "Podium", medal, 22f, true);
            UIKit.Place(block.rectTransform, new Vector2(0.5f, 1f), new Vector2(x, baseY), new Vector2(blockW, blockH), new Vector2(0.5f, 0f));
            KidUI.Stroke(block.transform, KidUI.Lighter(medal, 0.55f), 3f, -3f);
            var pill = KidUI.Block(block.transform, "Score", new Color(0.3f, 0.17f, 0.5f, 0.85f), 22f);
            UIKit.Place(pill.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(blockW - 90, 48));
            var star = UIKit.Image(pill.transform, "Star", KidUI.Gold, UiIcons.Star);
            UIKit.Place(star.rectTransform, new Vector2(0f, 0.5f), new Vector2(30, 0), new Vector2(40, 40)); star.raycastTarget = false;
            var so = star.gameObject.AddComponent<Outline>(); so.effectColor = new Color(0.6f, 0.35f, 0f); so.effectDistance = new Vector2(1.5f, -1.5f);
            var score = KidUI.Title(pill.transform, r != null ? FormatScore(r.score) : "—", first ? 34 : 30);
            UIKit.Stretch(score.rectTransform, 56, 10, 0, 4);

            var ribbon = KidUI.Block(c, "NameRibbon", MedalRibbon[rank], 20f, true);
            UIKit.Place(ribbon.rectTransform, new Vector2(0.5f, 1f), new Vector2(x, baseY + blockH + 4), new Vector2(blockW - 24, 54), new Vector2(0.5f, 0.5f));
            KidUI.Stroke(ribbon.transform, KidUI.Lighter(MedalRibbon[rank], 0.5f), 2.5f);
            var name = KidUI.Title(ribbon.transform, r != null ? r.playerName : "Chưa có", 27, Color.white, KidUI.Darker(MedalRibbon[rank], 0.45f));
            UIKit.Stretch(name.rectTransform, 14, 14, 2, 6);

            var ring = UIKit.Image(c, "Ring", KidUI.Darker(medal, 0.75f), UIKit.Circle);
            UIKit.Place(ring.rectTransform, new Vector2(0.5f, 1f), new Vector2(x, baseY + blockH + 30), new Vector2(av + 14, av + 14), new Vector2(0.5f, 0f));
            ring.raycastTarget = false;
            if (r != null) Avatar(ring.transform, r.playerName, av, medal, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0.5f, 0.5f));
            else
            {
                var empty = UIKit.Image(ring.transform, "Empty", KidUI.Lighter(medal, 0.5f), UIKit.Circle);
                UIKit.Stretch(empty.rectTransform, 7, 7, 7, 7); empty.raycastTarget = false;
                var q = KidUI.Title(empty.transform, "?", 60, Color.white, KidUI.Darker(medal, 0.5f));
                UIKit.Stretch(q.rectTransform);
            }
            var badge = UIKit.Image(ring.transform, "RankBadge", medal, UIKit.Circle);
            UIKit.Place(badge.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, 16), new Vector2(first ? 64 : 54, first ? 64 : 54), new Vector2(0.5f, 0.5f));
            badge.raycastTarget = false;
            var badgeRing = UIKit.Image(badge.transform, "In", KidUI.Lighter(medal, 0.35f), UIKit.Circle);
            UIKit.Stretch(badgeRing.rectTransform, 5, 5, 5, 5); badgeRing.raycastTarget = false;
            var num = KidUI.Title(badgeRing.transform, (rank + 1).ToString(), first ? 34 : 28, Color.white, KidUI.Darker(medal, 0.45f));
            UIKit.Stretch(num.rectTransform);
            if (first)
            {
                foreach (var side in new[] { -1f, 1f })
                {
                    for (int l = 0; l < 3; l++)
                    {
                        var leaf = UIKit.Image(ring.transform, "Laurel", new Color(1f, 0.78f, 0.22f), UIKit.Circle);
                        float ang = (200f + l * 30f) * Mathf.Deg2Rad;
                        float rr = av / 2f + 18f;
                        UIKit.Place(leaf.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(side * Mathf.Cos(ang) * -rr, Mathf.Sin(ang) * -rr), new Vector2(26, 16));
                        leaf.rectTransform.localRotation = Quaternion.Euler(0, 0, side * (60f - l * 30f));
                        leaf.raycastTarget = false;
                    }
                }
                foreach (var (sx, sy, ss) in new[] { (-120f, 60f, 26f), (130f, 40f, 22f), (110f, 150f, 18f) })
                {
                    var sp = UIKit.Image(ring.transform, "Sparkle", new Color(1f, 0.95f, 0.6f), UiIcons.Star);
                    UIKit.Place(sp.rectTransform, new Vector2(0.5f, 0f), new Vector2(sx, sy), new Vector2(ss, ss)); sp.raycastTarget = false;
                }
            }
        }

        static void RankRow(RectTransform content, int i, RunRecord r)
        {
            var row = KidUI.Block(content, "Row", RowLav, 26f, true);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 70;
            KidUI.Stroke(row.transform, new Color(0.78f, 0.72f, 0.97f), 2.5f);
            var rank = UIKit.Image(row.transform, "Rank", RankPurple, UIKit.Circle);
            UIKit.Place(rank.rectTransform, new Vector2(0f, 0.5f), new Vector2(50, 0), new Vector2(52, 52)); rank.raycastTarget = false;
            var rn = KidUI.Title(rank.transform, (i + 1).ToString(), 27);
            UIKit.Stretch(rn.rectTransform);
            Avatar(row.transform, r.playerName, 56, Color.white, new Vector2(0f, 0.5f), new Vector2(200, 0), new Vector2(0f, 0.5f));
            var name = UIKit.Label(row.transform, r.playerName, 29, Ink2, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(276, 12), new Vector2(520, 36), new Vector2(0f, 0.5f));
            string result = r.victory ? "<color=#2E9E4F>Thắng</color>" : "<color=#D24A5A>Thua</color>";
            var sub = UIKit.Label(row.transform, $"{(string.IsNullOrEmpty(r.setTitle) ? "—" : r.setTitle)} · {result}", 19, new Color(0.45f, 0.4f, 0.66f), TextAnchor.MiddleLeft);
            UIKit.Place(sub.rectTransform, new Vector2(0f, 0.5f), new Vector2(276, -16), new Vector2(560, 26), new Vector2(0f, 0.5f));
            var time = UIKit.Label(row.transform, FormatTime(r.totalSeconds), 26, Ink2, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(time.rectTransform, new Vector2(1f, 0.5f), new Vector2(-426, 0), new Vector2(150, 50), new Vector2(0f, 0.5f));
            var star = UIKit.Image(row.transform, "Star", KidUI.Gold, UiIcons.Star);
            UIKit.Place(star.rectTransform, new Vector2(1f, 0.5f), new Vector2(-230, 0), new Vector2(40, 40), new Vector2(0f, 0.5f)); star.raycastTarget = false;
            var so = star.gameObject.AddComponent<Outline>(); so.effectColor = new Color(0.65f, 0.38f, 0f); so.effectDistance = new Vector2(1.5f, -1.5f);
            var score = UIKit.Label(row.transform, FormatScore(r.score), 30, ScoreBrown, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(score.rectTransform, new Vector2(1f, 0.5f), new Vector2(-180, 0), new Vector2(170, 50), new Vector2(0f, 0.5f));
        }

        static string FormatScore(int n) => n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(",", ".");

        // ---------------------------- HƯỚNG DẪN: thẻ to, mỗi trang 3 thẻ, chữ dài thì cuộn ----------------------------
        const string Hi = "<color=#7A3FE0><b>", HiEnd = "</b></color>";
        int _helpPage;
        readonly List<GameObject> _helpPages = new List<GameObject>();
        readonly List<Image> _helpDots = new List<Image>();
        Text _helpPageText;

        enum HelpArt { Math, Runes, Boss, Crit, Affinity, Reaction, Heavy, Combo, Stars, Chest, Control, Ar, BossCard }

        void BuildHelpTab(RectTransform c)
        {
            var cards = new List<(string title, HelpArt art, string body, BossDef boss)>
            {
                ("Giải bài toán", HelpArt.Math, $"Đọc câu hỏi rồi {Hi}vẽ đáp án{HiEnd} (số 0–9 hoặc chữ A–D) lên bảng phép, hoặc {Hi}bấm chọn{HiEnd} đáp án để {Hi}phá khiên{HiEnd} của boss!", null),
                ("Vẽ ấn chú", HelpArt.Runes, $"Khiên vỡ thì {Hi}vẽ một ấn chú{HiEnd} để tung phép:\nTam giác: Hoả Cầu\nTia sét: Lôi Điện\nXoắn ốc: Lốc Xoáy\nVòng tròn: Băng Tuyết\nNgôi sao: Ánh Sao\nHình vuông: Khiên chặn đòn\nTrái tim: Hồi 1 máu", null),
                ("Đánh bại boss", HelpArt.Boss, $"Mỗi câu đúng gây {Hi}sát thương{HiEnd}. Mỗi vạch trên thanh máu boss là {Hi}một câu đúng{HiEnd}. Hạ hết boss là {Hi}thắng{HiEnd}!", null),
                ("Chí mạng", HelpArt.Crit, $"Phá khiên trong {Hi}10 giây đầu{HiEnd} của câu hỏi (câu Thông hiểu 15 giây, Vận dụng 20 giây): phép tiếp theo {Hi}CHÍ MẠNG ×1,5{HiEnd}. Vùng vàng trên thanh thời gian nhắc bạn còn kịp hay không.", null),
                ("Khắc chế & kháng", HelpArt.Affinity, $"Mỗi boss có một {Hi}hệ{HiEnd}. Dùng phép {Hi}khắc chế ×1,5{HiEnd}, tránh phép {Hi}bị kháng ×0,5{HiEnd}.\nCó boss {Hi}hấp thụ{HiEnd} hệ (hồi máu) hoặc {Hi}phản đòn{HiEnd} (bạn mất 1 máu).", null),
                ("Phản ứng nguyên tố", HelpArt.Reaction, ReactionText(), null),
                ("Đòn gồng của boss", HelpArt.Heavy, $"Cứ {Hi}3 câu{HiEnd}, boss gồng một đòn lớn (mất thêm 1 máu). Phá khiên trong {Hi}10 giây{HiEnd} để {Hi}chặn{HiEnd} đòn gồng!", null),
                ("Chuỗi đúng liên tiếp", HelpArt.Combo, $"Đúng liên tiếp tạo {Hi}chuỗi{HiEnd}: điểm {Hi}×1,2{HiEnd} từ câu thứ 2 và {Hi}×1,5{HiEnd} từ câu thứ 3. Sai một câu là mất chuỗi.", null),
                ("Nhận sao & mở khoá", HelpArt.Stars, $"Mỗi phòng boss tối đa {Hi}3 sao{HiEnd}: hạ boss, mất tối đa 1 máu, có đòn chí mạng. Gom sao để {Hi}mở khoá nhân vật{HiEnd} mới!", null),
                ("Rương & cổng phong ấn", HelpArt.Chest, $"Trên hành lang có {Hi}rương buff{HiEnd}: Bình máu, Đồng hồ cát (+15 giây), Chí mạng, Gợi ý (loại 2 đáp án sai).\nSau mỗi boss có {Hi}cổng phong ấn{HiEnd}: vẽ đúng ấn để mở.", null),
                ("Cách điều khiển", HelpArt.Control, GameApp.IsMobile
                    ? $"Trên điện thoại: {Hi}vẽ bằng ngón tay{HiEnd} hoặc {Hi}bấm chọn{HiEnd} đáp án. Đổi trong mục Cài đặt."
                    : $"Bấm chọn, {Hi}vẽ bằng chuột{HiEnd}, hoặc {Hi}vẽ bằng tay{HiEnd} qua webcam (phím F):\ntrỏ ngón để vẽ, nắm tay nhấc bút, chụm để bấm, xoè giữ để thi triển, hai ngón giữ để xoá.", null),
                ("Chế độ AR", HelpArt.Ar, $"Bật trong {Hi}Cài đặt{HiEnd} (điện thoại có ARCore). Quét mặt bàn, chạm để {Hi}đặt đấu trường{HiEnd}, chụm 2 ngón để đổi cỡ.", null),
            };
            foreach (var b in GameConfig.CreateBosses(7)) cards.Add((b.name, HelpArt.BossCard, BossText(b), b));

            const float gap = 30f;
            int pages = (cards.Count + 2) / 3;
            for (int p = 0; p < pages; p++)
            {
                var page = UIKit.Node("HelpPage" + p, c).GetComponent<RectTransform>();
                page.anchorMin = Vector2.zero; page.anchorMax = Vector2.one;
                page.offsetMin = new Vector2(0f, 64f); page.offsetMax = Vector2.zero;
                for (int k = 0; k < 3 && p * 3 + k < cards.Count; k++)
                {
                    int n = p * 3 + k;
                    var cardRt = UIKit.Node("Card", page).GetComponent<RectTransform>();
                    cardRt.anchorMin = new Vector2(k / 3f, 0f); cardRt.anchorMax = new Vector2((k + 1) / 3f, 1f);
                    cardRt.offsetMin = new Vector2(k == 0 ? 0f : gap / 2f, 0f); cardRt.offsetMax = new Vector2(k == 2 ? 0f : -gap / 2f, 0f);
                    HelpCardView(cardRt, n + 1, cards[n].title, cards[n].art, cards[n].body, cards[n].boss);
                }
                _helpPages.Add(page.gameObject);
            }

            // Chấm trang + "Trang x / y"
            var dots = UIKit.Node("Dots", c).GetComponent<RectTransform>();
            UIKit.Place(dots, new Vector2(0.5f, 0f), new Vector2(0, 8), new Vector2(700, 48), new Vector2(0.5f, 0f));
            float dotsW = pages * 40f;
            for (int p = 0; p < pages; p++)
            {
                int idx = p;
                var d = UIKit.Image(dots, "Dot", Color.white, UIKit.Circle);
                UIKit.Place(d.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-150 - dotsW / 2f + p * 40f + 20f, 0), new Vector2(30, 30));
                d.gameObject.AddComponent<Button>().onClick.AddListener(() => ShowHelpPage(idx));
                _helpDots.Add(d);
            }
            var pill = KidUI.Block(dots, "PagePill", RankPurple, 22f, true);
            UIKit.Place(pill.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(150, 0), new Vector2(230, 48));
            _helpPageText = KidUI.Title(pill.transform, "", 26);
            UIKit.Stretch(_helpPageText.rectTransform);

            // Mũi tên trang ở hai mép bảng
            foreach (var (dir, icon, anchorX) in new[] { (-1, UiIcons.ChevronLeft, 0f), (1, UiIcons.ChevronRight, 1f) })
            {
                var arrow = KidUI.Button(_panel, "", new Color(0.46f, 0.36f, 0.92f), () => ShowHelpPage(_helpPage + dir), 10, 50f);
                arrow.Rect.anchorMin = arrow.Rect.anchorMax = new Vector2(anchorX, 0.5f);
                arrow.Rect.pivot = new Vector2(0.5f, 0.5f);
                arrow.Rect.sizeDelta = new Vector2(100, 100);
                arrow.Rect.anchoredPosition = Vector2.zero;
                KidUI.Stroke(arrow.Body.transform, new Color(0.9f, 0.86f, 1f), 3f);
                var ai = UIKit.Image(arrow.Body.transform, "Icon", Color.white, icon);
                UIKit.Place(ai.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(52, 52)); ai.raycastTarget = false;
                _helpArrows.Add(arrow.Rect.gameObject);
            }
            ShowHelpPage(0);
        }

        readonly List<GameObject> _helpArrows = new List<GameObject>();

        void ShowHelpPage(int page)
        {
            if (_helpPages.Count == 0) return;
            _helpPage = (page + _helpPages.Count) % _helpPages.Count;
            for (int i = 0; i < _helpPages.Count; i++) _helpPages[i].SetActive(i == _helpPage);
            for (int i = 0; i < _helpDots.Count; i++)
            {
                bool on = i == _helpPage;
                _helpDots[i].color = on ? KidUI.Gold : new Color(0.72f, 0.66f, 0.95f);
                _helpDots[i].rectTransform.sizeDelta = Vector2.one * (on ? 34 : 26);
            }
            _helpPageText.text = $"Trang {_helpPage + 1} / {_helpPages.Count}";
            if (_playText != null) RefreshPlayButton();
        }

        static string ReactionText()
        {
            var sb = new StringBuilder($"Trúng {Hi}hai hệ khác nhau{HiEnd} liên tiếp tạo phản ứng ({Hi}×1,5{HiEnd}):\n");
            foreach (var (r, pair) in GameConfig.ReactionTable)
                sb.Append($"\n<color=#{UIKit.Hex(KidUI.Darker(GameConfig.ReactionColor(r), 0.75f))}><b>{GameConfig.ReactionName(r)}</b></color> ({pair}): {GameConfig.ReactionEffect(r)}");
            return sb.ToString();
        }

        static string BossText(BossDef b)
        {
            string Col(Element e) => UIKit.Hex(KidUI.Darker(GameConfig.ElementColor(e), 0.7f));
            var sb = new StringBuilder();
            sb.Append($"Hệ: <color=#{UIKit.Hex(KidUI.Darker(b.attributeColor, 0.7f))}><b>{b.attribute}</b></color>\n");
            sb.Append($"Khắc chế (×1,5): <color=#{Col(b.weakness)}><b>{GameConfig.ElementName(b.weakness)}</b></color>\n");
            sb.Append($"Bị kháng (×0,5): <b>{GameConfig.ElementName(b.resist)}</b>\n");
            sb.Append($"Đặc biệt: {Hi}{GameConfig.SpecialText(b)}{HiEnd}");
            if (b.HasDualShield) sb.Append($"\nKhiên kép: vẽ {Hi}{GameConfig.ElementName(b.dualShield[0])}{HiEnd} rồi {Hi}{GameConfig.ElementName(b.dualShield[1])}{HiEnd}");
            if (b.form2 != null) sb.Append($"\nHoá hình khi còn nửa máu: thành {Hi}{b.form2.attribute}{HiEnd}, khắc chế đổi sang <b>{GameConfig.ElementName(b.form2.weakness)}</b>");
            return sb.ToString();
        }

        /// <summary>Một thẻ hướng dẫn: dải tiêu đề có số, khung minh hoạ, phần chữ to cuộn được.</summary>
        void HelpCardView(RectTransform card, int number, string title, HelpArt art, string body, BossDef boss)
        {
            var bg = KidUI.Block(card, "Bg", new Color(1f, 0.985f, 0.95f), 30f, true);
            UIKit.Stretch(bg.rectTransform);
            KidUI.Stroke(bg.transform, new Color(0.84f, 0.77f, 0.97f), 3f);
            // Dải tiêu đề
            var head = KidUI.Block(card, "Head", new Color(0.46f, 0.36f, 0.9f), 24f, true);
            HStretch(head.rectTransform, -10f, 62f);
            head.rectTransform.offsetMin = new Vector2(14f, head.rectTransform.offsetMin.y);
            head.rectTransform.offsetMax = new Vector2(-14f, head.rectTransform.offsetMax.y);
            KidUI.Stroke(head.transform, new Color(1f, 1f, 1f, 0.3f), 2f, -3f);
            var num = UIKit.Image(head.transform, "Num", KidUI.Gold, UIKit.Circle);
            UIKit.Place(num.rectTransform, new Vector2(0f, 0.5f), new Vector2(-6, 0), new Vector2(62, 62), new Vector2(0f, 0.5f)); num.raycastTarget = false;
            KidUI.Stroke(num.transform, new Color(0.75f, 0.45f, 0.05f), 2.5f);
            var nt = KidUI.Title(num.transform, number.ToString(), 30, new Color(0.45f, 0.22f, 0f), new Color(1f, 0.95f, 0.7f, 0.8f));
            UIKit.Stretch(nt.rectTransform);
            var tt = KidUI.Title(head.transform, title, 27);
            UIKit.Stretch(tt.rectTransform, 64, 10, 2, 6);
            // Khung minh hoạ
            var box = KidUI.Block(card, "Art", art == HelpArt.BossCard && boss != null ? KidUI.Lighter(boss.attributeColor, 0.35f) : new Color(0.6f, 0.78f, 1f), 22f, true);
            HStretch(box.rectTransform, -84f, 176f);
            box.rectTransform.offsetMin = new Vector2(18f, box.rectTransform.offsetMin.y);
            box.rectTransform.offsetMax = new Vector2(-18f, box.rectTransform.offsetMax.y);
            KidUI.Stroke(box.transform, new Color(1f, 1f, 1f, 0.6f), 3f);
            DrawHelpArt(box.rectTransform, art, boss);
            // Chữ: cuộn được nếu dài
            var view = UIKit.Node("TextView", card).GetComponent<RectTransform>();
            view.anchorMin = Vector2.zero; view.anchorMax = Vector2.one;
            view.offsetMin = new Vector2(22f, 16f); view.offsetMax = new Vector2(-22f, -272f);
            view.gameObject.AddComponent<RectMask2D>();
            var hit = view.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0);
            var text = UIKit.Label(view, body, 26, Ink2, TextAnchor.UpperCenter);
            var trt = text.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f); trt.pivot = new Vector2(0.5f, 1f);
            trt.offsetMin = trt.offsetMax = Vector2.zero;
            text.lineSpacing = 1.12f;
            text.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = view; scroll.content = trt; scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 30f;
        }

        static Text ArtText(Transform parent, string s, int size, Color color, Vector2 pos, Vector2 sizeBox)
        {
            var t = KidUI.Title(parent, s, size, color, new Color(0.2f, 0.12f, 0.45f, 0.9f));
            UIKit.Place(t.rectTransform, new Vector2(0.5f, 0.5f), pos, sizeBox);
            return t;
        }

        static void ArtIcon(Transform parent, Sprite s, Color c, Vector2 pos, float size)
        {
            var i = UIKit.Image(parent, "ArtIcon", c, s);
            UIKit.Place(i.rectTransform, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size)); i.raycastTarget = false;
            var o = i.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0.2f, 0.12f, 0.45f, 0.6f); o.effectDistance = new Vector2(2, -2);
        }

        static void ArtRune(Transform parent, GlyphClass g, Color c, Vector2 pos, float size)
        {
            var i = UIKit.Image(parent, "Rune", c, ArtLibrary.RuneCircle(g, Color.white));
            UIKit.Place(i.rectTransform, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size)); i.raycastTarget = false;
        }

        /// <summary>Hình minh hoạ đơn giản vẽ bằng khối và icon cho từng thẻ.</summary>
        static void DrawHelpArt(RectTransform box, HelpArt art, BossDef boss)
        {
            var t = box.transform;
            switch (art)
            {
                case HelpArt.Math:
                {
                    var q = KidUI.Block(t, "Q", Color.white, 18f, true);
                    UIKit.Place(q.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(240, 66));
                    var qt = UIKit.Label(q.transform, "6 + 4 = ?", 38, new Color(0.45f, 0.25f, 0.85f), TextAnchor.MiddleCenter, FontStyle.Bold);
                    UIKit.Stretch(qt.rectTransform);
                    string[] opts = { "8", "9", "10", "11" };
                    for (int i = 0; i < 4; i++)
                    {
                        var o = KidUI.Block(t, "Opt", i == 2 ? KidUI.Yellow : KidUI.Blue, 14f, true);
                        UIKit.Place(o.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-129 + i * 86, -38), new Vector2(76, 54));
                        var ot = KidUI.Title(o.transform, opts[i], 28);
                        UIKit.Stretch(ot.rectTransform);
                    }
                    break;
                }
                case HelpArt.Runes:
                {
                    var g = new[] { GlyphClass.Triangle, GlyphClass.Lightning, GlyphClass.Spiral, GlyphClass.Circle, GlyphClass.Star };
                    for (int i = 0; i < g.Length; i++) ArtRune(t, g[i], Color.white, new Vector2(-150 + i * 75, 0), 92);
                    break;
                }
                case HelpArt.Boss:
                {
                    var barBg = KidUI.Block(t, "Bar", new Color(0.2f, 0.12f, 0.35f), 14f);
                    UIKit.Place(barBg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 46), new Vector2(280, 34));
                    var fill = KidUI.Block(barBg.transform, "Fill", KidUI.Red, 12f, true);
                    fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = new Vector2(0.6f, 1f);
                    fill.rectTransform.offsetMin = new Vector2(4, 4); fill.rectTransform.offsetMax = new Vector2(0, -4);
                    for (int i = 1; i < 5; i++)
                    {
                        var tick = UIKit.Image(barBg.transform, "Tick", new Color(0f, 0f, 0f, 0.4f));
                        tick.rectTransform.anchorMin = new Vector2(i / 5f, 0f); tick.rectTransform.anchorMax = new Vector2(i / 5f, 1f);
                        tick.rectTransform.sizeDelta = new Vector2(3, 0); tick.raycastTarget = false;
                    }
                    ArtText(t, "−150", 52, new Color(1f, 0.85f, 0.3f), new Vector2(0, -26), new Vector2(260, 70));
                    ArtIcon(t, UiIcons.Star, KidUI.Gold, new Vector2(-130, -26), 46);
                    break;
                }
                case HelpArt.Crit:
                    ArtText(t, "10 giây", 44, Color.white, new Vector2(0, 38), new Vector2(300, 60));
                    ArtText(t, "×1,5", 64, new Color(1f, 0.82f, 0.2f), new Vector2(0, -34), new Vector2(300, 80));
                    break;
                case HelpArt.Affinity:
                    ArtText(t, "Khắc chế ×1,5", 36, new Color(0.6f, 1f, 0.6f), new Vector2(0, 36), new Vector2(340, 56));
                    ArtText(t, "Bị kháng ×0,5", 36, new Color(1f, 0.7f, 0.7f), new Vector2(0, -32), new Vector2(340, 56));
                    break;
                case HelpArt.Reaction:
                    ArtRune(t, GlyphClass.Triangle, Color.white, new Vector2(-120, 0), 100);
                    ArtText(t, "+", 54, Color.white, new Vector2(-50, 0), new Vector2(60, 60));
                    ArtRune(t, GlyphClass.Spiral, Color.white, new Vector2(20, 0), 100);
                    ArtText(t, "=", 54, Color.white, new Vector2(90, 0), new Vector2(60, 60));
                    ArtIcon(t, UiIcons.Star, KidUI.Orange, new Vector2(150, 0), 70);
                    break;
                case HelpArt.Heavy:
                    for (int i = 0; i < 3; i++)
                    {
                        var d = UIKit.Image(t, "Charge", i < 2 ? new Color(1f, 0.55f, 0.3f) : KidUI.Red, UIKit.Circle);
                        UIKit.Place(d.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-90 + i * 90, 10), new Vector2(64, 64)); d.raycastTarget = false;
                        var n = KidUI.Title(d.transform, (i + 1).ToString(), 32);
                        UIKit.Stretch(n.rectTransform);
                    }
                    ArtText(t, "Đòn gồng!", 34, new Color(1f, 0.85f, 0.3f), new Vector2(0, -56), new Vector2(300, 50));
                    break;
                case HelpArt.Combo:
                    ArtText(t, "×1,2", 52, Color.white, new Vector2(-80, 0), new Vector2(160, 70));
                    ArtIcon(t, UiIcons.ChevronRight, Color.white, new Vector2(10, 0), 50);
                    ArtText(t, "×1,5", 64, new Color(1f, 0.82f, 0.2f), new Vector2(100, 0), new Vector2(170, 80));
                    break;
                case HelpArt.Stars:
                    ArtIcon(t, UiIcons.Star, KidUI.Gold, new Vector2(-100, -6), 80);
                    ArtIcon(t, UiIcons.Star, KidUI.Gold, new Vector2(0, 18), 100);
                    ArtIcon(t, UiIcons.Star, KidUI.Gold, new Vector2(100, -6), 80);
                    break;
                case HelpArt.Chest:
                {
                    var chest = KidUI.Block(t, "Chest", new Color(0.62f, 0.4f, 0.85f), 16f, true);
                    UIKit.Place(chest.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(170, 110));
                    KidUI.Stroke(chest.transform, KidUI.Gold, 5f);
                    var lid = KidUI.Block(t, "Lid", new Color(0.7f, 0.48f, 0.92f), 30f, true);
                    UIKit.Place(lid.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 52), new Vector2(180, 50));
                    KidUI.Stroke(lid.transform, KidUI.Gold, 5f);
                    ArtIcon(t, UiIcons.Star, KidUI.Gold, new Vector2(0, 14), 52);
                    break;
                }
                case HelpArt.Control:
                    ArtIcon(t, UiIcons.Hand, Color.white, new Vector2(-70, 0), 110);
                    ArtRune(t, GlyphClass.Star, Color.white, new Vector2(80, 0), 120);
                    break;
                case HelpArt.Ar:
                    ArtIcon(t, UiIcons.Cube, Color.white, new Vector2(0, 8), 120);
                    ArtText(t, "AR", 34, new Color(1f, 0.85f, 0.3f), new Vector2(0, -62), new Vector2(120, 44));
                    break;
                case HelpArt.BossCard:
                    if (boss == null) break;
                    var orb = UIKit.Image(t, "Orb", boss.attributeColor, UIKit.Circle);
                    UIKit.Place(orb.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-90, 0), new Vector2(130, 130)); orb.raycastTarget = false;
                    KidUI.Stroke(orb.transform, Color.white, 4f);
                    var at = KidUI.Title(orb.transform, boss.attribute, 26);
                    UIKit.Stretch(at.rectTransform, 6, 6, 6, 6);
                    var weak = GlyphFor(boss.weakness);
                    ArtRune(t, weak, Color.white, new Vector2(80, 14), 110);
                    ArtText(t, "Khắc chế", 24, Color.white, new Vector2(80, -62), new Vector2(160, 34));
                    break;
            }
        }

        static GlyphClass GlyphFor(Element e)
        {
            foreach (var sp in GameConfig.Spells) if (sp.element == e) return sp.rune;
            return GlyphClass.Star;
        }

        // ---------------------------- CÀI ĐẶT: dòng tím nhạt, icon màu, công tắc kẹo ----------------------------
        readonly List<KidButton> _controlKids = new List<KidButton>();
        KidToggle _fullToggle, _arToggle;
        Text _arNote;

        void BuildSettingsTab(RectTransform c)
        {
            var control = SettingRow(c, 0, "Cách điều khiển", UiIcons.Hand, KidUI.Teal);
            var modes = GameApp.AvailableModes;
            for (int i = 0; i < modes.Length; i++)
            {
                var m = modes[i];
                var kb = KidUI.Button(control, GameApp.ControlName(m), KidUI.Blue, () => { ApplyControl(App, Hand, m); if (_arToggle != null) RefreshArButton(null); }, 24, 26f);
                kb.Rect.anchorMin = kb.Rect.anchorMax = new Vector2(1f, 0.5f); kb.Rect.pivot = new Vector2(1f, 0.5f);
                kb.Rect.sizeDelta = new Vector2(220, 66);
                kb.Rect.anchoredPosition = new Vector2(-24 - (modes.Length - 1 - i) * 236, 2);
                _controlKids.Add(kb);
            }

            var volume = SettingRow(c, 1, "Âm thanh (hiệu ứng)", UiIcons.Speaker, KidUI.Orange);
            RowSlider(volume, Audio.Sfx.MasterVolume, KidUI.Orange, v =>
            {
                Audio.Sfx.MasterVolume = v;
                PlayerPrefs.SetFloat(VolumeKey, v);
            }, true);
            var music = SettingRow(c, 2, "Nhạc nền", UiIcons.Music, KidUI.Purple);
            RowSlider(music, Audio.Music.Volume, KidUI.Purple, v => Audio.Music.Volume = v, false);

            // AI nhận diện chữ viết (CNN) luôn bật: không cần hàng bật/tắt
            var screen = SettingRow(c, 3, "Toàn màn hình", UiIcons.Expand, KidUI.Blue);
            _fullToggle = RowToggle(screen, () => { Screen.fullScreen = !Screen.fullScreen; _fullToggle.Set(!_fullToggle.On); });
            _fullToggle.Set(GameApp.IsMobile || Screen.fullScreen, "BẬT", "TẮT");
            if (GameApp.IsMobile) { _fullToggle.Btn.interactable = false; _fullToggle.Set(true, "BẬT"); }

            var ar = SettingRow(c, 4, "Chế độ AR (khi chơi một mình)", UiIcons.Cube, KidUI.Pink);
            _arToggle = RowToggle(ar, ToggleAr);
            _arNote = UIKit.Label(ar, "", 19, new Color(0.55f, 0.4f, 0.7f), TextAnchor.MiddleRight, FontStyle.Bold);
            UIKit.Place(_arNote.rectTransform, new Vector2(1f, 0.5f), new Vector2(-196, 0), new Vector2(260, 40), new Vector2(1f, 0.5f));
            if (!GameApp.IsMobile) _arToggle.Btn.interactable = false;
            RefreshArButton(null);

            // Bản đồ: chỉ còn Đảo bay → không còn hàng chọn bản đồ

            // Thoát game (chuyển từ cột trái vào đây để trẻ không bấm nhầm), hỏi lại trước khi thoát
            // Cùng hàng: Đăng xuất (đã đăng nhập) hoặc Đăng nhập (đang chơi khách) → về màn Đăng nhập toàn màn hình
            bool logged = RuneMathMage.Room.Account.LoggedIn;
            var quit = SettingRow(c, 5, logged ? "Đăng xuất / Thoát game" : "Đăng nhập / Thoát game", UiIcons.Exit, KidUI.Red);
            var qb = KidUI.Button(quit, "Thoát", KidUI.Red, () =>
                RoomUI.Confirm(Root, "Thoát game?", "Thoát", KidUI.Red, Application.Quit, "Chơi tiếp"), 26, 26f);
            qb.Rect.anchorMin = qb.Rect.anchorMax = qb.Rect.pivot = new Vector2(1f, 0.5f);
            qb.Rect.sizeDelta = new Vector2(200, 62);
            qb.Rect.anchoredPosition = new Vector2(-24, 2);
            var lb = KidUI.Button(quit, logged ? "Đăng xuất" : "Đăng nhập", logged ? KidUI.Orange : KidUI.Blue, () =>
            {
                if (!RuneMathMage.Room.Account.LoggedIn) { App.ShowLogin(); return; }
                RoomUI.Confirm(Root, "Đăng xuất khỏi tài khoản?", "Đăng xuất", KidUI.Orange, () =>
                {
                    RuneMathMage.Room.Account.Logout(App);
                    App.ShowLogin();
                }, "Ở lại");
            }, 26, 26f);
            lb.Rect.anchorMin = lb.Rect.anchorMax = lb.Rect.pivot = new Vector2(1f, 0.5f);
            lb.Rect.sizeDelta = new Vector2(220, 62);
            lb.Rect.anchoredPosition = new Vector2(-240, 2);
        }


        static RectTransform SettingRow(RectTransform c, int index, string label, Sprite icon, Color iconColor)
        {
            var row = KidUI.Block(c, "Setting", RowLav, 30f, true);
            HStretch(row.rectTransform, (_paperDrop > 0f ? -8f : 14f) - index * (_paperDrop > 0f ? 98f : 102f), _paperDrop > 0f ? 80f : 82f); // 6 hàng giãn đều trong bảng (khung vàng: hạ xuống, khít hơn)
            row.rectTransform.offsetMin = new Vector2(30f, row.rectTransform.offsetMin.y);
            row.rectTransform.offsetMax = new Vector2(-30f, row.rectTransform.offsetMax.y);
            KidUI.Stroke(row.transform, new Color(0.78f, 0.72f, 0.97f), 3f);
            var badge = UIKit.Image(row.transform, "Badge", Color.white, UIKit.Circle);
            UIKit.Place(badge.rectTransform, new Vector2(0f, 0.5f), new Vector2(22, 0), new Vector2(74, 74), new Vector2(0f, 0.5f)); badge.raycastTarget = false;
            var inner = UIKit.Image(badge.transform, "Inner", iconColor, UIKit.Circle);
            UIKit.Stretch(inner.rectTransform, 5, 5, 5, 5); inner.raycastTarget = false;
            var ic = UIKit.Image(inner.transform, "Icon", Color.white, icon);
            UIKit.Stretch(ic.rectTransform, 13, 13, 13, 13); ic.raycastTarget = false;
            ic.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.3f);
            var l = UIKit.Label(row.transform, label, 32, Ink2, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(l.rectTransform, new Vector2(0f, 0.5f), new Vector2(116, 0), new Vector2(560, 70), new Vector2(0f, 0.5f));
            l.resizeTextForBestFit = true; l.resizeTextMinSize = 20; l.resizeTextMaxSize = 32;
            return row.rectTransform;
        }

        /// <summary>Thanh kéo âm lượng ở bên phải một dòng cài đặt. tick = kêu "tách" nhẹ mỗi nấc 10% để nghe thử âm hiệu ứng.</summary>
        static void RowSlider(RectTransform row, float value, Color col, UnityEngine.Events.UnityAction<float> onChange, bool tick)
        {
            int lastStep = Mathf.RoundToInt(value * 10f);
            var sl = KidUI.Slider(row, value, col, v =>
            {
                onChange(v);
                int step = Mathf.RoundToInt(v * 10f);
                if (tick && step != lastStep) Audio.Sfx.Play("whoosh_in", 0.5f, 1.3f, 0f, 0.15f);
                lastStep = step;
            }, out _, 560f, 66f);
            var rt = (RectTransform)sl.transform.parent;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(-24, 2);
        }

        static KidToggle RowToggle(RectTransform row, UnityEngine.Events.UnityAction onClick)
        {
            var t = KidToggle.Create(row, onClick);
            t.Rect.anchorMin = t.Rect.anchorMax = t.Rect.pivot = new Vector2(1f, 0.5f);
            t.Rect.sizeDelta = new Vector2(160, 66);
            t.Rect.anchoredPosition = new Vector2(-24, 2);
            return t;
        }

        Button _arBtn; // giữ để tương thích (không dùng)
        bool _arChecking;

        void ToggleAr()
        {
            if (_arChecking) return;
            if (App.ArMode) { App.ArMode = false; RefreshArButton(null); return; }
            // Bật AR thì bỏ vẽ qua camera (hai chế độ cùng cần camera)
            if (App.Control == ControlMode.Hand) { ApplyControl(App, Hand, ControlMode.Mouse); RefreshControlButtons(); }
            _arChecking = true;
            RefreshArButton("Đang kiểm tra...");
            App.StartCoroutine(World.ArStage.CheckSupport(ok =>
            {
                _arChecking = false;
                if (_arToggle == null || _arNote == null) return;
                if (ok) App.ArMode = true;
                RefreshArButton(ok ? null : "Máy không hỗ trợ AR");
            }));
        }

        void RefreshArButton(string status)
        {
            _arToggle.Set(App.ArMode);
            _arNote.text = status ?? (!GameApp.IsMobile ? "Chỉ có trên điện thoại" : "");
        }

        /// <summary>Tô sáng nút của cách điều khiển đang chọn.</summary>
        void RefreshControlButtons()
        {
            for (int i = 0; i < _controlKids.Count; i++)
            {
                bool on = (int)App.Control == i;
                _controlKids[i].SetColor(on ? KidUI.Yellow : KidUI.Blue);
                _controlKids[i].SetSelected(on, false);
            }
        }

        // ---------------------------- Mỗi khung ----------------------------
        public override void Update()
        {
            float dt = Time.deltaTime;
            _t += dt;
            float k = 1f - Mathf.Exp(-dt * 10f);
            _plateGroup.alpha = Mathf.MoveTowards(_plateGroup.alpha, StageTab ? 1f : 0f, dt * 5f);
            _plateGroup.blocksRaycasts = _plateGroup.interactable = StageTab;
            _stage.ShowCharacter = StageTab;
            // Trang chủ chỉ có nhân vật đang dùng: không có mũi tên đổi nhân vật
            if (_arrowL.Rect.gameObject.activeSelf != (_tab == 0)) { _arrowL.Rect.gameObject.SetActive(_tab == 0); _arrowR.Rect.gameObject.SetActive(_tab == 0); }
            if (Hand != null) Hand.PreviewAllowed = _tab == HomeTab;   // mục Nhân vật: góc phải là lưới nhân vật
            UpdateRoster(dt);   // các mục khác bảng nội dung chiếm chỗ góc phải → ẩn khung camera
            _stage.Tick(dt);
            LayoutBackdrop();
            ApplyLayout(k);
            for (int i = 0; i < _navKids.Count; i++)
            {
                var rt = _navKids[i].Rect;
                float x = (i == _tab ? NavX + 16f : NavX) + NavNudge(i); // mục đang chọn nhô ra một chút
                rt.anchoredPosition = new Vector2(Mathf.Lerp(rt.anchoredPosition.x, x, k), rt.anchoredPosition.y);
            }
            _tabFade = Mathf.Min(1f, _tabFade + dt * 5f);
            _tabGroups[_tab].alpha = Mathf.Clamp01(_tabFade);

            UpdateHandCursor();
            RefreshControlButtons();
            _playBtn.localScale = Vector3.one * (1f + Mathf.Sin(_t * 3f) * 0.015f);
        }

        public override void Dispose()
        {
            _stage.Dispose();
            base.Dispose();
        }

        public static string FormatLeaderboard(List<RunRecord> records, int max)
        {
            if (records.Count == 0) return $"<color=#{UIKit.Hex(Palette.Muted)}>Chưa có lượt chơi nào.</color>";
            var sb = new StringBuilder();
            for (int i = 0; i < Mathf.Min(max, records.Count); i++)
            {
                var r = records[i];
                string status = r.victory ? $"<color=#{UIKit.Hex(Palette.Good)}>{FormatTime(r.totalSeconds)}</color>" : $"<color=#{UIKit.Hex(Palette.Danger)}>thua</color>";
                sb.AppendLine($"{i + 1}. <b>{r.playerName}</b> — {status} · {r.score} điểm");
            }
            return sb.ToString();
        }

        public static string FormatTime(float s) => $"{(int)s / 60:00}:{(int)s % 60:00}";
    }

    // =====================================================================
    //  KẾT QUẢ
    // =====================================================================
    public class ResultScreen : ScreenBase
    {
        public ResultScreen(GameApp app, BattleSession s, RunRecord record, List<CharacterDef> unlocked = null, bool roomMatch = false) : base(app, "ResultScreen")
        {
            bool win = s.Phase == BattlePhase.Victory;
            var bg = UIKit.Image(Root, "Arena", new Color(0.7f, 0.7f, 0.7f), ArtLibrary.Arena(win ? 2 : 1));
            UIKit.Stretch(bg.rectTransform);

            var panel = UIKit.Panel(Root, "ResultPanel", new Color(0.06f, 0.07f, 0.13f, 0.94f));
            var pr = panel.rectTransform;
            UIKit.Place(pr, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1560, 900));
            UIKit.Frame(panel.transform, new Color(1f, 0.8f, 0.4f, 0.8f), 2.5f);

            var title = UIKit.Label(pr, win ? "CHIẾN THẮNG!" : "THẤT BẠI...", 80, win ? Palette.Gold : Palette.Danger, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -26), new Vector2(1400, 100), new Vector2(0.5f, 1f));
            var sub = UIKit.Label(pr,
                win ? $"{App.PlayerName} đã hạ gục cả {s.Bosses.Count} boss của bộ đề \"{App.QuestionSet.title}\"."
                    : $"{App.PlayerName} gục ngã trước {s.Boss.name}. Luyện thêm và thử lại nhé!",
                27, Palette.Text, TextAnchor.MiddleCenter);
            UIKit.Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -126), new Vector2(1400, 44), new Vector2(0.5f, 1f));

            // ---- Cột trái: sao từng phòng + chỉ số ----
            var left = UIKit.Image(pr, "Stats", new Color(1f, 1f, 1f, 0.05f), UIKit.Rounded);
            UIKit.Place(left.rectTransform, new Vector2(0f, 1f), new Vector2(50, -190), new Vector2(700, 560), new Vector2(0f, 1f));
            left.raycastTarget = false;
            var lt = left.rectTransform;
            for (int i = 0; i < s.Bosses.Count; i++)
            {
                float y = -24 - i * 52;
                bool done = i < s.BossStars.Count;
                var name = UIKit.Label(lt, $"Phòng {i + 1} · {s.Bosses[i].name}", 22, done ? Palette.Text : Palette.Muted, TextAnchor.MiddleLeft, FontStyle.Bold);
                UIKit.Place(name.rectTransform, new Vector2(0f, 1f), new Vector2(28, y), new Vector2(460, 44), new Vector2(0f, 1f));
                for (int k = 0; k < 3; k++)
                {
                    var st = UIKit.Image(lt, "Star", done && k < s.BossStars[i] ? Palette.Gold : new Color(1f, 1f, 1f, 0.14f), UiIcons.Star);
                    UIKit.Place(st.rectTransform, new Vector2(0f, 1f), new Vector2(520 + k * 50, y - 2), new Vector2(42, 42), new Vector2(0f, 1f));
                    st.raycastTarget = false;
                }
            }
            float accuracy = s.Casts > 0 ? 100f * s.SuccessfulCasts / s.Casts : 0f;
            int rank = 1;
            foreach (var r in Leaderboard.Load()) if (Leaderboard.Compare(r, record) < 0) rank++;
            string gold = UIKit.Hex(Palette.Gold);
            var stats = UIKit.Label(lt,
                $"Điểm: <b><color=#{gold}>{s.Score}</color></b>   ·   Xếp hạng: <b>#{rank}</b>\n" +
                $"Thời gian: <b>{MenuScreen.FormatTime(s.TotalSeconds)}</b>\n" +
                $"Câu trả lời đúng: <b>{s.QuestionsCleared}</b> / {s.QuestionsAnswered}\n" +
                $"Độ chính xác nét vẽ: <b>{accuracy:0}%</b> ({s.SuccessfulCasts}/{s.Casts})\n" +
                $"Chí mạng: <b>{s.Crits}</b>  ·  Phản ứng: <b>{s.Reactions}</b>  ·  Chuỗi dài nhất: <b>{s.MaxCombo}</b>\n" +
                $"Sao trận này: <b><color=#{gold}>{s.TotalStars}</color></b>  ·  Sao tích luỹ: <b>{Progress.TotalStars}</b>",
                25, Palette.Text, TextAnchor.UpperLeft);
            stats.lineSpacing = 1.25f;
            float statsY = -40 - s.Bosses.Count * 52;
            UIKit.Place(stats.rectTransform, new Vector2(0f, 1f), new Vector2(28, statsY), new Vector2(650, 260), new Vector2(0f, 1f));
            if (unlocked != null && unlocked.Count > 0)
            {
                var names = new List<string>();
                foreach (var c in unlocked) names.Add(c.name);
                var un = UIKit.Label(lt, $"MỞ KHOÁ NHÂN VẬT MỚI: {string.Join(", ", names)}!", 25, new Color(0.55f, 1f, 0.7f), TextAnchor.MiddleLeft, FontStyle.Bold);
                UIKit.Place(un.rectTransform, new Vector2(0f, 0f), new Vector2(28, 16), new Vector2(650, 40), new Vector2(0f, 0f));
            }

            // ---- Cột phải: câu cần ôn lại ----
            var right = UIKit.Image(pr, "Review", new Color(1f, 1f, 1f, 0.05f), UIKit.Rounded);
            UIKit.Place(right.rectTransform, new Vector2(1f, 1f), new Vector2(-50, -190), new Vector2(710, 560), new Vector2(1f, 1f));
            right.raycastTarget = false;
            var rt = right.rectTransform;
            var head = UIKit.Label(rt, "CÂU CẦN ÔN LẠI", 26, Palette.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(head.rectTransform, new Vector2(0f, 1f), new Vector2(28, -16), new Vector2(660, 40), new Vector2(0f, 1f));
            var sb = new StringBuilder();
            const int maxShow = 6;
            if (s.Mistakes.Count == 0) sb.Append("Không sai câu nào. Tuyệt vời!");
            for (int i = 0; i < s.Mistakes.Count && i < maxShow; i++)
            {
                var q = s.Mistakes[i];
                string prompt = q.prompt.Replace("\n", " ");
                if (prompt.Length > 80) prompt = prompt.Substring(0, 77) + "...";
                string ans = q.IsChoice && q.options != null && q.answer < q.options.Length ? $"{q.AnswerLetter}. {q.options[q.answer]}" : q.AnswerText;
                sb.Append($"<b>{i + 1}.</b> {prompt}\n    <color=#8CF0A8>Đáp án: <b>{ans}</b></color>\n");
            }
            if (s.Mistakes.Count > maxShow) sb.Append($"<color=#A6A1CC>... và {s.Mistakes.Count - maxShow} câu khác</color>");
            var list = UIKit.Label(rt, sb.ToString(), 21, Palette.Text, TextAnchor.UpperLeft);
            list.lineSpacing = 1.1f;
            list.verticalOverflow = VerticalWrapMode.Truncate;
            UIKit.Place(list.rectTransform, new Vector2(0f, 1f), new Vector2(28, -66), new Vector2(656, 480), new Vector2(0f, 1f));

            var buttons = UIKit.Node("Buttons", pr).GetComponent<RectTransform>();
            UIKit.Place(buttons, new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(760, 90), new Vector2(0.5f, 0f));
            UIKit.HRow(buttons.gameObject, 24);
            if (roomMatch)
            {
                // Trận của phòng học: không chơi lại riêng, quay về phòng xem bảng xếp hạng cả lớp
                UIKit.Button(buttons, "Về phòng học · xem hạng cả lớp", App.ShowWaitRoom, new Color(0.2f, 0.6f, 0.4f));
            }
            else
            {
                UIKit.Button(buttons, "Menu", App.ShowMenu, Palette.PanelLight);
                UIKit.Button(buttons, "Chơi lại (xáo đề mới)", App.StartBattle, new Color(0.85f, 0.45f, 0.15f));
            }

            AddHandCursor(new Vector2(36, 40));
        }

        public override void Update() => UpdateHandCursor();
    }

    /// <summary>Logo phập phồng rất nhẹ cho sống động.</summary>
    public class LogoBreath : MonoBehaviour
    {
        void Update() => transform.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 1.6f) * 0.012f);
    }

    /// <summary>Giữ ô tên trên sảnh khớp với App.PlayerName (tên có thể đổi sau khi tải hồ sơ tài khoản từ máy chủ).</summary>
    public class NameSync : MonoBehaviour
    {
        GameApp _app; InputField _input; float _next;
        public void Init(GameApp app, InputField input) { _app = app; _input = input; }
        void Update()
        {
            if (_app == null || _input == null || _input.isFocused || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.5f;
            if (_input.text != _app.PlayerName) _input.SetTextWithoutNotify(_app.PlayerName);
        }
    }
}
