using System;
using System.Collections.Generic;
using System.Text;
using RuneMathMage.Battle;
using RuneMathMage.Data;
using UnityEngine;
using UnityEngine.Networking;

namespace RuneMathMage.Room
{
    // =====================================================================
    //  PHÒNG HỌC QUA MÁY CHỦ THẬT (thư mục Server/: FastAPI chạy trong Docker, đặt trên Render).
    //  Cùng giao diện IRoomService với bản giả lập nên các màn hình giữ nguyên.
    //   · Lệnh gửi lên theo hàng đợi, lần lượt từng cái (giữ đúng thứ tự: bắt đầu lượt → tiến độ → nộp bài).
    //   · Cứ ~1,5 giây hỏi lại máy chủ để cập nhật phòng (ai vào, ai làm tới đâu, cô đã bấm bắt đầu chưa).
    //   · Thao tác của mình hiện ngay trên máy (đoán trước), máy chủ trả về thì ghi đè cho đúng.
    //   · Giờ giấc tính theo đồng hồ máy chủ, đổi sang giờ máy mình bằng độ lệch (nowMs).
    // =====================================================================
    public class CloudRoomService : IRoomService
    {
        public const string DefaultUrl = "http://127.0.0.1:8000";
        /// <summary>Tài khoản Adafruit IO của nhóm: máy chủ đăng địa chỉ công khai (Cloudflare Tunnel) lên feed
        /// "rune-server-url" của tài khoản này, game đọc để tự tìm máy chủ. Để trống = chưa dùng.</summary>
        public const string DefaultAioUser = "";
        const string AioUserKey = "room_aio_user", UrlFeed = "rune-server-url";
        public static string AioUser
        {
            get => PlayerPrefs.GetString(AioUserKey, DefaultAioUser).Trim();
            set { PlayerPrefs.SetString(AioUserKey, (value ?? "").Trim()); PlayerPrefs.Save(); }
        }
        const string TeacherKeyPref = "room_teacher_key", TokenPrefix = "room_token_";
        const float PollRoom = 1.5f, PollList = 5f;

        public string BaseUrl { get; }
        public bool IsOnline => true;
        /// <summary>Lỗi kết nối gần nhất (null = đang ổn).</summary>
        public string LastError { get; private set; }

        readonly List<RoomInfo> _rooms = new List<RoomInfo>();
        public IReadOnlyList<RoomInfo> MyRooms { get { _listWanted = Time.unscaledTime; if (!_listLoaded) _pollListIn = Mathf.Min(_pollListIn, 0f); return _rooms; } }
        public RoomInfo Room { get; private set; }
        public bool IsHost { get; private set; }
        public RoomPlayer Me { get; private set; }
        public event Action Changed;
        public event Action<string> Closed;
        /// <summary>Báo lỗi cho người dùng (GameApp hiện thành thông báo nhỏ).</summary>
        public event Action<string> Failed;
        /// <summary>Thông báo cô gõ trên dashboard Adafruit IO (máy chủ chuyển xuống kèm dữ liệu phòng).</summary>
        public event Action<string> Announced;
        long _lastAnnounceMs;

        string _playerId, _token;
        bool _listLoaded, _listFull;
        float _listWanted = -100f, _pollListIn, _pollRoomIn;
        int _failStreak;

        public int OpenCount { get { int n = 0; foreach (var r in _rooms) if (!r.IsClosed) n++; return n; } }

        public CloudRoomService(string baseUrl)
        {
            BaseUrl = (string.IsNullOrWhiteSpace(baseUrl) ? DefaultUrl : baseUrl.Trim()).TrimEnd('/');
        }

        internal static string TeacherKey
        {
            get
            {
                string k = PlayerPrefs.GetString(TeacherKeyPref, "");
                if (k.Length < 16)
                {
                    k = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N").Substring(0, 8);
                    PlayerPrefs.SetString(TeacherKeyPref, k);
                    PlayerPrefs.Save();
                }
                return k;
            }
        }

        // ================================================================ hàng đợi gửi lên máy chủ
        class Req
        {
            public string method, path, body;
            public bool teacher, isAction;
            public string token;                          // khoá học sinh lúc xếp hàng (rời phòng xong vẫn gửi đúng khoá)
            public float timeout = 20f;
            public int retries;
            public int seq;
            public Action<string> ok;
            public Action<long, string, string> fail;   // (mã HTTP, mã lỗi, câu báo)
            public UnityWebRequest web;
        }

