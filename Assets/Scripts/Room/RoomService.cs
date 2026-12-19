using System;
using System.Collections.Generic;
using System.IO;
using RuneMathMage.Battle;
using RuneMathMage.Data;
using UnityEngine;

namespace RuneMathMage.Room
{
    // =====================================================================
    //  PHÒNG HỌC: mỗi phòng gắn liền một bộ câu hỏi. Giáo viên tạo nhiều phòng, mỗi phòng có mã 6 số.
    //   · Trực tiếp: cô bấm Bắt đầu, cả lớp đánh cùng lúc, bảng điểm trực tiếp, chơi nhiều ván.
    //   · Giao bài: học sinh vào làm lúc nào cũng được cho tới hạn nộp, có giới hạn số lần làm.
    //  Phòng không phụ thuộc màn hình giáo viên: cô thoát ra phòng vẫn chạy, vào lại từ "Phòng học của tôi".
    //  Giao diện chỉ nói chuyện qua IRoomService → bản giả lập (MockRoomService) để thử luồng bấm,
    //  sau thay bằng bản nối máy chủ mà không phải sửa màn hình.
    // =====================================================================

    public enum RoomKind { Live, Assignment }
    /// <summary>Trực tiếp: Waiting → Playing → Finished (→ ván mới). Giao bài: Playing = đang mở nhận bài. Cả hai: Closed = đã đóng.</summary>
    public enum RoomState { Waiting, Playing, Finished, Closed }
    public enum PlayerStatus { Waiting, Playing, Done, Left }
    public enum JoinError { None, BadCode, NotFound, AlreadyStarted, Full, Kicked, Network, Closed }

    [Serializable]
    public class RoomPlayer
    {
        public string id;
        public string name;
        public PlayerStatus status;
        public int score;
        public int bossesDefeated;
        public int answered;
        public int correct;
        public bool victory;
        public float seconds;
        public int attempts;                                  // Giao bài: số lần đã làm
        public List<string> mistakes = new List<string>();   // đề bài các câu trả lời sai
        [NonSerialized] public bool isMe;

        public int Accuracy => answered == 0 ? 0 : Mathf.RoundToInt(100f * correct / answered);
    }

    [Serializable]
    public class RoomInfo
    {
        public const int MaxPlayers = 30, MaxOpenRooms = 10, LiveIdleHours = 2;
        public static readonly int[] Lengths = { 3, 4, 5 };            // Ngắn / Vừa / Dài = số boss
        public static readonly string[] LengthNames = { "Ngắn", "Vừa", "Dài" };
        public static readonly int[] DeadlineDays = { 1, 3, 7, 14 };
        public static readonly string[] DeadlineNames = { "1 ngày", "3 ngày", "1 tuần", "2 tuần" };
        public static readonly int[] AttemptOptions = { 1, 3, 0 };     // 0 = không giới hạn
        public static readonly string[] AttemptNames = { "1 lần", "3 lần", "Không giới hạn" };

        public string id;
        public string code;
        public string title;
        public string teacher;
        public QuestionSet set;
        public RoomKind kind;
        public int bossCount = 3;
        public int questionGoal = GameConfig.DefaultQuestions;
        public RoomState state;
        public int round = 1;
        public float elapsed;                                          // giây kể từ lúc bắt đầu trận / mở bài
        public List<RoomPlayer> players = new List<RoomPlayer>();
        public long createdTicks, closesAtTicks, closedTicks, lastActiveTicks;
        public int attemptLimit = 1;                                   // Giao bài; 0 = không giới hạn
        public int[] qAsked = new int[0], qWrong = new int[0];         // thống kê từng câu (theo vị trí trong bộ đề)
        [NonSerialized] public bool isDemo;                            // phòng thử của học sinh (không lưu)

        public bool IsLive => kind == RoomKind.Live;
        public bool IsClosed => state == RoomState.Closed;
        public DateTime Created => new DateTime(createdTicks);
        public DateTime ClosesAt => new DateTime(closesAtTicks);
        public DateTime ClosedAt => new DateTime(closedTicks);
        public TimeSpan TimeLeft => closesAtTicks == 0 ? TimeSpan.Zero : ClosesAt - DateTime.Now;
        public string CodeSpaced => code != null && code.Length == 6 ? code.Substring(0, 3) + " " + code.Substring(3) : code;

        /// <summary>Học sinh còn trong phòng (không tính đã rời).</summary>
        public int ActiveCount { get { int n = 0; foreach (var p in players) if (p.status != PlayerStatus.Left) n++; return n; } }
        public int Count(PlayerStatus s) { int n = 0; foreach (var p in players) if (p.status == s) n++; return n; }

        /// <summary>Đã có học sinh làm bài → khoá sửa câu hỏi để thống kê không bị lệch.</summary>
        public bool HasResults
        {
            get
            {
                foreach (var p in players) if (p.answered > 0 || p.attempts > 0) return true;
                foreach (var a in qAsked) if (a > 0) return true;
                return false;
            }
        }

