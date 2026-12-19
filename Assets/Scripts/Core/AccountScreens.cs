using System;
using RuneMathMage.Data;
using RuneMathMage.Room;
using RuneMathMage.UI;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RuneMathMage.Core
{
    /// <summary>
    /// Hộp Tài khoản trên sảnh: Đăng nhập / Đăng ký (chưa đăng nhập) hoặc thông tin + Đăng xuất (đã đăng nhập).
    /// Mọi tài khoản như nhau. Nút "Chơi không cần tài khoản" đóng hộp, game chạy như trước.
    ///
    /// Giao diện dùng bộ ảnh vẽ sẵn trong Resources/UI (cắt từ bộ UI nhóm gửi): khung vàng có ruy băng + nút X
    /// (AccFrame), ô nhập có biểu tượng (AccInputUser / AccInputPass, đã xoá chữ gợi ý in chìm), thẻ Đăng nhập xanh lá /
    /// Đăng ký tím, nút Chơi không cần tài khoản xanh dương, nút vàng ĐĂNG NHẬP (và bản trơn để viết chữ khác).
    /// Toạ độ dưới đây tính trên khung rộng W×H, gốc ở góc trên trái (y đi xuống).
    /// </summary>
    public static class AccountUI
    {
        // Khung 871×657 phóng lên 1160×875 (giữ tỉ lệ)
        const float W = 1160f, H = 875f, CX = 576f;
        static readonly Vector2 RibbonC = new Vector2(597, 129), CloseC = new Vector2(1079, 133);
        static readonly Color Lavender = new Color(0.78f, 0.78f, 1f, 0.75f);
        static readonly Color Ink = new Color(0.42f, 0.2f, 0.02f, 0.95f);

        static Action _closeHook;   // màn Đăng nhập toàn màn hình: đóng khung (khách / X / đăng nhập xong) → vào game

        /// <summary>Đóng khung; nếu đang ở màn Đăng nhập toàn màn hình thì đi tiếp vào game.</summary>
        static void Close(GameObject go)
        {
            Object.Destroy(go);
            var hook = _closeHook; _closeHook = null;
            hook?.Invoke();
        }

        /// <summary>Dựng khung Đăng nhập / Đăng ký vào sẵn một ô (màn Đăng nhập lúc mở game). onClose: đóng khung bằng
        /// bất cứ cách nào (Chơi không cần tài khoản, nút X, đăng nhập / đăng ký xong).</summary>
        public static void ShowIn(RectTransform slot, GameApp app, Action onClose)
        {
            _closeHook = onClose;
            BuildForm(slot, app, null, false, "");
        }

        /// <summary>Mở hộp. onChanged: gọi sau khi đăng nhập / đăng xuất (sảnh vẽ lại).</summary>
        public static void Show(RectTransform root, GameApp app, Action onChanged, bool register = false)
        {
            _closeHook = null;
            var overlay = UIKit.Image(root, "AccountOverlay", new Color(0.04f, 0.02f, 0.16f, 0.72f));
            UIKit.Stretch(overlay.rectTransform);
            overlay.raycastTarget = true;   // chặn bấm xuyên xuống sảnh
            if (Account.LoggedIn) BuildInfo(overlay.rectTransform, app, onChanged);
            else BuildForm(overlay.rectTransform, app, onChanged, register, "");
            Audio.Sfx.Play("whoosh_in", 0.4f, 1.3f);
        }

        // ---------------------------------------------------------------- khung và các mảnh ảnh
        static Sprite Art(string name) => GoldSkin.Load(name);

        /// <summary>Đặt rect theo góc trên trái (x, y) trong khung, kích thước (w, h).</summary>
        static void At(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
        }

        static RectTransform Frame(RectTransform overlay, string title)
        {
            for (int i = overlay.childCount - 1; i >= 0; i--) Object.Destroy(overlay.GetChild(i).gameObject);
            var holder = UIKit.Node("AccountBox", overlay).GetComponent<RectTransform>();
            UIKit.Place(holder, new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(W, H));
            holder.gameObject.AddComponent<PopIn>();
            var bg = UIKit.Image(holder, "Frame", Color.white, Art("AccFrame"));
            UIKit.Stretch(bg.rectTransform); bg.raycastTarget = true;

            var t = KidUI.Title(holder, title, 40, Color.white, new Color(0.24f, 0.08f, 0.45f));
            UIKit.Place(t.rectTransform, new Vector2(0f, 1f), new Vector2(RibbonC.x, -RibbonC.y + 4), new Vector2(400, 60), new Vector2(0.5f, 0.5f));
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 24; t.resizeTextMaxSize = 40;

            // Nút X đã vẽ sẵn trên khung → chỉ cần vùng bấm trong suốt
            var go = overlay.gameObject;
            var hit = UIKit.Image(holder, "Close", new Color(1f, 1f, 1f, 0f));
            UIKit.Place(hit.rectTransform, new Vector2(0f, 1f), new Vector2(CloseC.x, -CloseC.y), new Vector2(96, 96), new Vector2(0.5f, 0.5f));
            hit.raycastTarget = true;
            hit.gameObject.AddComponent<Button>().onClick.AddListener(() => { Audio.Sfx.Play("whoosh_in", 0.25f, 1.6f); Close(go); });
            return holder;
        }

        /// <summary>Nút là một ảnh vẽ sẵn (rê sáng, bấm tối). Chiều rộng tự tính theo tỉ lệ ảnh.</summary>
        static Button ArtButton(RectTransform parent, string art, float cx, float y, float h, Action onClick, out Image img)
        {
            img = UIKit.Image(parent, art, Color.white, Art(art));
            float w = img.sprite != null ? h * img.sprite.rect.width / img.sprite.rect.height : h * 2.5f;
            At(img.rectTransform, cx - w / 2f, y, w, h);
            img.raycastTarget = true; img.preserveAspect = true;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cols = b.colors;
            cols.highlightedColor = new Color(1.1f, 1.1f, 1.1f); cols.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            cols.selectedColor = Color.white; cols.disabledColor = new Color(0.55f, 0.55f, 0.6f, 0.9f);
            b.colors = cols;
            b.onClick.AddListener(() => { Audio.Sfx.Play("whoosh_in", 0.25f, 1.6f); onClick?.Invoke(); });
            return b;
        }

        /// <summary>Nút vàng trơn + chữ viết bằng code (cho nhãn không có sẵn trong ảnh).</summary>
        static Button GoldButton(RectTransform parent, string label, float cx, float y, float h, Action onClick)
        {
            var b = ArtButton(parent, "AccBtnGoldBlank", cx, y, h, onClick, out var img);
            var t = KidUI.Title(img.transform, label, 34, Color.white, Ink);
            UIKit.Stretch(t.rectTransform, img.rectTransform.sizeDelta.x * 0.17f, img.rectTransform.sizeDelta.x * 0.17f, 6, 10);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 20; t.resizeTextMaxSize = 34;
            return b;
        }

        /// <summary>Ô nhập dùng ảnh có biểu tượng; chữ gõ nằm sau biểu tượng. password = có con mắt bấm để hiện / ẩn.</summary>
        static InputField Field(RectTransform parent, bool password, string placeholder, float x, float y, float w, int limit)
        {
            var f = UIKit.Input(parent, placeholder, 30, InputField.ContentType.Standard, limit);
            var bg = f.GetComponent<Image>();
            bg.sprite = Art(password ? "AccInputPass" : "AccInputUser"); bg.color = Color.white; bg.type = Image.Type.Simple;
            float h = bg.sprite != null ? w * bg.sprite.rect.height / bg.sprite.rect.width : 90f;
            At((RectTransform)f.transform, x, y, w, h);
            f.gameObject.AddComponent<RectMask2D>();
            int font = Mathf.RoundToInt(Mathf.Clamp(h * 0.34f, 22f, 32f));
            float left = w * 0.165f, right = password ? w * 0.15f : w * 0.06f;
            foreach (var t in new[] { f.textComponent, (Text)f.placeholder })
            {
                UIKit.Stretch(t.rectTransform, left, right, 4, 6);
                t.fontSize = font; t.alignment = TextAnchor.MiddleLeft;
            }
            f.textComponent.color = Color.white; f.textComponent.fontStyle = FontStyle.Bold;
            ((Text)f.placeholder).color = Lavender;
            f.caretColor = KidUI.Gold; f.caretWidth = 3;
            f.selectionColor = new Color(1f, 0.85f, 0.4f, 0.35f);
            var spr = bg.sprite; f.transition = Selectable.Transition.None;
            if (password)
            {
                f.contentType = InputField.ContentType.Password; f.asteriskChar = '•';
                // Con mắt vẽ sẵn ở mép phải: bấm để hiện / ẩn mật khẩu
                var eye = UIKit.Image(f.transform, "Eye", new Color(1f, 1f, 1f, 0f));
                UIKit.Place(eye.rectTransform, new Vector2(1f, 0.5f), new Vector2(-w * 0.075f, 0), new Vector2(h * 0.9f, h * 0.9f), new Vector2(0.5f, 0.5f));
                eye.raycastTarget = true;
                eye.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    f.contentType = f.contentType == InputField.ContentType.Password ? InputField.ContentType.Standard : InputField.ContentType.Password;
                    f.ForceLabelUpdate();
                });
            }
            return f;
        }

        static Text Line(RectTransform parent, string text, int size, Color col, float y, float h, float w = 980f)
        {
            var t = UIKit.Label(parent, text, size, col, TextAnchor.MiddleCenter, FontStyle.Bold);
            At(t.rectTransform, CX - w / 2f, y, w, h);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.supportRichText = true;
            var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0.05f, 0.02f, 0.2f, 0.8f); sh.effectDistance = new Vector2(2, -2);
            return t;
        }

        // ---------------------------------------------------------------- chưa đăng nhập
        static void BuildForm(RectTransform overlay, GameApp app, Action onChanged, bool register, string userText, string notice = null)
        {
            var box = Frame(overlay, register ? "TẠO TÀI KHOẢN" : "ĐĂNG NHẬP");

            // Hai thẻ chuyển chế độ: thẻ đang chọn sáng và to hơn một chút, thẻ kia mờ
            var tabIn = ArtButton(box, "AccBtnLoginTab", CX - 150, 186, 90, null, out var inImg);
            var tabUp = ArtButton(box, "AccBtnRegisterTab", CX + 150, 186, 90, null, out var upImg);
            var (on, off) = register ? (upImg, inImg) : (inImg, upImg);
            on.rectTransform.localScale = Vector3.one * 1.06f;
            off.color = new Color(0.62f, 0.62f, 0.75f, 0.9f);

            InputField user, name = null, pass, pass2 = null;
            if (register)
            {
                const float fw = 480f, lx = CX - fw - 12f, rx = CX + 12f;
                user = Field(box, false, "Tên đăng nhập", lx, 312, fw, 24);
                name = Field(box, false, "Tên hiện trong game", rx, 312, fw, 40);
                pass = Field(box, true, "Mật khẩu (≥ 6 ký tự)", lx, 418, fw, 72);
                pass2 = Field(box, true, "Nhập lại mật khẩu", rx, 418, fw, 72);
                name.text = app.PlayerName == "Pháp sư" ? "" : app.PlayerName;
            }
            else
            {
                const float fw = 720f;
                user = Field(box, false, "Tên đăng nhập...", CX - fw / 2f, 300, fw, 24);
                pass = Field(box, true, "Mật khẩu...", CX - fw / 2f, 425, fw, 72);
            }
            user.text = userText;

            var status = Line(box, register ? "Tài khoản mới bắt đầu từ 0 sao. Các phòng đã tạo trên máy này sẽ chuyển vào tài khoản."
                                            : "Đăng nhập để giữ sao, nhân vật và phòng của bạn trên mọi máy.",
                              23, new Color(0.86f, 0.86f, 1f), 548, 64, 900);
            if (notice != null) { status.text = notice; status.color = new Color(0.55f, 1f, 0.6f); }

            tabIn.onClick.AddListener(() => { if (register) BuildForm(overlay, app, onChanged, false, user.text); });
            tabUp.onClick.AddListener(() => { if (!register) BuildForm(overlay, app, onChanged, true, user.text); });

            var go = overlay.gameObject;
            ArtButton(box, "AccBtnGuest", CX - 190, 640, 124, () => Close(go), out _);
            Button submit = null;
            Action send = () =>
            {
                string u = user.text.Trim(), p = pass.text;
                string bad = u.Length < 3 ? "Nhập tên đăng nhập (ít nhất 3 ký tự)."
                           : u.Contains(" ") ? "Tên đăng nhập viết liền, không có dấu cách."
                           : p.Length < 6 ? "Mật khẩu cần ít nhất 6 ký tự."
                           : register && pass2.text != p ? "Hai lần nhập mật khẩu chưa giống nhau."
                           : null;
                if (bad != null) { Say(status, bad, true); return; }
                Say(status, "Đang kết nối máy chủ…", false);
                submit.interactable = false;
                Action<string> done = err =>
                {
                    if (go == null) return;   // đã đóng hộp trong lúc chờ
                    submit.interactable = true;
                    if (err != null) { Say(status, err, true); return; }
                    if (register)
                    {
                        // Tạo xong không vào game luôn: thoát phiên vừa tạo, chuyển sang thẻ Đăng nhập (điền sẵn tên) để đăng nhập lại
                        Account.Logout(app);
                        BuildForm(overlay, app, onChanged, false, u, "Tạo tài khoản xong! Nhập mật khẩu để đăng nhập nhé.");
                        return;
                    }
                    var toastRoot = (RectTransform)overlay.parent;
                    bool fullScreen = _closeHook != null;
                    Close(go);
                    if (!fullScreen) RoomUI.Toast(toastRoot, $"Chào {Account.DisplayName}!", 4f);
                    onChanged?.Invoke();
                };
                if (register) Account.Register(app, u, p, name.text, done);
                else Account.Login(app, u, p, done);
            };
            submit = register ? GoldButton(box, "TẠO TÀI KHOẢN", CX + 190, 640, 124, send)
                              : ArtButton(box, "AccBtnLogin", CX + 190, 640, 124, send, out _);
            // Enter ở ô mật khẩu cuối = bấm nút chính
            (register ? pass2 : pass).onEndEdit.AddListener(_ =>
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) && submit.interactable) send();
            });
        }

        static void Say(Text status, string msg, bool error)
        {
            status.text = msg;
            status.color = error ? new Color(1f, 0.6f, 0.58f) : new Color(0.86f, 0.86f, 1f);
        }

        // ---------------------------------------------------------------- đã đăng nhập
        static void BuildInfo(RectTransform overlay, GameApp app, Action onChanged)
        {
            var box = Frame(overlay, "TÀI KHOẢN");
            var name = Line(box, Account.DisplayName, 54, KidUI.Gold, 210, 80);
            name.GetComponent<Shadow>().effectDistance = new Vector2(3, -3);
            Line(box, "@" + Account.Username, 28, new Color(0.86f, 0.86f, 1f), 290, 44);

            // Hai ô số liệu: sao + nhân vật đang dùng
            string[] heads = { "Sao đã có", "Nhân vật" };
            string[] vals = { Progress.TotalStars.ToString(), CharacterCatalog.Current.name };
            for (int i = 0; i < 2; i++)
            {
                var tile = KidUI.Block(box, "Tile", new Color(0.12f, 0.1f, 0.42f, 0.85f), 26f, true);
                At(tile.rectTransform, CX - 430 + i * 450, 360, 410, 130);
                KidUI.Stroke(tile.transform, new Color(1f, 0.8f, 0.35f, 0.8f), 2.5f);
                var hd = UIKit.Label(tile.transform, heads[i], 24, new Color(0.8f, 0.8f, 1f), TextAnchor.UpperCenter, FontStyle.Bold);
                UIKit.Stretch(hd.rectTransform, 8, 8, 14, 70);
                var v = KidUI.Title(tile.transform, vals[i], 42, KidUI.Gold, Ink);
                UIKit.Stretch(v.rectTransform, 8, 8, 52, 10);
            }
            Line(box, "Sao, nhân vật, tên và các phòng bạn tạo được lưu theo tài khoản: đăng nhập máy khác vẫn còn nguyên.",
                 22, new Color(0.86f, 0.86f, 1f), 512, 70, 880);

            var go = overlay.gameObject;
            var logout = GoldButton(box, "ĐĂNG XUẤT", CX - 190, 640, 124, () =>
                RoomUI.Confirm(overlay, "Đăng xuất khỏi tài khoản?", "Đăng xuất", RoomUI.SecondaryCol, () =>
                {
                    Account.Logout(app);
                    Object.Destroy(go);
                    app.ShowLogin();   // giống nút Đăng xuất trong Cài đặt: về màn Đăng nhập toàn màn hình
                }));
            ((Image)logout.targetGraphic).color = new Color(0.78f, 0.74f, 0.95f);   // nút phụ: vàng ngả tím nhạt
            GoldButton(box, "XONG", CX + 190, 640, 124, () => Object.Destroy(go));
        }

        /// <summary>Hộp hiện ra: phóng nhẹ từ 0,9 → 1 trong 0,18 giây.</summary>
        class PopIn : MonoBehaviour
        {
            float _t;
            void Update()
            {
                _t += Time.unscaledDeltaTime / 0.18f;
                float k = Mathf.Clamp01(_t), e = 1f - (1f - k) * (1f - k);
                transform.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, e);
                if (k >= 1f) enabled = false;
            }
        }
    }
    /// <summary>
    /// Màn Đăng nhập lúc mở game (chưa đăng nhập): toàn màn hình, không có sảnh phía sau.
    /// Nền lâu đài phủ tím nhẹ, logo game ở góc trên trái (nhịp thở), khung Đăng nhập / Đăng ký chính giữa màn,
    /// pháp sư đọc sách góc dưới trái, sao lấp lánh. Chơi không cần tài khoản / X / đăng nhập xong → vào sảnh (hoặc phòng trong link).
    /// </summary>
    public class LoginScreen : ScreenBase
    {
        readonly Action _next;
        bool _left;

        public LoginScreen(GameApp app, Action next) : base(app, "LoginScreen")
        {
            _next = next;
            var fill = UIKit.Image(Root, "Fill", new Color(0.16f, 0.1f, 0.42f));
            UIKit.Stretch(fill.rectTransform); fill.raycastTarget = true;
            var bgTex = Resources.Load<Texture2D>("UI/LobbyBackground");
            if (bgTex != null)
            {
                var bg = UIKit.Node("Background", Root).AddComponent<RawImage>();
                bg.texture = bgTex; bg.raycastTarget = false;
                var fit = bg.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = (float)bgTex.width / bgTex.height;
            }
            // Phủ tím nhẹ đều cả màn cho khung và logo nổi lên
            var shade = UIKit.Image(Root, "Shade", new Color(0.12f, 0.05f, 0.32f, 0.38f));
            UIKit.Stretch(shade.rectTransform); shade.raycastTarget = false;

            // Logo ở góc trên trái, khung đăng nhập nằm chính giữa màn
            var logoTex = Resources.Load<Texture2D>("UI/GameLogo");
            if (logoTex != null)
            {
                var logo = UIKit.Node("GameLogo", Root).AddComponent<RawImage>();
                logo.texture = logoTex; logo.raycastTarget = false;
                float lw = 420f, lh = lw * logoTex.height / logoTex.width;
                UIKit.Place(logo.rectTransform, new Vector2(0f, 1f), new Vector2(24 + lw / 2f, -14 - lh / 2f), new Vector2(lw, lh), new Vector2(0.5f, 0.5f));
                logo.gameObject.AddComponent<LogoBreath>();
            }

            // Pháp sư đọc sách ở góc dưới trái, nhún nhẹ
            var wizTex = Resources.Load<Texture2D>("UI/WizardReading");
            if (wizTex != null)
            {
                var wiz = UIKit.Node("Wizard", Root).AddComponent<RawImage>();
                wiz.texture = wizTex; wiz.raycastTarget = false;
                float wh = 340f, ww = wh * wizTex.width / wizTex.height;
                UIKit.Place(wiz.rectTransform, new Vector2(0f, 0f), new Vector2(30, 16), new Vector2(ww, wh), new Vector2(0f, 0f));
                var bob = wiz.gameObject.AddComponent<UiBob>(); bob.amp = 7f; bob.speed = 1.2f;
            }

            // Sao lấp lánh rải khắp màn (cố định chỗ, nhấp nháy lệch nhịp)
            var rnd = new System.Random(7);
            for (int i = 0; i < 22; i++)
            {
                var star = UIKit.Image(Root, "Sparkle", new Color(1f, 0.93f, 0.6f, 0.8f), UIKit.Circle);
                float size = 6 + (float)rnd.NextDouble() * 10f;
                UIKit.Place(star.rectTransform, new Vector2((float)rnd.NextDouble(), (float)rnd.NextDouble()), Vector2.zero, new Vector2(size, size));
                star.raycastTarget = false;
                star.gameObject.AddComponent<Twinkle>().phase = (float)rnd.NextDouble() * 6.28f;
            }

            // Khung đăng nhập (ảnh 1160×875) thu nhỏ, chính giữa màn
            var slot = UIKit.Node("AccountSlot", Root).GetComponent<RectTransform>();
            UIKit.Place(slot, new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(1160, 875));
            slot.localScale = Vector3.one * 0.86f;
            AccountUI.ShowIn(slot, app, Leave);
            Audio.Sfx.Play("whoosh_in", 0.4f, 1.3f);
        }

        void Leave()
        {
            if (_left) return;
            _left = true;
            _next?.Invoke();
        }

        public override void Dispose()
        {
            _left = true;
            base.Dispose();
        }
    }

    /// <summary>Chấm sáng nhấp nháy (màn Đăng nhập).</summary>
    public class Twinkle : MonoBehaviour
    {
        public float phase;
        Image _img;
        void Awake() => _img = GetComponent<Image>();
        void Update()
        {
            float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 1.7f + phase);
            if (_img != null) { var c = _img.color; c.a = 0.15f + 0.75f * k; _img.color = c; }
            transform.localScale = Vector3.one * (0.7f + 0.5f * k);
        }
    }
}