        readonly List<Req> _queue = new List<Req>();
        Req _busy;
        int _seq, _lastActionSeq;

        void Send(string method, string path, object body, bool teacher, Action<string> ok, Action<long, string, string> fail = null,
                  bool action = true, float timeout = 20f, int retries = 2)
        {
            var r = new Req
            {
                method = method, path = path, body = body == null ? null : body as string ?? JsonUtility.ToJson(body),
                teacher = teacher, token = teacher ? null : _token, isAction = action, timeout = timeout, retries = retries,
                seq = ++_seq, ok = ok, fail = fail,
            };
            if (action) _lastActionSeq = r.seq;
            _queue.Add(r);
        }

        bool Queued(string path)
        {
            if (_busy != null && _busy.path == path) return true;
            foreach (var q in _queue) if (q.path == path) return true;
            return false;
        }

        void Pump()
        {
            if (_busy != null)
            {
                var w = _busy.web;
                if (!w.isDone) return;
                var r = _busy; _busy = null;
                long status = w.responseCode;
                string text = w.downloadHandler?.text ?? "";
                bool netError = w.result == UnityWebRequest.Result.ConnectionError || status == 0
                                || status == 502 || status == 503 || status == 504;   // Render đang khởi động
                w.Dispose();
                if (netError)
                {
                    if (r.retries-- > 0) { _queue.Insert(0, r); return; }
                    NetFailed();
                    r.fail?.Invoke(0, "Network", "Không kết nối được máy chủ.");
                    return;
                }
                if (_failStreak > 0) { _failStreak = 0; LastError = null; Changed?.Invoke(); }
                if (status >= 200 && status < 300)
                {
                    // Bỏ câu trả lời cũ nếu sau nó mình đã gửi thêm thao tác (lần trả lời sau sẽ đúng hơn)
                    if (r.seq >= _lastActionSeq || r.isAction) r.ok?.Invoke(text);
                }
                else
                {
                    var e = ParseError(text);
                    if (r.fail != null) r.fail(status, e.error, e.message);
                    else if (!string.IsNullOrEmpty(e.message)) Failed?.Invoke(e.message);
                }
            }
            if (_queue.Count == 0) return;
            var next = _queue[0]; _queue.RemoveAt(0);
            var web = new UnityWebRequest(BaseUrl + next.path, next.method) { downloadHandler = new DownloadHandlerBuffer(), timeout = Mathf.CeilToInt(next.timeout) };
            if (next.body != null)
            {
                web.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(next.body));
                web.SetRequestHeader("Content-Type", "application/json");
            }
            if (next.teacher) web.SetRequestHeader("X-Teacher-Key", TeacherKey);
            else if (!string.IsNullOrEmpty(next.token)) web.SetRequestHeader("X-Player-Token", next.token);
            next.web = web;
            _busy = next;
            web.SendWebRequest();
        }

        void NetFailed()
        {
            _failStreak++;
            if (_failStreak == 1 || LastError == null)
            {
                LastError = "Không kết nối được máy chủ. Kiểm tra mạng (máy chủ miễn phí có thể mất ~1 phút để thức dậy).";
                Failed?.Invoke(LastError);
                Changed?.Invoke();
            }
        }

        [Serializable] class ErrorDto { public string error = "", message = ""; }
        static ErrorDto ParseError(string text)
        {
            try { return JsonUtility.FromJson<ErrorDto>(text) ?? new ErrorDto(); } catch { return new ErrorDto(); }
        }

        // ================================================================ đọc phòng từ máy chủ
        [Serializable] class TimesDto { public long createdMs, closesAtMs, closedMs, lastActiveMs, nowMs; }
        [Serializable] class AnnounceDto { public string announce; public long announceMs; }
        const long AnnounceFreshMs = 10 * 60 * 1000;   // chỉ hiện thông báo gõ trong 10 phút gần đây

        static long Local(long ms, long serverNow) =>
            ms <= 0 ? 0 : DateTime.Now.Ticks + (ms - serverNow) * TimeSpan.TicksPerMillisecond;