        public void EnsureStats()
        {
            int n = set?.questions?.Count ?? 0;
            if (qAsked == null || qAsked.Length != n) qAsked = new int[n];
            if (qWrong == null || qWrong.Length != n) qWrong = new int[n];
        }

        public int IndexOf(string prompt)
        {
            if (set == null) return -1;
            for (int i = 0; i < set.questions.Count; i++) if (set.questions[i].prompt == prompt) return i;
            return -1;
        }

        /// <summary>Ghi vào thống kê từng câu: các câu đã gặp và các câu sai của một lượt làm.</summary>
        public void RecordAnswers(IEnumerable<Question> asked, IEnumerable<Question> wrong)
        {
            EnsureStats();
            if (asked != null) foreach (var q in asked) { int i = IndexOf(q.prompt); if (i >= 0) qAsked[i]++; }
            if (wrong != null) foreach (var q in wrong) { int i = IndexOf(q.prompt); if (i >= 0) qWrong[i]++; }
        }

        /// <summary>Thống kê từng câu: (vị trí, số lượt gặp, số lượt sai), câu khó nhất (tỉ lệ đúng thấp nhất) lên đầu.</summary>
        public List<(int index, int asked, int wrong)> QuestionStats()
        {
            EnsureStats();
            var list = new List<(int, int, int)>();
            for (int i = 0; i < qAsked.Length; i++) list.Add((i, qAsked[i], Mathf.Min(qWrong[i], qAsked[i])));
            list.Sort((a, b) =>
            {
                if ((a.Item2 == 0) != (b.Item2 == 0)) return a.Item2 == 0 ? 1 : -1;   // câu chưa ai gặp xuống cuối
                float ra = a.Item2 == 0 ? 1f : 1f - (float)a.Item3 / a.Item2, rb = b.Item2 == 0 ? 1f : 1f - (float)b.Item3 / b.Item2;
                return ra != rb ? ra.CompareTo(rb) : a.Item1.CompareTo(b.Item1);
            });
            return list;
        }

        /// <summary>Tỉ lệ đúng chung của cả phòng (%), -1 = chưa có dữ liệu.</summary>
        public int ClassAccuracy
        {
            get
            {
                int a = 0, c = 0;
                foreach (var p in players) { a += p.answered; c += p.correct; }
                return a == 0 ? -1 : Mathf.RoundToInt(100f * c / a);
            }
        }

        /// <summary>Xếp hạng: điểm cao trước, bằng điểm thì ai xong nhanh hơn trước; chưa làm / đã rời xuống cuối.</summary>
        public List<RoomPlayer> Ranked()
        {
            var list = new List<RoomPlayer>(players);
            list.Sort((a, b) =>
            {
                // nhóm: đang/đã làm → chưa làm → đã rời
                int ga = a.status == PlayerStatus.Left ? 2 : a.status == PlayerStatus.Waiting && a.answered == 0 ? 1 : 0;
                int gb = b.status == PlayerStatus.Left ? 2 : b.status == PlayerStatus.Waiting && b.answered == 0 ? 1 : 0;
                if (ga != gb) return ga.CompareTo(gb);
                if (a.score != b.score) return b.score.CompareTo(a.score);
                return a.seconds.CompareTo(b.seconds);
            });
            return list;
        }

        /// <summary>Các câu sai nhiều nhất (đề bài, số lượt sai).</summary>
        public List<(string prompt, int count)> MostMissed(int max)
        {
            var list = new List<(string, int)>();
            foreach (var s in QuestionStats())
                if (s.wrong > 0) list.Add((set.questions[s.index].prompt, s.wrong));
            list.Sort((a, b) => b.Item2.CompareTo(a.Item2));
            if (list.Count > max) list.RemoveRange(max, list.Count - max);
            return list;
        }

        public static string LengthName(int bosses)
        {
            int i = Array.IndexOf(Lengths, bosses);
            return i >= 0 ? LengthNames[i] : bosses + " boss";
        }

        public static string AttemptName(int limit) => limit <= 0 ? "Không giới hạn" : limit + " lần";

        /// <summary>"2 ngày 3 giờ", "45 phút"...</summary>
        public static string Span(TimeSpan t)
        {
            if (t.TotalMinutes < 1) return "dưới 1 phút";
            if (t.TotalHours < 1) return $"{(int)t.TotalMinutes} phút";
            if (t.TotalDays < 1) return $"{(int)t.TotalHours} giờ {t.Minutes} phút";
            return $"{(int)t.TotalDays} ngày {t.Hours} giờ";
        }

        static readonly string[] Dow = { "CN", "T2", "T3", "T4", "T5", "T6", "T7" };
        /// <summary>"20:30 · T5 26/11"</summary>
        public static string When(DateTime d) => $"{d:HH:mm} · {Dow[(int)d.DayOfWeek]} {d:dd/MM}";
    }

