using System;
using System.Text;
using RuneMathMage.Data;
using UnityEngine;
using UnityEngine.Networking;

namespace RuneMathMage.Room
{
    /// <summary>
    /// Tài khoản người chơi (không bắt buộc). Mọi tài khoản như nhau: tạo phòng, vào phòng, soạn đề đều được.
    ///
    /// - Đăng nhập: game nhận token (gửi trong X-Account-Token) và ownerKey. ownerKey thay cho khoá chủ phòng của máy,
    ///   nên đăng nhập ở máy nào cũng thấy các phòng mình đã tạo. Sao, nhân vật đang dùng, tên hiển thị lấy theo tài khoản.
    /// - Đăng ký: khoá chủ phòng, sao và nhân vật hiện có trên máy được chuyển vào tài khoản mới (không mất gì).
    /// - Đăng xuất: trả lại khoá, sao, nhân vật của máy như lúc chưa đăng nhập.
    /// - Đang đăng nhập: cứ vài giây so sánh sao / nhân vật / tên với lần gửi trước, khác thì lưu lên máy chủ.
    /// </summary>
    public static class Account
    {
        const string TokenKey = "acc_token", UserKey = "acc_user", NameKey = "acc_name";
        const string GuestKeyKey = "acc_guest_key", GuestStarsKey = "acc_guest_stars", GuestCharKey = "acc_guest_char";
        const string TeacherKeyPref = "room_teacher_key";   // = CloudRoomService.TeacherKeyPref
        public const string PromptedKey = "acc_prompted";

        public static bool LoggedIn => Token.Length > 0;
        public static string Token => PlayerPrefs.GetString(TokenKey, "");
        public static string Username => PlayerPrefs.GetString(UserKey, "");
        public static string DisplayName => PlayerPrefs.GetString(NameKey, "");
        /// <summary>Đăng nhập / đăng xuất / hồ sơ đổi → sảnh vẽ lại ô hồ sơ.</summary>
        public static event Action Changed;

        // Lần gửi gần nhất (khác thì gửi lại)
        static int _sentStars = -1;
        static string _sentChar, _sentName;
        static bool _busy, _refreshed;
        static float _nextTick;

        [Serializable] class RegisterDto { public string username, password, displayName, deviceKey, character; public int stars; }
        [Serializable] class LoginDto { public string username, password; }
        [Serializable] class ProfileDto { public string displayName, character; public int stars; }
        [Serializable] class AccountDto { public string username, displayName, ownerKey, character, token; public int stars; }
        [Serializable] class ErrorDto { public string error = "", message = ""; }

        // ================================================================ gọi máy chủ
        /// <summary>Lấy địa chỉ máy chủ đang dùng; chưa nối thì tự tìm qua Adafruit IO (như khi vào Phòng học).</summary>
        static void WithServer(Core.GameApp app, Action<string, string> got)
        {
            if (Core.GameApp.RoomServerOnline) { got(Core.GameApp.RoomServerUrl, null); return; }
            app.AutoFindServer(err =>
            {
                if (err == null && Core.GameApp.RoomServerOnline) got(Core.GameApp.RoomServerUrl, null);
                else got(null, "Chưa kết nối được máy chủ. " + (err ?? "Kiểm tra mạng rồi thử lại."));
            }, force: true);
        }