        /// <summary>Ghi JSON phòng của máy chủ đè lên đối tượng đang có (giữ nguyên tham chiếu cho các màn hình).</summary>
        RoomInfo Apply(RoomInfo target, string json, long serverNow = 0)
        {
            target ??= new RoomInfo();
            JsonUtility.FromJsonOverwrite(json, target);   // trường nào máy chủ không gửi (vd. bộ đề) thì giữ nguyên
            var t = JsonUtility.FromJson<TimesDto>(json);
            long now = t.nowMs > 0 ? t.nowMs : serverNow;
            target.createdTicks = Local(t.createdMs, now);
            target.closesAtTicks = Local(t.closesAtMs, now);
            target.closedTicks = Local(t.closedMs, now);
            target.lastActiveTicks = Local(t.lastActiveMs, now);
            target.players ??= new List<RoomPlayer>();
            foreach (var p in target.players) p.mistakes ??= new List<string>();
            target.EnsureStats();
            if (target == Room && !IsHost) FindMe();
            if (target == Room) CheckAnnounce(json, now);
            return target;
        }

        void CheckAnnounce(string json, long serverNow)
        {
            var a = JsonUtility.FromJson<AnnounceDto>(json);
            if (a == null || a.announceMs <= _lastAnnounceMs) return;
            _lastAnnounceMs = a.announceMs;
            if (!string.IsNullOrWhiteSpace(a.announce) && serverNow - a.announceMs < AnnounceFreshMs)
                Announced?.Invoke(a.announce.Trim());
        }

        void FindMe()
        {
            Me = null;
            if (Room == null) return;
            foreach (var p in Room.players)
                if (p.id == _playerId) { p.isMe = true; Me = p; }
        }

        [Serializable] class NowDto { public long nowMs; }

        /// <summary>Danh sách phòng của cô: cập nhật từng phòng theo id, phòng mới thì thêm, phòng mất thì bỏ.</summary>
        void ApplyList(string json)
        {
            long now = JsonUtility.FromJson<NowDto>(json).nowMs;
            var items = SplitArray(json, "rooms");
            var keep = new List<RoomInfo>();
            bool missingSet = false;
            foreach (var item in items)
            {
                string id = JsonUtility.FromJson<IdDto>(item).id;
                var r = _rooms.Find(x => x.id == id);
                if (r == null && Room != null && Room.id == id) r = Room;
                r = Apply(r, item, now);
                if (r.set == null || r.set.questions == null || r.set.questions.Count == 0) missingSet = true;
                keep.Add(r);
            }
            _rooms.Clear();
            _rooms.AddRange(keep);
            _listLoaded = true;
            if (missingSet) _listFull = false;   // có phòng mới tạo từ máy khác → lần sau lấy kèm bộ đề
            Changed?.Invoke();
        }

        [Serializable] class IdDto { public string id; }

        /// <summary>Tách mảng JSON "key": [ {...}, {...} ] thành từng chuỗi object (JsonUtility không tự làm được).</summary>
        static List<string> SplitArray(string json, string key)
        {
            var list = new List<string>();
            int i = json.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
            if (i < 0) return list;
            i = json.IndexOf('[', i);
            if (i < 0) return list;
            int depth = 0, start = -1;
            bool str = false;
            for (i++; i < json.Length; i++)
            {
                char c = json[i];
                if (str) { if (c == '\\') i++; else if (c == '"') str = false; continue; }
                if (c == '"') str = true;
                else if (c == '{') { if (depth++ == 0) start = i; }
                else if (c == '}') { if (--depth == 0 && start >= 0) { list.Add(json.Substring(start, i - start + 1)); start = -1; } }
                else if (c == ']' && depth == 0) break;
            }
            return list;
        }

        // ================================================================ giáo viên
        [Serializable] class CreateDto
        {
            public QuestionSet set; public string title, teacher; public int kind, bossCount, questionGoal, days, attemptLimit;
        }

