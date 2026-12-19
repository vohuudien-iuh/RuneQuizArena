using RuneMathMage.AI;
using RuneMathMage.Battle;
using RuneMathMage.Data;
using RuneMathMage.Room;
using RuneMathMage.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace RuneMathMage.Core
{
    /// <summary>
    /// Điểm vào của game. Tự khởi tạo khi nhấn Play ở bất kỳ scene nào (không cần kéo thả gì trong Editor),
    /// dựng Canvas + EventSystem và điều hướng giữa các màn hình.
    /// </summary>
    public class GameApp : MonoBehaviour
    {
        public static GameApp Instance { get; private set; }

        public Transform UIRoot { get; private set; }
        public QuestionSet QuestionSet { get; set; }
        public string PlayerName { get; set; } = "Pháp sư";
        public IGlyphRecognizer Recognizer { get; private set; }
        /// <summary>Bộ giả lập nếu ĐANG được dùng (null khi đang chạy CNN thật).</summary>
        public SimulatedRecognizer Simulated => Recognizer as SimulatedRecognizer;
        public bool HasCnn => RecognizerFactory.Cnn != null;
        public bool UsingCnn => Recognizer is InferenceRecognizer;
        /// <summary>Cách trả lời đang chọn (lưu lại giữa các lần mở game).</summary>
        public ControlMode Control { get; private set; } = ControlMode.Mouse;
        /// <summary>Đang điều khiển bằng tay: giữ nguyên khi chuyển giữa các màn. Bật = chế độ Tay; tắt từ chế độ Tay = về Vẽ chuột.</summary>
        public bool HandMode
        {
            get => Control == ControlMode.Hand;
            set { if (value) SetControl(ControlMode.Hand); else if (Control == ControlMode.Hand) SetControl(ControlMode.Mouse); }
        }

        const string ArKey = "rmm_ar";
        bool _arPref;
        /// <summary>Chơi ở chế độ AR (chỉ có tác dụng trên điện thoại).</summary>
        public bool ArMode
        {
            get => IsMobile && _arPref;
            set { _arPref = value; PlayerPrefs.SetInt(ArKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public void SetControl(ControlMode mode)
        {
            if (Control == mode) return;
            Control = mode;
            PlayerPrefs.SetInt(ControlKey, (int)mode);
            PlayerPrefs.Save();
        }

        public static string ControlName(ControlMode m) => m switch
        {
            ControlMode.Click => "Bấm chọn",
            ControlMode.Hand => IsMobile ? "Vẽ qua camera" : "Vẽ bằng tay",
            _ => IsMobile ? "Vẽ bằng ngón tay" : "Vẽ bằng chuột",
        };

        /// <summary>Nhãn kèm phím tắt "(Esc)" trên máy tính; điện thoại không có bàn phím nên bỏ phần phím.</summary>
        public static string Key(string label, string key) => IsMobile ? label : $"{label} ({key})";
        /// <summary>Đang chạy trên điện thoại (Android/iOS).</summary>
        public static bool IsMobile => Application.isMobilePlatform;
        /// <summary>Vẽ bằng tay qua camera: máy tính (webcam) và app Android (camera trước). Web trên điện thoại thì không (quá chậm).</summary>
        public static bool HandSupported => !IsMobile || Application.platform == RuntimePlatform.Android;
        /// <summary>Các cách điều khiển có trên máy này.</summary>
        public static ControlMode[] AvailableModes => HandSupported
            ? new[] { ControlMode.Click, ControlMode.Mouse, ControlMode.Hand }
            : new[] { ControlMode.Click, ControlMode.Mouse };
        /// <summary>Lớp đang chọn từ ngân hàng câu hỏi; 0 = dùng bộ đề giáo viên.</summary>
        public int BankGrade { get; private set; }
        public string BankSubject { get; private set; } = QuestionBank.AllSubjects;
        /// <summary>Số boss của trận (1–7).</summary>
        public int BossCount { get; private set; } = GameConfig.DefaultBosses;
        /// <summary>Số câu trả lời đúng cần để thắng (máu boss tính theo số này). Chí mạng nhiều thì thắng sớm hơn.</summary>
        public int QuestionGoal { get; private set; } = GameConfig.DefaultQuestions;
        public string BankChapter { get; private set; } = QuestionBank.AllChapters;

        const string BankGradeKey = "rmm_bank_grade", BankSubjectKey = "rmm_bank_subject", BossCountKey = "rmm_boss_count", QuestionGoalKey = "rmm_question_goal", BankChapterKey = "rmm_bank_chapter", ControlKey = "rmm_control";

        public void SelectBank(int grade, string subject)
        {
            // Đổi lớp hoặc môn thì chương cũ không còn đúng
            string chapter = BankGrade > 0 && (grade != BankGrade || subject != BankSubject) ? QuestionBank.AllChapters : BankChapter;
            if (!QuestionBank.ChaptersOf(grade, subject).Contains(chapter)) chapter = QuestionBank.AllChapters;
            var set = QuestionBank.Build(grade, subject, chapter);
            if (set == null) return;
            BankGrade = grade; BankSubject = subject; BankChapter = chapter; QuestionSet = set;
            PlayerPrefs.SetString(BankChapterKey, chapter);
            PlayerPrefs.SetInt(BankGradeKey, grade);
            PlayerPrefs.SetString(BankSubjectKey, subject);
            PlayerPrefs.Save();
        }

        public void SetBankChapter(string chapter)
        {
            if (BankGrade == 0) return;
            BankChapter = chapter;
            SelectBank(BankGrade, BankSubject);
        }

        public void SetBossCount(int count)
        {
            BossCount = Mathf.Clamp(count, GameConfig.MinBosses, GameConfig.MaxBosses);
            QuestionGoal = GameConfig.ClampQuestions(QuestionGoal, BossCount); // mỗi boss ít nhất 2 câu
            PlayerPrefs.SetInt(BossCountKey, BossCount);
            PlayerPrefs.SetInt(QuestionGoalKey, QuestionGoal);
            PlayerPrefs.Save();
        }

        public void SetQuestionGoal(int questions)
        {
            QuestionGoal = GameConfig.ClampQuestions(questions, BossCount);
            PlayerPrefs.SetInt(QuestionGoalKey, QuestionGoal);
            PlayerPrefs.Save();
        }

        /// <summary>Quay lại bộ đề giáo viên (set = null: bộ đã lưu).</summary>
        public void UseTeacherSet(QuestionSet set = null)
        {
            BankGrade = 0; BankSubject = QuestionBank.AllSubjects; BankChapter = QuestionBank.AllChapters;
            QuestionSet = set ?? QuestionRepository.Load();
            PlayerPrefs.SetInt(BankGradeKey, 0);
            PlayerPrefs.SetString(BankSubjectKey, BankSubject);
            PlayerPrefs.Save();
        }

        /// <summary>Chuyển CNN thật ⇄ giả lập (để demo / so sánh).</summary>
        public void ToggleRecognizer()
        {
            if (UsingCnn) Recognizer = RecognizerFactory.Simulated;
            else if (HasCnn) Recognizer = RecognizerFactory.Cnn;
            Debug.Log($"[GameApp] Bộ nhận diện: {Recognizer.Name}");
        }

        ScreenBase _current;

        // ---------------- Phòng học ----------------
        /// <summary>Dịch vụ phòng: bản giả lập trên máy (thử giao diện) hoặc máy chủ thật (thư mục Server/, Docker + Render).</summary>
        public IRoomService Rooms => _rooms ??= MakeRoomService();
        IRoomService _rooms;
        const string RoomOnlineKey = "room_server_online", RoomUrlKey = "room_server_url";
        /// <summary>Đang dùng máy chủ thật (lưu lại cho lần mở game sau).</summary>
        public static bool RoomServerOnline => PlayerPrefs.GetInt(RoomOnlineKey, 0) == 1;
        public static string RoomServerUrl => PlayerPrefs.GetString(RoomUrlKey, CloudRoomService.DefaultUrl);

        IRoomService MakeRoomService()
        {
            if (!RoomServerOnline) return new MockRoomService();
            var cloud = new CloudRoomService(RoomServerUrl);
            cloud.Failed += msg => { if (UIRoot is RectTransform rt) RoomUI.Toast(rt, msg); };
            cloud.Announced += msg => { if (UIRoot is RectTransform rt) RoomUI.Toast(rt, "Thông báo của cô: " + msg, 7f); };
            return cloud;
        }

        /// <summary>Đổi giữa bản giả lập và máy chủ (màn Phòng học → nút Máy chủ).</summary>
        public void UseRoomServer(bool online, string url)
        {
            if (_rooms != null && _rooms.Room != null) _rooms.Leave();
            PlayerPrefs.SetInt(RoomOnlineKey, online ? 1 : 0);
            if (!string.IsNullOrWhiteSpace(url)) PlayerPrefs.SetString(RoomUrlKey, url.Trim().TrimEnd('/'));
            PlayerPrefs.Save();
            _rooms = null;
        }

        /// <summary>Link mời vào phòng (trang /j/123456 của máy chủ).</summary>
        public string RoomLink(string code) => (Rooms is CloudRoomService c ? c.BaseUrl : CloudRoomService.DefaultUrl) + "/j/" + code;
        BattleSession _roomSession;
        float _reportTimer;
        /// <summary>Học sinh đang đánh trận của phòng học.</summary>
        public bool InRoomMatch => _roomSession != null && Rooms.Room != null && !Rooms.IsHost;
        /// <summary>Học sinh đang ở trong một phòng (chờ / đã đánh xong).</summary>
        public bool InStudentRoom => Rooms.Room != null && !Rooms.IsHost;
        /// <summary>Đang ở màn đánh trận (trận thường, phòng học hay chơi thử).</summary>
        public bool InBattle => _current is BattleScreen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<GameApp>() != null) return;
            new GameObject("RuneMathMage").AddComponent<GameApp>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Application.targetFrameRate = 60;
            if (IsMobile)
            {
                Screen.sleepTimeout = SleepTimeout.NeverSleep; // không tắt màn hình khi đang nghĩ đáp án
                Screen.orientation = ScreenOrientation.LandscapeLeft;
                Screen.autorotateToPortrait = Screen.autorotateToPortraitUpsideDown = false;
                Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = true;
                Screen.orientation = ScreenOrientation.AutoRotation;
            }

            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Palette.Bg;
            }

            BuildEventSystem();
            BuildCanvas();

            QuestionSet = QuestionRepository.Load();
            BossCount = Mathf.Clamp(PlayerPrefs.GetInt(BossCountKey, GameConfig.DefaultBosses), GameConfig.MinBosses, GameConfig.MaxBosses);
            QuestionGoal = GameConfig.ClampQuestions(PlayerPrefs.GetInt(QuestionGoalKey, GameConfig.DefaultQuestions), BossCount);
            Control = (ControlMode)Mathf.Clamp(PlayerPrefs.GetInt(ControlKey, (int)ControlMode.Mouse), 0, 2);
            if (!HandSupported && Control == ControlMode.Hand) Control = ControlMode.Mouse;
            _arPref = PlayerPrefs.GetInt(ArKey, 0) == 1;
            BankChapter = PlayerPrefs.GetString(BankChapterKey, QuestionBank.AllChapters);
            int savedGrade = PlayerPrefs.GetInt(BankGradeKey, 0);
            if (savedGrade > 0) SelectBank(savedGrade, PlayerPrefs.GetString(BankSubjectKey, QuestionBank.AllSubjects));
            Recognizer = RecognizerFactory.Create();
            Debug.Log($"[GameApp] Bộ nhận diện: {Recognizer.Name}");

            // Chưa đăng nhập → màn Đăng nhập toàn màn hình trước (app, link game, link phòng). Có nút Chơi không cần tài khoản.
            // Xong (đăng nhập / khách / X): vào phòng trong link nếu mở bằng link phòng, không thì vào sảnh.
            // Đang đăng nhập: lấy tên tài khoản đã lưu ngay (trước đây sảnh hiện "Pháp sư" tới khi bấm vào hồ sơ)
            if (Account.LoggedIn && Account.DisplayName.Length > 0 && (string.IsNullOrEmpty(PlayerName) || PlayerName == "Pháp sư"))
                PlayerName = Account.DisplayName;
            if (Account.LoggedIn) ShowMenu();
            else Show(new LoginScreen(this, AfterLogin));
            Application.deepLinkActivated += OnDeepLink;
            if (!string.IsNullOrEmpty(Application.absoluteURL)) OnDeepLink(Application.absoluteURL);   // game mở lần đầu bằng link
        }

        void AfterLogin()
        {
            if (_startJoinCode != null && !InRoomMatch && Rooms.Room == null) ShowJoinRoom(null, _startJoinCode);
            else ShowMenu();
        }

        string _startJoinCode;   // mã phòng trong link lúc mở game

        /// <summary>Đăng xuất (hoặc khách bấm Đăng nhập) trong Cài đặt → về màn Đăng nhập toàn màn hình.</summary>
        public void ShowLogin()
        {
            _startJoinCode = null;
            Show(new LoginScreen(this, AfterLogin));
        }

        void BuildEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem));
            var module = es.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
            DontDestroyOnLoad(es);
        }

        void BuildCanvas()
        {
            var go = new GameObject("UICanvas", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            // Điện thoại màn dài (20:9): giữ trọn khung 1920×1080 trong màn hình, phần dư thành lề hai bên
            if (IsMobile) scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            go.AddComponent<GraphicRaycaster>();

            // Không đặt nền đặc ở đây: màn chơi cần nhìn xuyên xuống thế giới 3D; mỗi màn menu tự vẽ nền riêng.
            UIRoot = go.transform;
        }

        // ---------------- Điều hướng ----------------
        void Show(ScreenBase screen)
        {
            _current?.Dispose();
            _current = screen;
            // Nhạc nền: phát ở sảnh và các màn phòng học, vào trận thì nhỏ dần rồi dừng
            if (screen is BattleScreen) Audio.Music.Stop(); else Audio.Music.PlayLobby();
        }

        public void ShowMenu()
        {
            // Học sinh bỏ trận giữa chừng: vẫn ở lại phòng, giữ điểm đang có
            if (InRoomMatch)
            {
                Rooms.ReportQuit();
                _roomSession = null;
                ShowWaitRoom();
                return;
            }
            _roomSession = null;
            // Giáo viên chơi thử câu hỏi của phòng xong → về lại phòng đó
            if (_trialRoom != null)
            {
                var room = _trialRoom;
                QuestionSet = _trialPrev ?? QuestionSet;
                _trialRoom = null; _trialPrev = null; _trialSet = null;
                ShowRoomDetail(room, RoomTab.Questions);
                return;
            }
            Show(new MenuScreen(this));
        }

        /// <summary>Màn có gõ chữ: tạm tắt camera cho đỡ nặng máy, về trang chủ sẽ tự bật lại nếu đang dùng tay.</summary>
        void StopHand() => GetComponent<Hand.BlazeHandTracker>()?.StopTracking();

        /// <summary>Phòng học giờ là một mục trong khung sảnh (như Hướng dẫn, Cài đặt): mở sảnh ở mục đó.</summary>
        public void ShowRoomHub() { MenuScreen.OpenTab(2); ShowMenu(); AutoFindServer(); }

        float _lastAutoFind = -999f;
        /// <summary>Tự tìm máy chủ: đọc địa chỉ mới nhất trên Adafruit IO, gọi thử /health, được thì chuyển sang máy chủ đó.
        /// report(lỗi) — null là đã nối (hoặc không cần đổi).</summary>
        public void AutoFindServer(System.Action<string> report = null, bool force = false)
        {
            if (!force && Time.unscaledTime - _lastAutoFind < 20f) return;
            _lastAutoFind = Time.unscaledTime;
            string user = CloudRoomService.AioUser;
            if (user.Length == 0) { report?.Invoke("Chưa nhập tài khoản Adafruit IO."); return; }
            CloudRoomService.FindServer(user, (url, err) =>
            {
                if (url == null) { report?.Invoke(err); return; }
                CloudRoomService.Ping(url, (ok, msg) =>
                {
                    if (!ok) { report?.Invoke("Máy chủ " + url + " chưa bật. " + msg); return; }
                    if (RoomServerOnline && RoomServerUrl == url) { report?.Invoke(null); return; }
                    if (_rooms != null && _rooms.Room != null) { report?.Invoke("Đang ở trong phòng, chưa đổi máy chủ."); return; }
                    UseRoomServer(true, url);
                    if (UIRoot is RectTransform rt) RoomUI.Toast(rt, "Đã nối máy chủ phòng học qua Internet", 4f);
                    if (_current is RoomHubScreen) Show(new RoomHubScreen(this));
                    report?.Invoke(null);
                });
            });
        }
        /// <summary>Giáo viên: danh sách phòng của tôi.</summary>
        public void ShowMyRooms() { StopHand(); if (Rooms.IsHost) Rooms.StopHosting(); Show(new MyRoomsScreen(this)); }
        /// <summary>Soạn câu hỏi: bước 2 khi tạo phòng (set = null → bộ trống) hoặc sửa câu hỏi của phòng.</summary>
        public void ShowRoomEditor(QuestionSet set, EditorMode mode, RoomInfo room = null) { StopHand(); Show(new RoomEditorScreen(this, set, mode, room)); }
        /// <summary>Tạo phòng — bước 3: cài đặt.</summary>
        public void ShowRoomSetup(QuestionSet set) { StopHand(); Show(new RoomSetupScreen(this, set)); }
        /// <summary>Giáo viên: chi tiết một phòng (tab = null → giữ tab đang xem).</summary>
        public void ShowRoomDetail(RoomInfo room, RoomTab? tab = null, string toast = null) { StopHand(); Show(new RoomDetailScreen(this, room, tab, toast)); }
        public void ShowJoinRoom(string error = null, string code = null) { StopHand(); Show(new JoinRoomScreen(this, error, code)); }

        /// <summary>
        /// Mở game từ link mời: runemathmage://join/123456?server=https://... (nút "Mở game" trên trang /j/123456 của máy chủ).
        /// Có địa chỉ máy chủ thì tự chuyển sang máy chủ đó, rồi mở màn Vào phòng với mã điền sẵn.
        /// </summary>
        void OnDeepLink(string url)
        {
            if (string.IsNullOrEmpty(url)) return;
            var m = System.Text.RegularExpressions.Regex.Match(url, @"join/(\d{6})");
            if (!m.Success) return;
            if (InRoomMatch) return;   // đang đánh trận phòng học: không cắt ngang
            string server = null;
            int q = url.IndexOf("server=", System.StringComparison.Ordinal);
            if (q >= 0)
            {
                server = UnityEngine.Networking.UnityWebRequest.UnEscapeURL(url.Substring(q + 7).Split('&')[0]);
                if (!(server.StartsWith("https://") || server.StartsWith("http://"))) server = null;
            }
            if (server != null && (!RoomServerOnline || RoomServerUrl != server.TrimEnd('/'))) UseRoomServer(true, server);
            _startJoinCode = m.Groups[1].Value;
            if (_current is LoginScreen) return;   // đang ở màn Đăng nhập: đăng nhập / chọn khách xong mới vào phòng
            ShowJoinRoom(null, m.Groups[1].Value);
        }

        RoomInfo _trialRoom;
        QuestionSet _trialPrev, _trialSet;

        /// <summary>Giáo viên chơi thử câu hỏi của phòng (không đổi bộ luyện tập đang dùng, không tính vào phòng).</summary>
        public void StartTrial(QuestionSet set, RoomInfo room)
        {
            if (_trialRoom == null) _trialPrev = QuestionSet;
            _trialRoom = room; _trialSet = set;
            QuestionSet = set;
            var bosses = GameConfig.CreateBosses(room.bossCount, room.questionGoal);
            Show(new BattleScreen(this, new BattleSession(bosses, set.ForPlay(), shuffle: set.shuffleQuestions)));
        }
        public void ShowWaitRoom() { _roomSession = null; Show(new WaitRoomScreen(this)); }

        /// <summary>Học sinh: giáo viên đã bấm Bắt đầu → vào trận với bộ đề và độ dài trận của phòng.</summary>
        public void StartRoomBattle()
        {
            var room = Rooms.Room;
            if (room == null || Rooms.IsHost) return;
            QuestionSet = room.set;
            var bosses = GameConfig.CreateBosses(room.bossCount, room.questionGoal);
            _roomSession = new BattleSession(bosses, room.set.ForPlay(), shuffle: room.set.shuffleQuestions);
            _reportTimer = 0f;
            Show(new BattleScreen(this, _roomSession));
        }

        public void StartBattle()
        {
            if (_trialRoom != null) { StartTrial(_trialSet, _trialRoom); return; }   // "Chơi lại" khi đang chơi thử
            if (BankGrade > 0) SelectBank(BankGrade, BankSubject); // nạp lại bộ câu theo lựa chọn hiện tại
            var bosses = GameConfig.CreateBosses(BossCount, QuestionGoal);
            // Câu trong ngân hàng dài hơn phép tính ngắn: gấp đôi thời gian để học sinh kịp đọc
            if (BankGrade > 0) foreach (var b in bosses) b.secondsPerQuestion *= 2f;
            // Câu hỏi được xáo và bốc lần lượt trong trận cho tới khi hạ hết boss
            Show(new BattleScreen(this, new BattleSession(bosses, QuestionSet.ForPlay(), shuffle: QuestionSet.shuffleQuestions)));
        }

        public void ShowResult(BattleSession session)
        {
            bool roomMatch = InRoomMatch && session == _roomSession;
            if (roomMatch) Rooms.ReportFinished(session);
            else if (_trialRoom == null) PlayStats.ReportResult(this, session, QuestionSet?.title);   // trận thường → dashboard
            _roomSession = null;
            var record = session.ToRecord(PlayerName, QuestionSet.title);
            Leaderboard.Add(record);
            var unlocked = Progress.AddStars(session.TotalStars); // sao từng phòng cộng dồn để mở khoá nhân vật
            Show(new ResultScreen(this, session, record, unlocked, roomMatch));
        }

        void Update()
        {
            Rooms.Tick(Time.unscaledDeltaTime);
            Account.Tick(this);   // đang đăng nhập: lưu sao / nhân vật / tên lên tài khoản
            PlayStats.Tick(this); // báo máy chủ đang mở game (đếm online, nhật ký trên dashboard)
            if (InRoomMatch && (_reportTimer -= Time.unscaledDeltaTime) <= 0f)
            {
                _reportTimer = 1f;   // gửi tiến độ mỗi giây cho bảng điểm của giáo viên
                Rooms.ReportProgress(_roomSession);
            }
            _current?.Update();
        }
    }

    /// <summary>Cách người chơi trả lời: bấm nút chọn đáp án/ấn chú, vẽ bằng chuột, hoặc vẽ bằng tay qua webcam.</summary>
    public enum ControlMode { Click = 0, Mouse = 1, Hand = 2 }

    /// <summary>Màn hình cơ sở: mỗi màn sở hữu một GameObject gốc và tự huỷ khi chuyển màn.</summary>
    public abstract class ScreenBase
    {
        protected readonly GameApp App;
        protected readonly RectTransform Root;
        protected HandControl Hand;

        protected ScreenBase(GameApp app, string name)
        {
            App = app;
            Root = UIKit.Stretch(UIKit.Node(name, app.UIRoot).GetComponent<RectTransform>());
        }

        public virtual void Update() { }

        /// <summary>Con trỏ bàn tay cho màn không có bảng vẽ. Gọi ở CUỐI hàm dựng để khung camera nằm trên các phần khác.</summary>
        protected void AddHandCursor(Vector2 previewPos) => Hand = new HandControl(App, Root, previewPos);
        protected void AddHandCursor(Vector2 previewPos, Vector2 anchor) => Hand = new HandControl(App, Root, previewPos, anchor);

        /// <summary>Gọi mỗi khung: phím F bật/tắt tay (trừ khi đang gõ chữ) và cập nhật con trỏ.</summary>
        protected void UpdateHandCursor()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            var focused = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            bool typing = focused != null && focused.GetComponent<InputField>() != null;
            if (kb != null && !typing && !GameApp.IsMobile && kb.fKey.wasPressedThisFrame) Hand.Toggle();
            Hand.Update(Time.deltaTime);
        }

        /// <summary>Đổi cách điều khiển và bật/tắt webcam cho khớp.</summary>
        protected static void ApplyControl(GameApp app, HandControl hand, ControlMode mode)
        {
            // Điện thoại: camera trước (vẽ bằng tay) và AR (camera sau) không chạy cùng lúc → chọn vẽ bằng tay thì tắt AR
            if (mode == ControlMode.Hand && app.ArMode) app.ArMode = false;
            app.SetControl(mode);
            if (hand != null && hand.Enabled != (mode == ControlMode.Hand)) hand.Toggle();
        }

        public virtual void Dispose()
        {
            Hand?.Dispose();
            if (Root != null) Object.Destroy(Root.gameObject);
        }
    }
}
