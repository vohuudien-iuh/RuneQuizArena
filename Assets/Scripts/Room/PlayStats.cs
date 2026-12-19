using System;
using System.Collections.Generic;
using System.Text;
using RuneMathMage.Battle;
using UnityEngine;
using UnityEngine.Networking;

namespace RuneMathMage.Room
{
    /// <summary>
    /// Báo máy chủ phòng học cả khi chơi chế độ thường (không vào phòng), để dashboard Adafruit IO và trang /admin thấy:
    /// - Đang mở game: mỗi 30 giây gửi /api/play/ping (mã máy ngẫu nhiên, tên, đang ở sảnh / trận / phòng, nền tảng).
    ///   Máy chủ cộng vào ô "Học sinh online" và ghi nhật ký "… vừa mở game".
    /// - Chơi xong một trận thường: gửi /api/play/result (thắng/thua, boss, câu đúng, điểm, sao, thời gian).
    ///   Máy chủ ghi nhật ký và đẩy điểm lên biểu đồ "Điểm chơi thường".
    /// Chưa nối máy chủ thì tự tìm qua Adafruit IO; mất mạng thì giữ tối đa 5 kết quả, nối lại sẽ gửi bù.
    /// Mã máy KHÔNG phải khoá chủ phòng (khoá đó là bí mật), chỉ để máy chủ phân biệt các máy.
    /// </summary>
    public static class PlayStats
    {
        const string DeviceKey = "play_device_id";
        const float PingEvery = 30f, FindEvery = 60f;
        const int MaxPending = 5;

        [Serializable] class PingDto { public string deviceId, name, mode, platform; }
        [Serializable] class ResultDto
        {
            public string deviceId, name, platform, setTitle;
            public bool victory;
            public int score, answered, correct, bossesDefeated, bossCount, stars, seconds, maxCombo;
        }

        static readonly List<ResultDto> _pending = new List<ResultDto>();
        static float _nextPing, _nextFind;
        static bool _busy;
        static int _fails;
        static string _lastMode;

        public static string DeviceId
        {
            get
            {
                string id = PlayerPrefs.GetString(DeviceKey, "");
                if (id.Length < 8)
                {
                    id = Guid.NewGuid().ToString("N");
                    PlayerPrefs.SetString(DeviceKey, id);
                    PlayerPrefs.Save();
                }
                return id;
            }
        }

        static string Platform
        {
            get
            {
                switch (Application.platform)
                {
                    case RuntimePlatform.Android: return "Android";
                    case RuntimePlatform.IPhonePlayer: return "iPhone";
                    case RuntimePlatform.WebGLPlayer: return "Web";
                    case RuntimePlatform.OSXEditor:
                    case RuntimePlatform.WindowsEditor:
                    case RuntimePlatform.LinuxEditor: return "Unity Editor";
                    default: return "Máy tính";
                }
            }
        }

        static string Name(Core.GameApp app)
        {
            string n = app.PlayerName;
            if ((string.IsNullOrWhiteSpace(n) || n == "Pháp sư") && Account.DisplayName.Length > 0) n = Account.DisplayName;
            return string.IsNullOrWhiteSpace(n) ? "Pháp sư" : n.Trim();
        }

        static string Mode(Core.GameApp app) =>
            app.InStudentRoom || app.Rooms.IsHost ? "room" : app.InBattle ? "battle" : "menu";

        // ================================================================ gọi mỗi khung từ GameApp.Update
        public static void Tick(Core.GameApp app)
        {
            float now = Time.unscaledTime;
            if (!Core.GameApp.RoomServerOnline)
            {
                if (now >= _nextFind) { _nextFind = now + FindEvery; app.AutoFindServer(); }
                return;
            }
            string mode = Mode(app);
            bool changed = mode != _lastMode;   // vào / ra trận: báo ngay cho trang /admin đúng hơn
            if (_busy || (!changed && now < _nextPing)) return;
            _nextPing = now + PingEvery;
            _lastMode = mode;
            string url = Core.GameApp.RoomServerUrl;
            _busy = true;
            Post(url, "/api/play/ping", new PingDto { deviceId = DeviceId, name = Name(app), mode = mode, platform = Platform }, ok =>
            {
                _busy = false;
                if (!ok)
                {
                    // Địa chỉ tunnel có thể đã đổi: hỏng 2 lần liền thì tìm lại trên Adafruit IO
                    if (++_fails >= 2) { _fails = 0; app.AutoFindServer(force: true); }
                    return;
                }
                _fails = 0;
                FlushPending(url);
            });
        }

        // ================================================================ kết quả trận thường
        /// <summary>Gọi khi chơi xong một trận thường (không phải trận phòng học, không phải chơi thử của chủ phòng).</summary>
        public static void ReportResult(Core.GameApp app, BattleSession s, string setTitle)
        {
            if (s == null) return;
            var dto = new ResultDto
            {
                deviceId = DeviceId, name = Name(app), platform = Platform, setTitle = setTitle ?? "",
                victory = s.Phase == BattlePhase.Victory,
                score = s.Score, answered = s.QuestionsAnswered, correct = s.QuestionsCleared,
                bossesDefeated = s.Phase == BattlePhase.Victory ? s.Bosses.Count : s.BossIndex,
                bossCount = s.Bosses.Count, stars = s.TotalStars,
                seconds = Mathf.RoundToInt(s.TotalSeconds), maxCombo = s.MaxCombo,
            };
            if (!Core.GameApp.RoomServerOnline) { Queue(dto); return; }
            string url = Core.GameApp.RoomServerUrl;
            Post(url, "/api/play/result", dto, ok => { if (!ok) Queue(dto); });
        }

        static void Queue(ResultDto dto)
        {
            if (_pending.Count >= MaxPending) _pending.RemoveAt(0);
            _pending.Add(dto);
        }

        /// <summary>Gửi bù các trận chơi lúc mất mạng (cách nhau 9 giây vì máy chủ chặn gửi dồn).</summary>
        static void FlushPending(string url)
        {
            if (_pending.Count == 0) return;
            var dto = _pending[0];
            _pending.RemoveAt(0);
            Post(url, "/api/play/result", dto, ok =>
            {
                if (!ok) { _pending.Insert(0, dto); return; }
                if (_pending.Count > 0) _nextPing = Mathf.Min(_nextPing, Time.unscaledTime + 9f);
            });
        }

        // ================================================================ HTTP
        static void Post(string baseUrl, string path, object body, Action<bool> done)
        {
            var w = new UnityWebRequest(baseUrl.TrimEnd('/') + path, "POST")
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body))),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = 15,
            };
            w.SetRequestHeader("Content-Type", "application/json");
            w.SendWebRequest().completed += _ =>
            {
                bool ok = w.result == UnityWebRequest.Result.Success;
                w.Dispose();
                done?.Invoke(ok);
            };
        }
    }
}