        static void Call(string baseUrl, string method, string path, object body, string token, Action<long, string> done)
        {
            var w = new UnityWebRequest(baseUrl.TrimEnd('/') + path, method) { downloadHandler = new DownloadHandlerBuffer(), timeout = 20 };
            if (body != null)
            {
                w.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)));
                w.SetRequestHeader("Content-Type", "application/json");
            }
            if (!string.IsNullOrEmpty(token)) w.SetRequestHeader("X-Account-Token", token);
            w.SendWebRequest().completed += _ =>
            {
                long code = w.result == UnityWebRequest.Result.ConnectionError ? 0 : w.responseCode;
                string text = w.downloadHandler?.text ?? "";
                w.Dispose();
                done(code, text);
            };
        }

        static string ErrorText(long code, string text)
        {
            if (code == 0) return "Không kết nối được máy chủ. Kiểm tra mạng rồi thử lại.";
            try
            {
                var e = JsonUtility.FromJson<ErrorDto>(text);
                if (e != null && !string.IsNullOrEmpty(e.message)) return e.message;
            }
            catch (Exception) { }
            return code == 422 ? "Thông tin chưa hợp lệ, kiểm tra lại nhé." : $"Máy chủ báo lỗi ({code}).";
        }

        // ================================================================ đăng ký / đăng nhập / đăng xuất
        /// <summary>Tạo tài khoản. done(lỗi) — null là thành công (đã đăng nhập luôn).</summary>
        public static void Register(Core.GameApp app, string username, string password, string displayName, Action<string> done)
        {
            WithServer(app, (url, err) =>
            {
                if (url == null) { done(err); return; }
                var body = new RegisterDto
                {
                    username = username.Trim(), password = password, displayName = displayName.Trim(),
                    deviceKey = CloudRoomService.TeacherKey, stars = 0, character = CharacterCatalog.All[0].id,   // tài khoản mới bắt đầu từ 0 sao, nhân vật đầu tiên (không lấy sao của máy)
                };
                Call(url, "POST", "/api/account/register", body, null, (code, text) => Finish(app, code, text, done));
            });
        }

        public static void Login(Core.GameApp app, string username, string password, Action<string> done)
        {
            WithServer(app, (url, err) =>
            {
                if (url == null) { done(err); return; }
                Call(url, "POST", "/api/account/login", new LoginDto { username = username.Trim(), password = password }, null,
                     (code, text) => Finish(app, code, text, done));
            });
        }

        static void Finish(Core.GameApp app, long code, string text, Action<string> done)
        {
            if (code < 200 || code >= 300) { done(ErrorText(code, text)); return; }
            var acc = JsonUtility.FromJson<AccountDto>(text);
            if (acc == null || string.IsNullOrEmpty(acc.token)) { done("Máy chủ trả về dữ liệu lạ."); return; }
            // Giữ lại khoá / sao / nhân vật của máy để trả lại khi đăng xuất
            if (!LoggedIn)
            {
                PlayerPrefs.SetString(GuestKeyKey, CloudRoomService.TeacherKey);
                PlayerPrefs.SetInt(GuestStarsKey, Progress.TotalStars);
                PlayerPrefs.SetString(GuestCharKey, CharacterCatalog.Current.id);
            }
            PlayerPrefs.SetString(TokenKey, acc.token);
            PlayerPrefs.SetString(UserKey, acc.username);
            PlayerPrefs.SetString(TeacherKeyPref, acc.ownerKey);
            PlayerPrefs.SetInt(PromptedKey, 1);
            Apply(app, acc, keepHigherStars: false);
            RestartRooms(app);
            done(null);
            Changed?.Invoke();
        }

        /// <summary>Đăng xuất máy này: báo máy chủ (không chờ) rồi trả lại dữ liệu của máy.</summary>
        public static void Logout(Core.GameApp app)
        {
            if (!LoggedIn) return;
            string token = Token;
            if (Core.GameApp.RoomServerOnline) Call(Core.GameApp.RoomServerUrl, "POST", "/api/account/logout", null, token, (_, __) => { });
            ClearLocal(app);
        }

        static void ClearLocal(Core.GameApp app)
        {
            PlayerPrefs.DeleteKey(TokenKey);
            PlayerPrefs.DeleteKey(UserKey);
            PlayerPrefs.DeleteKey(NameKey);
            string guestKey = PlayerPrefs.GetString(GuestKeyKey, "");
            if (guestKey.Length >= 16) PlayerPrefs.SetString(TeacherKeyPref, guestKey);
            else PlayerPrefs.DeleteKey(TeacherKeyPref);   // CloudRoomService tự tạo khoá mới cho máy
            Progress.SetStars(PlayerPrefs.GetInt(GuestStarsKey, Progress.TotalStars));
            SelectCharacter(PlayerPrefs.GetString(GuestCharKey, ""));
            app.PlayerName = "Pháp sư";
            PlayerPrefs.Save();
            _sentStars = -1; _sentChar = _sentName = null; _refreshed = false;
            RestartRooms(app);
            Changed?.Invoke();
        }

        /// <summary>Dữ liệu tài khoản → máy: tên, sao, nhân vật.</summary>
        static void Apply(Core.GameApp app, AccountDto acc, bool keepHigherStars)
        {
            PlayerPrefs.SetString(NameKey, acc.displayName ?? "");
            if (!string.IsNullOrEmpty(acc.displayName)) app.PlayerName = acc.displayName;
            Progress.SetStars(keepHigherStars ? Mathf.Max(acc.stars, Progress.TotalStars) : acc.stars);
            SelectCharacter(acc.character);
            PlayerPrefs.Save();
            _sentStars = acc.stars; _sentChar = acc.character; _sentName = acc.displayName;
            _refreshed = true;
        }

        static void SelectCharacter(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            var def = CharacterCatalog.All.Find(c => c.id == id);
            if (def != null && def.Unlocked) CharacterCatalog.Select(def);
        }

        /// <summary>Đổi khoá chủ phòng → tạo lại dịch vụ phòng để danh sách "Phòng của tôi" tải theo khoá mới.</summary>
        static void RestartRooms(Core.GameApp app)
        {
            if (Core.GameApp.RoomServerOnline && app.Rooms.Room == null) app.UseRoomServer(true, Core.GameApp.RoomServerUrl);
        }

        // ================================================================ đồng bộ hồ sơ
        /// <summary>Gọi mỗi khung từ GameApp.Update.</summary>
        public static void Tick(Core.GameApp app)
        {
            if (!LoggedIn || _busy || Time.unscaledTime < _nextTick) return;
            _nextTick = Time.unscaledTime + 3f;
            if (string.IsNullOrEmpty(app.PlayerName) || app.PlayerName == "Pháp sư")
                if (DisplayName.Length > 0) app.PlayerName = DisplayName;   // mở lại game: lấy tên đã lưu
            if (!Core.GameApp.RoomServerOnline) { app.AutoFindServer(); return; }
            string url = Core.GameApp.RoomServerUrl, token = Token;

            if (!_refreshed)
            {
                // Mở game khi đang đăng nhập: lấy hồ sơ mới nhất (có thể đã chơi ở máy khác)
                _busy = true;
                Call(url, "GET", "/api/account/me", null, token, (code, text) =>
                {
                    _busy = false;
                    if (token != Token) return;
                    if (code == 401) { Expired(app); return; }
                    if (code < 200 || code >= 300) return;   // mất mạng: thử lại sau
                    var acc = JsonUtility.FromJson<AccountDto>(text);
                    if (acc == null) return;
                    if (!string.IsNullOrEmpty(acc.ownerKey)) PlayerPrefs.SetString(TeacherKeyPref, acc.ownerKey);
                    Apply(app, acc, keepHigherStars: true);   // sao kiếm lúc mất mạng không bị mất
                    Changed?.Invoke();
                });
                return;
            }

            int stars = Progress.TotalStars;
            string ch = CharacterCatalog.Current.id, name = app.PlayerName == "Pháp sư" ? DisplayName : app.PlayerName;
            if (stars == _sentStars && ch == _sentChar && name == _sentName) return;
            _busy = true;
            Call(url, "PUT", "/api/account/me", new ProfileDto { stars = stars, character = ch, displayName = name }, token, (code, text) =>
            {
                _busy = false;
                if (token != Token) return;
                if (code == 401) { Expired(app); return; }
                if (code < 200 || code >= 300) return;
                _sentStars = stars; _sentChar = ch; _sentName = name;
                if (name != DisplayName) { PlayerPrefs.SetString(NameKey, name); PlayerPrefs.Save(); Changed?.Invoke(); }
            });
        }

        static void Expired(Core.GameApp app)
        {
            ClearLocal(app);
            if (app.UIRoot is RectTransform rt) Core.RoomUI.Toast(rt, "Phiên đăng nhập đã hết. Đăng nhập lại để lưu sao vào tài khoản nhé.", 5f);
        }
    }
}