    /// <summary>Cài đặt khi tạo phòng (bước 3).</summary>
    public class RoomSettings
    {
        public string title = "", teacher = "";
        public RoomKind kind = RoomKind.Live;
        public int bossCount = 3;
        public int days = 3;            // Giao bài: hạn nộp sau bao nhiêu ngày
        public int attemptLimit = 1;    // Giao bài: 0 = không giới hạn
    }

    /// <summary>Danh sách phòng của giáo viên trên máy này (class_rooms.json).</summary>
    public static class RoomStore
    {
        [Serializable] class RoomList { public List<RoomInfo> rooms = new List<RoomInfo>(); }
        static string FilePath => Path.Combine(Application.persistentDataPath, "class_rooms.json");
        static List<RoomInfo> _cache;

        public static List<RoomInfo> All
        {
            get
            {
                if (_cache != null) return _cache;
                _cache = new List<RoomInfo>();
                try
                {
                    if (File.Exists(FilePath))
                    {
                        var list = JsonUtility.FromJson<RoomList>(File.ReadAllText(FilePath));
                        if (list?.rooms != null)
                            foreach (var r in list.rooms)
                                if (r != null && r.set != null && r.set.questions != null && r.set.questions.Count > 0 && !string.IsNullOrEmpty(r.code))
                                {
                                    r.players ??= new List<RoomPlayer>();
                                    foreach (var p in r.players) p.mistakes ??= new List<string>();
                                    r.EnsureStats();
                                    _cache.Add(r);
                                }
                    }
                }
                catch (Exception e) { Debug.LogWarning($"[RoomStore] Không đọc được danh sách phòng: {e.Message}"); }
                return _cache;
            }
        }