        public void Create(QuestionSet set, RoomSettings st, Action<RoomInfo, string> done)
        {
            int bosses = Mathf.Clamp(st.bossCount, GameConfig.MinBosses, GameConfig.MaxBosses);
            var body = new CreateDto
            {
                set = set, title = st.title?.Trim() ?? "", teacher = st.teacher?.Trim() ?? "", kind = (int)st.kind,
                bossCount = bosses, questionGoal = GameConfig.ClampQuestions(bosses * 3, bosses),
                days = Mathf.Max(1, st.days), attemptLimit = st.attemptLimit,
            };
            Send("POST", "/api/rooms", body, true,
                text => { var r = Apply(null, text); _rooms.Insert(0, r); done?.Invoke(r, null); Changed?.Invoke(); },
                (code, err, msg) => done?.Invoke(null, err == "Network" ? "Không kết nối được máy chủ. Thử lại sau ít phút nhé." : msg),
                timeout: 70f, retries: 1);
        }

        public void Host(RoomInfo room)
        {
            if (room == null) return;
            if (!IsHost && Room != null) Leave();
            Room = room; IsHost = true; Me = null;
            _pollRoomIn = 0f;
        }

        public void StopHosting()
        {
            if (!IsHost) return;
            Room = null; IsHost = false;
        }

        [Serializable] class LengthDto { public int bossCount, questionGoal; }
        [Serializable] class KickDto { public string playerId; }
        [Serializable] class DaysDto { public int days; }
        [Serializable] class SetDto { public QuestionSet set; }

        void RoomAction(RoomInfo r, string op, object body = null, string method = "POST")
        {
            if (r == null) return;
            Send(method, $"/api/rooms/{r.id}/{op}", body ?? "{}", true, text => { Apply(r, text); Changed?.Invoke(); });
        }

        public void SetLength(int bosses)
        {
            var r = Room;
            if (r == null || !r.IsLive || r.state != RoomState.Waiting) return;
            r.bossCount = Mathf.Clamp(bosses, GameConfig.MinBosses, GameConfig.MaxBosses);
            r.questionGoal = GameConfig.ClampQuestions(r.bossCount * 3, r.bossCount);
            RoomAction(r, "length", new LengthDto { bossCount = r.bossCount, questionGoal = r.questionGoal });
            Changed?.Invoke();
        }

        public void Kick(string playerId)
        {
            var r = Room;
            if (r == null || !IsHost || r.state != RoomState.Waiting) return;
            r.players.RemoveAll(p => p.id == playerId);
            RoomAction(r, "kick", new KickDto { playerId = playerId });
            Changed?.Invoke();
        }

        public void StartMatch()
        {
            var r = Room;
            if (r == null || !r.IsLive || r.state != RoomState.Waiting || r.ActiveCount == 0) return;
            r.state = RoomState.Playing; r.elapsed = 0f;
            r.players.RemoveAll(p => p.status == PlayerStatus.Left);
            foreach (var p in r.players) p.status = PlayerStatus.Playing;
            RoomAction(r, "start");
            Changed?.Invoke();
        }

        public void EndMatch()
        {
            var r = Room;
            if (r == null || r.state != RoomState.Playing || !r.IsLive) return;
            r.state = RoomState.Finished;
            foreach (var p in r.players) if (p.status == PlayerStatus.Playing) { p.status = PlayerStatus.Done; p.seconds = r.elapsed; }
            RoomAction(r, "end");
            Changed?.Invoke();
        }

        public void NewRound()
        {
            var r = Room;
            if (r == null || r.state != RoomState.Finished) return;
            r.state = RoomState.Waiting; r.round++;
            r.players.RemoveAll(p => p.status == PlayerStatus.Left);
            foreach (var p in r.players) Reset(p, PlayerStatus.Waiting);
            RoomAction(r, "new-round");
            Changed?.Invoke();
        }

        static void Reset(RoomPlayer p, PlayerStatus s)
        {
            p.status = s; p.score = 0; p.bossesDefeated = 0; p.answered = 0; p.correct = 0;
            p.victory = false; p.seconds = 0f; p.mistakes.Clear();
        }

        public void CloseRoom(RoomInfo r)
        {
            if (r == null || r.IsClosed) return;
            foreach (var p in r.players) if (p.status == PlayerStatus.Playing) { p.status = PlayerStatus.Done; p.seconds = r.elapsed; }
            r.state = RoomState.Closed;
            r.closedTicks = DateTime.Now.Ticks;
            RoomAction(r, "close");
            Changed?.Invoke();
        }

