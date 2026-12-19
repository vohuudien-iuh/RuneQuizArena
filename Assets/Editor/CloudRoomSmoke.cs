using System;
using System.Collections.Generic;
using System.Threading;
using RuneMathMage.Data;
using RuneMathMage.Room;
using UnityEditor;
using UnityEngine;

namespace RuneMathMage.EditorTools
{
    /// <summary>
    /// Thử phòng học qua máy chủ thật: một "giáo viên" và một "học sinh" (hai CloudRoomService) cùng gọi máy chủ.
    /// Chạy máy chủ trước (Server/: docker compose up), rồi menu Tools ▸ Rune & Math Mage ▸ Thử máy chủ phòng học,
    /// hoặc:  Unity -batchmode -projectPath . -executeMethod RuneMathMage.EditorTools.CloudRoomSmoke.RunFromCommandLine -serverUrl http://127.0.0.1:8000
    /// </summary>
    public static class CloudRoomSmoke
    {
        [MenuItem("Tools/Rune & Math Mage/Thử máy chủ phòng học")]
        public static void RunMenu() => Debug.Log(Run("http://127.0.0.1:8000") ? "[CloudSmoke] QUA HẾT" : "[CloudSmoke] CÓ LỖI (xem log)");

        public static void RunFromCommandLine()
        {
            string url = "http://127.0.0.1:8000";
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-serverUrl") url = args[i + 1];
            bool ok = Run(url);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static int _fails;

        static void Check(bool cond, string what)
        {
            Debug.Log((cond ? "[CloudSmoke] ĐÚNG  " : "[CloudSmoke] SAI   ") + what);
            if (!cond) _fails++;
        }

        /// <summary>Gọi Tick cho cả hai bên tới khi điều kiện đúng (tối đa vài giây).</summary>
        static bool Wait(Func<bool> cond, float seconds, params IRoomService[] services)
        {
            var t0 = DateTime.Now;
            while ((DateTime.Now - t0).TotalSeconds < seconds)
            {
                foreach (var s in services) s.Tick(0.05f);
                if (cond()) return true;
                Thread.Sleep(50);
            }
            return cond();
        }

        public static bool Run(string url)
        {
            _fails = 0;
            const string keyPref = "room_teacher_key";
            bool hadKey = PlayerPrefs.HasKey(keyPref);
            string oldKey = PlayerPrefs.GetString(keyPref, "");
            PlayerPrefs.SetString(keyPref, "smoke" + Guid.NewGuid().ToString("N"));   // khoá riêng cho bài thử
            var codes = new List<string>();
            try { Scenario(url, codes); }
            catch (Exception e) { Debug.LogError("[CloudSmoke] Lỗi: " + e); _fails++; }
            finally
            {
                if (hadKey) PlayerPrefs.SetString(keyPref, oldKey); else PlayerPrefs.DeleteKey(keyPref);
                foreach (var c in codes) PlayerPrefs.DeleteKey("room_token_" + c);
                PlayerPrefs.Save();
            }
            Debug.Log($"[CloudSmoke] Xong: {_fails} lỗi");
            return _fails == 0;
        }

        static void Scenario(string url, List<string> codes)
        {
            var set = new QuestionSet { title = "Bộ thử" };
            for (int i = 0; i < 6; i++) set.questions.Add(new Question($"{i} + 2 = ?", (i + 2) % 10));

            var teacher = new CloudRoomService(url);
            var student = new CloudRoomService(url);
            string err = "";
            teacher.Failed += m => { err = m; Debug.LogWarning("[CloudSmoke] giáo viên: " + m); };
            student.Failed += m => Debug.LogWarning("[CloudSmoke] học sinh: " + m);
            string closedReason = null;
            student.Closed += r => closedReason = r;

            // ---- Phòng trực tiếp
            RoomInfo live = null; string createErr = null; bool created = false;
            teacher.Create(set, new RoomSettings { title = "Lớp 3A thử máy chủ", teacher = "Cô Lan", kind = RoomKind.Live, bossCount = 3 },
                (r, e) => { live = r; createErr = e; created = true; });
            Wait(() => created, 30, teacher);
            Check(live != null && live.code.Length == 6, $"Tạo phòng trực tiếp → mã {live?.code} {createErr}");
            if (live == null) return;
            codes.Add(live.code);
            Check(live.set != null && live.set.questions.Count == 6 && live.state == RoomState.Waiting, "Phòng có đủ 6 câu, đang chờ");
            Check(Math.Abs((live.Created - DateTime.Now).TotalSeconds) < 30, "Giờ tạo phòng đổi đúng sang giờ máy");
            teacher.Host(live);

            JoinError je = JoinError.Network; bool joined = false;
            student.Join(live.CodeSpaced, "Minh", e => { je = e; joined = true; });
            Wait(() => joined, 30, student);
            Check(je == JoinError.None && student.Me != null && student.Me.name == "Minh", $"Học sinh vào phòng ({je})");
            Check(student.Room != null && student.Room.set.questions.Count == 6, "Học sinh nhận được bộ đề");

            bool bad = false;
            student.Join("000001", "X", e => { je = e; bad = true; });
            Wait(() => bad, 20, student);
            Check(je == JoinError.NotFound, $"Mã không tồn tại → {je}");
            // vào lại đúng phòng (lỗi mã sai không làm mất phòng đang ở)
            Check(student.Room != null && student.Room.id == live.id, "Vẫn ở trong phòng sau khi nhập mã sai");

            Check(Wait(() => live.players.Count == 1 && live.players[0].name == "Minh", 10, teacher, student), "Giáo viên thấy Minh trong phòng");

            teacher.SetLength(5);
            Wait(() => false, 1.5f, teacher, student);
            Check(Wait(() => student.Room.bossCount == 5, 6, teacher, student), "Học sinh thấy độ dài trận đổi thành 5 boss");

            teacher.StartMatch();
            Check(Wait(() => student.Room.state == RoomState.Playing && student.Me != null && student.Me.status == PlayerStatus.Playing, 8, teacher, student),
                "Cô bấm Bắt đầu → học sinh vào trận");
            Wait(() => false, 1.2f, teacher, student);
            Check(student.Room.elapsed > 0.5f, $"Đồng hồ trận chạy ({student.Room.elapsed:0.0}s)");

            student.ReportQuit();
            Check(Wait(() => live.state == RoomState.Finished && live.players[0].status == PlayerStatus.Done, 8, teacher, student),
                "Cả lớp xong → giáo viên thấy ván kết thúc");

            teacher.CloseRoom(live);
            Check(Wait(() => closedReason != null, 8, teacher, student), $"Cô đóng phòng → học sinh được báo: {closedReason}");
            Check(student.Room == null, "Học sinh đã ra khỏi phòng");
            teacher.StopHosting();

            // ---- Bài giao
            RoomInfo hw = null; created = false;
            teacher.Create(set, new RoomSettings { title = "Bài về nhà thử", teacher = "Cô Lan", kind = RoomKind.Assignment, days = 3, attemptLimit = 2 },
                (r, e) => { hw = r; created = true; });
            Wait(() => created, 30, teacher);
            Check(hw != null && hw.state == RoomState.Playing, "Tạo bài giao");
            if (hw == null) return;
            codes.Add(hw.code);
            Check(Math.Abs((hw.ClosesAt - DateTime.Now.AddDays(3)).TotalMinutes) < 2, $"Hạn nộp sau 3 ngày ({RoomInfo.When(hw.ClosesAt)})");

            joined = false;
            student.Join(hw.code, "Minh", e => { je = e; joined = true; });
            Wait(() => joined, 30, student);
            Check(je == JoinError.None, "Học sinh vào bài giao");
            Check(student.BeginAttempt(), "Bắt đầu lượt 1");
            student.ReportQuit();
            Check(student.BeginAttempt(), "Bắt đầu lượt 2");
            student.ReportQuit();
            Check(!student.BeginAttempt(), "Hết lượt (giới hạn 2)");
            Check(Wait(() => { var l = teacher.MyRooms; var r = Find(l, hw.id); return r != null && r.players.Count == 1 && r.players[0].attempts == 2; }, 12, teacher, student),
                "Danh sách phòng của cô thấy Minh đã làm 2 lượt");

            teacher.Extend(hw, 1);
            Wait(() => false, 1f, teacher);
            student.Leave();
            Wait(() => false, 1f, student);

            // ---- Dọn: xoá 2 phòng thử
            teacher.Delete(live);
            teacher.Delete(hw);
            Check(Wait(() => { var l = teacher.MyRooms; return l.Count == 0; }, 12, teacher), "Xoá phòng thử");
            Check(string.IsNullOrEmpty(err), "Không có lỗi từ máy chủ " + err);
        }

        static RoomInfo Find(IReadOnlyList<RoomInfo> list, string id)
        {
            foreach (var r in list) if (r.id == id) return r;
            return null;
        }
    }
}