        public static void Save()
        {
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(new RoomList { rooms = All }, true)); }
            catch (Exception e) { Debug.LogWarning($"[RoomStore] Không lưu được: {e.Message}"); }
        }
    }

    public interface IRoomService
    {
        /// <summary>false = bản giả lập (chưa nối mạng).</summary>
        bool IsOnline { get; }
        /// <summary>Các phòng giáo viên đã tạo (mới nhất trước).</summary>
        IReadOnlyList<RoomInfo> MyRooms { get; }
        /// <summary>Phòng đang mở trên màn hình (giáo viên quản lý / học sinh đang ở trong).</summary>
        RoomInfo Room { get; }
        bool IsHost { get; }
        RoomPlayer Me { get; }
        /// <summary>Trạng thái phòng / danh sách học sinh thay đổi.</summary>
        event Action Changed;
        /// <summary>Học sinh: phòng bị đóng hoặc bị mời ra (kèm lý do).</summary>
        event Action<string> Closed;

        // Giáo viên
        int OpenCount { get; }
        void Create(QuestionSet set, RoomSettings settings, Action<RoomInfo, string> done);
        void Host(RoomInfo room);
        void StopHosting();
        void SetLength(int bosses);
        void Kick(string playerId);
        void StartMatch();
        void EndMatch();
        void NewRound();
        void CloseRoom(RoomInfo room);
        bool Reopen(RoomInfo room, int days, out string error);
        void Extend(RoomInfo room, int days);
        void Delete(RoomInfo room);
        bool UpdateQuestions(RoomInfo room, QuestionSet set);
        // Học sinh
        void Join(string code, string name, Action<JoinError> done);
        /// <summary>Giao bài: bắt đầu một lượt làm (false = hết lượt / phòng đã đóng).</summary>
        bool BeginAttempt();
        void ReportProgress(BattleSession s);
        void ReportFinished(BattleSession s);
        void ReportQuit();
        // Cả hai
        void Leave();
        void Tick(float dt);
    }

    /// <summary>
    /// Phòng giả lập chạy ngay trên máy: bạn cùng lớp ảo vào phòng, làm bài, rời phòng... để thử đủ các trường hợp
    /// của giao diện mà chưa cần mạng. Phòng giáo viên tạo được lưu lại (class_rooms.json) và học sinh trên cùng máy
    /// nhập đúng mã đó cũng vào được. Mã thử: 123456 (phòng trực tiếp), 234567 (bài giao), 000000 (đang thi đấu), 999999 (đầy).
    /// </summary>
    public class MockRoomService : IRoomService
    {
        public const string DemoCode = "123456", AssignCode = "234567", StartedCode = "000000", FullCode = "999999";
        static readonly string[] Names =
        {
            "An", "Bình", "Chi", "Dũng", "Giang", "Hà", "Khoa", "Lan", "Minh", "Nam", "Ngọc", "Phúc", "Quân", "Thảo", "Vy", "Tú",
            "Bảo", "Châu", "Đức", "Hiếu", "Linh", "My", "Sơn", "Trang",
        };

        class Bot { public RoomPlayer p; public float skill, nextAct, speed; public int hp; }
        class Sim { public readonly List<Bot> bots = new List<Bot>(); public int cap; public float nextJoin; public int nameCursor; }

        public bool IsOnline => false;
        public IReadOnlyList<RoomInfo> MyRooms => RoomStore.All;
        public RoomInfo Room { get; private set; }
        public bool IsHost { get; private set; }
        public RoomPlayer Me { get; private set; }
        public event Action Changed;
        public event Action<string> Closed;

        readonly Dictionary<RoomInfo, Sim> _sims = new Dictionary<RoomInfo, Sim>();
        readonly List<(float at, Action act)> _pending = new List<(float, Action)>();
        RoomInfo _demo;                        // phòng thử 123456 / 234567 (không lưu)
        float _now, _autoStartAt = -1f, _saveIn = -1f, _expiryCheck;
        RoomPlayer _best;                      // Giao bài: kết quả tốt nhất trước lượt đang làm
        public const float AutoStartSeconds = 10f;
        /// <summary>Học sinh (giả lập): giây còn lại tới lúc "cô giáo" bấm Bắt đầu; &lt; 0 = không đếm.</summary>
        public float AutoStartIn => _autoStartAt < 0f ? -1f : Mathf.Max(0f, _autoStartAt - _now);

        void Later(float seconds, Action act) => _pending.Add((_now + seconds, act));
        void Notify() => Changed?.Invoke();
        void Dirty() { if (_saveIn < 0f) _saveIn = 1.5f; }

        public int OpenCount { get { int n = 0; foreach (var r in RoomStore.All) if (!r.IsClosed) n++; return n; } }

        Sim SimOf(RoomInfo r)
        {
            if (_sims.TryGetValue(r, out var s)) return s;
            s = new Sim
            {
                cap = r.IsLive ? UnityEngine.Random.Range(6, 10) : UnityEngine.Random.Range(9, 14),
                nextJoin = _now + 1.5f, nameCursor = UnityEngine.Random.Range(0, Names.Length),
            };
            // Mở lại game: bạn ảo đang làm dở thì làm tiếp
            foreach (var p in r.players)
                if (!p.isMe && p.status == PlayerStatus.Playing)
                    s.bots.Add(new Bot { p = p, skill = UnityEngine.Random.Range(0.55f, 0.95f), speed = UnityEngine.Random.Range(0.8f, 1.3f), hp = GameConfig.PlayerMaxHp, nextAct = _now + UnityEngine.Random.Range(2f, 6f) });
            _sims[r] = s;
            return s;
        }

        // ---------------- Giáo viên ----------------
        public void Create(QuestionSet set, RoomSettings st, Action<RoomInfo, string> done)
        {
            Later(0.6f, () =>
            {
                if (OpenCount >= RoomInfo.MaxOpenRooms)
                {
                    done?.Invoke(null, $"Thầy cô đang mở {RoomInfo.MaxOpenRooms} phòng. Đóng bớt một phòng rồi tạo phòng mới nhé.");
                    return;
                }
                var now = DateTime.Now;
                var r = new RoomInfo
                {
                    id = Guid.NewGuid().ToString("N"), code = NewCode(),
                    title = string.IsNullOrWhiteSpace(st.title) ? set.title : st.title.Trim(),
                    teacher = string.IsNullOrWhiteSpace(st.teacher) ? "Giáo viên" : st.teacher.Trim(),
                    set = set.Clone(), kind = st.kind,
                    state = st.kind == RoomKind.Live ? RoomState.Waiting : RoomState.Playing,
                    createdTicks = now.Ticks, lastActiveTicks = now.Ticks,
                    closesAtTicks = st.kind == RoomKind.Assignment ? now.AddDays(Mathf.Max(1, st.days)).Ticks : 0,
                    attemptLimit = st.attemptLimit,
                };
                r.set.title = r.title;
                ApplyLength(r, st.bossCount);
                r.EnsureStats();
                RoomStore.All.Insert(0, r);
                RoomStore.Save();
                done?.Invoke(r, null);
                Notify();
            });
        }

        static string NewCode()
        {
            for (int k = 0; k < 50; k++)
            {
                string c = UnityEngine.Random.Range(100000, 1000000).ToString();
                if (c == DemoCode || c == AssignCode || c == StartedCode || c == FullCode) continue;
                if (RoomStore.All.Exists(r => r.code == c)) continue;
                return c;
            }
            return UnityEngine.Random.Range(100000, 1000000).ToString();
        }

        static void ApplyLength(RoomInfo r, int bosses)
        {
            r.bossCount = Mathf.Clamp(bosses, GameConfig.MinBosses, GameConfig.MaxBosses);
            r.questionGoal = GameConfig.ClampQuestions(r.bossCount * 3, r.bossCount);
        }

        public void Host(RoomInfo room)
        {
            if (room == null) return;
            if (!IsHost && Room != null) Leave();
            Room = room; IsHost = true; Me = null;
            room.lastActiveTicks = DateTime.Now.Ticks;
            SimOf(room);
            Dirty();
        }

        public void StopHosting()
        {
            if (!IsHost) return;
            Room = null; IsHost = false;
            RoomStore.Save();
        }

        public void SetLength(int bosses)
        {
            if (Room == null || !Room.IsLive || Room.state != RoomState.Waiting) return;
            ApplyLength(Room, bosses);
            Dirty(); Notify();
        }

        public void Kick(string playerId)
        {
            if (Room == null || !IsHost || Room.state != RoomState.Waiting) return;
            Room.players.RemoveAll(p => p.id == playerId);
            SimOf(Room).bots.RemoveAll(b => b.p.id == playerId);
            Dirty(); Notify();
        }

        public void StartMatch() => StartMatch(Room);

        void StartMatch(RoomInfo r)
        {
            if (r == null || !r.IsLive || r.state != RoomState.Waiting || r.ActiveCount == 0) return;
            var sim = SimOf(r);
            r.players.RemoveAll(p => p.status == PlayerStatus.Left);
            sim.bots.RemoveAll(b => b.p.status == PlayerStatus.Left);
            r.state = RoomState.Playing;
            r.elapsed = 0f;
            r.lastActiveTicks = DateTime.Now.Ticks;
            if (r == Room) _autoStartAt = -1f;
            foreach (var p in r.players) ResetPlayer(p, PlayerStatus.Playing);
            foreach (var b in sim.bots) { b.hp = GameConfig.PlayerMaxHp; b.nextAct = _now + UnityEngine.Random.Range(4f, 7f); }
            Dirty(); Notify();
        }

        public void EndMatch()
        {
            var r = Room;
            if (r == null || r.state != RoomState.Playing || !r.IsLive) return;
            FinishPlaying(r);
            r.state = RoomState.Finished;
            Dirty(); Notify();
        }

        /// <summary>Em nào đang chơi được chốt điểm hiện tại.</summary>
        static void FinishPlaying(RoomInfo r)
        {
            foreach (var p in r.players)
                if (p.status == PlayerStatus.Playing) { p.status = PlayerStatus.Done; p.seconds = r.elapsed; }
        }

        public void NewRound()
        {
            var r = Room;
            if (r == null || r.state != RoomState.Finished) return;
            r.state = RoomState.Waiting;
            r.round++;
            r.players.RemoveAll(p => p.status == PlayerStatus.Left);
            SimOf(r).bots.RemoveAll(b => b.p.status == PlayerStatus.Left);
            foreach (var p in r.players) ResetPlayer(p, PlayerStatus.Waiting);
            if (!IsHost) _autoStartAt = _now + AutoStartSeconds;
            Dirty(); Notify();
        }

        static void ResetPlayer(RoomPlayer p, PlayerStatus status)
        {
            p.status = status; p.score = 0; p.bossesDefeated = 0; p.answered = 0; p.correct = 0;
            p.victory = false; p.seconds = 0f; p.mistakes.Clear();
        }

        public void CloseRoom(RoomInfo r)
        {
            if (r == null || r.IsClosed) return;
            FinishPlaying(r);
            r.state = RoomState.Closed;
            r.closedTicks = DateTime.Now.Ticks;
            if (_sims.TryGetValue(r, out var s)) s.bots.Clear();
            if (Room == r && !IsHost) { Leave(); Closed?.Invoke("Cô/thầy đã đóng phòng."); }
            RoomStore.Save();
            Notify();
        }

        public bool Reopen(RoomInfo r, int days, out string error)
        {
            error = null;
            if (r == null || !r.IsClosed) return false;
            if (OpenCount >= RoomInfo.MaxOpenRooms) { error = $"Đang mở {RoomInfo.MaxOpenRooms} phòng. Đóng bớt một phòng trước nhé."; return false; }
            var now = DateTime.Now;
            r.lastActiveTicks = now.Ticks;
            r.closedTicks = 0;
            if (r.IsLive)
            {
                // Mở lại phòng trực tiếp = ván mới, các em vào lại bằng mã cũ; thống kê câu hỏi giữ nguyên
                r.state = RoomState.Waiting; r.round++; r.players.Clear(); r.elapsed = 0f;
                _sims.Remove(r);
            }
            else
            {
                r.state = RoomState.Playing;
                r.closesAtTicks = now.AddDays(Mathf.Max(1, days)).Ticks;
                _sims.Remove(r);
            }
            RoomStore.Save();
            Notify();
            return true;
        }

        public void Extend(RoomInfo r, int days)
        {
            if (r == null || r.IsLive || r.IsClosed) return;
            var from = r.closesAtTicks > DateTime.Now.Ticks ? r.ClosesAt : DateTime.Now;
            r.closesAtTicks = from.AddDays(days).Ticks;
            RoomStore.Save();
            Notify();
        }

        public void Delete(RoomInfo r)
        {
            if (r == null) return;
            if (Room == r) { Room = null; IsHost = false; Me = null; }
            _sims.Remove(r);
            RoomStore.All.Remove(r);
            RoomStore.Save();
            Notify();
        }

        public bool UpdateQuestions(RoomInfo r, QuestionSet set)
        {
            if (r == null || set == null || r.HasResults) return false;
            r.set = set.Clone();
            r.set.title = r.title;
            r.qAsked = new int[0]; r.qWrong = new int[0];
            r.EnsureStats();
            RoomStore.Save();
            Notify();
            return true;
        }

        // ---------------- Học sinh ----------------
        public void Join(string code, string name, Action<JoinError> done)
        {
            code = (code ?? "").Trim();
            if (code.Length != 6 || !int.TryParse(code, out _)) { done?.Invoke(JoinError.BadCode); return; }
            name = string.IsNullOrWhiteSpace(name) ? "Pháp sư" : name.Trim();
            Later(0.9f, () =>
            {
                if (code == StartedCode) { done?.Invoke(JoinError.AlreadyStarted); return; }
                if (code == FullCode) { done?.Invoke(JoinError.Full); return; }
                RoomInfo r = RoomStore.All.Find(x => x.code == code);
                if (r == null && code == DemoCode) r = MakeDemo(RoomKind.Live);
                if (r == null && code == AssignCode) r = MakeDemo(RoomKind.Assignment);
                if (r == null) { done?.Invoke(JoinError.NotFound); return; }
                if (r.IsClosed) { done?.Invoke(JoinError.Closed); return; }

                // Vào lại bằng đúng tên cũ → chơi tiếp với kết quả cũ
                var me = r.players.Find(p => p.id != null && p.id.StartsWith("me") && p.status != PlayerStatus.Playing && string.Equals(p.name, name, StringComparison.OrdinalIgnoreCase));
                if (me == null)
                {
                    if (r.IsLive && r.state == RoomState.Playing) { done?.Invoke(JoinError.AlreadyStarted); return; }
                    if (r.ActiveCount >= RoomInfo.MaxPlayers) { done?.Invoke(JoinError.Full); return; }
                    string unique = name;
                    for (int k = 2; r.players.Exists(p => string.Equals(p.name, unique, StringComparison.OrdinalIgnoreCase)); k++) unique = name + " " + k;
                    me = new RoomPlayer { id = "me" + Guid.NewGuid().ToString("N").Substring(0, 6), name = unique, status = PlayerStatus.Waiting };
                    r.players.Add(me);
                }
                else if (me.status == PlayerStatus.Left) me.status = r.IsLive && r.state == RoomState.Waiting ? PlayerStatus.Waiting : PlayerStatus.Done;
                if (r.IsLive && r.state == RoomState.Waiting) me.status = PlayerStatus.Waiting;

                if (IsHost) StopHosting();
                IsHost = false;
                Room = r; Me = me; me.isMe = true;
                SimOf(r);
                _autoStartAt = r.IsLive && r.state == RoomState.Waiting ? _now + AutoStartSeconds : -1f;
                if (!r.isDemo) Dirty();
                done?.Invoke(JoinError.None);
                Notify();
            });
        }

        RoomInfo MakeDemo(RoomKind kind)
        {
            var teacherSet = QuestionRepository.Load();
            var now = DateTime.Now;
            var r = new RoomInfo
            {
                id = "demo", code = kind == RoomKind.Live ? DemoCode : AssignCode, isDemo = true, kind = kind,
                title = teacherSet.title, teacher = string.IsNullOrWhiteSpace(teacherSet.teacher) ? "Cô Lan" : teacherSet.teacher,
                set = teacherSet, state = kind == RoomKind.Live ? RoomState.Waiting : RoomState.Playing,
                createdTicks = now.AddHours(-5).Ticks, lastActiveTicks = now.Ticks,
                closesAtTicks = kind == RoomKind.Assignment ? now.AddDays(2).AddHours(3).Ticks : 0,
                attemptLimit = 3,
            };
            ApplyLength(r, 3);
            r.EnsureStats();
            _demo = r;
            _sims.Remove(r);
            var sim = SimOf(r);
            if (kind == RoomKind.Live) { for (int i = 0; i < 3; i++) AddBot(r, sim); sim.cap = 7; sim.nextJoin = _now + 2f; }
            else
            {
                // Bài giao đã mở từ sáng: vài bạn đã làm xong, vài bạn đang làm
                for (int i = 0; i < 6; i++)
                {
                    var b = AddBot(r, sim);
                    b.p.status = PlayerStatus.Playing; b.p.attempts = 1;
                    for (int k = 0; k < 40 && b.p.status == PlayerStatus.Playing; k++) BotAnswer(r, b);
                    if (i >= 4 && b.p.status == PlayerStatus.Done) { ResetPlayer(b.p, PlayerStatus.Playing); b.hp = GameConfig.PlayerMaxHp; }
                }
                sim.cap = 10;
            }
            return r;
        }

        public bool BeginAttempt()
        {
            var r = Room;
            if (r == null || Me == null || r.IsLive || r.IsClosed) return false;
            if (r.attemptLimit > 0 && Me.attempts >= r.attemptLimit) return false;
            _best = Me.attempts > 0 ? new RoomPlayer
            {
                score = Me.score, bossesDefeated = Me.bossesDefeated, answered = Me.answered, correct = Me.correct,
                victory = Me.victory, seconds = Me.seconds, mistakes = new List<string>(Me.mistakes),
            } : null;
            Me.attempts++;
            ResetPlayer(Me, PlayerStatus.Playing);
            r.elapsed = 0f;
            if (!r.isDemo) Dirty();
            Notify();
            return true;
        }

        public void ReportProgress(BattleSession s)
        {
            if (Me == null || Room == null || Me.status != PlayerStatus.Playing) return;
            Copy(s, Me);
        }

        public void ReportFinished(BattleSession s)
        {
            if (Me == null || Room == null || Me.status != PlayerStatus.Playing) return;
            Copy(s, Me);
            Me.victory = s.Phase == BattlePhase.Victory;
            Me.mistakes.Clear();
            foreach (var q in s.Mistakes) Me.mistakes.Add(q.prompt);
            Room.RecordAnswers(s.Asked, s.Mistakes);
            EndMyAttempt();
        }

        public void ReportQuit()
        {
            if (Me == null || Room == null || Me.status != PlayerStatus.Playing) return;
            EndMyAttempt();   // bỏ trận nhưng vẫn ở trong phòng, giữ điểm đang có
        }

        void EndMyAttempt()
        {
            Me.status = PlayerStatus.Done;
            Me.seconds = Room.elapsed;
            // Giao bài: giữ lượt có điểm cao nhất
            if (!Room.IsLive && _best != null && _best.score > Me.score)
            {
                Me.score = _best.score; Me.bossesDefeated = _best.bossesDefeated; Me.answered = _best.answered; Me.correct = _best.correct;
                Me.victory = _best.victory; Me.seconds = _best.seconds; Me.mistakes = _best.mistakes;
            }
            _best = null;
            Room.lastActiveTicks = DateTime.Now.Ticks;
            CheckAllDone(Room);
            if (!Room.isDemo) Dirty();
            Notify();
        }

        static void Copy(BattleSession s, RoomPlayer p)
        {
            p.score = s.Score;
            p.answered = s.QuestionsAnswered;
            p.correct = s.QuestionsCleared;
            p.bossesDefeated = s.Phase == BattlePhase.Victory ? s.Bosses.Count : s.BossIndex;
        }

        // ---------------- Chung ----------------
        public void Leave()
        {
            if (IsHost) { StopHosting(); return; }
            var r = Room;
            if (r != null && Me != null)
            {
                Me.isMe = false;
                if (r.IsLive && r.state == RoomState.Waiting) r.players.Remove(Me);        // chưa chơi: rời hẳn
                else if (Me.status == PlayerStatus.Playing) Me.status = PlayerStatus.Left;  // đang chơi: giữ kết quả, báo đã rời
                if (!r.isDemo) Dirty();
            }
            if (r != null && r.isDemo) { _sims.Remove(r); _demo = null; }
            Room = null; Me = null; IsHost = false;
            _autoStartAt = -1f; _best = null;
        }

        public void Tick(float dt)
        {
            _now += dt;
            for (int i = _pending.Count - 1; i >= 0; i--)
                if (_now >= _pending[i].at) { var a = _pending[i].act; _pending.RemoveAt(i); a(); }

            bool changed = false;
            foreach (var r in RoomStore.All) if (!r.IsClosed) changed |= Simulate(r, dt);
            if (_demo != null && !_demo.IsClosed) changed |= Simulate(_demo, dt);

            // Hết hạn: bài giao quá hạn nộp, phòng trực tiếp 2 giờ không hoạt động → tự đóng
            if ((_expiryCheck -= dt) <= 0f)
            {
                _expiryCheck = 1f;
                long now = DateTime.Now.Ticks;
                foreach (var r in RoomStore.All.ToArray())
                {
                    if (r.IsClosed) continue;
                    bool expired = r.IsLive
                        ? r.state != RoomState.Playing && now - r.lastActiveTicks > TimeSpan.FromHours(RoomInfo.LiveIdleHours).Ticks
                        : r.closesAtTicks > 0 && now >= r.closesAtTicks;
                    if (expired) CloseRoom(r);
                }
            }

            if (changed) { Dirty(); Notify(); }
            if (_saveIn >= 0f && (_saveIn -= dt) < 0f) RoomStore.Save();
        }

        bool Simulate(RoomInfo r, float dt)
        {
            var sim = SimOf(r);
            bool changed = false;
            bool joinable = r.IsLive ? r.state == RoomState.Waiting : r.state == RoomState.Playing;
            if (joinable && sim.bots.Count < sim.cap && _now >= sim.nextJoin && r.players.Count < RoomInfo.MaxPlayers)
            {
                var b = AddBot(r, sim);
                if (!r.IsLive) { b.p.status = PlayerStatus.Playing; b.p.attempts = 1; b.nextAct = _now + UnityEngine.Random.Range(3f, 6f); }
                sim.nextJoin = _now + (r.IsLive ? UnityEngine.Random.Range(1.5f, 4f) : UnityEngine.Random.Range(5f, 12f));
                changed = true;
            }
            if (r.IsLive && r.state == RoomState.Waiting && r == Room && !IsHost && _autoStartAt > 0f && _now >= _autoStartAt)
            {
                StartMatch(r);
                return true;
            }
            if (r.state == RoomState.Playing)
            {
                r.elapsed += dt;
                foreach (var b in sim.bots)
                {
                    if (b.p.status != PlayerStatus.Playing || _now < b.nextAct) continue;
                    BotAnswer(r, b); changed = true;
                    b.nextAct = _now + UnityEngine.Random.Range(4f, 9f) / b.speed;
                }
                if (changed) CheckAllDone(r);
            }
            return changed;
        }

        Bot AddBot(RoomInfo r, Sim sim)
        {
            string name = Names[sim.nameCursor++ % Names.Length];
            while (r.players.Exists(p => p.name == name)) name = Names[sim.nameCursor++ % Names.Length] + (sim.nameCursor > Names.Length ? " " + (sim.nameCursor / Names.Length + 1) : "");
            var bot = new Bot
            {
                p = new RoomPlayer { id = "bot" + Guid.NewGuid().ToString("N").Substring(0, 6), name = name, status = PlayerStatus.Waiting },
                skill = UnityEngine.Random.Range(0.55f, 0.95f),
                speed = UnityEngine.Random.Range(0.8f, 1.3f),
                hp = GameConfig.PlayerMaxHp,
            };
            sim.bots.Add(bot);
            r.players.Add(bot.p);
            return bot;
        }

        void BotAnswer(RoomInfo r, Bot b)
        {
            var p = b.p;
            // thỉnh thoảng có bạn thoát giữa chừng (trận trực tiếp) để thử trạng thái "Đã rời"
            if (r.IsLive && UnityEngine.Random.value < 0.015f) { p.status = PlayerStatus.Left; return; }
            p.answered++;
            var qs = r.set.questions;
            r.EnsureStats();
            int qi = qs.Count > 0 ? UnityEngine.Random.Range(0, qs.Count) : -1;
            // câu càng về sau càng khó một chút để bảng thống kê có câu dễ, câu khó
            float skill = qi >= 0 ? b.skill - 0.25f * qi / Mathf.Max(1, qs.Count - 1) + 0.1f : b.skill;
            if (qi >= 0) r.qAsked[qi]++;
            if (UnityEngine.Random.value < skill)
            {
                p.correct++;
                p.score += UnityEngine.Random.Range(90, 160);
                int perBoss = Mathf.Max(1, r.questionGoal / Mathf.Max(1, r.bossCount));
                p.bossesDefeated = Mathf.Min(r.bossCount, p.correct / perBoss);
            }
            else
            {
                b.hp--;
                if (qi >= 0)
                {
                    r.qWrong[qi]++;
                    if (!p.mistakes.Contains(qs[qi].prompt)) p.mistakes.Add(qs[qi].prompt);
                }
            }
            if (p.bossesDefeated >= r.bossCount || b.hp <= 0)
            {
                p.victory = p.bossesDefeated >= r.bossCount;
                p.status = PlayerStatus.Done;
                p.seconds = r.elapsed;
            }
        }

        static void CheckAllDone(RoomInfo r)
        {
            if (r == null || !r.IsLive || r.state != RoomState.Playing) return;
            foreach (var p in r.players) if (p.status == PlayerStatus.Playing) return;
            r.state = RoomState.Finished;
            r.lastActiveTicks = DateTime.Now.Ticks;
        }

        /// <summary>Thử trường hợp giáo viên đóng phòng khi học sinh đang chờ (nút thử trong màn chờ).</summary>
        public void SimulateTeacherClosed()
        {
            if (Room == null || IsHost) return;
            if (Room.isDemo) { Leave(); Closed?.Invoke("Cô/thầy đã đóng phòng."); }
            else CloseRoom(Room);
        }
    }
}