        public bool Reopen(RoomInfo r, int days, out string error)
        {
            error = null;
            if (r == null || !r.IsClosed) return false;
            if (OpenCount >= RoomInfo.MaxOpenRooms) { error = $"Đang mở {RoomInfo.MaxOpenRooms} phòng. Đóng bớt một phòng trước nhé."; return false; }
            r.closedTicks = 0;
            r.lastActiveTicks = DateTime.Now.Ticks;
            if (r.IsLive) { r.state = RoomState.Waiting; r.round++; r.players.Clear(); r.elapsed = 0f; }
            else { r.state = RoomState.Playing; r.closesAtTicks = DateTime.Now.AddDays(Mathf.Max(1, days)).Ticks; }
            RoomAction(r, "reopen", new DaysDto { days = Mathf.Max(1, days) });
            Changed?.Invoke();
            return true;
        }

        public void Extend(RoomInfo r, int days)
        {
            if (r == null || r.IsLive || r.IsClosed) return;
            var from = r.closesAtTicks > DateTime.Now.Ticks ? r.ClosesAt : DateTime.Now;
            r.closesAtTicks = from.AddDays(days).Ticks;
            RoomAction(r, "extend", new DaysDto { days = days });
            Changed?.Invoke();
        }

        public void Delete(RoomInfo r)
        {
            if (r == null) return;
            if (Room == r) { Room = null; IsHost = false; Me = null; }
            _rooms.Remove(r);
            Send("DELETE", $"/api/rooms/{r.id}", null, true, _ => { });
            Changed?.Invoke();
        }

        public bool UpdateQuestions(RoomInfo r, QuestionSet set)
        {
            if (r == null || set == null || r.HasResults) return false;
            r.set = set.Clone();
            r.set.title = r.title;
            r.qAsked = new int[0]; r.qWrong = new int[0];
            r.EnsureStats();
            RoomAction(r, "questions", new SetDto { set = r.set }, "PUT");
            Changed?.Invoke();
            return true;
        }

        // ================================================================ học sinh
        [Serializable] class JoinDto { public string code, name, token; }
        [Serializable] class JoinResult { public string roomId, playerId, token; }

        public void Join(string code, string name, Action<JoinError> done)
        {
            code = (code ?? "").Trim().Replace(" ", "");
            if (code.Length != 6 || !int.TryParse(code, out _)) { done?.Invoke(JoinError.BadCode); return; }
            name = string.IsNullOrWhiteSpace(name) ? "Pháp sư" : name.Trim();
            string saved = PlayerPrefs.GetString(TokenPrefix + code, "");
            Send("POST", "/api/join", new JoinDto { code = code, name = name, token = saved }, false, text =>
            {
                var res = JsonUtility.FromJson<JoinResult>(text);
                var roomJson = ExtractObject(text, "room");
                if (res == null || string.IsNullOrEmpty(res.token) || roomJson == null) { done?.Invoke(JoinError.Network); return; }
                if (IsHost) StopHosting();
                IsHost = false;
                _token = res.token; _playerId = res.playerId;
                PlayerPrefs.SetString(TokenPrefix + code, res.token);
                PlayerPrefs.Save();
                Room = new RoomInfo();
                Apply(Room, roomJson);
                FindMe();
                _pollRoomIn = PollRoom;
                done?.Invoke(JoinError.None);
                Changed?.Invoke();
            }, (status, err, msg) =>
            {
                done?.Invoke(Enum.TryParse(err, out JoinError je) ? je : JoinError.Network);
            }, timeout: 70f, retries: 1);
        }

        /// <summary>Lấy chuỗi object con "key": {...}.</summary>
        static string ExtractObject(string json, string key)
        {
            int i = json.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
            if (i < 0) return null;
            i = json.IndexOf('{', i);
            if (i < 0) return null;
            int depth = 0;
            bool str = false;
            for (int k = i; k < json.Length; k++)
            {
                char c = json[k];
                if (str) { if (c == '\\') k++; else if (c == '"') str = false; continue; }
                if (c == '"') str = true;
                else if (c == '{') depth++;
                else if (c == '}' && --depth == 0) return json.Substring(i, k - i + 1);
            }
            return null;
        }

        void PlayAction(string op, object body = null, Action after = null)
        {
            var r = Room;
            if (r == null || IsHost || string.IsNullOrEmpty(_token)) return;
            string id = r.id;
            Send("POST", $"/api/play/{id}/{op}", body ?? "{}", false, text =>
            {
                if (Room == null || Room.id != id || IsHost) return;   // đã rời phòng trong lúc chờ
                if (text.Contains("\"players\"")) Apply(Room, text);
                after?.Invoke();
                Changed?.Invoke();
            }, StudentFailed, retries: 3);
        }

        public bool BeginAttempt()
        {
            var r = Room;
            if (r == null || Me == null || r.IsLive || r.IsClosed) return false;
            if (r.attemptLimit > 0 && Me.attempts >= r.attemptLimit) return false;
            Me.attempts++;
            Reset(Me, PlayerStatus.Playing);
            r.elapsed = 0f;
            PlayAction("attempt");
            Changed?.Invoke();
            return true;
        }

        [Serializable] class ProgressDto { public int score, answered, correct, bossesDefeated; }
        [Serializable] class FinishDto { public int score, answered, correct, bossesDefeated; public bool victory; public List<string> mistakes, asked; }

        static void Copy(BattleSession s, RoomPlayer p)
        {
            p.score = s.Score;
            p.answered = s.QuestionsAnswered;
            p.correct = s.QuestionsCleared;
            p.bossesDefeated = s.Phase == BattlePhase.Victory ? s.Bosses.Count : s.BossIndex;
        }

        public void ReportProgress(BattleSession s)
        {
            if (Me == null || Room == null || Me.status != PlayerStatus.Playing) return;
            Copy(s, Me);
            string path = $"/api/play/{Room.id}/progress";
            if (Queued(path)) return;   // mạng chậm: không dồn nhiều gói tiến độ
            PlayAction("progress", new ProgressDto { score = Me.score, answered = Me.answered, correct = Me.correct, bossesDefeated = Me.bossesDefeated });
        }

        public void ReportFinished(BattleSession s)
        {
            if (Me == null || Room == null || Me.status != PlayerStatus.Playing) return;
            Copy(s, Me);
            Me.victory = s.Phase == BattlePhase.Victory;
            Me.mistakes.Clear();
            foreach (var q in s.Mistakes) Me.mistakes.Add(q.prompt);
            var asked = new List<string>();
            foreach (var q in s.Asked) asked.Add(q.prompt);
            Room.RecordAnswers(s.Asked, s.Mistakes);
            var body = new FinishDto
            {
                score = Me.score, answered = Me.answered, correct = Me.correct, bossesDefeated = Me.bossesDefeated,
                victory = Me.victory, mistakes = new List<string>(Me.mistakes), asked = asked,
            };
            Me.status = PlayerStatus.Done;
            Me.seconds = Room.elapsed;
            PlayAction("finish", body);
            Changed?.Invoke();
        }

        public void ReportQuit()
        {
            if (Me == null || Room == null || Me.status != PlayerStatus.Playing) return;
            Me.status = PlayerStatus.Done;
            Me.seconds = Room.elapsed;
            PlayAction("quit");
            Changed?.Invoke();
        }

        void StudentFailed(long status, string err, string msg)
        {
            if (Room == null || IsHost) return;
            if (err == "Kicked" || (status == 404 && err == "NotFound")) GoneFromRoom(err == "Kicked" ? "Cô/thầy đã mời em ra khỏi phòng." : "Phòng không còn nữa.");
            else if (err != "Network" && !string.IsNullOrEmpty(msg)) Failed?.Invoke(msg);
        }

        void GoneFromRoom(string reason)
        {
            ClearStudent();
            Closed?.Invoke(reason);
        }

        void ClearStudent()
        {
            Room = null; Me = null; IsHost = false; _token = null; _playerId = null;
        }

        // ================================================================ chung
        public void Leave()
        {
            if (IsHost) { StopHosting(); return; }
            var r = Room;
            if (r != null && !string.IsNullOrEmpty(_token))
                Send("POST", $"/api/play/{r.id}/leave", "{}", false, _ => { }, (a, b, c) => { }, retries: 1);
            ClearStudent();
        }

        public void Tick(float dt)
        {
            Pump();

            var r = Room;
            if (r != null && r.state == RoomState.Playing) r.elapsed += dt;

            if (r != null)
            {
                if ((_pollRoomIn -= dt) <= 0f)
                {
                    _pollRoomIn = PollRoom;
                    if (IsHost) PollHosted(r);
                    else PollStudent(r);
                }
            }
            else if (Time.unscaledTime - _listWanted < 12f && (_pollListIn -= dt) <= 0f)
            {
                _pollListIn = PollList;
                const string path = "/api/rooms";
                if (!Queued(path) && !Queued(path + "?full=true"))
                {
                    bool full = !_listFull;
                    Send("GET", full ? path + "?full=true" : path, null, true, text => { if (full) _listFull = true; ApplyList(text); },
                        (s, e, m) => { }, action: false, timeout: full ? 70f : 20f, retries: 0);
                }
            }
        }

        void PollHosted(RoomInfo r)
        {
            string path = $"/api/rooms/{r.id}";
            if (Queued(path)) return;
            bool full = r.set == null || r.set.questions == null || r.set.questions.Count == 0;
            Send("GET", full ? path + "?full=true" : path, null, true, text =>
            {
                Apply(r, text);
                Changed?.Invoke();
            }, (s, e, m) => { if (s == 404) { _rooms.Remove(r); if (Room == r) StopHosting(); Changed?.Invoke(); } },
            action: false, retries: 0);
        }

        void PollStudent(RoomInfo r)
        {
            string path = $"/api/play/{r.id}";
            if (Queued(path) || string.IsNullOrEmpty(_token)) return;
            string id = r.id;
            Send("GET", path, null, false, text =>
            {
                if (Room == null || Room.id != id || IsHost) return;
                Apply(Room, text);
                if (Room.IsClosed) { GoneFromRoom("Cô/thầy đã đóng phòng."); return; }
                if (Me == null) { GoneFromRoom("Cô/thầy đã mời em ra khỏi phòng."); return; }
                Changed?.Invoke();
            }, StudentFailed, action: false, retries: 0);
        }

        // ================================================================ nhập đề từ file Word / Excel
        [Serializable] public class ImportTicket { public string token, page, sample; }
        [Serializable] public class ImportState
        {
            public string status = "", filename = "", error = "";   // status: waiting | done | error
            public QuestionSet set;
            public int count, skipped, found;
            public List<string> warnings = new List<string>();
        }
        [Serializable] class DetailDto { public string detail; }

        public string PageUrl(string path) => BaseUrl + path;

        /// <summary>Xin mã nhập file. done(phiếu, lỗi). Trang tải file: PageUrl(phiếu.page).</summary>
        public void StartImport(Action<ImportTicket, string> done)
        {
            var w = new UnityWebRequest(BaseUrl + "/api/import/start", "POST") { downloadHandler = new DownloadHandlerBuffer(), timeout = 30 };
            w.SetRequestHeader("X-Teacher-Key", TeacherKey);
            w.SendWebRequest().completed += _ =>
            {
                ImportTicket t = null;
                string err = null;
                if (w.result == UnityWebRequest.Result.Success)
                    try { t = JsonUtility.FromJson<ImportTicket>(w.downloadHandler.text); } catch { }
                if (t == null || string.IsNullOrEmpty(t?.token)) err = "Máy chủ chưa hỗ trợ nhập file (cần chạy lại docker compose up --build).";
                if (w.result != UnityWebRequest.Result.Success) err = "Không kết nối được máy chủ: " + w.error;
                w.Dispose();
                done?.Invoke(err == null ? t : null, err);
            };
        }

        /// <summary>Gửi thẳng nội dung file (chọn trong game, không qua trình duyệt) lên mã nhập. done(lỗi) — null = máy chủ đã đọc xong,
        /// kết quả lấy bằng PollImport như khi tải qua trang web.</summary>
        public void UploadImport(string token, byte[] data, string fileName, Action<string> done)
        {
            var w = new UnityWebRequest(BaseUrl + "/api/import/" + UnityWebRequest.EscapeURL(token) + "/file?name=" + UnityWebRequest.EscapeURL(fileName ?? "de.docx"), "POST")
            {
                uploadHandler = new UploadHandlerRaw(data), downloadHandler = new DownloadHandlerBuffer(), timeout = 60,
            };
            w.SetRequestHeader("Content-Type", "application/octet-stream");
            w.SendWebRequest().completed += _ =>
            {
                string err = null;
                if (w.result != UnityWebRequest.Result.Success)
                {
                    try { err = JsonUtility.FromJson<DetailDto>(w.downloadHandler?.text ?? "")?.detail; } catch { }
                    if (string.IsNullOrEmpty(err)) err = w.responseCode >= 400 ? "Không đọc được file này." : "Không gửi được file: " + w.error;
                }
                w.Dispose();
                done?.Invoke(err);
            };
        }

        /// <summary>Hỏi kết quả đọc file. done(trạng thái, lỗi mạng).</summary>
        public void PollImport(string token, Action<ImportState, string> done)
        {
            var w = UnityWebRequest.Get(BaseUrl + "/api/import/" + UnityWebRequest.EscapeURL(token));
            w.timeout = 20;
            w.SendWebRequest().completed += _ =>
            {
                ImportState st = null;
                string err = null;
                string text = w.downloadHandler?.text ?? "";
                if (w.result == UnityWebRequest.Result.Success)
                    try { st = JsonUtility.FromJson<ImportState>(text); } catch { err = "Máy chủ trả về dữ liệu lạ."; }
                else if (w.responseCode == 404)
                {
                    try { err = JsonUtility.FromJson<DetailDto>(text)?.detail; } catch { }
                    err = string.IsNullOrEmpty(err) ? "Mã nhập file đã hết hạn." : err;
                }
                else err = "Mất kết nối máy chủ: " + w.error;
                w.Dispose();
                done?.Invoke(st, err);
            };
        }

        // ================================================================ tự tìm máy chủ qua Adafruit IO
        [Serializable] class FeedValue { public string value; }

        /// <summary>Đọc địa chỉ máy chủ mới nhất trên feed công khai Adafruit IO (không cần khoá). done(địa chỉ, lỗi).</summary>
        public static void FindServer(string aioUser, Action<string, string> done)
        {
            aioUser = (aioUser ?? "").Trim();
            if (aioUser.Length == 0) { done?.Invoke(null, "Chưa nhập tài khoản Adafruit IO."); return; }
            var w = UnityWebRequest.Get($"https://io.adafruit.com/api/v2/{UnityWebRequest.EscapeURL(aioUser)}/feeds/{UrlFeed}/data/last");
            w.timeout = 15;
            w.SendWebRequest().completed += _ =>
            {
                string url = null, err = null;
                if (w.result == UnityWebRequest.Result.Success)
                {
                    try { url = JsonUtility.FromJson<FeedValue>(w.downloadHandler.text)?.value?.Trim().TrimEnd('/'); } catch { }
                    if (string.IsNullOrEmpty(url) || !(url.StartsWith("https://") || url.StartsWith("http://")))
                    { url = null; err = "Adafruit IO chưa có địa chỉ máy chủ (máy tính đã chạy docker compose chưa?)."; }
                }
                else err = w.responseCode == 404 ? "Không thấy feed địa chỉ máy chủ trên Adafruit IO của " + aioUser + "."
                                                 : "Không đọc được Adafruit IO: " + w.error;
                w.Dispose();
                done?.Invoke(url, err);
            };
        }

        // ================================================================ kiểm tra kết nối (màn chọn máy chủ)
        [Serializable] public class Health { public bool ok; public string version, database; public int rooms, players; }

        /// <summary>Gọi /health. Trả về (thành công, câu mô tả).</summary>
        public static UnityWebRequestAsyncOperation Ping(string baseUrl, Action<bool, string> done)
        {
            var w = UnityWebRequest.Get((baseUrl ?? "").Trim().TrimEnd('/') + "/health");
            w.timeout = 70;
            var op = w.SendWebRequest();
            op.completed += _ =>
            {
                bool ok = w.result == UnityWebRequest.Result.Success;
                string msg;
                if (ok)
                {
                    Health h = null;
                    try { h = JsonUtility.FromJson<Health>(w.downloadHandler.text); } catch { }
                    ok = h != null && h.ok;
                    msg = ok ? $"Đã nối máy chủ (v{h.version}, {h.database}, {h.rooms} phòng)." : "Địa chỉ này không phải máy chủ của game.";
                }
                else msg = "Không kết nối được: " + w.error;
                w.Dispose();
                done?.Invoke(ok, msg);
            };
            return op;
        }
    }
}
