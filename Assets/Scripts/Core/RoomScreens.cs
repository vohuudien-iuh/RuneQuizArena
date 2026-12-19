using System;
using System.Collections.Generic;
using RuneMathMage.Battle;
using RuneMathMage.Data;
using RuneMathMage.Room;
using RuneMathMage.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RuneMathMage.Core
{
    // =====================================================================
    //  PHÒNG HỌC — các màn hình
    //   Sảnh Phòng học ─┬─ Học sinh: Nhập mã → Phòng (chờ cô bắt đầu / bài giao: Bắt đầu làm bài) → Trận → Phòng (xem hạng)
    //                   └─ Giáo viên: Phòng học của tôi ─┬─ + Tạo phòng mới: (1) chọn nguồn câu hỏi → (2) soạn câu hỏi → (3) cài đặt
    //                                                   └─ Chi tiết phòng: Tổng quan · Bảng xếp hạng · Thống kê câu hỏi · Câu hỏi
    //  Quy tắc giao diện chung:
    //   · Mỗi màn tối đa MỘT nút chính (cam). Nút phụ cùng một màu xám tím. Màu đỏ chỉ dùng trong hộp xác nhận xoá.
    //   · Quay lại luôn là nút mũi tên tròn ở góc trên bên trái. Nút đặt cạnh thứ nó tác động.
    //   · Chọn một trong nhiều: thanh chọn liền khối (Segmented). Bật / tắt: công tắc gạt.
    //   · Cỡ chữ 4 mức: tiêu đề 46 · mục 26 · nội dung 24 · chú thích 21.
    // =====================================================================

    /// <summary>Khối giao diện dùng chung cho các màn phòng học (toạ độ neo góc trên-trái của khung cha, y âm đi xuống).</summary>
    public static class RoomUI
    {
        public static readonly Vector2 PageSize = new Vector2(1840, 980);
        // Bảng màu đồng bộ với sảnh chính: khung tím kẹo viền vàng, thẻ tím đậm viền tím nhạt, nút chính vàng như "CHƠI NGAY"
        public static readonly Color PanelCol = new Color(0.26f, 0.22f, 0.62f, 0.97f);
        public static readonly Color CardCol = new Color(0.17f, 0.15f, 0.45f, 0.96f);
        public static readonly Color CardHi = new Color(0.36f, 0.28f, 0.7f, 1f);
        public static readonly Color Lav = new Color(0.8f, 0.76f, 1f, 0.45f);
        public static readonly Color Line = new Color(0.85f, 0.8f, 1f, 0.28f);
        public static readonly Color Soft = new Color(0.87f, 0.86f, 1f);
        public static readonly Color GoldText = new Color(1f, 0.84f, 0.3f);
        public static readonly Color TitleInk = new Color(0.2f, 0.11f, 0.46f);
        public static readonly Color FrameGold = new Color(1f, 0.82f, 0.4f);
        public static readonly Color PrimaryCol = KidUI.Yellow;
        public static readonly Color SecondaryCol = new Color(0.38f, 0.31f, 0.83f);
        public static readonly Color PaperCol = new Color(1f, 0.96f, 0.88f);
        public static readonly Color PaperInk = new Color(0.27f, 0.2f, 0.5f);
        public static readonly Color WaitCol = new Color(1f, 0.8f, 0.3f);
        public static readonly Color LiveCol = new Color(0.47f, 0.87f, 1f);
        public static readonly Color GoodCol = new Color(0.45f, 0.95f, 0.55f);
        public static readonly Color MutedCol = new Color(0.66f, 0.68f, 0.8f);
        public static readonly Color BadCol = new Color(1f, 0.52f, 0.5f);
        public static readonly Color DangerText = new Color(1f, 0.6f, 0.6f);
        static readonly Color SegInk = new Color(0.25f, 0.15f, 0.02f);

        /// <summary>Ảnh nền sảnh phủ kín màn + lớp tối cho dễ đọc.</summary>
        public static void Backdrop(RectTransform root)
        {
            var bg = UIKit.Node("Backdrop", root).AddComponent<RawImage>();
            bg.texture = Resources.Load<Texture2D>("UI/LobbyBackground");
            bg.raycastTarget = false;
            UIKit.Stretch(bg.rectTransform);
            var fit = bg.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = 1672f / 941f;
            var dim = UIKit.Image(root, "Dim", new Color(0.1f, 0.06f, 0.3f, 0.28f));
            UIKit.Stretch(dim.rectTransform);
            dim.raycastTarget = false;
        }

        /// <summary>
        /// Khung kẹo tím như bảng giữa của sảnh: bóng đổ + gờ dưới + thân chuyển sắc + viền vàng + viền tím nhạt bên trong + sao vàng ở 4 góc.
        /// Đặt giữa khung cha, trả về thân khung (nhận bấm để chặn xuyên xuống dưới).
        /// </summary>
        public static Image Frame(Transform parent, string name, Vector2 size, Vector2 pos, bool stars = true)
        {
            var holder = UIKit.Node(name, parent).GetComponent<RectTransform>();
            UIKit.Place(holder, new Vector2(0.5f, 0.5f), pos, size);
            var gold = GoldFrame();
            if (gold != null)
            {
                // Khung vàng đồng bộ bảng giữa sảnh (Resources/UI/RoomFrame.png, cắt 9 mảnh: góc giữ nguyên, cạnh kéo giãn theo cỡ hộp).
                // Viền vàng nằm ngoài mép hộp → vùng đặt nội dung giữ nguyên như khung tím cũ.
                float m = Mathf.Max(1.3f, 900f / Mathf.Min(size.x, size.y * 1.5f)), o = 30f / m;
                var shade = KidUI.Block(holder, "Shadow", new Color(0.08f, 0.04f, 0.25f, 0.35f), 44f);
                UIKit.Stretch(shade.rectTransform, -o + 4, -o + 4, 10, -o - 16);
                shade.raycastTarget = false;
                var art = UIKit.Image(holder, "GoldFrame", Color.white, gold);
                art.type = Image.Type.Sliced;
                art.pixelsPerUnitMultiplier = m;
                UIKit.Stretch(art.rectTransform, -o, -o, -o * 0.8f, -o * 1.1f);
                art.raycastTarget = false;
                var hit = UIKit.Image(holder, "Body", new Color(0f, 0f, 0f, 0f));
                UIKit.Stretch(hit.rectTransform);
                hit.raycastTarget = true;   // chặn bấm xuyên xuống dưới
                return hit;
            }
            var shadow = KidUI.Block(holder, "Shadow", new Color(0.08f, 0.04f, 0.25f, 0.45f), 44f);
            UIKit.Stretch(shadow.rectTransform, -6, -6, 14, -22);
            var lip = KidUI.Block(holder, "Lip", new Color(0.15f, 0.1f, 0.4f), 40f);
            UIKit.Stretch(lip.rectTransform, 0, 0, 8, -10);
            var body = KidUI.Block(holder, "Body", PanelCol, 40f, true);
            UIKit.Stretch(body.rectTransform);
            body.raycastTarget = true;
            KidUI.Stroke(body.transform, FrameGold, 3.5f);
            KidUI.Stroke(body.transform, new Color(0.62f, 0.55f, 1f, 0.55f), 2f, -10f);
            if (stars)
                foreach (var corner in new[] { new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f) })
                {
                    var st = UIKit.Image(holder, "CornerStar", new Color(1f, 0.84f, 0.3f), UiIcons.Star);
                    UIKit.Place(st.rectTransform, corner, new Vector2(corner.x < 0.5f ? 6 : -6, corner.y > 0.5f ? -6 : 6), new Vector2(40, 40), new Vector2(0.5f, 0.5f));
                    st.raycastTarget = false;
                    var so = st.gameObject.AddComponent<Outline>(); so.effectColor = new Color(0.6f, 0.32f, 0.02f); so.effectDistance = new Vector2(1.5f, -1.5f);
                }
            return body;
        }

        static Sprite _goldFrame; static bool _goldTried;
        /// <summary>Khung vàng trơn (không ruy băng / nút X) dạng 9 mảnh; null nếu thiếu ảnh → dùng khung tím vẽ bằng code.</summary>
        static Sprite GoldFrame()
        {
            if (_goldTried) return _goldFrame;
            _goldTried = true;
            var tex = Resources.Load<Texture2D>("UI/RoomFrame");
            if (tex != null)
                _goldFrame = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(300f, 180f, 300f, 170f));   // trái, dưới, phải, trên: chừa trọn hoa văn góc
            return _goldFrame;
        }

        /// <summary>Tiêu đề lớn kiểu logo game: chữ vàng viền tím đậm.</summary>
        public static Text BigTitle(Transform parent, string text, float x, float y, float w, float h = 66, int size = 46)
        {
            var t = KidUI.Title(parent, text, size, GoldText, TitleInk, TextAnchor.MiddleLeft);
            t.GetComponent<Outline>().effectDistance = new Vector2(3f, -3f);
            UIKit.Place(t.rectTransform, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, h), new Vector2(0f, 1f));
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 26; t.resizeTextMaxSize = size;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        /// <summary>Nút quay lại: ô vuông tím kẹo có mũi tên trái.</summary>
        public static KidButton BackButton(Transform parent, UnityAction onBack, float x, float y, float s = 80)
        {
            var back = Btn(parent, "", SecondaryCol, onBack, x, y, s, s, 30);
            var ic = UIKit.Image(back.Body.transform, "Icon", Color.white, UiIcons.ChevronLeft);
            UIKit.Stretch(ic.rectTransform, s * 0.24f, s * 0.24f, s * 0.22f, s * 0.26f); ic.raycastTarget = false;
            ic.gameObject.AddComponent<Shadow>().effectColor = new Color(0.1f, 0.05f, 0.3f, 0.7f);
            return back;
        }

        /// <summary>Ô biểu tượng vuông tím kẹo (đầu dòng của biểu mẫu).</summary>
        public static Image IconBadge(Transform parent, Sprite icon, float x, float y, float s = 76, Color? col = null)
        {
            var c = col ?? SecondaryCol;
            var lip = KidUI.Block(parent, "IconLip", KidUI.Darker(c), 18f);
            UIKit.Place(lip.rectTransform, new Vector2(0f, 1f), new Vector2(x, y - 6), new Vector2(s, s), new Vector2(0f, 1f));
            var b = KidUI.Block(parent, "IconBadge", c, 18f, true);
            UIKit.Place(b.rectTransform, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(s, s), new Vector2(0f, 1f));
            KidUI.Stroke(b.transform, new Color(1f, 1f, 1f, 0.45f), 2f, -3f);
            var ic = UIKit.Image(b.transform, "Icon", Color.white, icon);
            UIKit.Stretch(ic.rectTransform, s * 0.2f, s * 0.2f, s * 0.2f, s * 0.2f); ic.raycastTarget = false;
            ic.gameObject.AddComponent<Shadow>().effectColor = new Color(0.1f, 0.05f, 0.3f, 0.6f);
            return b;
        }

        /// <summary>Ô nhập kiểu game: nền tím đậm, viền tím nhạt, chữ trắng.</summary>
        public static void StyleInput(InputField f)
        {
            var bg = f.GetComponent<Image>();
            bg.sprite = KidUI.Flat; KidUI.Round(bg, 16f);
            bg.color = new Color(0.13f, 0.11f, 0.38f, 0.96f);
            KidUI.Stroke(f.transform, Lav, 2f);
            f.textComponent.color = Color.white;
            f.placeholder.color = new Color(0.78f, 0.76f, 0.95f, 0.6f);
            f.caretColor = GoldText;
        }

        /// <summary>
        /// Ô sổ xuống: bấm mở danh sách lựa chọn nổi phía dưới (hoặc phía trên nếu sát đáy). light = nền trắng trên giấy kem.
        /// popupRoot: khung phủ toàn màn để đặt danh sách lên trên mọi thứ.
        /// </summary>
        public static Text Dropdown(Transform parent, RectTransform popupRoot, string[] options, int selected, Action<int> onPick,
            float x, float y, float w, float h, bool light = false, bool enabled = true)
        {
            var field = KidUI.Block(parent, "Dropdown", light ? Color.white : new Color(0.13f, 0.11f, 0.38f, 0.96f), 16f);
            UIKit.Place(field.rectTransform, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, h), new Vector2(0f, 1f));
            KidUI.Stroke(field.transform, light ? new Color(0.72f, 0.66f, 0.9f) : Lav, 2f);
            Color ink = light ? PaperInk : Color.white;
            if (!enabled) ink.a = 0.45f;
            string cur = selected >= 0 && selected < options.Length ? options[selected] : "Chọn…";
            SplitOption(cur, out string left, out string right);
            float rw = 0f;
            if (right != null)
            {
                Txt(field.transform, right, 23, light ? new Color(0.45f, 0.4f, 0.65f) : Soft, TextAnchor.MiddleRight, w - h - 170, 0, 150, h, true);
                rw = 160f;
            }
            var t = Txt(field.transform, left, 26, ink, TextAnchor.MiddleLeft, 22, 0, w - h - 30 - rw, h, true);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 16; t.resizeTextMaxSize = 26;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            var chev = KidUI.Block(field.transform, "Chevron", light ? new Color(0.9f, 0.87f, 1f) : new Color(1f, 1f, 1f, 0.12f), 12f);
            UIKit.Place(chev.rectTransform, new Vector2(1f, 0.5f), new Vector2(-8, 0), new Vector2(h - 16, h - 16), new Vector2(1f, 0.5f));
            var ci = UIKit.Image(chev.transform, "Icon", light ? SecondaryCol : Soft, UiIcons.ChevronDown);
            UIKit.Stretch(ci.rectTransform, (h - 16) * 0.22f, (h - 16) * 0.22f, (h - 16) * 0.22f, (h - 16) * 0.22f); ci.raycastTarget = false;
            if (!enabled) return t;
            field.raycastTarget = true;
            var b = field.gameObject.AddComponent<Button>();
            var cols = b.colors; cols.highlightedColor = new Color(0.94f, 0.94f, 1f); cols.pressedColor = new Color(0.85f, 0.85f, 0.9f); b.colors = cols;
            b.onClick.AddListener(() => { Audio.Sfx.Play("whoosh_in", 0.25f, 1.6f); OpenList(field.rectTransform, popupRoot, options, selected, onPick); });
            return t;
        }

        /// <summary>Lựa chọn dạng "tên\tghi chú": tên bên trái, ghi chú (số câu...) mờ bên phải.</summary>
        static void SplitOption(string s, out string left, out string right)
        {
            int k = s.IndexOf('\t');
            left = k < 0 ? s : s.Substring(0, k);
            right = k < 0 ? null : s.Substring(k + 1);
        }

        static void OpenList(RectTransform field, RectTransform popupRoot, string[] options, int selected, Action<int> onPick)
        {
            var catcher = UIKit.Image(popupRoot, "DropdownList", new Color(0f, 0f, 0f, 0f));
            UIKit.Stretch(catcher.rectTransform);
            catcher.raycastTarget = true;
            var go = catcher.gameObject;
            catcher.gameObject.AddComponent<Button>().onClick.AddListener(() => Object.Destroy(go));

            const float rowH = 64f, gap = 6f, pad = 10f;
            float w = field.rect.width;
            var c = new Vector3[4];
            field.GetWorldCorners(c);
            Vector2 bl = popupRoot.InverseTransformPoint(c[0]), tl = popupRoot.InverseTransformPoint(c[1]);
            // Mở về phía còn nhiều chỗ hơn; số dòng hiện vừa khoảng trống đó (tối đa 7, còn lại cuộn)
            var area = popupRoot.rect;
            float below = bl.y - area.yMin - 24f, above = area.yMax - tl.y - 24f;
            float need = Mathf.Min(options.Length, 5) * (rowH + gap) + pad * 2f;   // ưu tiên mở xuống nếu thấy được ít nhất 5 dòng
            bool down = below >= need || below >= above;
            float room = down ? below : above;
            int visible = Mathf.Clamp(Mathf.FloorToInt((room - pad * 2f) / (rowH + gap)), 2, Mathf.Min(options.Length, 7));
            visible = Mathf.Min(visible, options.Length);
            float listH = visible * (rowH + gap) + pad * 2f;
            var box = KidUI.Block(catcher.transform, "List", Color.white, 18f);
            box.raycastTarget = true;
            var rt = box.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0f, down ? 1f : 0f);
            rt.sizeDelta = new Vector2(w, listH);
            rt.anchoredPosition = (down ? bl + new Vector2(0, -8) : tl + new Vector2(0, 8)) - popupRoot.rect.center;
            KidUI.Stroke(box.transform, SecondaryCol, 3f);
            box.gameObject.AddComponent<Shadow>().effectColor = new Color(0.05f, 0.02f, 0.2f, 0.45f);
            var list = Scroll(box.transform, pad, -pad, w - pad * 2f, listH - pad * 2f, gap);
            list.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(0, options.Length > visible ? 12 : 0, 0, 0);
            for (int i = 0; i < options.Length; i++)
            {
                int idx = i;
                bool on = i == selected;
                var row = KidUI.Block(list, "Option", on ? KidUI.Yellow : new Color(0.95f, 0.93f, 1f), 12f, on);
                UIKit.Layout(row, prefH: rowH);
                row.raycastTarget = true;
                var rb = row.gameObject.AddComponent<Button>();
                var cols = rb.colors; cols.highlightedColor = new Color(0.86f, 0.84f, 1f); rb.colors = cols;
                rb.onClick.AddListener(() => { Audio.Sfx.Play("whoosh_in", 0.25f, 1.6f); Object.Destroy(go); if (idx != selected) onPick?.Invoke(idx); });
                SplitOption(options[i], out string left, out string right);
                float tw = w - pad * 2f - 40;
                if (right != null)
                {
                    Txt(row.transform, right, 22, on ? new Color(0.45f, 0.28f, 0.05f) : new Color(0.45f, 0.4f, 0.65f), TextAnchor.MiddleRight, tw - 150, 0, 150, rowH, true);
                    tw -= 160f;
                }
                var t = Txt(row.transform, left, 25, on ? new Color(0.3f, 0.17f, 0.02f) : PaperInk, TextAnchor.MiddleLeft, 18, 0, tw, rowH, true);
                t.resizeTextForBestFit = true; t.resizeTextMinSize = 15; t.resizeTextMaxSize = 25;
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            }
            if (selected > visible - 1 && options.Length > visible)
            {
                Canvas.ForceUpdateCanvases();
                var sr = box.GetComponentInChildren<ScrollRect>();
                sr.verticalNormalizedPosition = 1f - Mathf.Clamp01((float)selected / (options.Length - 1));
            }
        }

        /// <summary>
        /// Khung trang chuẩn: nút quay lại tròn (trên-trái), tiêu đề vàng, dòng phụ, vạch ngăn. Nội dung đặt từ y = -160 tới -860,
        /// hàng nút cuối ở y = -880 (cao 84).
        /// </summary>
        public static RectTransform Page(RectTransform root, string title, string subtitle, UnityAction onBack, out Text titleText, out Text subText, float titleWidth = 0f)
        {
            var size = PageSize;
            var p = Frame(root, "RoomPage", size, new Vector2(0, 22));
            var rt = p.rectTransform;
            float tx = 48f;
            if (onBack != null)
            {
                BackButton(p.transform, onBack, 40, -30);
                tx = 142f;
            }
            float tw = titleWidth > 0f ? titleWidth : size.x - tx - 48;
            titleText = BigTitle(p.transform, (title ?? "").ToUpper(), tx, -20, tw);
            subText = UIKit.Label(p.transform, subtitle, 24, Soft, TextAnchor.MiddleLeft);
            UIKit.Place(subText.rectTransform, new Vector2(0f, 1f), new Vector2(tx + 2, -86), new Vector2(tw, 38), new Vector2(0f, 1f));
            subText.horizontalOverflow = HorizontalWrapMode.Wrap; subText.verticalOverflow = VerticalWrapMode.Truncate;
            var line = UIKit.Image(p.transform, "Line", Line);
            UIKit.Place(line.rectTransform, new Vector2(0f, 1f), new Vector2(48, -138), new Vector2(size.x - 96, 2), new Vector2(0f, 1f));
            line.raycastTarget = false;
            return rt;
        }

        public static Image Box(Transform parent, Color c, float x, float y, float w, float h, float radius = 20f)
        {
            var b = KidUI.Block(parent, "Box", c, radius);
            UIKit.Place(b.rectTransform, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, h), new Vector2(0f, 1f));
            return b;
        }

        public static Image Section(Transform parent, float x, float y, float w, float h)
        {
            var b = Box(parent, new Color(0.13f, 0.1f, 0.38f, 0.55f), x, y, w, h, 24);
            KidUI.Stroke(b.transform, Lav, 2f);
            return b;
        }

        public static Text Txt(Transform parent, string text, int size, Color col, TextAnchor align, float x, float y, float w, float h, bool bold = false)
        {
            var t = UIKit.Label(parent, text, size, col, align, bold ? FontStyle.Bold : FontStyle.Normal);
            UIKit.Place(t.rectTransform, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, h), new Vector2(0f, 1f));
            return t;
        }

        /// <summary>Nhãn mục (vàng, 26, đậm).</summary>
        public static Text Head(Transform parent, string text, float x, float y, float w = 700) => Txt(parent, text, 26, GoldText, TextAnchor.MiddleLeft, x, y, w, 40, true);

        public static KidButton Btn(Transform parent, string label, Color c, UnityAction onClick, float x, float y, float w, float h, int font = 30)
        {
            var kb = KidUI.Button(parent, label, c, () => { Audio.Sfx.Play("whoosh_in", 0.25f, 1.6f); onClick?.Invoke(); }, font, Mathf.Min(34f, h * 0.4f));
            kb.Place(x, y, w, h);
            if (c == PrimaryCol) GoldSkin.Apply(kb);   // nút chính: ảnh nút vàng vẽ sẵn
            return kb;
        }

        /// <summary>Nút chính của màn (vàng như "CHƠI NGAY" ở sảnh) — mỗi màn chỉ một.</summary>
        public static KidButton Primary(Transform p, string label, UnityAction a, float x, float y, float w, float h = 84, int font = 32) => Btn(p, label, PrimaryCol, a, x, y, w, h, font);

        /// <summary>Nút phụ (tím kẹo như các mục bên trái sảnh).</summary>
        public static KidButton Secondary(Transform p, string label, UnityAction a, float x, float y, float w, float h = 84, int font = 27) => Btn(p, label, SecondaryCol, a, x, y, w, h, font);

        /// <summary>Nút chữ không nền (thao tác ít dùng / nguy hiểm như Xoá phòng).</summary>
        public static Button Ghost(Transform p, string label, Color col, UnityAction a, float x, float y, float w, float h, int font = 24)
        {
            var hit = UIKit.Image(p, "Ghost", new Color(1f, 1f, 1f, 0f));
            UIKit.Place(hit.rectTransform, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, h), new Vector2(0f, 1f));
            hit.raycastTarget = true;
            var t = UIKit.Label(hit.transform, label, font, col, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Stretch(t.rectTransform, 6, 6, 0, 0);
            var b = hit.gameObject.AddComponent<Button>();
            b.targetGraphic = t;
            var cols = b.colors; cols.highlightedColor = new Color(1.2f, 1.2f, 1.2f); cols.pressedColor = new Color(0.7f, 0.7f, 0.7f); b.colors = cols;
            b.onClick.AddListener(() => { Audio.Sfx.Play("whoosh_in", 0.25f, 1.6f); a?.Invoke(); });
            return b;
        }

        /// <summary>Thanh chọn liền khối: một trong nhiều lựa chọn, ô đang chọn tô vàng.</summary>
        public static void Segmented(Transform parent, string[] labels, int selected, Action<int> onPick, float x, float y, float w, float h, int font = 25)
        {
            var track = Box(parent, new Color(0.1f, 0.07f, 0.3f, 0.6f), x, y, w, h, Mathf.Min(30f, h * 0.45f));
            KidUI.Stroke(track.transform, Lav, 2f);
            float sw = (w - 10f) / labels.Length;
            for (int i = 0; i < labels.Length; i++)
            {
                int idx = i;
                bool on = i == selected;
                var seg = KidUI.Block(track.transform, "Seg", on ? KidUI.Yellow : new Color(1f, 1f, 1f, 0f), Mathf.Min(26f, (h - 10f) * 0.45f), on);
                UIKit.Place(seg.rectTransform, new Vector2(0f, 1f), new Vector2(5 + i * sw, -5), new Vector2(sw, h - 10), new Vector2(0f, 1f));
                seg.raycastTarget = true;
                var b = seg.gameObject.AddComponent<Button>();
                var cols = b.colors; cols.highlightedColor = new Color(1.1f, 1.1f, 1.1f); b.colors = cols;
                if (!on)
                {
                    // ô chưa chọn: nền trong suốt nhưng sáng lên khi rê chuột
                    var hover = UIKit.Image(seg.transform, "Hover", new Color(1f, 1f, 1f, 0.07f), UIKit.Rounded);
                    UIKit.Stretch(hover.rectTransform); hover.raycastTarget = false;
                    b.targetGraphic = hover;
                    cols = b.colors; cols.normalColor = new Color(1f, 1f, 1f, 0f); cols.highlightedColor = Color.white; cols.pressedColor = new Color(1f, 1f, 1f, 1.5f); b.colors = cols;
                }
                b.onClick.AddListener(() => { if (idx == selected) return; Audio.Sfx.Play("whoosh_in", 0.25f, 1.6f); onPick?.Invoke(idx); });
                var t = UIKit.Label(seg.transform, labels[i], font, on ? SegInk : Soft, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIKit.Stretch(t.rectTransform, 6, 6, 2, 2);
                t.lineSpacing = 0.85f;
                t.resizeTextForBestFit = true; t.resizeTextMinSize = 15; t.resizeTextMaxSize = font;
            }
        }

        /// <summary>Viên trạng thái: chấm màu + chữ trên nền nhạt cùng màu. Trả về chiều rộng.</summary>
        public static float Pill(Transform parent, string text, Color c, float x, float y, float h = 40, int font = 21)
        {
            var box = Box(parent, new Color(c.r * 0.35f, c.g * 0.35f, c.b * 0.35f, 0.9f), x, y, 10, h, h * 0.5f);
            UIKit.Frame(box.transform, new Color(c.r, c.g, c.b, 0.55f), 1.5f);
            var dot = UIKit.Image(box.transform, "Dot", c, UIKit.Circle);
            UIKit.Place(dot.rectTransform, new Vector2(0f, 0.5f), new Vector2(15, 0), new Vector2(12, 12), new Vector2(0f, 0.5f));
            dot.raycastTarget = false;
            var t = UIKit.Label(box.transform, text, font, Color.Lerp(c, Color.white, 0.35f), TextAnchor.MiddleLeft, FontStyle.Bold);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            float w = t.preferredWidth + 52f;
            box.rectTransform.sizeDelta = new Vector2(w, h);
            UIKit.Place(t.rectTransform, new Vector2(0f, 1f), new Vector2(36, 0), new Vector2(w - 40, h), new Vector2(0f, 1f));
            return w;
        }

        /// <summary>Ô số liệu: số to + nhãn nhỏ.</summary>
        public static Text Tile(Transform p, string value, string label, Color c, float x, float y, float w, float h = 124)
        {
            var b = Box(p, CardCol, x, y, w, h, 20);
            KidUI.Stroke(b.transform, Lav, 2f);
            var v = KidUI.Title(b.transform, value, 48, c);
            UIKit.Place(v.rectTransform, new Vector2(0f, 1f), new Vector2(0, -10), new Vector2(w, h - 46), new Vector2(0f, 1f));
            v.resizeTextForBestFit = true; v.resizeTextMinSize = 22; v.resizeTextMaxSize = 48;
            Txt(b.transform, label, 21, Soft, TextAnchor.MiddleCenter, 0, -(h - 44), w, 36, true);
            return v;
        }

        /// <summary>Ô số liệu có biểu tượng: nền ngả màu, vòng biểu tượng trên cùng, số to, nhãn dưới.</summary>
        public static void StatTile(Transform p, Sprite icon, string value, string label, Color c, float x, float y, float w, float h = 160)
        {
            var b = Box(p, new Color(c.r * 0.35f, c.g * 0.3f, c.b * 0.55f + 0.12f, 0.9f), x, y, w, h, 20);
            KidUI.Stroke(b.transform, new Color(c.r, c.g, c.b, 0.7f), 2.5f);
            var halo = UIKit.Image(b.transform, "Halo", c, UIKit.Circle);
            UIKit.Place(halo.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -12), new Vector2(46, 46), new Vector2(0.5f, 1f)); halo.raycastTarget = false;
            var ic = UIKit.Image(halo.transform, "Icon", new Color(0.12f, 0.08f, 0.3f), icon);
            UIKit.Stretch(ic.rectTransform, 10, 10, 10, 10); ic.raycastTarget = false;
            var v = KidUI.Title(b.transform, value, 46, Color.white);
            UIKit.Place(v.rectTransform, new Vector2(0f, 1f), new Vector2(0, -60), new Vector2(w, 56), new Vector2(0f, 1f));
            Txt(b.transform, label, 20, Soft, TextAnchor.MiddleCenter, 0, -(h - 40), w, 32, true);
        }

        /// <summary>Bảng trống của phòng đang mở: 3 bước học sinh vào phòng, có biểu tượng và mã phòng to.</summary>
        public static void JoinSteps(Transform p, RoomInfo room, float x, float y, float w, float h)
        {
            var b = Box(p, new Color(0.13f, 0.1f, 0.38f, 0.5f), x, y, w, h, 24);
            KidUI.Stroke(b.transform, Lav, 2f);
            Txt(b.transform, "Chưa có ai vào phòng", 32, Color.white, TextAnchor.MiddleCenter, 0, -40, w, 50, true);
            Txt(b.transform, "Hướng dẫn mọi người vào phòng theo 3 bước:", 22, Soft, TextAnchor.MiddleCenter, 0, -94, w, 34);
            var steps = new (Sprite icon, Color col, string title, string body)[]
            {
                (UiIcons.Play, KidUI.Blue, "Mở game", "Rune Quiz Arena"),
                (UiIcons.Group, KidUI.Teal, "Phòng học", "bấm Vào phòng"),
                (UiIcons.Pencil, KidUI.Orange, "Nhập mã", room.CodeSpaced),
            };
            float cw = 300f, gap = (w - 3 * cw) / 4f, cy = -160f, ch = h - 210f;
            for (int i = 0; i < steps.Length; i++)
            {
                var (icon, col, title, body) = steps[i];
                float cx = gap + i * (cw + gap);
                var card = Box(b.transform, CardCol, cx, cy, cw, ch, 22);
                KidUI.Stroke(card.transform, new Color(col.r, col.g, col.b, 0.8f), 3f);
                var num = UIKit.Image(card.transform, "Num", KidUI.Gold, UIKit.Circle);
                UIKit.Place(num.rectTransform, new Vector2(0f, 1f), new Vector2(14, -14), new Vector2(40, 40), new Vector2(0f, 1f)); num.raycastTarget = false;
                Txt(num.transform, (i + 1).ToString(), 24, new Color(0.35f, 0.2f, 0.02f), TextAnchor.MiddleCenter, 0, 0, 40, 40, true);
                IconBadge(card.transform, icon, (cw - 96) / 2f, -40, 96, col);
                Txt(card.transform, title, 30, Color.white, TextAnchor.MiddleCenter, 10, -160, cw - 20, 44, true);
                bool code = i == 2;
                var t = Txt(card.transform, body, code ? 40 : 22, code ? GoldText : Soft, TextAnchor.MiddleCenter, 10, code ? -206 : -208, cw - 20, code ? 56 : 40, true);
                t.resizeTextForBestFit = true; t.resizeTextMinSize = 16; t.resizeTextMaxSize = code ? 40 : 22;
                if (i < steps.Length - 1)
                {
                    var arrow = UIKit.Image(b.transform, "Arrow", new Color(1f, 0.84f, 0.3f, 0.85f), UiIcons.ChevronRight);
                    UIKit.Place(arrow.rectTransform, new Vector2(0f, 1f), new Vector2(cx + cw + gap / 2f, cy - ch / 2f), new Vector2(40, 40), new Vector2(0.5f, 0.5f));
                    arrow.raycastTarget = false;
                }
            }
        }

        /// <summary>Khung trống có lời mời (không xin lỗi).</summary>
        public static Image Empty(Transform p, float x, float y, float w, float h, string title, string body)
        {
            var b = Box(p, new Color(0.13f, 0.1f, 0.38f, 0.5f), x, y, w, h, 24);
            KidUI.Stroke(b.transform, Lav, 2f);
            Txt(b.transform, title, 34, Color.white, TextAnchor.LowerCenter, 40, -h * 0.5f + 70, w - 80, 70, true);
            Txt(b.transform, body, 24, Soft, TextAnchor.UpperCenter, 60, -h * 0.5f - 10, w - 120, 110);
            return b;
        }

        /// <summary>Thẻ lựa chọn lớn có biểu tượng (chọn nguồn câu hỏi, kiểu phòng...).</summary>
        public static Image ChoiceCard(Transform p, float x, float y, float w, float h, Sprite icon, Color col, string title, string desc, UnityAction onClick, bool selected = false, bool compact = false)
        {
            var card = KidUI.Block(p, "Card", selected ? CardHi : CardCol, 26f, true);
            UIKit.Place(card.rectTransform, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, h), new Vector2(0f, 1f));
            KidUI.Stroke(card.transform, selected ? FrameGold : new Color(col.r, col.g, col.b, 0.75f), selected ? 4f : 2.5f);
            card.raycastTarget = true;
            var b = card.gameObject.AddComponent<Button>();
            var cols = b.colors; cols.highlightedColor = new Color(1.15f, 1.15f, 1.15f); cols.pressedColor = new Color(0.85f, 0.85f, 0.85f); b.colors = cols;
            b.onClick.AddListener(() => { Audio.Sfx.Play("whoosh_in", 0.25f, 1.6f); onClick?.Invoke(); });
            float iconS = compact ? 84 : 132;
            var halo = UIKit.Image(card.transform, "Halo", col, UIKit.Circle);
            halo.raycastTarget = false;
            if (compact) UIKit.Place(halo.rectTransform, new Vector2(0f, 0.5f), new Vector2(26, 0), new Vector2(iconS, iconS), new Vector2(0f, 0.5f));
            else UIKit.Place(halo.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -34), new Vector2(iconS, iconS), new Vector2(0.5f, 1f));
            var ic = UIKit.Image(halo.transform, "Icon", Color.white, icon);
            UIKit.Stretch(ic.rectTransform, iconS * 0.2f, iconS * 0.2f, iconS * 0.2f, iconS * 0.2f); ic.raycastTarget = false;
            if (compact)
            {
                Txt(card.transform, title, 30, Color.white, TextAnchor.LowerLeft, 128, -18, w - 150, 54, true);
                var d = Txt(card.transform, desc, 21, Soft, TextAnchor.UpperLeft, 128, -78, w - 146, h - 86);
                d.verticalOverflow = VerticalWrapMode.Truncate;
            }
            else
            {
                Txt(card.transform, title, 36, Color.white, TextAnchor.MiddleCenter, 20, -186, w - 40, 56, true);
                Txt(card.transform, desc, 24, Soft, TextAnchor.UpperCenter, 36, -250, w - 72, h - 260);
            }
            if (selected)
            {
                var chk = UIKit.Image(card.transform, "Check", KidUI.Gold, UIKit.Circle);
                UIKit.Place(chk.rectTransform, new Vector2(1f, 1f), new Vector2(-14, -14), new Vector2(46, 46), new Vector2(1f, 1f)); chk.raycastTarget = false;
                var tick = UIKit.Image(chk.transform, "Tick", new Color(0.35f, 0.2f, 0.02f), UiIcons.Check);
                UIKit.Stretch(tick.rectTransform, 9, 9, 9, 9); tick.raycastTarget = false;
            }
            return card;
        }

        /// <summary>Hộp hỏi lại trước thao tác không hoàn tác được. cancelLabel = null → chỉ một nút.</summary>
        public static void Confirm(RectTransform root, string message, string okLabel, Color okColor, UnityAction onOk, string cancelLabel = "Huỷ")
        {
            var overlay = UIKit.Image(root, "ConfirmOverlay", new Color(0.06f, 0.03f, 0.2f, 0.6f));
            UIKit.Stretch(overlay.rectTransform);
            overlay.raycastTarget = true;   // chặn bấm xuyên xuống màn dưới
            var box = Frame(overlay.transform, "ConfirmBox", new Vector2(860, 420), Vector2.zero, false);
            var msg = UIKit.Label(box.transform, message, 30, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(msg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -36), new Vector2(780, 220), new Vector2(0.5f, 1f));
            var go = overlay.gameObject;
            if (cancelLabel == null)
                Btn(box.transform, okLabel, okColor, () => { Object.Destroy(go); onOk?.Invoke(); }, 250, -290, 360, 92, 30);
            else
            {
                Btn(box.transform, cancelLabel, SecondaryCol, () => Object.Destroy(go), 60, -290, 360, 92, 28);
                Btn(box.transform, okLabel, okColor, () => { Object.Destroy(go); onOk?.Invoke(); }, 440, -290, 360, 92, 28);
            }
        }

        /// <summary>Hộp chọn một trong vài lựa chọn (gia hạn, mở lại...).</summary>
        public static void Choose(RectTransform root, string message, string[] options, Action<int> onPick)
        {
            var overlay = UIKit.Image(root, "ChooseOverlay", new Color(0.06f, 0.03f, 0.2f, 0.6f));
            UIKit.Stretch(overlay.rectTransform);
            overlay.raycastTarget = true;
            var box = Frame(overlay.transform, "ChooseBox", new Vector2(900, 440), Vector2.zero, false);
            Txt(box.transform, message, 30, Color.white, TextAnchor.MiddleCenter, 40, -34, 820, 110, true);
            var go = overlay.gameObject;
            float bw = (820f - 20f * (options.Length - 1)) / options.Length;
            for (int i = 0; i < options.Length; i++)
            {
                int idx = i;
                Btn(box.transform, options[i], PrimaryCol, () => { Object.Destroy(go); onPick?.Invoke(idx); }, 40 + i * (bw + 20), -170, bw, 110, 30);
            }
            Ghost(box.transform, "Huỷ", Soft, () => Object.Destroy(go), 390, -320, 120, 70, 26).GetComponentInChildren<Text>().alignment = TextAnchor.MiddleCenter;
        }

        /// <summary>Thông báo ngắn tự biến mất.</summary>
        public static void Toast(RectTransform root, string message, float seconds = 3f)
        {
            var b = KidUI.Block(root, "Toast", new Color(0.18f, 0.62f, 0.4f, 0.98f), 24f, true);
            KidUI.Stroke(b.transform, new Color(1f, 1f, 1f, 0.6f), 2.5f);
            var t = UIKit.Label(b.transform, message, 25, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            float pw = t.preferredWidth;
            bool wrap = pw > 1520f;                              // câu dài (vd. thông báo của cô) → xuống 2–3 dòng
            if (wrap) t.horizontalOverflow = HorizontalWrapMode.Wrap;
            float w = wrap ? 1600f : pw + 80f;
            float h = wrap ? 64f + 34f * Mathf.Min(2, Mathf.CeilToInt(pw / 1520f) - 1) : 64f;
            UIKit.Place(b.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 92), new Vector2(w, h), new Vector2(0.5f, 0f));
            UIKit.Stretch(t.rectTransform, 20, 20, 2, 2);
            Object.Destroy(b.gameObject, seconds);
        }

        /// <summary>Vùng cuộn dọc; trả về Content (có VerticalLayoutGroup) để thêm từng dòng.</summary>
        public static RectTransform Scroll(Transform parent, float x, float y, float w, float h, float spacing = 10f)
        {
            var view = UIKit.Node("Scroll", parent).GetComponent<RectTransform>();
            UIKit.Place(view, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, h), new Vector2(0f, 1f));
            view.gameObject.AddComponent<RectMask2D>();
            var hit = view.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0);
            var content = UIKit.Node("Content", view).GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = content.offsetMax = Vector2.zero;
            var v = content.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing; v.childControlWidth = true; v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            v.padding = new RectOffset(4, 14, 4, 12);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = view.gameObject.AddComponent<ScrollRect>();
            sr.content = content; sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 40f;
            return content;
        }

        /// <summary>Vùng cuộn dạng lưới (thẻ cùng cỡ).</summary>
        public static RectTransform Grid(Transform parent, float x, float y, float w, float h, Vector2 cell, Vector2 spacing)
        {
            var content = Scroll(parent, x, y, w, h);
            Object.DestroyImmediate(content.GetComponent<VerticalLayoutGroup>());
            Object.DestroyImmediate(content.GetComponent<ContentSizeFitter>());
            var g = content.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = cell; g.spacing = spacing; g.padding = new RectOffset(4, 4, 4, 12);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return content;
        }

        /// <summary>Nhãn nhỏ báo đang ở bản giả lập (chưa nối mạng).</summary>
        public static bool ShowMockBadge = false;

        public static void MockBadge(RectTransform root, IRoomService rooms, string extra = null)
        {
            // Đã bỏ dòng "Chế độ thử": game tự tìm máy chủ; chế độ chạy thử trên máy để dành phát triển sau
            if (ShowMockBadge == false || rooms.IsOnline) return;
            var b = KidUI.Block(root, "MockBadge", new Color(0.16f, 0.11f, 0.42f, 0.9f), 14f);
            KidUI.Stroke(b.transform, new Color(1f, 0.82f, 0.4f, 0.6f), 1.5f);
            UIKit.Place(b.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 12), new Vector2(1640, 38), new Vector2(0.5f, 0f));
            var t = UIKit.Label(b.transform, "Chế độ thử (chưa nối mạng): học sinh trong phòng là giả lập." + (extra != null ? "  " + extra : ""), 19, new Color(1f, 0.93f, 0.78f), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(t.rectTransform, 12, 12, 2, 2);
        }

        public static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{s / 60:00}:{s % 60:00}";
        }

        public static string KindName(RoomKind k) => k == RoomKind.Live ? "Trực tiếp" : "Giao bài";
        public static Color KindColor(RoomKind k) => k == RoomKind.Live ? new Color(0.5f, 0.72f, 1f) : new Color(0.78f, 0.62f, 1f);

        /// <summary>Trạng thái phòng bằng lời + màu.</summary>
        public static string Status(RoomInfo r, out Color c)
        {
            if (r.IsClosed) { c = MutedCol; return "Đã đóng"; }
            if (!r.IsLive) { c = GoodCol; return "Đang mở · còn " + RoomInfo.Span(r.TimeLeft); }
            switch (r.state)
            {
                case RoomState.Waiting: c = WaitCol; return "Đang chờ người chơi";
                case RoomState.Playing: c = LiveCol; return "Đang thi đấu · " + Clock(r.elapsed);
                default: c = GoodCol; return $"Xong ván {r.round}";
            }
        }

        public static string Flags(QuestionSet s) =>
            (s.shuffleQuestions ? "tráo thứ tự câu" : "giữ thứ tự câu") + " · " + (s.shuffleOptions ? "tráo đáp án A–D" : "giữ thứ tự đáp án");

        public static string StatusName(PlayerStatus s) => s switch
        {
            PlayerStatus.Waiting => "Chưa làm",
            PlayerStatus.Playing => "Đang chơi",
            PlayerStatus.Done => "Đã xong",
            _ => "Đã rời",
        };

        static Color StatusColor(PlayerStatus s) => s switch
        {
            PlayerStatus.Playing => LiveCol,
            PlayerStatus.Done => GoodCol,
            PlayerStatus.Left => BadCol,
            _ => Soft,
        };

        /// <summary>Thẻ tên học sinh (vòng tròn chữ cái đầu + tên).</summary>
        public static Image NameChip(Transform parent, RoomPlayer p, Color col, UnityAction onClick = null)
        {
            var chip = KidUI.Block(parent, "Chip", p.isMe ? CardHi : CardCol, 20f);
            UIKit.Frame(chip.transform, p.isMe ? GoldText : new Color(col.r, col.g, col.b, 0.6f), p.isMe ? 3f : 2f);
            if (onClick != null)
            {
                chip.raycastTarget = true;
                var b = chip.gameObject.AddComponent<Button>();
                var cols = b.colors; cols.highlightedColor = new Color(1.25f, 1.25f, 1.25f); b.colors = cols;
                b.onClick.AddListener(() => { Audio.Sfx.Play("whoosh_in", 0.25f, 1.6f); onClick(); });
            }
            var dot = UIKit.Image(chip.transform, "Dot", col, UIKit.Circle);
            UIKit.Place(dot.rectTransform, new Vector2(0f, 0.5f), new Vector2(16, 0), new Vector2(58, 58), new Vector2(0f, 0.5f)); dot.raycastTarget = false;
            UIKit.Stretch(KidUI.Title(dot.transform, p.name.Substring(0, 1).ToUpper(), 30).rectTransform);
            var nm = Txt(chip.transform, p.name + (p.isMe ? " (em)" : ""), 27, Color.white, TextAnchor.MiddleLeft, 86, 0, 180, 92, true);
            nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 16; nm.resizeTextMaxSize = 27;
            return chip;
        }

        /// <summary>Bảng xếp hạng: Hạng | Học sinh | Boss | Đúng/Đã làm | Điểm | Trạng thái. Trả về thứ hạng của "em" (0 nếu không có).</summary>
        public static int Ranking(Transform parent, RoomInfo room, float x, float y, float w, float h)
        {
            var ranked = room.Ranked();
            if (ranked.Count == 0)
            {
                if (room.IsClosed) Empty(parent, x, y, w, h, "Chưa có người chơi", "Phòng đóng khi chưa có ai vào.");
                else JoinSteps(parent, room, x, y, w, h);
                return 0;
            }
            float[] cols = { 0f, 0.09f, 0.42f, 0.58f, 0.76f, 0.88f };
            string[] heads = { "Hạng", "Người chơi", "Boss", "Đúng / đã làm", "Điểm", "Trạng thái" };
            var head = Box(parent, new Color(0.36f, 0.3f, 0.78f, 0.95f), x, y, w, 50, 14);
            for (int i = 0; i < heads.Length; i++)
            {
                float cx = cols[i] * w, cw = (i + 1 < cols.Length ? cols[i + 1] : 1f) * w - cx;
                Txt(head.transform, heads[i], 21, Soft, i == 1 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, cx + (i == 1 ? 14 : 0), 0, cw, 50, true);
            }
            var content = Scroll(parent, x, y - 58, w, h - 58, 6f);
            int myRank = 0, shown = 0;
            for (int r = 0; r < ranked.Count; r++)
            {
                var p = ranked[r];
                bool dim = p.status == PlayerStatus.Left || (p.status == PlayerStatus.Waiting && p.answered == 0);
                if (!dim) shown++;
                if (p.isMe && !dim) myRank = shown;
                var row = KidUI.Block(content, "Row", p.isMe ? CardHi : CardCol, 14f);
                UIKit.Layout(row, prefH: 58);
                if (p.isMe) UIKit.Frame(row.transform, GoldText, 2f);
                string rank = dim ? "–" : shown.ToString();
                Color rankCol = shown == 1 ? new Color(1f, 0.82f, 0.25f) : shown == 2 ? new Color(0.85f, 0.88f, 0.95f) : shown == 3 ? new Color(0.95f, 0.6f, 0.35f) : Color.white;
                string boss = new string('●', Mathf.Min(p.bossesDefeated, room.bossCount)) + new string('○', Mathf.Max(0, room.bossCount - p.bossesDefeated));
                string status = StatusName(p.status) + (p.status == PlayerStatus.Done && p.victory ? " ★" : "");
                if (!room.IsLive && p.attempts > 1) status += $" · {p.attempts} lần";
                string[] vals = { rank, p.name + (p.isMe ? "  (em)" : ""), boss, p.answered == 0 ? "–" : $"{p.correct} / {p.answered}", p.score.ToString(), status };
                for (int i = 0; i < vals.Length; i++)
                {
                    float cx = cols[i] * w, cw = (i + 1 < cols.Length ? cols[i + 1] : 1f) * w - cx;
                    var col = i == 0 && !dim ? rankCol : i == 5 ? StatusColor(p.status) : i == 2 ? GoldText : Color.white;
                    if (dim && i != 5) col = new Color(1f, 1f, 1f, 0.45f);
                    var t = Txt(row.transform, vals[i], i == 0 ? 30 : i == 5 ? 22 : 25, col, i == 1 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, cx + (i == 1 ? 14 : 0), 0, cw - 4, 58, i <= 1 || i == 4);
                    t.horizontalOverflow = HorizontalWrapMode.Overflow;
                    if (i == 1 || i == 5) { t.horizontalOverflow = HorizontalWrapMode.Wrap; t.resizeTextForBestFit = true; t.resizeTextMinSize = 15; t.resizeTextMaxSize = t.fontSize; }
                }
            }
            return myRank;
        }

        /// <summary>Lưới xem trước câu hỏi: số câu, đề bài, đáp án đúng.</summary>
        public static void QuestionGrid(Transform parent, QuestionSet set, float x, float y, float w, float h)
        {
            float cw = (w - 18f - 14f) / 2f;
            var grid = Grid(parent, x, y, w, h, new Vector2(cw, 108), new Vector2(14, 10));
            for (int i = 0; i < set.questions.Count; i++)
            {
                var q = set.questions[i];
                var row = KidUI.Block(grid, "Q", CardCol, 14f);
                Txt(row.transform, (i + 1).ToString(), 28, GoldText, TextAnchor.MiddleCenter, 6, 0, 54, 108, true);
                var pt = Txt(row.transform, q.prompt, 24, Color.white, TextAnchor.MiddleLeft, 64, -6, cw - 84, 64, true);
                pt.resizeTextForBestFit = true; pt.resizeTextMinSize = 19; pt.resizeTextMaxSize = 24;
                pt.verticalOverflow = VerticalWrapMode.Truncate;
                var at = Txt(row.transform, "Đáp án: " + RightAnswer(q), 21, GoodCol, TextAnchor.MiddleLeft, 64, -70, cw - 84, 30);
                at.horizontalOverflow = HorizontalWrapMode.Wrap; at.verticalOverflow = VerticalWrapMode.Truncate;
            }
        }

        public static string RightAnswer(Question q) =>
            q.IsChoice && q.options != null && q.answer >= 0 && q.answer < q.options.Length ? q.options[q.answer] : q.answer.ToString();
    }

    // =====================================================================
    //  SẢNH PHÒNG HỌC: chọn vai Học sinh / Giáo viên
    // =====================================================================
    public class RoomHubScreen : ScreenBase
    {
        public RoomHubScreen(GameApp app) : base(app, "RoomHubScreen")
        {
            RoomUI.Backdrop(Root);
            var p = RoomUI.Page(Root, "PHÒNG HỌC", "Chơi cùng cả lớp hoặc rủ bạn bè ôn bài, ai hạ boss giỏi nhất sẽ đứng đầu bảng.", App.ShowMenu, out _, out _);
            RoleCard(p, 120, -250f, "RoleStudent", new Color(0.18f, 0.74f, 0.7f), new Color(0.55f, 0.93f, 0.85f), "VÀO PHÒNG",
                "Nhập mã 6 số của thầy cô\nhoặc bạn bè để chơi cùng nhau!", "VÀO PHÒNG", 0f, () => App.ShowJoinRoom());
            RoleCard(p, 960, -250f, "RoleTeacher", new Color(0.97f, 0.47f, 0.58f), new Color(1f, 0.78f, 0.7f), "TẠO PHÒNG",
                "Mở phòng cho lớp học hoặc nhóm ôn bài:\nchọn câu hỏi, gửi mã, xem bảng xếp hạng.", "TẠO PHÒNG", 1.7f,
                () => { MyRoomsScreen.FromRoomHub = true; App.ShowMyRooms(); });
            // Máy chủ: game tự tìm qua Adafruit IO khi vào Phòng học (GameApp.AutoFindServer), không cần nút chọn tay
            RoomUI.MockBadge(Root, App.Rooms);
        }

        /// <summary>
        /// Thẻ chọn vai kiểu sách thiếu nhi: nền màu tươi chuyển sắc, nhân vật đứng nhô lên khỏi mép trên và nhún nhẹ,
        /// tên vai chữ to viền đậm, lời mời ngắn và nút lớn. Bấm vào bất kì đâu trên thẻ cũng được.
        /// </summary>
        public static RectTransform RoleCard(Transform p, float x, float Top, string art, Color col, Color light, string title, string desc, string action, float phase, UnityAction go)
        {
            const float W = 760f, H = 660f;
            var holder = UIKit.Node(title + "Card", p).GetComponent<RectTransform>();
            UIKit.Place(holder, new Vector2(0f, 1f), new Vector2(x, Top), new Vector2(W, H), new Vector2(0f, 1f));
            var lip = KidUI.Block(holder, "Lip", KidUI.Darker(col, 0.7f), 48f);
            UIKit.Stretch(lip.rectTransform, 0, 0, 12, -12);
            var body = KidUI.Block(holder, "Body", col, 48f, true);
            UIKit.Stretch(body.rectTransform);
            body.raycastTarget = true;
            KidUI.Stroke(body.transform, Color.white, 6f);
            KidUI.Stroke(body.transform, new Color(1f, 1f, 1f, 0.35f), 3f, -14f);
            var btn = body.gameObject.AddComponent<Button>();
            var cols = btn.colors; cols.highlightedColor = new Color(1.08f, 1.08f, 1.08f); cols.pressedColor = new Color(0.88f, 0.88f, 0.88f); btn.colors = cols;
            btn.onClick.AddListener(() => { Audio.Sfx.Play("whoosh_in", 0.25f, 1.6f); go(); });

            // Vầng sáng tròn sau lưng nhân vật + vài ngôi sao, chấm tròn trang trí
            var sun = UIKit.Image(holder, "Sun", new Color(light.r, light.g, light.b, 0.9f), UIKit.Circle);
            UIKit.Place(sun.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, 30), new Vector2(380, 380), new Vector2(0.5f, 1f));
            sun.raycastTarget = false;
            var ring = UIKit.Image(sun.transform, "Ring", new Color(1f, 1f, 1f, 0.5f), UIKit.Ring);
            UIKit.Stretch(ring.rectTransform, -16, -16, -16, -16); ring.raycastTarget = false;
            var dots = new[] { (new Vector2(70, -60), 46f, KidUI.Yellow), (new Vector2(W - 90, -90), 38f, Color.white), (new Vector2(110, -250), 26f, Color.white),
                               (new Vector2(W - 70, -270), 50f, KidUI.Yellow), (new Vector2(W / 2 + 230, -30), 24f, Color.white) };
            for (int i = 0; i < dots.Length; i++)
            {
                var (pos, size, c) = dots[i];
                var st = UIKit.Image(holder, "Sparkle", c, i % 2 == 0 ? UiIcons.Star : UIKit.Circle);
                UIKit.Place(st.rectTransform, new Vector2(0f, 1f), pos, new Vector2(size, size), new Vector2(0.5f, 0.5f));
                st.raycastTarget = false;
                st.gameObject.AddComponent<RuneMathMage.World.Spin>().degreesPerSecond = (i % 2 == 0 ? 18f : 0f) * (i % 3 == 0 ? -1 : 1);
            }

            // Nhân vật: đứng trên vạch giữa thẻ, đầu nhô ra khỏi mép trên
            var tex = Resources.Load<Texture2D>("UI/" + art);
            if (tex != null)
            {
                float h = 430f, w = h * tex.width / tex.height;
                if (w > 460f) { w = 460f; h = w * tex.height / tex.width; }
                var shadow = UIKit.Image(holder, "Feet", new Color(0f, 0f, 0f, 0.18f), UIKit.Circle);
                UIKit.Place(shadow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -330), new Vector2(w * 0.7f, 34), new Vector2(0.5f, 0.5f));
                shadow.raycastTarget = false;
                var img = UIKit.Node("Art", holder).AddComponent<RawImage>();
                img.texture = tex; img.raycastTarget = false;
                UIKit.Place(img.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -340 + h), new Vector2(w, h), new Vector2(0.5f, 1f));
                var bob = img.gameObject.AddComponent<UiBob>();
                bob.amp = 8f; bob.speed = 2.2f; bob.phase = phase;
            }

            var t = KidUI.Title(holder, title, 60, Color.white, KidUI.Darker(col, 0.5f));
            t.GetComponent<Outline>().effectDistance = new Vector2(3.5f, -3.5f);
            UIKit.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -362), new Vector2(W - 60, 72), new Vector2(0.5f, 1f));
            var d = UIKit.Label(holder, desc, 26, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(d.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -432), new Vector2(W - 70, 72), new Vector2(0.5f, 1f));
            d.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.25f);
            d.raycastTarget = false;
            var kb = KidUI.Button(holder, action + "  ▶", KidUI.Yellow, () => { Audio.Sfx.Play("whoosh_in", 0.25f, 1.6f); go(); }, 32, 34f);
            kb.Place((W - 380f) / 2f, -522, 380, 104);
            GoldSkin.Apply(kb);
            return holder;
        }

        public override void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) App.ShowMenu();
        }
    }

    /// <summary>Nhún nhẹ lên xuống cho hình trên giao diện (nhân vật ở sảnh Phòng học).</summary>
    public class UiBob : MonoBehaviour
    {
        public float amp = 8f, speed = 2f, phase;
        RectTransform _rt;
        Vector2 _base;

        void Start() { _rt = (RectTransform)transform; _base = _rt.anchoredPosition; }

        void Update()
        {
            if (_rt == null) return;
            float s = Mathf.Sin(Time.unscaledTime * speed + phase);
            _rt.anchoredPosition = _base + new Vector2(0f, Mathf.Abs(s) * amp);
            _rt.localScale = new Vector3(1f + s * 0.012f, 1f - s * 0.012f, 1f);
        }
    }

    // =====================================================================
    //  CHỌN MÁY CHỦ: chạy thử trên máy (giả lập) hoặc nối máy chủ thật qua Internet
    // =====================================================================
    public static class ServerDialog
    {
        public static void Open(GameApp app, RectTransform root, Action changed)
        {
            var overlay = UIKit.Image(root, "ServerOverlay", new Color(0.06f, 0.03f, 0.2f, 0.6f));
            UIKit.Stretch(overlay.rectTransform);
            overlay.raycastTarget = true;
            var go = overlay.gameObject;
            var box = RoomUI.Frame(overlay.transform, "ServerBox", new Vector2(1180, 800), Vector2.zero).transform;
            RoomUI.BigTitle(box, "MÁY CHỦ PHÒNG HỌC", 60, -36, 1060, 66, 44);
            RoomUI.Txt(box, "Chạy thử: học sinh là bạn ảo trên chính máy này. Máy chủ: nhiều điện thoại vào cùng một phòng qua Internet.",
                23, RoomUI.Soft, TextAnchor.UpperLeft, 60, -112, 1060, 70);

            bool online = GameApp.RoomServerOnline;
            RoomUI.IconBadge(box, UiIcons.Gear, 60, -200, 76, KidUI.Teal);
            RoomUI.Txt(box, "Chế độ", 28, Color.white, TextAnchor.MiddleLeft, 156, -200, 220, 76, true);
            var segHolder = UIKit.Node("Seg", box).GetComponent<RectTransform>();
            UIKit.Stretch(segHolder);
            void Seg() =>
                RoomUI.Segmented(segHolder, new[] { "Chạy thử trên máy", "Máy chủ (Internet)" }, online ? 1 : 0,
                    i => { online = i == 1; foreach (Transform c in segHolder) Object.Destroy(c.gameObject); Seg(); }, 380, -198, 740, 80, 26);
            Seg();

            RoomUI.IconBadge(box, UiIcons.Bolt, 60, -306, 76, KidUI.Orange);
            RoomUI.Txt(box, "Địa chỉ", 28, Color.white, TextAnchor.MiddleLeft, 156, -306, 220, 76, true);
            var url = RoomEditorScreen.Field(box, CloudRoomService.DefaultUrl, 24, 380, -306, 740, 76, 200, false);
            url.text = GameApp.RoomServerUrl;
            // Tự tìm: máy tính chạy docker compose (máy chủ + Cloudflare Tunnel) tự đăng địa chỉ lên Adafruit IO
            RoomUI.IconBadge(box, UiIcons.Gear, 60, -404, 76, KidUI.Teal);
            RoomUI.Txt(box, "Adafruit IO", 28, Color.white, TextAnchor.MiddleLeft, 156, -404, 220, 76, true);
            var aio = RoomEditorScreen.Field(box, "tên tài khoản", 24, 380, -404, 420, 76, 60, false);
            aio.text = CloudRoomService.AioUser;
            RoomUI.Txt(box, "Máy tính chạy docker compose sẽ tự đăng địa chỉ lên Adafruit IO. Bấm Tự tìm để lấy.",
                20, RoomUI.Soft, TextAnchor.MiddleLeft, 380, -486, 740, 40);

            var status = RoomUI.Txt(box, "", 23, RoomUI.Soft, TextAnchor.MiddleCenter, 60, -536, 1060, 60, true);
            bool busy = false;
            RoomUI.Secondary(box, "Tự tìm", () =>
            {
                if (busy) return;
                busy = true;
                CloudRoomService.AioUser = aio.text;
                status.color = RoomUI.Soft;
                status.text = "Đang đọc địa chỉ máy chủ trên Adafruit IO…";
                CloudRoomService.FindServer(aio.text, (found, err) =>
                {
                    busy = false;
                    if (status == null) return;
                    if (found == null) { status.color = RoomUI.DangerText; status.text = err; return; }
                    url.text = found;
                    online = true; foreach (Transform c in segHolder) Object.Destroy(c.gameObject); Seg();
                    status.color = new Color(0.6f, 1f, 0.7f);
                    status.text = "Tìm thấy máy chủ. Bấm Kiểm tra kết nối hoặc LƯU.";
                });
            }, 820, -404, 300, 76, 24);
            RoomUI.Secondary(box, "Kiểm tra kết nối", () =>
            {
                if (busy) return;
                busy = true;
                status.color = RoomUI.Soft;
                status.text = "Đang gọi máy chủ… (máy chủ miễn phí có thể mất ~1 phút để thức dậy)";
                CloudRoomService.Ping(url.text, (ok, msg) =>
                {
                    busy = false;
                    if (status == null) return;
                    status.color = ok ? new Color(0.6f, 1f, 0.7f) : RoomUI.DangerText;
                    status.text = msg;
                });
            }, 60, -640, 400, 92, 26);
            RoomUI.Secondary(box, "Huỷ", () => Object.Destroy(go), 500, -640, 220, 92, 26);
            RoomUI.Primary(box, "LƯU", () =>
            {
                string u = (url.text ?? "").Trim();
                if (online && !(u.StartsWith("http://") || u.StartsWith("https://")))
                {
                    status.color = RoomUI.DangerText;
                    status.text = "Địa chỉ phải bắt đầu bằng http:// hoặc https://";
                    return;
                }
                CloudRoomService.AioUser = aio.text;
                app.UseRoomServer(online, u);
                Object.Destroy(go);
                changed?.Invoke();
            }, 760, -640, 360, 92, 30);
        }
    }

    // =====================================================================
    //  GIÁO VIÊN: PHÒNG HỌC CỦA TÔI (danh sách phòng)
    // =====================================================================
    public class MyRoomsScreen : ScreenBase
    {
        /// <summary>Vào từ Sảnh phòng học (true) hay từ tab Câu hỏi (false) → nút quay lại về đúng chỗ.</summary>
        public static bool FromRoomHub = true;
        static bool _showClosed;

        readonly RectTransform _panel;
        RectTransform _dyn;
        bool _dirty;
        float _cool;

        public MyRoomsScreen(GameApp app) : base(app, "MyRoomsScreen")
        {
            RoomUI.Backdrop(Root);
            _panel = RoomUI.Page(Root, "PHÒNG HỌC CỦA TÔI", "Mỗi phòng có bộ câu hỏi riêng. Bấm vào một phòng để quản lý, xem bảng xếp hạng và thống kê.", Back, out _, out _, 1250);
            RoomUI.Primary(_panel, "+ Tạo phòng mới", () => NewRoomFlow.Begin(App, Root), 1430, -28, 362, 88, 30);
            App.Rooms.Changed += OnChanged;
            RoomUI.MockBadge(Root, App.Rooms);
            Rebuild();
        }

        void Back() { if (FromRoomHub) App.ShowRoomHub(); else App.ShowMenu(); }
        void OnChanged() => _dirty = true;

        public override void Dispose()
        {
            App.Rooms.Changed -= OnChanged;
            base.Dispose();
        }

        public override void Update()
        {
            _cool -= Time.unscaledDeltaTime;
            if (_cool <= 0f && (_dirty || _cool < -5f))   // cập nhật số học sinh / trạng thái — chỉ vẽ lại khi khác thật (không chớp)
            {
                _dirty = false; _cool = 1f;
                if (Sig() != _sig) Rebuild();
            }
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && Root.Find("ConfirmOverlay") == null) Back();
        }

        string _sig;

        string Sig()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var r in App.Rooms.MyRooms)
                sb.Append(r.id).Append(':').Append(r.title).Append(':').Append((int)r.state).Append(':').Append(r.ActiveCount).Append(':')
                  .Append(r.closesAtTicks).Append(':').Append(r.bossCount).Append(':').Append(RoomUI.Status(r, out _)).Append(';');
            return sb.ToString();
        }

        void Rebuild()
        {
            _dirty = false; _cool = 1f;
            _sig = Sig();
            float scroll = 1f;
            if (_dyn != null)
            {
                var sr = _dyn.GetComponentInChildren<ScrollRect>();
                if (sr != null) scroll = sr.verticalNormalizedPosition;
                Object.Destroy(_dyn.gameObject);
            }
            _dyn = UIKit.Node("Dyn", _panel).GetComponent<RectTransform>();
            UIKit.Stretch(_dyn);

            var open = new List<RoomInfo>();
            var closed = new List<RoomInfo>();
            foreach (var r in App.Rooms.MyRooms) (r.IsClosed ? closed : open).Add(r);
            RoomUI.Segmented(_dyn, new[] { $"Đang mở ({open.Count})", $"Đã đóng ({closed.Count})" }, _showClosed ? 1 : 0, i => { _showClosed = i == 1; Rebuild(); }, 48, -162, 600, 70, 26);
            RoomUI.Txt(_dyn, $"Đang mở {open.Count} / {RoomInfo.MaxOpenRooms} phòng", 22, RoomUI.Soft, TextAnchor.MiddleRight, 1192, -162, 600, 70);

            var list = _showClosed ? closed : open;
            if (list.Count == 0)
            {
                if (_showClosed)
                    RoomUI.Empty(_dyn, 48, -256, 1744, 620, "Chưa có phòng nào đã đóng", "Phòng hết hạn nộp hoặc được đóng sẽ nằm ở đây để xem lại kết quả.");
                else
                {
                    RoomUI.Empty(_dyn, 48, -256, 1744, 620, "Tạo phòng đầu tiên", "Chọn câu hỏi, chọn kiểu phòng rồi gửi mã cho mọi người vào chơi.\nBấm \"+ Tạo phòng mới\" ở góc trên bên phải.");
                }
                return;
            }
            // 3 cột × 2 hàng vừa khít bảng; nhiều hơn 6 phòng thì cuộn xuống
            var grid = RoomUI.Grid(_dyn, 44, -256, 1752, 694, new Vector2(568, 333), new Vector2(24, 24));
            foreach (var r in list) Card(grid, r);
            Canvas.ForceUpdateCanvases();
            var s2 = _dyn.GetComponentInChildren<ScrollRect>();
            if (s2 != null) s2.verticalNormalizedPosition = scroll;
        }

        static readonly Color Navy = new Color(0.1f, 0.15f, 0.42f);

        /// <summary>Nhãn bo tròn trên thẻ phòng (chữ đậm, có chấm tròn màu tuỳ chọn). Trả về độ rộng.</summary>
        static float CardPill(Transform p, string text, Color bg, Color fg, Color? dot, float x, float y, float h, int font, float maxRight = 520f)
        {
            float w = Mathf.Min(text.Length * font * 0.55f + (dot.HasValue ? h + 14 : 28), maxRight - x);
            var b = KidUI.Block(p, "Pill", bg, h / 2f, true);
            UIKit.Place(b.rectTransform, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, h), new Vector2(0f, 1f));
            b.raycastTarget = false;
            float tx = 14;
            if (dot.HasValue)
            {
                var d = UIKit.Image(b.transform, "Dot", dot.Value, UIKit.Circle);
                UIKit.Place(d.rectTransform, new Vector2(0f, 0.5f), new Vector2(12, 0), new Vector2(h * 0.42f, h * 0.42f), new Vector2(0f, 0.5f));
                d.raycastTarget = false;
                tx = 16 + h * 0.42f;
            }
            var t = UIKit.Label(b.transform, text, font, fg, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Stretch(t.rectTransform, tx, 8, 0, 0); t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Max(12, font - 6); t.resizeTextMaxSize = font;   // dài quá thì chữ nhỏ lại, không tràn ra ngoài thẻ
            return w;
        }

        /// <summary>
        /// Thẻ phòng kiểu sticker: viền ngoài màu (xanh = trực tiếp, theo kiểu phòng; xám = đã đóng) bóng như kẹo, nền kem viền vàng,
        /// sao ở giữa mép trên/dưới, nhãn kiểu phòng + trạng thái, tên phòng chữ đậm to, biểu tượng sách, ô MÃ PHÒNG nền xanh nhạt,
        /// số học sinh và các nhãn số câu · độ dài trận / hạn nộp.
        /// </summary>
        void Card(Transform grid, RoomInfo r)
        {
            string status = RoomUI.Status(r, out var sc);
            bool closed = false;   // phòng đã đóng vẫn giữ màu theo kiểu phòng (nhãn "Đã đóng" + ngày đóng cho biết trạng thái)
            Color outer = closed ? new Color(0.62f, 0.64f, 0.72f) : r.IsLive ? new Color(0.26f, 0.56f, 0.95f) : new Color(0.55f, 0.42f, 0.9f);
            Color cream = closed ? new Color(0.95f, 0.95f, 0.96f) : new Color(1f, 0.97f, 0.9f);
            Color gold = closed ? new Color(0.8f, 0.8f, 0.84f) : new Color(1f, 0.8f, 0.36f);

            var card = KidUI.Block(grid, "Room", outer, 34f, true);
            card.raycastTarget = true;
            KidUI.Stroke(card.transform, KidUI.Lighter(outer, 0.35f), 3f);
            var b = card.gameObject.AddComponent<Button>();
            var cols = b.colors; cols.highlightedColor = new Color(1.1f, 1.1f, 1.1f); cols.pressedColor = new Color(0.85f, 0.85f, 0.85f); b.colors = cols;
            b.onClick.AddListener(() => { Audio.Sfx.Play("whoosh_in", 0.25f, 1.6f); App.ShowRoomDetail(r); });
            var tr = card.transform;

            var inner = KidUI.Block(tr, "Inner", cream, 26f);
            UIKit.Stretch(inner.rectTransform, 14, 14, 16, 16);
            inner.raycastTarget = false;
            KidUI.Stroke(inner.transform, gold, 3.5f);
            var it = inner.transform;
            const float W = 538f;   // độ rộng phần kem

            // sao giữa mép trên / dưới và 2 góc
            foreach (var (anchor, pos, size) in new[] { (new Vector2(0.5f, 1f), new Vector2(0, 2), 38f), (new Vector2(0.5f, 0f), new Vector2(0, -2), 34f),
                                                       (new Vector2(0f, 1f), new Vector2(28, -28), 22f), (new Vector2(1f, 1f), new Vector2(-28, -28), 22f) })
            {
                var st = UIKit.Image(tr, "Star", closed ? new Color(0.85f, 0.85f, 0.88f) : KidUI.Yellow, UiIcons.Star);
                UIKit.Place(st.rectTransform, anchor, pos, new Vector2(size, size), new Vector2(0.5f, 0.5f));
                st.raycastTarget = false;
            }

            // nhãn kiểu phòng + trạng thái
            float px = 20;
            px += CardPill(it, RoomUI.KindName(r.kind), closed ? new Color(0.6f, 0.62f, 0.7f) : outer, Color.white, new Color(0.7f, 0.95f, 1f), px, -18, 40, 20) + 10;
            CardPill(it, status, KidUI.Lighter(sc, 0.55f), KidUI.Darker(sc, 0.45f), sc, px, -18, 40, 20, W - 20);

            // tên phòng
            var t = UIKit.Label(it, r.title, 38, closed ? new Color(0.45f, 0.47f, 0.55f) : Navy, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(t.rectTransform, new Vector2(0f, 1f), new Vector2(20, -66), new Vector2(W - 150, 84), new Vector2(0f, 1f));
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 22; t.resizeTextMaxSize = 42; t.raycastTarget = false;

            // biểu tượng sách bên phải
            var book = KidUI.Block(it, "Book", closed ? new Color(0.65f, 0.67f, 0.75f) : new Color(0.25f, 0.5f, 0.95f), 18f, true);
            UIKit.Place(book.rectTransform, new Vector2(1f, 1f), new Vector2(-24, -64), new Vector2(72, 78), new Vector2(1f, 1f));
            book.raycastTarget = false;
            book.rectTransform.localRotation = Quaternion.Euler(0, 0, -8f);
            KidUI.Stroke(book.transform, Color.white, 3f);
            var bi = UIKit.Image(book.transform, "Icon", Color.white, UiIcons.Book);
            UIKit.Stretch(bi.rectTransform, 14, 14, 16, 16); bi.raycastTarget = false;
            var pen = UIKit.Image(it, "Spark", closed ? new Color(0.85f, 0.85f, 0.88f) : KidUI.Yellow, UiIcons.Star);
            UIKit.Place(pen.rectTransform, new Vector2(1f, 1f), new Vector2(-110, -76), new Vector2(24, 24), new Vector2(0.5f, 0.5f)); pen.raycastTarget = false;

            var line = UIKit.Image(it, "Line", closed ? new Color(0.8f, 0.8f, 0.85f) : new Color(0.55f, 0.72f, 0.95f, 0.7f));
            UIKit.Place(line.rectTransform, new Vector2(0f, 1f), new Vector2(20, -158), new Vector2(W - 40, 3), new Vector2(0f, 1f)); line.raycastTarget = false;

            // ô MÃ PHÒNG
            var codeBox = KidUI.Block(it, "Code", closed ? new Color(0.9f, 0.9f, 0.93f) : new Color(0.84f, 0.92f, 1f), 18f);
            UIKit.Place(codeBox.rectTransform, new Vector2(0f, 1f), new Vector2(16, -176), new Vector2(240, 96), new Vector2(0f, 1f));
            codeBox.raycastTarget = false;
            KidUI.Stroke(codeBox.transform, new Color(1f, 1f, 1f, 0.9f), 2f);
            RoomUI.Txt(codeBox.transform, "MÃ PHÒNG", 18, closed ? RoomUI.MutedCol : new Color(0.15f, 0.25f, 0.6f), TextAnchor.MiddleLeft, 14, -6, 200, 26, true).raycastTarget = false;
            var code = RoomUI.Txt(codeBox.transform, r.CodeSpaced, 44, closed ? new Color(0.5f, 0.52f, 0.6f) : new Color(0.08f, 0.2f, 0.62f), TextAnchor.MiddleLeft, 12, -30, 226, 58, true);
            code.raycastTarget = false;

            // số học sinh + nhãn
            var kids = UIKit.Image(it, "Kids", closed ? new Color(0.6f, 0.62f, 0.7f) : new Color(0.25f, 0.5f, 0.95f), UiIcons.Group);
            UIKit.Place(kids.rectTransform, new Vector2(0f, 1f), new Vector2(274, -182), new Vector2(46, 46), new Vector2(0f, 1f)); kids.raycastTarget = false;
            var cnt = RoomUI.Txt(it, r.ActiveCount + " người chơi", 32, closed ? new Color(0.45f, 0.47f, 0.55f) : Navy, TextAnchor.MiddleLeft, 326, -178, 200, 52, true);
            cnt.raycastTarget = false;
            var pillBg = closed ? new Color(0.88f, 0.88f, 0.92f) : new Color(0.82f, 0.89f, 1f);
            var pillFg = closed ? new Color(0.45f, 0.47f, 0.55f) : new Color(0.12f, 0.22f, 0.55f);
            float mx = 274;
            int qn = r.set != null && r.set.questions != null ? r.set.questions.Count : 0;
            // ngày giờ dạng "15:10 · T5 03/12": trên thẻ chỉ cần ngày cho gọn
            string Day(DateTime d) { var w = RoomInfo.When(d); int k = w.IndexOf('·'); return k >= 0 ? w.Substring(k + 1).Trim() : w; }
            if (r.IsClosed) CardPill(it, "Đóng " + Day(r.ClosedAt), pillBg, pillFg, null, mx, -238, 38, 20, W - 14);
            else
            {
                mx += CardPill(it, qn + " câu", pillBg, pillFg, null, mx, -238, 38, 20, W - 14) + 8;
                CardPill(it, r.IsLive ? "trận " + RoomInfo.LengthName(r.bossCount) : "Hạn " + Day(r.ClosesAt), pillBg, pillFg, null, mx, -238, 38, 20, W - 14);
            }
        }
    }

    // =====================================================================
    //  TẠO PHÒNG — bước 1: chọn nguồn câu hỏi
    // =====================================================================
    public static class NewRoomFlow
    {
        public static void Begin(GameApp app, RectTransform root)
        {
            if (app.Rooms.OpenCount >= RoomInfo.MaxOpenRooms)
            {
                RoomUI.Confirm(root, $"Bạn đang mở {RoomInfo.MaxOpenRooms} phòng.\nĐóng bớt một phòng rồi tạo phòng mới nhé.", "Đã hiểu", RoomUI.PrimaryCol, null, null);
                return;
            }
            var ov = UIKit.Image(root, "NewRoomPicker", new Color(0.06f, 0.03f, 0.2f, 0.6f));
            UIKit.Stretch(ov.rectTransform);
            ov.raycastTarget = true;
            var go = ov.gameObject;
            var box = RoomUI.Frame(ov.transform, "Box", new Vector2(1520, 780), Vector2.zero);
            RoomUI.BackButton(box.transform, () => Object.Destroy(go), 40, -30);
            RoomUI.BigTitle(box.transform, "TẠO PHÒNG MỚI", 142, -20, 1000);
            RoomUI.Txt(box.transform, "Bước 1/3 · Lấy câu hỏi cho phòng bằng cách nào?", 24, RoomUI.Soft, TextAnchor.MiddleLeft, 144, -86, 1300, 38);
            var line = UIKit.Image(box.transform, "Line", RoomUI.Line);
            UIKit.Place(line.rectTransform, new Vector2(0f, 1f), new Vector2(48, -138), new Vector2(1424, 2), new Vector2(0f, 1f)); line.raycastTarget = false;

            const float cw = 450f, gap = 27f, y = -164f, h = 580f;
            PickCard(box.transform, 48, y, cw, h, "PickBank", new Color(0.33f, 0.78f, 0.45f), "Ngân hàng câu hỏi",
                "Chọn lớp, môn, chương\nvà số câu là xong.\nCâu hỏi lớp 1–5 theo\nsách Kết nối tri thức.", () =>
                {
                    Object.Destroy(go);
                    new BankPicker(root, set => app.ShowRoomEditor(set, EditorMode.NewRoom), () => Begin(app, root));
                });
            PickCard(box.transform, 48 + cw + gap, y, cw, h, "PickImport", new Color(0.3f, 0.6f, 0.96f), "Nhập từ Word, Excel",
                "Có sẵn đề trong máy?\nTải file lên, game tự tách\ncâu hỏi và đáp án đúng\n(in đậm, gạch chân, tô màu).", () =>
                {
                    Object.Destroy(go);
                    ImportFlow.Open(app, root, () => Begin(app, root));
                });
            PickCard(box.transform, 48 + 2 * (cw + gap), y, cw, h, "PickWrite", new Color(1f, 0.66f, 0.2f), "Soạn từng câu",
                "Tự gõ đề bài và đáp án.\nTrắc nghiệm A–D\nhoặc tự luận 0–9,\ntừ 5 đến 40 câu.", () => { Object.Destroy(go); app.ShowRoomEditor(null, EditorMode.NewRoom); });
        }

        /// <summary>Thẻ chọn cách lấy câu hỏi: nền màu tươi viền trắng, hình minh hoạ lớn, dải tên đậm, mô tả trên nền kem.</summary>
        static void PickCard(Transform p, float x, float y, float w, float h, string art, Color col, string title, string desc, UnityAction onClick)
        {
            var holder = UIKit.Node(art + "Card", p).GetComponent<RectTransform>();
            UIKit.Place(holder, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, h), new Vector2(0f, 1f));
            var lip = KidUI.Block(holder, "Lip", KidUI.Darker(col, 0.7f), 36f);
            UIKit.Stretch(lip.rectTransform, 0, 0, 10, -10);
            var body = KidUI.Block(holder, "Body", KidUI.Lighter(col, 0.12f), 36f, true);
            UIKit.Stretch(body.rectTransform);
            body.raycastTarget = true;
            KidUI.Stroke(body.transform, Color.white, 5f);
            var btn = body.gameObject.AddComponent<Button>();
            var cols = btn.colors; cols.highlightedColor = new Color(1.08f, 1.08f, 1.08f); cols.pressedColor = new Color(0.88f, 0.88f, 0.88f); btn.colors = cols;
            btn.onClick.AddListener(() => { Audio.Sfx.Play("whoosh_in", 0.25f, 1.6f); onClick?.Invoke(); });

            // vầng sáng sau hình + sao trang trí
            var glow = UIKit.Image(holder, "Glow", new Color(1f, 1f, 1f, 0.28f), UIKit.Circle);
            UIKit.Place(glow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -24), new Vector2(300, 260), new Vector2(0.5f, 1f));
            glow.raycastTarget = false;
            foreach (var (pos, size) in new[] { (new Vector2(40, -40), 34f), (new Vector2(w - 44, -52), 42f) })
            {
                var st = UIKit.Image(holder, "Star", KidUI.Yellow, UiIcons.Star);
                UIKit.Place(st.rectTransform, new Vector2(0f, 1f), pos, new Vector2(size, size), new Vector2(0.5f, 0.5f));
                st.raycastTarget = false;
            }
            var tex = Resources.Load<Texture2D>("UI/" + art);
            if (tex != null)
            {
                float ah = 260f, aw = ah * tex.width / tex.height;
                if (aw > w - 40f) { aw = w - 40f; ah = aw * tex.height / tex.width; }
                var img = UIKit.Node("Art", holder).AddComponent<RawImage>();
                img.texture = tex; img.raycastTarget = false;
                UIKit.Place(img.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -18 - (260f - ah) / 2f), new Vector2(aw, ah), new Vector2(0.5f, 1f));
                var bob = img.gameObject.AddComponent<UiBob>();
                bob.amp = 5f; bob.speed = 1.8f; bob.phase = x * 0.01f;
            }

            // dải tên
            var ribbon = KidUI.Block(holder, "Ribbon", KidUI.Darker(col, 0.82f), 30f, true);
            UIKit.Place(ribbon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -292), new Vector2(w - 36, 72), new Vector2(0.5f, 1f));
            ribbon.raycastTarget = false;
            KidUI.Stroke(ribbon.transform, Color.white, 3f);
            var t = KidUI.Title(ribbon.transform, title, 36, Color.white, KidUI.Darker(col, 0.45f));
            UIKit.Stretch(t.rectTransform, 10, 10, 0, 0);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 24; t.resizeTextMaxSize = 36;

            // mô tả trên nền kem
            var paper = KidUI.Block(holder, "Paper", new Color(1f, 0.97f, 0.88f), 24f);
            UIKit.Place(paper.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -378), new Vector2(w - 44, h - 400), new Vector2(0.5f, 1f));
            paper.raycastTarget = false;
            var d = UIKit.Label(paper.transform, desc, 24, new Color(0.25f, 0.2f, 0.42f), TextAnchor.MiddleCenter);
            UIKit.Stretch(d.rectTransform, 12, 12, 8, 8);
            d.raycastTarget = false;
        }
    }

    // =====================================================================
    //  TẠO PHÒNG — nhập đề từ file Word / Excel (kiểu Azota)
    //   Game xin mã nhập → mở trang /nhap/<mã> của máy chủ trên trình duyệt → thầy cô chọn file → máy chủ tách câu
    //   → game hỏi lại mỗi 2 giây → có kết quả thì mở màn soạn câu hỏi (bước 2) để xem lại, sửa trước khi tạo phòng.
    // =====================================================================
    public static class ImportFlow
    {
        class Poller : MonoBehaviour
        {
            public Action Tick, EveryFrame;
            float _t;
            void Update()
            {
                EveryFrame?.Invoke();
                _t -= Time.unscaledDeltaTime; if (_t <= 0f) { _t = 2f; Tick?.Invoke(); }
            }
            void OnDestroy() => NativeFilePicker.AcceptDrop(false);
        }

        static readonly Color Ink = new Color(0.2f, 0.17f, 0.35f);

        static Text Line(Transform p, string text, float x, float y, float w, float h, int size = 22, TextAnchor a = TextAnchor.MiddleLeft, Color? col = null)
        {
            var t = UIKit.Label(p, text, size, col ?? Ink, a);
            UIKit.Place(t.rectTransform, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, h), new Vector2(0f, 1f));
            t.supportRichText = true; t.raycastTarget = false;
            return t;
        }

        static void Tag(Transform p, string text, Color col, float x, float y, float w)
        {
            var b = KidUI.Block(p, "Tag", col, 14f);
            UIKit.Place(b.rectTransform, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, 40), new Vector2(0f, 1f));
            b.raycastTarget = false;
            var t = UIKit.Label(b.transform, "◀ " + text, 22, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(t.rectTransform, 6, 6, 0, 0); t.raycastTarget = false;
        }

        static RectTransform FileWindow(Transform p, string name, Color bar, string badge, float w, float h)
        {
            var page = KidUI.Block(p, name, Color.white, 18f);
            UIKit.Place(page.rectTransform, new Vector2(0f, 1f), new Vector2(0, -72), new Vector2(w, h), new Vector2(0f, 1f));
            page.raycastTarget = false;
            KidUI.Stroke(page.transform, new Color(0.8f, 0.8f, 0.88f), 2f);
            var top = KidUI.Block(page.transform, "Bar", bar, 16f);
            UIKit.Place(top.rectTransform, new Vector2(0f, 1f), Vector2.zero, new Vector2(w, 46), new Vector2(0f, 1f));
            top.raycastTarget = false;
            var bd = KidUI.Block(top.transform, "Badge", Color.white, 8f);
            UIKit.Place(bd.rectTransform, new Vector2(0f, 0.5f), new Vector2(12, 0), new Vector2(32, 32), new Vector2(0f, 0.5f));
            Line(bd.transform, $"<b>{badge}</b>", 0, 0, 32, 32, 20, TextAnchor.MiddleCenter, bar);
            Line(top.transform, name, 56, 0, w - 70, 46, 23, TextAnchor.MiddleLeft, Color.white);
            return page.rectTransform;
        }

        /// <summary>Khung xem trước file mẫu: tab Word (trang văn bản có nhãn cách đánh dấu đáp án) / tab Excel (bảng tính).</summary>
        static void SamplePreview(Transform box, float x, float y, float w, float h)
        {
            var holder = KidUI.Block(box, "SamplePreview", RoomUI.PaperCol, 26f);
            UIKit.Place(holder.rectTransform, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, h), new Vector2(0f, 1f));
            var area = holder.transform;
            float pw = w - 40, ph = h - 92;
            var word = UIKit.Node("Word", area).GetComponent<RectTransform>();
            var excel = UIKit.Node("Excel", area).GetComponent<RectTransform>();
            foreach (var r in new[] { word, excel }) UIKit.Place(r, new Vector2(0f, 1f), new Vector2(20, 0), new Vector2(pw, h), new Vector2(0f, 1f));

            // ---- Word: trang văn bản mẫu, nhãn màu chỉ cách đánh dấu đáp án đúng
            var wp = FileWindow(word, "de_mau.docx", new Color(0.17f, 0.36f, 0.75f), "W", pw, ph);
            float tx = 28, tagW = 360, tagX = pw - tagW - 24, yy = -66;
            void Row(string text, string tag = null, Color? tagCol = null, float gap = 40)
            {
                Line(wp, text, tx, yy, tagX - tx - 12, 40, 27);
                if (tag != null) Tag(wp, tag, tagCol ?? KidUI.Teal, tagX, yy, tagW);
                yy -= gap;
            }
            Row("<b>Câu 1:</b> 6 × 7 = ?");
            Row("A. 36      <b>B. 42</b>      C. 48      D. 49", "In đậm phương án đúng", new Color(0.2f, 0.6f, 0.35f), 56);
            Row("<b>Câu 2:</b> Một tuần lễ có mấy ngày?");
            Row("A. 5      B. 6      <color=#E53935>C. 7</color>      D. 8", "Hoặc tô màu / gạch chân", new Color(0.9f, 0.35f, 0.3f), 56);
            Row("<b>Câu 3:</b> Con vật nào biết bay?");
            Row("A. Con mèo    B. Con cá    <b>*</b>C. Con chim    D. Con chó", "Hoặc thêm dấu * trước chữ", new Color(0.95f, 0.6f, 0.15f), 56);
            Row("<b>Câu 4:</b> 1 kg = ? g");
            Row("A. 10      B. 100      C. 1 000      D. 10");
            Row("<b>Đáp án: C</b>", "Hoặc ghi dòng Đáp án", new Color(0.35f, 0.4f, 0.85f), 56);
            Row("<b>Câu 5:</b> 24 : 4 = ?");
            Row("<b>Đáp án: 6</b>", "Tự luận: 1 chữ số 0–9", new Color(0.55f, 0.35f, 0.8f), 50);
            Line(wp, "<i>Mỗi câu bắt đầu bằng \"Câu 1:\", \"Câu 2:\"…  ·  đủ 4 phương án A. B. C. D.</i>", tx, yy, pw - 56, 36, 22,
                 TextAnchor.MiddleLeft, new Color(0.4f, 0.38f, 0.55f));

            // ---- Excel: bảng tính mẫu
            var ep = FileWindow(excel, "de_mau.xlsx", new Color(0.13f, 0.53f, 0.3f), "X", pw, ph);
            float[] cw = { 52, 348, 124, 124, 124, 124, 150 };
            string[] letters = { "", "A", "B", "C", "D", "E", "F" };
            string[][] rows =
            {
                new[] { "1", "<b>Đề bài</b>", "<b>A</b>", "<b>B</b>", "<b>C</b>", "<b>D</b>", "<b>Đáp án</b>" },
                new[] { "2", "6 × 7 = ?", "36", "42", "48", "49", "B" },
                new[] { "3", "Một tuần có mấy ngày?", "5", "6", "7", "8", "C" },
                new[] { "4", "Thủ đô Việt Nam?", "Huế", "Hà Nội", "Vinh", "Đà Lạt", "B" },
                new[] { "5", "24 : 4 = ?", "", "", "", "", "6" },
            };
            float gx0 = 22, gy = -68, rh = 56;
            void Cell(float cx, float cyy, float cwid, string text, Color bg, TextAnchor an = TextAnchor.MiddleCenter, int size = 25)
            {
                var c = UIKit.Image(ep, "Cell", bg); c.raycastTarget = false;
                UIKit.Place(c.rectTransform, new Vector2(0f, 1f), new Vector2(cx, cyy), new Vector2(cwid - 2, rh - 2), new Vector2(0f, 1f));
                Line(c.transform, text, 8, 0, cwid - 18, rh - 2, size, an);
            }
            float cx0 = gx0;
            for (int k = 0; k < cw.Length; k++) { Cell(cx0, gy, cw[k], letters[k], new Color(0.93f, 0.94f, 0.95f), TextAnchor.MiddleCenter, 21); cx0 += cw[k]; }
            for (int r = 0; r < rows.Length; r++)
            {
                float cyy = gy - (r + 1) * rh; cx0 = gx0;
                for (int k = 0; k < cw.Length; k++)
                {
                    Color bg = k == 0 ? new Color(0.93f, 0.94f, 0.95f) : r == 0 ? new Color(0.84f, 0.94f, 0.86f) : k == 6 ? new Color(1f, 0.93f, 0.55f) : Color.white;
                    Cell(cx0, cyy, cw[k], rows[r][k], bg, k == 1 && r > 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, k == 0 ? 21 : 25);
                    cx0 += cw[k];
                }
            }
            float ny = gy - (rows.Length + 1) * rh - 16;
            Tag(ep, "Cột Đáp án: ghi A, B, C hoặc D", new Color(0.95f, 0.6f, 0.15f), gx0 + 1046 - 380, ny, 380);
            Line(ep, "• Mỗi dòng là một câu hỏi, hàng tiêu đề có hay không đều được.", 28, ny - 56, pw - 56, 38, 25);
            Line(ep, "• Câu tự luận: để trống A–D, cột Đáp án ghi một chữ số 0–9.", 28, ny - 98, pw - 56, 38, 25);
            Line(ep, "• Tuỳ chọn: thêm cột Mức độ (NB / TH / VD) và Mạch kiến thức.", 28, ny - 140, pw - 56, 38, 25);

            // ---- tab chuyển Word / Excel
            KidButton tw = null, te = null;
            void Show(bool isWord)
            {
                word.gameObject.SetActive(isWord); excel.gameObject.SetActive(!isWord);
                tw.SetSelected(isWord, false); te.SetSelected(!isWord, false);
                tw.SetColor(isWord ? new Color(0.17f, 0.36f, 0.75f) : new Color(0.6f, 0.62f, 0.72f));
                te.SetColor(!isWord ? new Color(0.13f, 0.53f, 0.3f) : new Color(0.6f, 0.62f, 0.72f));
            }
            tw = KidUI.Button(area, "Mẫu Word", new Color(0.17f, 0.36f, 0.75f), () => Show(true), 26, 24f);
            tw.Place(20, -14, 260, 54);
            te = KidUI.Button(area, "Mẫu Excel", new Color(0.13f, 0.53f, 0.3f), () => Show(false), 26, 24f);
            te.Place(296, -14, 260, 54);
            Line(area, "Bấm để xem từng loại", 576, -14, 300, 54, 22, TextAnchor.MiddleLeft, new Color(0.45f, 0.4f, 0.6f));
            Show(true);
        }

        public static void Open(GameApp app, RectTransform root, Action back)
        {
            var ov = UIKit.Image(root, "ImportFlow", new Color(0.06f, 0.03f, 0.2f, 0.6f));
            UIKit.Stretch(ov.rectTransform);
            ov.raycastTarget = true;
            var go = ov.gameObject;
            var box = RoomUI.Frame(ov.transform, "Box", new Vector2(1760, 950), Vector2.zero).transform;
            RoomUI.BackButton(box, () => { Object.Destroy(go); back?.Invoke(); }, 40, -30);
            RoomUI.BigTitle(box, "NHẬP TỪ FILE WORD, EXCEL", 142, -20, 1200);
            RoomUI.Txt(box, "Bước 1/3 · Tải file đề lên, game tự tách câu hỏi. Sau đó xem lại và sửa nếu cần.", 24, RoomUI.Soft, TextAnchor.MiddleLeft, 144, -86, 1400, 38);
            var line = UIKit.Image(box, "Line", RoomUI.Line);
            UIKit.Place(line.rectTransform, new Vector2(0f, 1f), new Vector2(48, -138), new Vector2(1664, 2), new Vector2(0f, 1f)); line.raycastTarget = false;

            // Bên trái: xem trước file mẫu ngay trong game (tab Word / Excel)
            SamplePreview(box, 40, -156, 1150, 764);

            // Bên phải: 3 bước + nút + trạng thái
            float rx = 1220f, rw = 500f;
            var steps = new[]
            {
                "Soạn đề trong <b>Word</b> hoặc <b>Excel</b> giống mẫu bên trái.",
                NativeFilePicker.Supported
                    ? (NativeFilePicker.CanDrop ? "Bấm <b>Chọn file</b> hoặc <b>kéo thả file</b> vào khung game." : "Bấm <b>Chọn file</b>, chọn file trong máy hoặc Google Drive.")
                    : "Bấm <b>Tải file lên</b>, chọn file trong máy hoặc Google Drive.",
                "Quay lại game: câu hỏi tự hiện ra để xem lại, sửa rồi tạo phòng.",
            };
            for (int i = 0; i < steps.Length; i++)
            {
                float sy = -166 - i * 104;
                var c = i == 1 ? KidUI.Yellow : KidUI.Teal;
                var dot = UIKit.Image(box, "Step", c, UIKit.Circle);
                UIKit.Place(dot.rectTransform, new Vector2(0f, 1f), new Vector2(rx, sy - 14), new Vector2(60, 60), new Vector2(0f, 1f));
                dot.raycastTarget = false;
                UIKit.Stretch(KidUI.Title(dot.transform, (i + 1).ToString(), 32, Color.white, KidUI.Darker(c, 0.5f)).rectTransform);
                var st = RoomUI.Txt(box, steps[i], 25, Color.white, TextAnchor.MiddleLeft, rx + 76, sy, rw - 76, 92);
                st.supportRichText = true;
            }
            var status = RoomUI.Txt(box, "Đang chuẩn bị…", 25, RoomUI.GoldText, TextAnchor.UpperLeft, rx, NativeFilePicker.Supported ? -806 : -760, rw, NativeFilePicker.Supported ? 130 : 150, true);
            status.supportRichText = true;
            KidButton openBtn = null, sampleBtn = null;
            string token = null;
            bool polling = false, finished = false;

            void Say(string msg) { if (status != null) status.text = msg; }

            void Poll(CloudRoomService cloud)
            {
                if (polling || finished || token == null) return;
                polling = true;
                cloud.PollImport(token, (st, err) =>
                {
                    polling = false;
                    if (go == null || finished) return;
                    if (err != null) { Say("<color=#FF9C9C>" + err + "</color>"); return; }
                    if (st.status == "waiting") return;
                    if (st.status == "error" || st.set == null || st.set.questions == null || st.set.questions.Count == 0)
                    {
                        Say("<color=#FF9C9C>" + (string.IsNullOrEmpty(st.error) ? "Không lấy được câu hỏi nào." : st.error) +
                            "</color>\nSửa file theo hướng dẫn rồi chọn lại file trên trang web.");
                        return;
                    }
                    finished = true;
                    var set = st.set;
                    foreach (var q in set.questions) { q.image = ""; q.options ??= new string[0]; }
                    string msg = $"Đã lấy được {set.questions.Count} câu từ file {st.filename}.";
                    if (set.questions.Count < QuestionSet.MinCount) msg += $"\nCần ít nhất {QuestionSet.MinCount} câu: thêm câu ở bước sau nhé.";
                    Object.Destroy(go);
                    app.ShowRoomEditor(set, EditorMode.NewRoom);
                    if (app.UIRoot is RectTransform rt) RoomUI.Toast(rt, msg, 5f);
                });
            }

            CloudRoomService.ImportTicket ticket = null;
            bool fetching = false;

            void BeginWaiting(CloudRoomService cloud)
            {
                finished = false;
                Application.OpenURL(cloud.PageUrl(ticket.page));
                Say("Trang tải file đã mở trên trình duyệt.\n<color=#FFE08A>Chọn file Word (.docx) hoặc Excel (.xlsx)</color>, rồi quay lại game.\n\nĐang chờ file…");
                if (!NativeFilePicker.Supported) openBtn.Label.text = "Tải file khác lên";
                var poller = go.GetComponent<Poller>() ?? go.AddComponent<Poller>();
                poller.Tick = () => { if (app.Rooms is CloudRoomService c) Poll(c); };
            }

            // Xin mã trước khi bấm nút: bản web chỉ được mở tab mới ngay trong lúc bấm (trình duyệt chặn cửa sổ bật lên muộn)
            void Prepare(Action then)
            {
                if (!(app.Rooms is CloudRoomService cloud))
                {
                    Say("Đang tìm máy chủ phòng học…");
                    app.AutoFindServer(err =>
                    {
                        if (go == null) return;
                        if (app.Rooms is CloudRoomService) Prepare(then);
                        else Say("<color=#FF9C9C>Nhập file cần máy chủ Internet.</color>\n" + (err ?? "") +
                                 "\nBật máy chủ (docker compose up) rồi bấm lại.");
                    }, true);
                    return;
                }
                if (fetching) return;
                fetching = true;
                cloud.StartImport((t, err) =>
                {
                    fetching = false;
                    if (go == null) return;
                    if (err != null) { Say("<color=#FF9C9C>" + err + "</color>"); return; }
                    ticket = t;
                    token = t.token;
                    if (then != null) then();
                    else Say("Sẵn sàng. Bấm <b>Tải file lên</b> để bắt đầu.");
                });
            }

            void Start()
            {
                if (ticket != null && app.Rooms is CloudRoomService cloud) { BeginWaiting(cloud); return; }
                Say("Đang mở trang tải file…");
                Prepare(() => { if (app.Rooms is CloudRoomService c) BeginWaiting(c); });
            }

            // ---- Chọn file ngay trong game (Android: trình chọn file của máy · web: hộp chọn file / kéo thả · Unity Editor)
            bool picking = false;
            void SendPicked(byte[] data, string fileName)
            {
                if (go == null) return;
                if (data == null || data.Length == 0) { Say("<color=#FF9C9C>File trống.</color>"); return; }
                if (data.Length > 8 * 1024 * 1024) { Say("<color=#FF9C9C>File lớn quá 8 MB.</color>"); return; }
                Say($"Đang gửi file <b>{fileName}</b>…");
                void Upload()
                {
                    if (!(app.Rooms is CloudRoomService cloud) || token == null) { Say("<color=#FF9C9C>Chưa nối được máy chủ, thử lại nhé.</color>"); return; }
                    cloud.UploadImport(token, data, fileName, err =>
                    {
                        if (go == null) return;
                        if (err != null) { Say("<color=#FF9C9C>" + err + "</color>\nSửa file theo mẫu bên trái rồi chọn lại."); return; }
                        Say("Đang tách câu hỏi…");
                        finished = false;
                        Poll(cloud);
                        var pl = go.GetComponent<Poller>() ?? go.AddComponent<Poller>();
                        pl.Tick = () => { if (app.Rooms is CloudRoomService c) Poll(c); };
                    });
                }
                if (ticket != null) Upload(); else Prepare(Upload);
            }
            void PickInGame()
            {
                if (picking) return;
                picking = true;
                Say("Đang mở trình chọn file…");
                NativeFilePicker.Pick(go.GetComponent<Poller>() ?? go.AddComponent<Poller>(), (data, fileName) =>
                {
                    picking = false;
                    if (go == null) return;
                    // Bấm đúp vào file trong hộp chọn: cú bấm thứ hai rơi xuống game (trúng nút Tải Word mẫu…) → chặn bấm 0,6 giây
                    var shield = UIKit.Image(ov.transform, "ClickShield", new Color(0f, 0f, 0f, 0f));
                    UIKit.Stretch(shield.rectTransform);
                    shield.raycastTarget = true;
                    Object.Destroy(shield.gameObject, 0.6f);
                    if (data == null) { Say(fileName != null ? "<color=#FF9C9C>" + fileName + "</color>" : "Chưa chọn file nào."); return; }
                    SendPicked(data, fileName);
                });
            }

            if (NativeFilePicker.Supported)
            {
                openBtn = RoomUI.Primary(box, "Chọn file", PickInGame, rx, -490, rw, 110, 38);
                NativeFilePicker.PrepareButton(openBtn.Rect.gameObject);
                var web = RoomUI.Secondary(box, "Hoặc tải qua trình duyệt", Start, rx, -728, rw, 64, 24);
                if (NativeFilePicker.CanDrop)
                {
                    NativeFilePicker.AcceptDrop(true);
                    var dp = go.GetComponent<Poller>() ?? go.AddComponent<Poller>();
                    dp.EveryFrame = () =>
                    {
                        if (picking) return;
                        if (NativeFilePicker.TakeDropped(out var bytes, out var dropName))
                        {
                            if (bytes == null) Say("<color=#FF9C9C>" + dropName + "</color>");
                            else SendPicked(bytes, dropName);
                        }
                    };
                }
            }
            else openBtn = RoomUI.Primary(box, "Tải file lên", Start, rx, -490, rw, 110, 38);
            sampleBtn = RoomUI.Secondary(box, "Tải Word mẫu", () =>
            {
                if (app.Rooms is CloudRoomService c) Application.OpenURL(c.PageUrl("/nhap/mau.docx"));
                else Say("Đang nối máy chủ, thử lại sau giây lát.");
            }, rx, -630, (rw - 16) / 2, 84, 26);
            RoomUI.Secondary(box, "Tải Excel mẫu", () =>
            {
                if (app.Rooms is CloudRoomService c) Application.OpenURL(c.PageUrl("/nhap/mau.xlsx"));
                else Say("Đang nối máy chủ, thử lại sau giây lát.");
            }, rx + (rw + 16) / 2, -630, (rw - 16) / 2, 84, 26);
            Prepare(null);
        }
    }

    /// <summary>
    /// Lấy câu hỏi từ ngân hàng bằng 4 ô sổ xuống trên tấm giấy kem (giống bảng Cài đặt ở sảnh): Lớp · Môn học · Chương · Số câu hỏi.
    /// Bấm "Tiếp tục" để sang màn soạn câu hỏi, xem lại / sửa trước khi tạo phòng.
    /// </summary>
    public class BankPicker
    {
        static readonly int[] CountSteps = { 10, 20, 30, 40 };
        const int DefaultCount = 20;
        // Nhớ lựa chọn lần trước cho lần tạo phòng sau
        static int _grade = 3, _count = DefaultCount;
        static string _subject = "toan", _chapter = QuestionBank.AllChapters;

        readonly RectTransform _root;
        readonly GameObject _overlay;
        readonly RectTransform _box;
        readonly Action<QuestionSet> _done;
        readonly Action _back;
        RectTransform _dyn;

        public BankPicker(RectTransform root, Action<QuestionSet> done, Action back = null)
        {
            _root = root;
            _done = done;
            _back = back;
            var ov = UIKit.Image(root, "BankPicker", new Color(0.06f, 0.03f, 0.2f, 0.6f));
            UIKit.Stretch(ov.rectTransform);
            ov.raycastTarget = true;
            _overlay = ov.gameObject;
            var b = RoomUI.Frame(ov.transform, "Box", new Vector2(1240, 900), Vector2.zero);
            _box = b.rectTransform;
            RoomUI.BackButton(b.transform, Back, 40, -30);
            RoomUI.BigTitle(b.transform, "LẤY TỪ NGÂN HÀNG CÂU HỎI", 142, -20, 1050);
            RoomUI.Txt(b.transform, "Bước 1/3 · Chọn câu hỏi có sẵn cho phòng học của bạn.", 24, RoomUI.Soft, TextAnchor.MiddleLeft, 144, -86, 1050, 38);
            Fix();
            Rebuild();
        }

        void Close() => Object.Destroy(_overlay);
        void Back() { Close(); _back?.Invoke(); }

        /// <summary>Giữ lựa chọn hợp lệ khi đổi lớp / môn (môn không có ở lớp mới, chương không còn...).</summary>
        static void Fix()
        {
            var grades = Grades();
            if (grades.Count > 0 && !grades.Contains(_grade)) _grade = grades[0];
            var subs = QuestionBank.SubjectsOf(_grade);
            if (subs.Count > 0 && !subs.Contains(_subject)) _subject = subs[0];
            if (_chapter != QuestionBank.AllChapters && !QuestionBank.ChaptersOf(_grade, _subject).Contains(_chapter)) _chapter = QuestionBank.AllChapters;
        }

        static List<int> Grades()
        {
            var g = new List<int>();
            for (int i = 1; i <= 5; i++) if (QuestionBank.SubjectsOf(i).Count > 0) g.Add(i);
            return g;
        }

        int Available() => QuestionBank.Count(_grade, _subject, _chapter);

        /// <summary>Các mức số câu không vượt quá số câu có sẵn (ít hơn 10 câu thì lấy hết, tối thiểu 5).</summary>
        List<int> Counts()
        {
            int n = Available();
            var list = new List<int>();
            foreach (var c in CountSteps) if (c <= n) list.Add(c);
            if (list.Count == 0 && n > 0) list.Add(Mathf.Max(n, QuestionSet.MinCount));   // ít câu: lấy thêm từ chương khác cho đủ
            return list;
        }

        void Rebuild()
        {
            if (_dyn != null) Object.Destroy(_dyn.gameObject);
            _dyn = UIKit.Node("Dyn", _box).GetComponent<RectTransform>();
            UIKit.Stretch(_dyn);

            // Tấm giấy kem viền vàng nâu như các bảng ở sảnh
            var paper = KidUI.Block(_dyn, "Paper", RoomUI.PaperCol, 34f, true);
            UIKit.Place(paper.rectTransform, new Vector2(0f, 1f), new Vector2(48, -160), new Vector2(1144, 528), new Vector2(0f, 1f));
            KidUI.Stroke(paper.transform, new Color(0.86f, 0.72f, 0.5f), 3.5f);
            KidUI.Stroke(paper.transform, new Color(0.9f, 0.8f, 0.62f, 0.85f), 2f, -10f);

            var grades = Grades();
            var gradeNames = grades.ConvertAll(g => "Lớp " + g).ToArray();
            var subs = QuestionBank.SubjectsOf(_grade);
            var subNames = subs.ConvertAll(x => $"{QuestionBank.SubjectName(x)}\t{QuestionBank.Count(_grade, x)} câu").ToArray();
            var chapters = new List<string> { QuestionBank.AllChapters };
            chapters.AddRange(QuestionBank.ChaptersOf(_grade, _subject));
            var chapNames = chapters.ConvertAll(c => c == QuestionBank.AllChapters
                ? $"Cả môn {QuestionBank.SubjectName(_subject)}\t{QuestionBank.Count(_grade, _subject)} câu"
                : $"{c}\t{QuestionBank.Count(_grade, _subject, c)} câu").ToArray();
            var counts = Counts();
            if (counts.Count > 0 && !counts.Contains(_count)) _count = counts.Contains(DefaultCount) ? DefaultCount : counts[counts.Count - 1];
            var countNames = counts.ConvertAll(c => c == DefaultCount ? $"{c} câu (nên dùng)" : $"{c} câu").ToArray();

            var rows = new (Sprite icon, Color col, string label, string[] opts, int sel, Action<int> pick)[]
            {
                (UiIcons.Group, KidUI.Teal, "Lớp", gradeNames, grades.IndexOf(_grade), i => { _grade = grades[i]; Fix(); Rebuild(); }),
                (UiIcons.Book, KidUI.Orange, "Môn học", subNames, subs.IndexOf(_subject), i => { _subject = subs[i]; _chapter = QuestionBank.AllChapters; Fix(); Rebuild(); }),
                (UiIcons.Question, KidUI.Purple, "Chương", chapNames, chapters.IndexOf(_chapter), i => { _chapter = chapters[i]; Rebuild(); }),
                (UiIcons.Star, KidUI.Pink, "Số câu hỏi", countNames, counts.IndexOf(_count), i => { _count = counts[i]; Rebuild(); }),
            };
            const float rowH = 104f, top = -36f;
            for (int i = 0; i < rows.Length; i++)
            {
                var r = rows[i];
                float y = top - i * (rowH + 18f);
                var bar = RoomUI.Box(paper.transform, new Color(0.93f, 0.9f, 1f, 0.75f), 34, y, 1076, rowH, 22);
                KidUI.Stroke(bar.transform, new Color(0.78f, 0.72f, 0.95f), 2f);
                RoomUI.IconBadge(bar.transform, r.icon, 16, -14, 72, r.col);
                RoomUI.Txt(bar.transform, r.label, 28, RoomUI.PaperInk, TextAnchor.MiddleLeft, 110, 0, 240, rowH, true);
                RoomUI.Dropdown(bar.transform, _root, r.opts, r.sel, r.pick, 360, -14, 700, rowH - 28, true, r.opts.Length > 0);
            }

            int n = Available();
            bool ok = counts.Count > 0;
            string info = ok
                ? (n > _count ? $"Lấy ngẫu nhiên {_count} câu trong {n} câu có sẵn." : n < _count ? $"Chương có {n} câu, lấy thêm {_count - n} câu cùng môn cho đủ." : $"Lấy cả {n} câu có sẵn.")
                  + " Bước sau xem lại và sửa từng câu."
                : "Môn này chưa có câu hỏi. Chọn môn khác nhé.";
            RoomUI.Txt(_dyn, info, 23, ok ? RoomUI.Soft : RoomUI.DangerText, TextAnchor.MiddleCenter, 48, -702, 1144, 44, true);
            var next = RoomUI.Primary(_dyn, "TIẾP TỤC  ›", Pick, 400, -768, 440, 100, 40);
            next.Interactable = ok;
        }

        void Pick()
        {
            if (Counts().Count == 0) return;
            var set = QuestionBank.Build(_grade, _subject, _chapter, _count);
            if (set == null) return;
            if (set.questions.Count > _count) set.questions.RemoveRange(_count, set.questions.Count - _count);
            string chap = _chapter == QuestionBank.AllChapters ? "Cả môn" : _chapter;
            set.title = $"{QuestionBank.SubjectName(_subject)} {_grade} · {chap}";
            if (set.title.Length > 50) set.title = set.title.Substring(0, 49) + "…";
            set.teacher = "";
            Close();
            _done?.Invoke(set);
        }
    }

    // =====================================================================
    //  TẠO PHÒNG — bước 3: cài đặt phòng
    // =====================================================================
    public class RoomSetupScreen : ScreenBase
    {
        const string TeacherKey = "rmm_teacher_name";
        static readonly RoomSettings Last = new RoomSettings();   // nhớ lựa chọn lần trước

        readonly QuestionSet _set;
        readonly RectTransform _panel;
        readonly InputField _name, _teacher;
        readonly Text _status;
        readonly KidButton _createBtn;
        RectTransform _dyn;
        bool _busy;

        public RoomSetupScreen(GameApp app, QuestionSet set) : base(app, "RoomSetupScreen")
        {
            _set = set;
            RoomUI.Backdrop(Root);
            _panel = RoomUI.Page(Root, "TẠO PHÒNG · CÀI ĐẶT", $"Bước 3/3 · {set.questions.Count} câu hỏi · {RoomUI.Flags(set)}", BackToQuestions, out _, out _);

            // Hai khung: THÔNG TIN (trái, có hình pháp sư) · CẤU HÌNH TRẬN ĐẤU (phải, 4 hàng, vẽ lại trong Rebuild)
            const float top = -160f, boxH = 696f;
            RoomUI.Section(_panel, LX, top, LW, boxH);
            RoomUI.Section(_panel, RX, top, RW, boxH);
            SectionTab(_panel, "THÔNG TIN", LX + LW / 2f, top, 260);
            SectionTab(_panel, "CẤU HÌNH TRẬN ĐẤU", RX + RW / 2f, top, 380);

            RoomUI.Head(_panel, "Tên phòng", LX + 122, -204);
            RoomUI.IconBadge(_panel, UiIcons.Question, LX + 28, -246, 72, KidUI.Teal);
            _name = RoomEditorScreen.Field(_panel, "VD: Toán 3A · Ôn chương 1", 30, LX + 122, -246, LW - 150, 72, 50, false);
            _name.text = set.title ?? "";
            RoomUI.Head(_panel, "Tên chủ phòng (mọi người sẽ thấy)", LX + 122, -340);
            RoomUI.IconBadge(_panel, UiIcons.Character, LX + 28, -382, 72, KidUI.Orange);
            _teacher = RoomEditorScreen.Field(_panel, "VD: Cô Lan, Nhóm ôn Toán", 30, LX + 122, -382, LW - 150, 72, 28, false);
            _teacher.text = PlayerPrefs.GetString(TeacherKey, "");

            // Pháp sư đọc sách lấp chỗ trống phía dưới khung thông tin, nhún nhẹ
            var wizTex = Resources.Load<Texture2D>("UI/WizardReading");
            if (wizTex != null)
            {
                var wiz = UIKit.Node("Wizard", _panel).AddComponent<RawImage>();
                wiz.texture = wizTex; wiz.raycastTarget = false;
                float wh = 372f, ww = wh * wizTex.width / wizTex.height;
                UIKit.Place(wiz.rectTransform, new Vector2(0f, 1f), new Vector2(LX + LW / 2f, top - boxH + 14), new Vector2(ww, wh), new Vector2(0.5f, 0f));
                var bob = wiz.gameObject.AddComponent<UiBob>(); bob.amp = 5f; bob.speed = 1.3f;
            }
            _name.onValueChanged.AddListener(_ => _status.text = "");

            _status = RoomUI.Txt(_panel, "", 23, RoomUI.DangerText, TextAnchor.MiddleLeft, 380, -880, 1050, 84, true);
            RoomUI.Secondary(_panel, "‹ Sửa câu hỏi", BackToQuestions, 48, -880, 310, 84);
            _createBtn = RoomUI.Primary(_panel, "Tạo phòng ▶", Create, 1450, -880, 342, 84, 32);
            RoomUI.MockBadge(Root, App.Rooms);
            Rebuild();
        }

        void BackToQuestions()
        {
            _set.title = (_name.text ?? "").Trim().Length > 0 ? _name.text.Trim() : _set.title;
            App.ShowRoomEditor(_set, EditorMode.NewRoom);
        }

        void Rebuild()
        {
            if (_dyn != null) Object.Destroy(_dyn.gameObject);
            _dyn = UIKit.Node("Dyn", _panel).GetComponent<RectTransform>();
            UIKit.Stretch(_dyn);
            var s = Last;

            // ---- Khung phải: 4 hàng cấu hình ----
            const float rx = RX + 28, rw = RW - 56;
            RoomUI.Head(_dyn, "Kiểu phòng", rx, -200);
            float cw = (rw - 20f) / 2f;
            RoomUI.ChoiceCard(_dyn, rx, -242, cw, 108, UiIcons.Play, KidUI.Blue, "Trực tiếp", "Cả lớp chơi cùng lúc.",
                () => { s.kind = RoomKind.Live; Rebuild(); }, s.kind == RoomKind.Live, true);
            RoomUI.ChoiceCard(_dyn, rx + cw + 20f, -242, cw, 108, UiIcons.Book, KidUI.Purple, "Giao bài", "Tự làm tới hạn nộp.",
                () => { s.kind = RoomKind.Assignment; Rebuild(); }, s.kind == RoomKind.Assignment, true);

            RoomUI.Head(_dyn, "Độ dài trận", rx, -366);
            var labels = new string[RoomInfo.Lengths.Length];
            for (int i = 0; i < labels.Length; i++) labels[i] = $"{RoomInfo.LengthNames[i]}\n<size=19>{RoomInfo.Lengths[i]} boss</size>";
            RoomUI.Segmented(_dyn, labels, Array.IndexOf(RoomInfo.Lengths, s.bossCount), i => { s.bossCount = RoomInfo.Lengths[i]; Rebuild(); }, rx, -408, rw, 78, 27);
            int goal = GameConfig.ClampQuestions(s.bossCount * 3, s.bossCount);
            Hint(_dyn, $"Mỗi người chơi cần trả lời đúng khoảng {goal} câu để hạ {s.bossCount} boss. Thứ tự câu hỏi được xáo trộn riêng.", rx, -492, rw);

            if (s.kind == RoomKind.Assignment)
            {
                RoomUI.Head(_dyn, "Hạn nộp", rx, -530);
                int di = Mathf.Max(0, Array.IndexOf(RoomInfo.DeadlineDays, s.days));
                RoomUI.Segmented(_dyn, RoomInfo.DeadlineNames, di, i => { s.days = RoomInfo.DeadlineDays[i]; Rebuild(); }, rx, -572, rw, 66, 25);
                Hint(_dyn, "Phòng tự động đóng lúc " + RoomInfo.When(DateTime.Now.AddDays(RoomInfo.DeadlineDays[di])) + ". Có thể gia hạn hoặc đóng sớm trong mục quản lý phòng.", rx, -644, rw);
                RoomUI.Head(_dyn, "Số lần làm", rx, -684);
                int ai = Mathf.Max(0, Array.IndexOf(RoomInfo.AttemptOptions, s.attemptLimit));
                RoomUI.Segmented(_dyn, RoomInfo.AttemptNames, ai, i => { s.attemptLimit = RoomInfo.AttemptOptions[i]; Rebuild(); }, rx, -726, rw, 66, 25);
                Hint(_dyn, "Bảng xếp hạng ghi nhận lần làm có điểm cao nhất của mỗi người.", rx, -798, rw);
            }
            else
            {
                var info = RoomUI.Box(_dyn, new Color(0.1f, 0.07f, 0.3f, 0.6f), rx, -540, rw, 290, 20);
                RoomUI.Head(info.transform, "Phòng trực tiếp hoạt động thế nào", 24, -16, rw - 48);
                RoomUI.Txt(info.transform,
                    "1.  Mọi người nhập mã phòng để vào phòng chờ.\n2.  Chủ phòng bấm Bắt đầu, cả phòng đánh boss cùng lúc.\n3.  Xem bảng điểm trực tiếp, chơi thêm ván nếu muốn.\n\nChủ phòng thoát ra, phòng vẫn chạy. Phòng tự đóng khi {0} giờ không có hoạt động.".Replace("{0}", RoomInfo.LiveIdleHours.ToString()),
                    21, Color.white, TextAnchor.UpperLeft, 26, -62, rw - 52, 220);
            }
        }

        // Toạ độ hai khung (trong bảng 1840 px)
        const float LX = 48f, LW = 860f, RX = 950f, RW = 842f;

        /// <summary>Dòng hướng dẫn dưới mỗi lựa chọn: biểu tượng ⓘ vàng + câu mô tả ngắn, giọng hướng dẫn.</summary>
        static void Hint(Transform p, string text, float x, float y, float w)
        {
            var dot = UIKit.Image(p, "HintIcon", new Color(1f, 0.8f, 0.3f, 0.9f), UIKit.Circle);
            UIKit.Place(dot.rectTransform, new Vector2(0f, 1f), new Vector2(x + 2, y - 3), new Vector2(22, 22), new Vector2(0f, 1f));
            dot.raycastTarget = false;
            var i = RoomUI.Txt(dot.transform, "i", 16, new Color(0.25f, 0.14f, 0.45f), TextAnchor.MiddleCenter, 0, 0, 22, 22, true);
            i.raycastTarget = false;
            var t = RoomUI.Txt(p, text, 19, new Color(0.78f, 0.78f, 0.92f), TextAnchor.UpperLeft, x + 32, y, w - 32, 30);
            t.fontStyle = FontStyle.Italic;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 15; t.resizeTextMaxSize = 19;
            t.raycastTarget = false;
        }

        /// <summary>Nhãn tên khung nằm vắt trên viền trên (nền tím đậm, viền vàng, chữ vàng).</summary>
        static void SectionTab(Transform p, string title, float cx, float y, float w)
        {
            var tab = RoomUI.Box(p, new Color(0.17f, 0.12f, 0.42f, 1f), cx - w / 2f, y + 22, w, 44, 14);
            KidUI.Stroke(tab.transform, RoomUI.FrameGold, 2.5f);
            var t = RoomUI.Txt(tab.transform, title, 24, RoomUI.GoldText, TextAnchor.MiddleCenter, 0, 0, w, 44, true);
            t.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.5f);
        }

        void Create()
        {
            if (_busy) return;
            string name = (_name.text ?? "").Trim();
            if (name.Length == 0) { _status.text = "Đặt tên phòng để mọi người biết đang vào phòng nào."; return; }
            PlayerPrefs.SetString(TeacherKey, (_teacher.text ?? "").Trim());
            PlayerPrefs.Save();
            var st = new RoomSettings
            {
                title = name, teacher = _teacher.text, kind = Last.kind, bossCount = Last.bossCount,
                days = Last.days, attemptLimit = Last.attemptLimit,
            };
            _set.teacher = (_teacher.text ?? "").Trim();
            _busy = true;
            _createBtn.Label.text = "Đang tạo…";
            App.Rooms.Create(_set, st, (room, err) =>
            {
                _busy = false;
                _createBtn.Label.text = "Tạo phòng ▶";
                if (room == null) { _status.text = err ?? "Không tạo được phòng. Thử lại nhé."; return; }
                App.ShowRoomDetail(room, RoomTab.Overview, $"Đã tạo phòng. Mã phòng: {room.CodeSpaced}");
            });
        }

        public override void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && !_name.isFocused && !_teacher.isFocused) BackToQuestions();
        }
    }

    // =====================================================================
    //  GIÁO VIÊN: CHI TIẾT PHÒNG
    // =====================================================================
    public enum RoomTab { Overview, Ranking, Stats, Questions }

    public class RoomDetailScreen : ScreenBase
    {
        static RoomTab _tab;
        static string _tabRoom;

        readonly RoomInfo _room;
        readonly RectTransform _panel;
        readonly Text _sub;
        RectTransform _dyn;
        Text _clock;
        bool _dirty;
        float _cool;
        string _builtKey;

        public RoomDetailScreen(GameApp app, RoomInfo room, RoomTab? tab, string toast) : base(app, "RoomDetailScreen")
        {
            _room = room;
            if (tab.HasValue) _tab = tab.Value;
            else if (_tabRoom != room.id) _tab = RoomTab.Overview;
            _tabRoom = room.id;
            App.Rooms.Host(room);
            RoomUI.Backdrop(Root);
            _panel = RoomUI.Page(Root, room.title, "", Back, out _, out _sub, 1000);

            // Mã phòng to + chia sẻ (góc trên phải, để chiếu lên bảng cho cả lớp)
            var codeBox = RoomUI.Box(_panel, new Color(0.12f, 0.09f, 0.34f, 0.96f), 1160, -20, 430, 108, 22);
            UIKit.Frame(codeBox.transform, room.IsClosed ? RoomUI.MutedCol : RoomUI.GoldText, 3f);
            RoomUI.Txt(codeBox.transform, "MÃ PHÒNG", 19, RoomUI.Soft, TextAnchor.MiddleLeft, 24, -6, 200, 28, true);
            var code = KidUI.Title(codeBox.transform, room.CodeSpaced, 62, room.IsClosed ? RoomUI.MutedCol : RoomUI.GoldText);
            UIKit.Place(code.rectTransform, new Vector2(0f, 1f), new Vector2(0, -28), new Vector2(430, 76), new Vector2(0f, 1f));
            RoomUI.Secondary(_panel, "Chia sẻ", Share, 1606, -20, 186, 108, 27);

            App.Rooms.Changed += OnChanged;
            RoomUI.MockBadge(Root, App.Rooms, "Bạn ảo tự vào phòng và tự làm bài.");
            Rebuild();
            if (!string.IsNullOrEmpty(toast)) RoomUI.Toast(Root, toast);
        }

        void OnChanged() => _dirty = true;

        public override void Dispose()
        {
            App.Rooms.Changed -= OnChanged;
            base.Dispose();
        }

        void Back()
        {
            App.Rooms.StopHosting();   // chỉ rời màn hình, phòng vẫn chạy
            App.ShowMyRooms();
        }

        void Share()
        {
            string link = App.RoomLink(_room.code);
            GUIUtility.systemCopyBuffer = $"Vào phòng \"{_room.title}\": mở game Rune Quiz Arena → Phòng học → Vào phòng, nhập mã {_room.CodeSpaced}. Hoặc mở link {link}";
            RoomUI.Toast(Root, App.Rooms.IsOnline ? "Đã chép lời mời và link vào bộ nhớ tạm" : "Đã chép lời mời (mã + link). Link sẽ dùng được khi game nối máy chủ.");
        }

        string Key() => $"{_tab}/{_room.state}/{_room.round}";
        string _dataSig;

        /// <summary>Dấu vân tay số liệu đang hiển thị: máy chủ báo "đổi" mỗi lần hỏi, nhưng chỉ vẽ lại khi số liệu khác thật (hết chớp).</summary>
        string DataSig()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(_room.bossCount).Append('|').Append(_room.closesAtTicks).Append('|').Append(_room.attemptLimit).Append('|');
            foreach (var p in _room.players)
                sb.Append(p.id).Append(':').Append((int)p.status).Append(':').Append(p.score).Append(':').Append(p.bossesDefeated).Append(':')
                  .Append(p.answered).Append(':').Append(p.correct).Append(':').Append(p.attempts).Append(':').Append(p.victory ? 1 : 0)
                  .Append(':').Append(p.status == PlayerStatus.Playing ? 0 : Mathf.RoundToInt(p.seconds)).Append(';');
            foreach (var v in _room.qAsked) sb.Append(v).Append(',');
            sb.Append('/');
            foreach (var v in _room.qWrong) sb.Append(v).Append(',');
            return sb.ToString();
        }

        public override void Update()
        {
            string st = RoomUI.Status(_room, out var c);
            _sub.text = UIKit.Colorize("● " + st, c) + "   ·   " + RoomUI.KindName(_room.kind) + $"   ·   {_room.set.questions.Count} câu"
                + (_room.IsLive ? $"   ·   trận {RoomInfo.LengthName(_room.bossCount)} ({_room.bossCount} boss)" : $"   ·   làm {RoomInfo.AttemptName(_room.attemptLimit).ToLower()}");
            if (_clock != null)
                _clock.text = _room.IsLive ? RoomUI.Clock(_room.elapsed) : (_room.IsClosed ? "Đã đóng" : "Còn " + RoomInfo.Span(_room.TimeLeft));
            _cool -= Time.unscaledDeltaTime;
            bool liveTab = _tab != RoomTab.Questions;   // tab Câu hỏi không cần cập nhật liên tục
            if (_timeFill != null) SetTimeBar();
            if (Key() != _builtKey) Rebuild();
            else if (_dirty && liveTab && _cool <= 0f)
            {
                _dirty = false;
                if (DataSig() != _dataSig) Rebuild();
            }
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && Root.Find("ConfirmOverlay") == null && Root.Find("ChooseOverlay") == null) Back();
        }

        void Rebuild()
        {
            _dirty = false; _cool = 0.6f;
            _dataSig = DataSig();
            _timeFill = null;
            bool same = Key() == _builtKey;
            _builtKey = Key();
            // Giữ vị trí cuộn khi chỉ cập nhật số liệu
            var scrolls = new List<float>();
            if (_dyn != null)
            {
                if (same) foreach (var sr in _dyn.GetComponentsInChildren<ScrollRect>()) scrolls.Add(sr.verticalNormalizedPosition);
                Object.Destroy(_dyn.gameObject);
            }
            _dyn = UIKit.Node("Dyn", _panel).GetComponent<RectTransform>();
            UIKit.Stretch(_dyn);
            _clock = null;

            RoomUI.Segmented(_dyn, new[] { "Tổng quan", "Bảng xếp hạng", "Thống kê câu hỏi", "Câu hỏi" }, (int)_tab, i => { _tab = (RoomTab)i; Rebuild(); }, 48, -160, 1200, 70, 26);
            switch (_tab)
            {
                case RoomTab.Overview: BuildOverview(); break;
                case RoomTab.Ranking:
                    RoomUI.Ranking(_dyn, _room, 48, -256, 1744, 600);
                    break;
                case RoomTab.Stats: BuildStats(); break;
                default: BuildQuestions(); break;
            }

            if (scrolls.Count > 0)
            {
                Canvas.ForceUpdateCanvases();
                var srs = _dyn.GetComponentsInChildren<ScrollRect>();
                for (int i = 0; i < srs.Length && i < scrolls.Count; i++) srs[i].verticalNormalizedPosition = scrolls[i];
            }
        }

        // ------------------------------ TỔNG QUAN ------------------------------
        const float LX = 48, LW = 540, RX = 620, RW = 1172, TopY = -256, BoxH = 600, FootY = -880;

        void BuildOverview()
        {
            if (_room.IsClosed) BuildClosed();
            else if (!_room.IsLive) BuildAssignment();
            else if (_room.state == RoomState.Waiting) BuildWaiting();
            else if (_room.state == RoomState.Playing) BuildPlaying();
            else BuildFinished();
        }

        void DeleteLink(float x = LX)
        {
            RoomUI.Ghost(_dyn, "Xoá phòng", RoomUI.DangerText, () =>
                RoomUI.Confirm(Root, $"Xoá phòng \"{_room.title}\"?\nBảng xếp hạng và thống kê sẽ mất, không lấy lại được.", "Xoá phòng", KidUI.Red,
                    () => { App.Rooms.Delete(_room); App.ShowMyRooms(); }), x, FootY, 220, 84, 24);
        }

        void BuildWaiting()
        {
            var left = RoomUI.Section(_dyn, LX, TopY, LW, BoxH);
            RoomUI.Head(left.transform, "Độ dài trận", 26, -20);
            var labels = new string[RoomInfo.Lengths.Length];
            for (int i = 0; i < labels.Length; i++) labels[i] = $"{RoomInfo.LengthNames[i]}\n<size=19>{RoomInfo.Lengths[i]} boss</size>";
            RoomUI.Segmented(left.transform, labels, Array.IndexOf(RoomInfo.Lengths, _room.bossCount), i => App.Rooms.SetLength(RoomInfo.Lengths[i]), 26, -68, LW - 52, 92, 27);
            RoomUI.Txt(left.transform, $"Mỗi em cần khoảng {_room.questionGoal} câu đúng để hạ hết {_room.bossCount} boss.", 21, RoomUI.Soft, TextAnchor.UpperLeft, 28, -172, LW - 56, 60);
            RoomUI.Head(left.transform, "Vào phòng thế nào", 26, -262, LW - 52);
            RoomUI.Txt(left.transform, $"1.  Mở game → Phòng học → Vào phòng\n2.  Nhập mã <b><color=#FFD666>{_room.CodeSpaced}</color></b> và tên của mình\n3.  Chờ chủ phòng bấm Bắt đầu",
                24, Color.white, TextAnchor.UpperLeft, 28, -310, LW - 56, 150);
            RoomUI.Txt(left.transform, "Chủ phòng có thể thoát ra, phòng vẫn mở. Vào lại từ \"Phòng học của tôi\".", 21, RoomUI.Soft, TextAnchor.UpperLeft, 28, -480, LW - 56, 90);

            int n = _room.ActiveCount;
            RoomUI.Head(_dyn, $"Người chơi trong phòng   {n} / {RoomInfo.MaxPlayers}", RX, TopY);
            if (n == 0) RoomUI.JoinSteps(_dyn, _room, RX, TopY - 50, RW, BoxH - 50);
            else
            {
                RoomUI.Txt(_dyn, "Bấm vào tên để mời ra", 21, RoomUI.Soft, TextAnchor.MiddleRight, RX + RW - 400, TopY, 400, 40);
                var grid = RoomUI.Grid(_dyn, RX, TopY - 50, RW, BoxH - 50, new Vector2(278, 92), new Vector2(16, 16));
                int k = 0;
                foreach (var p in _room.players)
                {
                    if (p.status == PlayerStatus.Left) continue;
                    string id = p.id, name = p.name;
                    RoomUI.NameChip(grid, p, KidUI.Rainbow[k++ % KidUI.Rainbow.Length], () =>
                        RoomUI.Confirm(Root, $"Mời {name} ra khỏi phòng?", "Mời ra", KidUI.Red, () => App.Rooms.Kick(id)));
                }
            }

            DeleteLink();
            RoomUI.Secondary(_dyn, "Đóng phòng", CloseRoom, 1180, FootY, 250);
            RoomUI.Primary(_dyn, n == 0 ? "Bắt đầu ▶" : $"Bắt đầu ▶  ({n} em)", () =>
            {
                if (_room.ActiveCount == 0) { RoomUI.Toast(Root, "Chưa có ai trong phòng."); return; }
                RoomUI.Confirm(Root, $"Bắt đầu trận cho {_room.ActiveCount} người chơi?\nSau khi bắt đầu, người vào sau phải chờ ván sau.", "Bắt đầu", RoomUI.PrimaryCol, App.Rooms.StartMatch);
            }, 1450, FootY, 342);
        }

        void BuildPlaying()
        {
            int playing = _room.Count(PlayerStatus.Playing), done = _room.Count(PlayerStatus.Done), left = _room.Count(PlayerStatus.Left);
            var box = RoomUI.Section(_dyn, LX, TopY, LW, BoxH);
            RoomUI.Head(box.transform, "Tiến độ cả lớp", 26, -20);
            float tw = (LW - 52 - 24) / 3f;
            RoomUI.Tile(box.transform, playing.ToString(), "Đang chơi", RoomUI.LiveCol, 26, -68, tw);
            RoomUI.Tile(box.transform, done.ToString(), "Đã xong", RoomUI.GoodCol, 26 + tw + 12, -68, tw);
            RoomUI.Tile(box.transform, left.ToString(), "Đã rời", RoomUI.BadCol, 26 + 2 * (tw + 12), -68, tw);

            // Thanh tiến độ: tổng số boss cả lớp đã hạ / tổng số boss cần hạ (em đã xong hoặc đã rời tính là hết chặng)
            int need = 0, got = 0;
            foreach (var p in _room.players)
            {
                need += _room.bossCount;
                got += p.status == PlayerStatus.Playing ? Mathf.Min(_room.bossCount, p.bossesDefeated) : _room.bossCount;
            }
            float frac = need == 0 ? 0f : (float)got / need;
            RoomUI.Txt(box.transform, "Chặng đường cả lớp", 21, RoomUI.Soft, TextAnchor.MiddleLeft, 28, -212, 300, 30, true);
            RoomUI.Txt(box.transform, Mathf.RoundToInt(frac * 100) + "%", 24, Color.white, TextAnchor.MiddleRight, LW - 226, -212, 200, 30, true);
            var bar = RoomUI.Box(box.transform, new Color(0f, 0f, 0f, 0.4f), 26, -248, LW - 52, 26, 13);
            if (frac > 0f) RoomUI.Box(bar.transform, RoomUI.GoodCol, 0, 0, Mathf.Max(26f, (LW - 52) * frac), 26, 13);

            RoomUI.Txt(box.transform, "Thời gian", 21, RoomUI.Soft, TextAnchor.MiddleLeft, 28, -300, 300, 30, true);
            _clock = KidUI.Title(box.transform, RoomUI.Clock(_room.elapsed), 54, Color.white, null, TextAnchor.MiddleLeft);
            UIKit.Place(_clock.rectTransform, new Vector2(0f, 1f), new Vector2(28, -330), new Vector2(300, 70), new Vector2(0f, 1f));
            RoomUI.Txt(box.transform, "Trận tự kết thúc khi mọi em đã xong. Kết thúc sớm thì em đang chơi được giữ điểm hiện tại.", 21, RoomUI.Soft, TextAnchor.UpperLeft, 28, -430, LW - 56, 90);

            RoomUI.Head(_dyn, "Bảng điểm trực tiếp", RX, TopY);
            RoomUI.Ranking(_dyn, _room, RX, TopY - 50, RW, BoxH - 50);

            RoomUI.Primary(_dyn, "Kết thúc trận", () =>
                RoomUI.Confirm(Root, $"Kết thúc trận ngay?\n{_room.Count(PlayerStatus.Playing)} em đang chơi sẽ được tính điểm hiện tại.", "Kết thúc", RoomUI.PrimaryCol, App.Rooms.EndMatch),
                1450, FootY, 342);
        }

        /// <summary>Tóm tắt kết quả: số em, điểm trung bình, tỉ lệ đúng, số em hạ hết boss + các câu sai nhiều.</summary>
        void Summary(Transform box, float y)
        {
            int n = 0, sum = 0, wins = 0;
            foreach (var p in _room.players) if (p.answered > 0 || p.status == PlayerStatus.Done) { n++; sum += p.score; if (p.victory) wins++; }
            int acc = _room.ClassAccuracy;
            float tw = (LW - 52 - 12) / 2f;
            RoomUI.Tile(box, n.ToString(), "Em đã làm", Color.white, 26, y, tw, 110);
            RoomUI.Tile(box, n == 0 ? "–" : (sum / n).ToString(), "Điểm trung bình", RoomUI.GoldText, 26 + tw + 12, y, tw, 110);
            RoomUI.Tile(box, acc < 0 ? "–" : acc + "%", "Tỉ lệ đúng", RoomUI.GoodCol, 26, y - 122, tw, 110);
            RoomUI.Tile(box, wins.ToString(), "Hạ hết boss", RoomUI.LiveCol, 26 + tw + 12, y - 122, tw, 110);

            RoomUI.Head(box, "Câu nhiều em sai nhất", 26, y - 252, LW - 52);
            var missed = _room.MostMissed(3);
            if (missed.Count == 0) RoomUI.Txt(box, "Chưa có câu nào bị sai.", 22, RoomUI.Soft, TextAnchor.UpperLeft, 28, y - 296, LW - 56, 40);
            for (int i = 0; i < missed.Count; i++)
            {
                var t = RoomUI.Txt(box, $"{i + 1}. {missed[i].prompt}", 21, Color.white, TextAnchor.MiddleLeft, 28, y - 292 - i * 50, LW - 190, 46);
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
                t.resizeTextForBestFit = true; t.resizeTextMinSize = 16; t.resizeTextMaxSize = 21;
                RoomUI.Txt(box, missed[i].count + " lượt sai", 20, RoomUI.BadCol, TextAnchor.MiddleRight, LW - 166, y - 292 - i * 50, 140, 46, true);
            }
        }

        void BuildFinished()
        {
            var box = RoomUI.Section(_dyn, LX, TopY, LW, BoxH);
            RoomUI.Head(box.transform, $"Kết quả ván {_room.round}", 26, -20);
            Summary(box.transform, -66);
            RoomUI.Head(_dyn, "Kết quả cả lớp", RX, TopY);
            RoomUI.Ranking(_dyn, _room, RX, TopY - 50, RW, BoxH - 50);
            DeleteLink();
            RoomUI.Secondary(_dyn, "Đóng phòng", CloseRoom, 1180, FootY, 250);
            RoomUI.Primary(_dyn, "Chơi ván mới", App.Rooms.NewRound, 1450, FootY, 342);
        }

        RectTransform _timeFill;
        Image _timeFillImg;

        /// <summary>Thanh thời gian còn lại: đầy lúc mở bài, ngắn dần tới hạn nộp; xanh → cam → đỏ.</summary>
        void SetTimeBar()
        {
            double total = (_room.ClosesAt - _room.Created).TotalSeconds;
            float frac = total <= 0 ? 0f : Mathf.Clamp01((float)(_room.TimeLeft.TotalSeconds / total));
            float w = (LW - 52) * frac;
            _timeFill.sizeDelta = new Vector2(Mathf.Max(frac > 0f ? 24f : 0f, w), _timeFill.sizeDelta.y);
            _timeFillImg.color = frac > 0.5f ? RoomUI.GoodCol : frac > 0.2f ? new Color(1f, 0.72f, 0.3f) : RoomUI.BadCol;
        }

        void BuildAssignment()
        {
            var box = RoomUI.Section(_dyn, LX, TopY, LW, BoxH);
            // Hạn nộp: còn bao lâu (chữ to) + giờ đóng + thanh thời gian
            RoomUI.Head(box.transform, "Thời gian còn lại", 26, -18);
            _clock = KidUI.Title(box.transform, "", 46, RoomUI.GoodCol, null, TextAnchor.MiddleLeft);
            UIKit.Place(_clock.rectTransform, new Vector2(0f, 1f), new Vector2(28, -58), new Vector2(LW - 56, 60), new Vector2(0f, 1f));
            var track = RoomUI.Box(box.transform, new Color(0f, 0f, 0f, 0.35f), 26, -126, LW - 52, 20, 10);
            _timeFillImg = RoomUI.Box(track.transform, RoomUI.GoodCol, 0, 0, LW - 52, 20, 10);
            _timeFill = _timeFillImg.rectTransform;
            SetTimeBar();
            RoomUI.Txt(box.transform, "Đóng lúc " + RoomInfo.When(_room.ClosesAt), 21, RoomUI.Soft, TextAnchor.MiddleLeft, 28, -152, LW - 56, 32);

            // Tiến độ: 3 ô có biểu tượng
            int joined = _room.ActiveCount, playing = _room.Count(PlayerStatus.Playing), done = _room.Count(PlayerStatus.Done);
            RoomUI.Head(box.transform, "Tiến độ cả lớp", 26, -198);
            float tw = (LW - 52 - 24) / 3f;
            RoomUI.StatTile(box.transform, UiIcons.Group, joined.ToString(), "Đã vào", new Color(0.55f, 0.7f, 1f), 26, -242, tw);
            RoomUI.StatTile(box.transform, UiIcons.Pencil, playing.ToString(), "Đang làm", RoomUI.LiveCol, 26 + tw + 12, -242, tw);
            RoomUI.StatTile(box.transform, UiIcons.Check, done.ToString(), "Đã nộp", RoomUI.GoodCol, 26 + 2 * (tw + 12), -242, tw);

            // Tỉ lệ đúng cả lớp: thanh ngang + phần trăm
            int acc = _room.ClassAccuracy;
            RoomUI.Head(box.transform, "Tỉ lệ đúng cả lớp", 26, -420);
            RoomUI.Txt(box.transform, acc < 0 ? "chưa có" : acc + "%", 28, acc < 0 ? RoomUI.MutedCol : Color.white, TextAnchor.MiddleRight, LW - 226, -420, 200, 40, true);
            var accTrack = RoomUI.Box(box.transform, new Color(0f, 0f, 0f, 0.35f), 26, -466, LW - 52, 20, 10);
            if (acc > 0) RoomUI.Box(accTrack.transform, acc >= 70 ? RoomUI.GoodCol : acc >= 40 ? new Color(1f, 0.72f, 0.3f) : RoomUI.BadCol, 0, 0, Mathf.Max(24f, (LW - 52) * acc / 100f), 20, 10);

            // Số lần làm: nhãn gọn
            var chip = RoomUI.Box(box.transform, new Color(0.3f, 0.24f, 0.7f, 0.9f), 26, -514, LW - 52, 56, 16);
            RoomUI.Txt(chip.transform, $"Số lần làm: <b>{RoomInfo.AttemptName(_room.attemptLimit)}</b>   ·   xếp hạng theo lần điểm cao nhất", 21, Color.white, TextAnchor.MiddleCenter, 0, 0, LW - 52, 56);

            RoomUI.Head(_dyn, "Bảng xếp hạng", RX, TopY);
            RoomUI.Ranking(_dyn, _room, RX, TopY - 50, RW, BoxH - 50);

            DeleteLink();
            RoomUI.Secondary(_dyn, "Gia hạn", () => RoomUI.Choose(Root, "Gia hạn thêm bao lâu?", new[] { "+1 ngày", "+3 ngày", "+1 tuần" }, i =>
            {
                App.Rooms.Extend(_room, new[] { 1, 3, 7 }[i]);
                RoomUI.Toast(Root, "Hạn nộp mới: " + RoomInfo.When(_room.ClosesAt));
                Rebuild();
            }), 1180, FootY, 250);
            RoomUI.Secondary(_dyn, "Đóng sớm", CloseRoom, 1450, FootY, 342);
        }

        void BuildClosed()
        {
            var box = RoomUI.Section(_dyn, LX, TopY, LW, BoxH);
            RoomUI.Head(box.transform, "Phòng đã đóng", 26, -20);
            RoomUI.Txt(box.transform, "Đóng lúc " + RoomInfo.When(_room.ClosedAt), 22, RoomUI.Soft, TextAnchor.MiddleRight, LW - 326, -20, 300, 40);
            Summary(box.transform, -66);
            RoomUI.Head(_dyn, "Kết quả", RX, TopY);
            RoomUI.Ranking(_dyn, _room, RX, TopY - 50, RW, BoxH - 50);

            DeleteLink();
            RoomUI.Secondary(_dyn, "Phòng mới cùng câu hỏi", NewWithSameQuestions, 1080, FootY, 350, 84, 25);
            RoomUI.Primary(_dyn, "Mở lại", Reopen, 1450, FootY, 342);
        }

        void Reopen()
        {
            void Do(int days)
            {
                if (App.Rooms.Reopen(_room, days, out var err)) { RoomUI.Toast(Root, _room.IsLive ? $"Đã mở lại. Mọi người nhập mã {_room.CodeSpaced} để vào ván mới." : "Đã mở lại tới " + RoomInfo.When(_room.ClosesAt)); Rebuild(); }
                else RoomUI.Confirm(Root, err ?? "Không mở lại được.", "Đã hiểu", RoomUI.PrimaryCol, null, null);
            }
            if (_room.IsLive) RoomUI.Confirm(Root, $"Mở lại phòng?\nMọi người nhập mã cũ {_room.CodeSpaced} để vào ván mới.", "Mở lại", RoomUI.PrimaryCol, () => Do(0));
            else RoomUI.Choose(Root, "Mở lại để mọi người làm tiếp trong bao lâu?", new[] { "1 ngày", "3 ngày", "1 tuần" }, i => Do(new[] { 1, 3, 7 }[i]));
        }

        void CloseRoom()
        {
            string msg = _room.state == RoomState.Playing && _room.Count(PlayerStatus.Playing) > 0
                ? $"Đóng phòng?\n{_room.Count(PlayerStatus.Playing)} em đang làm sẽ được chốt điểm hiện tại."
                : "Đóng phòng?\nKết quả vẫn được giữ để xem lại. Có thể mở lại sau.";
            RoomUI.Confirm(Root, msg, "Đóng phòng", RoomUI.PrimaryCol, () => { App.Rooms.CloseRoom(_room); Rebuild(); });
        }

        void NewWithSameQuestions()
        {
            var set = _room.set.Clone();
            set.title = _room.title;
            App.Rooms.StopHosting();
            App.ShowRoomEditor(set, EditorMode.NewRoom);
        }

        // ------------------------------ THỐNG KÊ ------------------------------
        void BuildStats()
        {
            var stats = _room.QuestionStats();
            bool any = false;
            foreach (var s in stats) if (s.asked > 0) { any = true; break; }
            if (!any)
            {
                RoomUI.Empty(_dyn, 48, -256, 1744, 600, "Chưa có ai làm bài", "Khi mọi người trả lời, tỉ lệ đúng của từng câu sẽ hiện ở đây, câu khó nhất xếp lên đầu.");
                return;
            }
            RoomUI.Txt(_dyn, "Câu khó nhất xếp lên đầu", 21, RoomUI.Soft, TextAnchor.MiddleRight, 1292, -160, 500, 70);
            float[] cx = { 0, 90, 1000, 1330 };
            var head = RoomUI.Box(_dyn, new Color(1f, 1f, 1f, 0.06f), 48, -256, 1744, 50, 14);
            string[] hs = { "Câu", "Đề bài", "Đáp án đúng", "Tỉ lệ trả lời đúng" };
            for (int i = 0; i < hs.Length; i++) RoomUI.Txt(head.transform, hs[i], 21, RoomUI.Soft, i == 0 ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft, cx[i] + (i == 0 ? 0 : 10), 0, i == 0 ? 90 : 300, 50, true);
            var list = RoomUI.Scroll(_dyn, 48, -314, 1744, 542, 8f);
            foreach (var s in stats)
            {
                var q = _room.set.questions[s.index];
                var row = KidUI.Block(list, "Row", RoomUI.CardCol, 14f);
                UIKit.Layout(row, prefH: 84);
                RoomUI.Txt(row.transform, (s.index + 1).ToString(), 28, RoomUI.GoldText, TextAnchor.MiddleCenter, 0, 0, 90, 84, true);
                var pt = RoomUI.Txt(row.transform, q.prompt, 23, Color.white, TextAnchor.MiddleLeft, cx[1] + 10, 0, 890, 84, true);
                pt.verticalOverflow = VerticalWrapMode.Truncate; pt.resizeTextForBestFit = true; pt.resizeTextMinSize = 17; pt.resizeTextMaxSize = 23;
                var at = RoomUI.Txt(row.transform, RoomUI.RightAnswer(q), 22, RoomUI.GoodCol, TextAnchor.MiddleLeft, cx[2] + 10, 0, 310, 84);
                at.verticalOverflow = VerticalWrapMode.Truncate; at.resizeTextForBestFit = true; at.resizeTextMinSize = 16; at.resizeTextMaxSize = 22;
                if (s.asked == 0)
                {
                    RoomUI.Txt(row.transform, "Chưa có em nào gặp câu này", 21, RoomUI.Soft, TextAnchor.MiddleLeft, cx[3] + 10, 0, 390, 84);
                    continue;
                }
                float pct = 1f - (float)s.wrong / s.asked;
                Color c = pct < 0.5f ? RoomUI.BadCol : pct < 0.8f ? RoomUI.WaitCol : RoomUI.GoodCol;
                var bar = RoomUI.Box(row.transform, new Color(0f, 0f, 0f, 0.4f), cx[3] + 10, -30, 200, 24, 12);
                if (pct > 0f) RoomUI.Box(bar.transform, c, 0, 0, Mathf.Max(24f, 200f * pct), 24, 12);
                RoomUI.Txt(row.transform, $"<b>{Mathf.RoundToInt(pct * 100)}%</b>  <size=19><color=#B9BEDA>{s.asked - s.wrong}/{s.asked} lượt</color></size>", 25, c, TextAnchor.MiddleLeft, cx[3] + 222, 0, 190, 84);
            }
        }

        // ------------------------------ CÂU HỎI ------------------------------
        void BuildQuestions()
        {
            bool locked = _room.HasResults;
            RoomUI.Txt(_dyn, $"{_room.set.questions.Count} câu · {RoomUI.Flags(_room.set)}", 22, RoomUI.Soft, TextAnchor.MiddleRight, 1262, -160, 530, 70);
            RoomUI.QuestionGrid(_dyn, _room.set, 48, -256, 1744, 590);
            if (locked)
            {
                var ic = UIKit.Image(_dyn, "Lock", RoomUI.Soft, UiIcons.Lock);
                UIKit.Place(ic.rectTransform, new Vector2(0f, 1f), new Vector2(52, FootY - 24), new Vector2(34, 34), new Vector2(0f, 1f)); ic.raycastTarget = false;
                RoomUI.Txt(_dyn, "Đã có người làm bài nên câu hỏi được khoá,\nđể bảng thống kê không bị lệch.", 21, RoomUI.Soft, TextAnchor.MiddleLeft, 96, FootY, 700, 84);
            }
            RoomUI.Secondary(_dyn, "Chơi thử", () => { App.Rooms.StopHosting(); App.StartTrial(_room.set.Clone(), _room); }, 800, FootY, 260);
            RoomUI.Secondary(_dyn, "Phòng mới cùng câu hỏi", NewWithSameQuestions, 1076, FootY, 360, 84, 25);
            RoomUI.Secondary(_dyn, "Sửa câu hỏi", () =>
            {
                if (_room.HasResults)
                {
                    RoomUI.Confirm(Root, "Phòng đã có người làm bài nên không sửa được câu hỏi.\nTạo phòng mới với câu hỏi này để sửa?", "Tạo phòng mới", RoomUI.PrimaryCol, NewWithSameQuestions, "Để sau");
                    return;
                }
                App.ShowRoomEditor(_room.set.Clone(), EditorMode.EditRoom, _room);
            }, 1452, FootY, 340);
        }
    }

    // =====================================================================
    //  HỌC SINH: NHẬP MÃ PHÒNG
    // =====================================================================
    public class JoinRoomScreen : ScreenBase
    {
        readonly InputField _name;
        readonly Text[] _digits = new Text[6];
        readonly Image[] _cells = new Image[6];
        readonly Text _error;
        readonly KidButton _joinBtn;
        string _code = "";
        bool _busy;
        float _blink;

        public JoinRoomScreen(GameApp app, string error, string code = null) : base(app, "JoinRoomScreen")
        {
            if (code != null && code.Length == 6 && int.TryParse(code, out _)) _code = code;   // mở từ link mời
            RoomUI.Backdrop(Root);
            var p = RoomUI.Page(Root, "VÀO PHÒNG HỌC", "Nhập tên của bạn và mã 6 số của chủ phòng.", App.ShowRoomHub, out _, out _);
            const float lx = 236;   // cột chữ; ô biểu tượng nằm bên trái

            var form = RoomUI.Section(p, 100, -176, 870, 420);
            RoomUI.IconBadge(form.transform, UiIcons.Character, 30, -58, 104, KidUI.Teal);
            RoomUI.Head(form.transform, "Tên của em", 160, -20);
            _name = UIKit.Input(form.transform, "Nhập tên của em...", 32, InputField.ContentType.Standard, 16);
            UIKit.Place((RectTransform)_name.transform, new Vector2(0f, 1f), new Vector2(160, -66), new Vector2(680, 84), new Vector2(0f, 1f));
            _name.gameObject.AddComponent<RectMask2D>();
            RoomUI.StyleInput(_name);
            _name.text = App.PlayerName == "Pháp sư" ? "" : App.PlayerName;
            _name.onValueChanged.AddListener(v => { if (!string.IsNullOrWhiteSpace(v)) App.PlayerName = v.Trim(); _error.text = ""; Refresh(); });

            RoomUI.IconBadge(form.transform, UiIcons.Group, 30, -256, 104, KidUI.Orange);
            RoomUI.Head(form.transform, "Mã phòng", 160, -206);
            for (int i = 0; i < 6; i++)
            {
                _cells[i] = RoomUI.Box(form.transform, RoomUI.CardCol, 160 + i * 112 + (i >= 3 ? 16 : 0), -252, 98, 124, 18);
                KidUI.Stroke(_cells[i].transform, RoomUI.Lav, 2f);
                _digits[i] = KidUI.Title(_cells[i].transform, "", 72, Color.white);
                UIKit.Stretch(_digits[i].rectTransform);
            }
            _error = RoomUI.Txt(p, error ?? "", 25, RoomUI.DangerText, TextAnchor.MiddleCenter, 100, -610, 870, 70, true);
            _joinBtn = RoomUI.Primary(p, "VÀO PHÒNG  ›", Join, lx, -700, 600, 120, 46);

            // Bàn phím số to cho tay trẻ em / màn cảm ứng
            var pad = RoomUI.Section(p, 1040, -170, 580, 690);
            string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "Xoá", "0", "⌫" };
            for (int i = 0; i < keys.Length; i++)
            {
                string k = keys[i];
                int c = i % 3, r = i / 3;
                RoomUI.Btn(pad.transform, k, k.Length > 1 ? RoomUI.SecondaryCol : new Color(0.52f, 0.42f, 0.95f), () => Press(k), 28 + c * 180, -26 - r * 164, 164, 148, k.Length > 1 ? 32 : 60);
            }
            RoomUI.MockBadge(Root, App.Rooms, $"Mã thử: {MockRoomService.DemoCode} trực tiếp · {MockRoomService.AssignCode} bài giao · {MockRoomService.StartedCode} đang thi · {MockRoomService.FullCode} đầy · hoặc mã phòng vừa tạo.");
            Refresh();
        }

        void Press(string k)
        {
            if (_busy) return;
            if (k == "Xoá") _code = "";
            else if (k == "⌫") { if (_code.Length > 0) _code = _code.Substring(0, _code.Length - 1); }
            else if (_code.Length < 6) _code += k;
            _error.text = "";
            Refresh();
        }

        void Refresh()
        {
            for (int i = 0; i < 6; i++)
            {
                _digits[i].text = i < _code.Length ? _code[i].ToString() : "";
                _cells[i].color = i == _code.Length ? RoomUI.CardHi : RoomUI.CardCol;
            }
            bool ready = _code.Length == 6 && !string.IsNullOrWhiteSpace(_name.text);
            _joinBtn.Interactable = ready && !_busy;
            _joinBtn.Label.text = _busy ? "Đang tìm phòng…" : "VÀO PHÒNG  ›";
        }

        void Join()
        {
            if (_busy) return;
            if (string.IsNullOrWhiteSpace(_name.text)) { _error.text = "Nhập tên để chủ phòng biết bạn là ai nhé."; return; }
            if (_code.Length != 6) { _error.text = "Mã phòng gồm đúng 6 chữ số."; return; }
            _busy = true; Refresh();
            App.PlayerName = _name.text.Trim();
            App.Rooms.Join(_code, App.PlayerName, err =>
            {
                _busy = false;
                if (err == JoinError.None) { App.ShowWaitRoom(); return; }
                _error.text = Message(err);
                if (err == JoinError.NotFound || err == JoinError.BadCode) _code = "";
                Refresh();
            });
        }

        public static string Message(JoinError e) => e switch
        {
            JoinError.BadCode => "Mã phòng gồm đúng 6 chữ số.",
            JoinError.NotFound => "Không tìm thấy phòng. Kiểm tra lại mã với chủ phòng nhé.",
            JoinError.AlreadyStarted => "Phòng này đang thi đấu. Em chờ ván sau nhé.",
            JoinError.Full => $"Phòng đã đủ {RoomInfo.MaxPlayers} bạn.",
            JoinError.Kicked => "Em đã được mời ra khỏi phòng.",
            JoinError.Network => "Không kết nối được mạng. Kiểm tra Wi-Fi rồi thử lại.",
            JoinError.Closed => "Phòng này đã đóng. Hỏi lại chủ phòng nhé.",
            _ => "",
        };

        public override void Update()
        {
            _blink += Time.unscaledDeltaTime;
            if (_code.Length < 6) _cells[_code.Length].color = Color.Lerp(RoomUI.CardCol, new Color(0.5f, 0.4f, 0.85f), 0.5f + 0.5f * Mathf.Sin(_blink * 6f));
            var kb = Keyboard.current;
            if (kb == null || _name.isFocused) return;
            for (int d = 0; d <= 9; d++)
                if (kb[(Key)((int)Key.Digit0 + d)].wasPressedThisFrame || kb[(Key)((int)Key.Numpad0 + d)].wasPressedThisFrame)
                    Press(d.ToString());
            if (kb.backspaceKey.wasPressedThisFrame) Press("⌫");
            if ((kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) && _joinBtn.Interactable) Join();
            if (kb.escapeKey.wasPressedThisFrame) App.ShowRoomHub();
        }
    }

    // =====================================================================
    //  HỌC SINH: TRONG PHÒNG
    //   Trực tiếp: chờ cô bắt đầu → đếm 3-2-1 → trận → xem hạng cả lớp
    //   Giao bài: Bắt đầu làm bài (giới hạn số lần) → trận → xem hạng
    // =====================================================================
    public class WaitRoomScreen : ScreenBase
    {
        readonly RectTransform _panel;
        readonly Text _title, _sub;
        RectTransform _dyn;
        Text _wait, _countText, _clock;
        GameObject _countOverlay;
        float _t, _countdown, _rebuildCooldown;
        bool _counting;
        bool _dirty = true;
        string _builtKey;

        public WaitRoomScreen(GameApp app) : base(app, "WaitRoomScreen")
        {
            RoomUI.Backdrop(Root);
            _panel = RoomUI.Page(Root, "PHÒNG HỌC", "", AskLeave, out _title, out _sub);
            App.Rooms.Changed += OnChanged;
            App.Rooms.Closed += OnClosed;
            RoomUI.MockBadge(Root, App.Rooms);
            Rebuild();
        }

        void OnChanged() => _dirty = true;
        void OnClosed(string reason) => App.ShowJoinRoom(reason);

        public override void Dispose()
        {
            App.Rooms.Changed -= OnChanged;
            App.Rooms.Closed -= OnClosed;
            base.Dispose();
        }

        string StateKey(RoomInfo r) => r == null ? "none" : $"{r.state}/{App.Rooms.Me?.status}/{r.round}/{App.Rooms.Me?.attempts}";

        public override void Update()
        {
            var room = App.Rooms.Room;
            if (room == null) { App.ShowJoinRoom("Em đã rời phòng."); return; }
            _t += Time.unscaledDeltaTime;
            var me = App.Rooms.Me;

            // Bắt đầu (cô bấm / em bấm Bắt đầu làm bài) → đếm 3-2-1 rồi vào trận
            if (room.state == RoomState.Playing && me != null && me.status == PlayerStatus.Playing)
            {
                if (!_counting) StartCountdown(room.IsLive ? "Chủ phòng đã bắt đầu! Chuẩn bị…" : "Chuẩn bị làm bài…");
                _countdown -= Time.unscaledDeltaTime;
                int n = Mathf.CeilToInt(_countdown);
                _countText.text = n > 0 ? n.ToString() : "ĐÁNH!";
                float frac = _countdown - Mathf.Floor(_countdown);
                _countText.rectTransform.localScale = Vector3.one * (1f + 0.5f * frac);
                if (_countdown <= -0.4f) { _counting = false; App.StartRoomBattle(); return; }
                return;
            }

            if (_wait != null)
            {
                int dots = 1 + (int)(_t * 2f) % 3;
                string auto = App.Rooms is MockRoomService m && m.AutoStartIn >= 0f ? $"   <size=22><color=#B9BEDA>(giả lập: chủ phòng bắt đầu sau {Mathf.CeilToInt(m.AutoStartIn)} giây)</color></size>" : "";
                _wait.text = "Chờ chủ phòng bắt đầu" + new string('.', dots) + auto;
            }
            if (_clock != null) _clock.text = room.IsClosed ? "Đã đóng" : "Còn " + RoomInfo.Span(room.TimeLeft);
            _rebuildCooldown -= Time.unscaledDeltaTime;
            if ((_dirty && _rebuildCooldown <= 0f) || StateKey(room) != _builtKey) Rebuild();
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && Root.Find("ConfirmOverlay") == null) AskLeave();
        }

        void StartCountdown(string caption)
        {
            _counting = true;
            _countdown = 3f;
            Audio.Sfx.Play("charge", 0.6f, 1f);
            var ov = UIKit.Image(Root, "Countdown", new Color(0.02f, 0.02f, 0.08f, 0.92f));
            UIKit.Stretch(ov.rectTransform);
            ov.raycastTarget = true;
            _countOverlay = ov.gameObject;
            var cap = KidUI.Title(ov.transform, caption, 48, RoomUI.GoldText);
            UIKit.Place(cap.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 240), new Vector2(1400, 80));
            _countText = KidUI.Title(ov.transform, "3", 220, Color.white);
            UIKit.Place(_countText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(800, 300));
        }

        void Rebuild()
        {
            _dirty = false; _rebuildCooldown = 0.5f;
            var room = App.Rooms.Room;
            if (room == null) return;
            _builtKey = StateKey(room);
            if (_dyn != null) Object.Destroy(_dyn.gameObject);
            _dyn = UIKit.Node("Dyn", _panel).GetComponent<RectTransform>();
            UIKit.Stretch(_dyn);
            _wait = null; _clock = null;
            var me = App.Rooms.Me;
            _title.text = $"PHÒNG {room.CodeSpaced} · {room.title}";
            _sub.text = $"Chủ phòng: {room.teacher}   ·   {RoomUI.KindName(room.kind)}   ·   trận {RoomInfo.LengthName(room.bossCount)} ({room.bossCount} boss)" + (room.IsLive ? $"   ·   ván {room.round}" : "");

            if (!room.IsLive) BuildAssignment(room, me);
            else if (room.state == RoomState.Waiting) BuildWaiting(room);
            else if ((me != null && me.status == PlayerStatus.Done) || room.state == RoomState.Finished) BuildAfter(room);
            else BuildWaiting(room);

            // Nút thử các trường hợp hiếm (chỉ có ở bản giả lập)
            if (App.Rooms is MockRoomService mock)
            {
                RoomUI.Ghost(_dyn, "Thử: chủ phòng đóng", RoomUI.Soft, mock.SimulateTeacherClosed, 1530, -880, 270, 84, 21);
                if (room.IsLive && room.state == RoomState.Finished)
                    RoomUI.Ghost(_dyn, "Thử: mở ván mới", RoomUI.Soft, mock.NewRound, 1250, -880, 270, 84, 21);
            }
        }

        void AskLeave()
        {
            var room = App.Rooms.Room;
            if (room != null && room.IsLive && room.state == RoomState.Waiting)
                RoomUI.Confirm(Root, "Rời phòng?\nMuốn vào lại em nhập mã lần nữa.", "Rời phòng", RoomUI.PrimaryCol, Leave, "Ở lại");
            else Leave();
        }

        void Leave()
        {
            App.Rooms.Leave();
            App.ShowRoomHub();
        }

        void BuildWaiting(RoomInfo room)
        {
            var banner = RoomUI.Box(_dyn, new Color(0.4f, 0.3f, 0.12f, 0.95f), 48, -164, 1744, 110, 24);
            UIKit.Frame(banner.transform, RoomUI.GoldText, 2.5f);
            _wait = RoomUI.Txt(banner.transform, "Chờ chủ phòng bắt đầu…", 40, Color.white, TextAnchor.MiddleCenter, 0, 0, 1744, 110, true);
            int n = room.ActiveCount;
            RoomUI.Head(_dyn, $"Các bạn trong phòng ({n})", 48, -300);
            var grid = RoomUI.Grid(_dyn, 48, -350, 1744, 500, new Vector2(278, 92), new Vector2(16, 16));
            int k = 0;
            foreach (var p in room.players)
                if (p.status != PlayerStatus.Left) RoomUI.NameChip(grid, p, KidUI.Rainbow[k++ % KidUI.Rainbow.Length]);
        }

        void BuildAfter(RoomInfo room)
        {
            var me = App.Rooms.Me;
            int stillPlaying = room.Count(PlayerStatus.Playing);
            var banner = RoomUI.Box(_dyn, new Color(0.1f, 0.25f, 0.16f, 1f), 48, -164, 1744, 110, 24);
            UIKit.Frame(banner.transform, RoomUI.GoodCol, 2.5f);
            string head = room.state == RoomState.Finished ? "Trận đã kết thúc!" : $"Em đã xong! Đang chờ {stillPlaying} bạn còn đang chơi…";
            RoomUI.Txt(banner.transform, head, 38, Color.white, TextAnchor.MiddleLeft, 36, 0, 1100, 110, true);
            var rankText = RoomUI.Txt(banner.transform, "", 40, RoomUI.GoldText, TextAnchor.MiddleRight, 1140, 0, 570, 110, true);
            int rank = RoomUI.Ranking(_dyn, room, 48, -300, 1744, 556);
            if (me != null && rank > 0) rankText.text = $"Hạng của em: {rank} / {room.ActiveCount}";
        }

        void BuildAssignment(RoomInfo room, RoomPlayer me)
        {
            const float lw = 560;
            var box = RoomUI.Section(_dyn, 48, -164, lw, 692);
            RoomUI.Head(box.transform, "Bài giao của " + room.teacher, 28, -22, lw - 56);
            RoomUI.Txt(box.transform, "Hạn nộp", 21, RoomUI.Soft, TextAnchor.MiddleLeft, 30, -80, 300, 30, true);
            var when = KidUI.Title(box.transform, RoomInfo.When(room.ClosesAt), 42, Color.white, null, TextAnchor.MiddleLeft);
            UIKit.Place(when.rectTransform, new Vector2(0f, 1f), new Vector2(30, -110), new Vector2(lw - 60, 56), new Vector2(0f, 1f));
            _clock = RoomUI.Txt(box.transform, "", 25, RoomUI.GoodCol, TextAnchor.MiddleLeft, 30, -168, lw - 60, 36, true);

            int used = me?.attempts ?? 0, limit = room.attemptLimit;
            bool canPlay = !room.IsClosed && (limit <= 0 || used < limit);
            string attempts = limit <= 0 ? $"Em đã làm {used} lần (không giới hạn)" : $"Em đã làm {used} / {limit} lần";
            RoomUI.Txt(box.transform, attempts, 24, Color.white, TextAnchor.MiddleLeft, 30, -232, lw - 60, 36, true);
            if (me != null && used > 0)
                RoomUI.Txt(box.transform, $"Điểm cao nhất của em: <b><color=#FFD666>{me.score}</color></b>  ·  đúng {me.correct}/{me.answered} câu", 22, RoomUI.Soft, TextAnchor.MiddleLeft, 30, -276, lw - 60, 34);
            RoomUI.Txt(box.transform, "Bảng xếp hạng tính lần làm có điểm cao nhất.", 21, RoomUI.Soft, TextAnchor.UpperLeft, 30, -330, lw - 60, 60);

            if (canPlay)
            {
                string label = used == 0 ? "BẮT ĐẦU LÀM BÀI ▶" : limit <= 0 ? "LÀM LẠI ▶" : $"LÀM LẠI ▶\n<size=22>còn {limit - used} lần</size>";
                RoomUI.Primary(box.transform, label, () =>
                {
                    if (!App.Rooms.BeginAttempt()) RoomUI.Toast(Root, "Em đã dùng hết lượt làm bài.");
                }, 28, -540, lw - 56, 124, 40);
            }
            else
            {
                var done = RoomUI.Box(box.transform, new Color(1f, 1f, 1f, 0.06f), 28, -540, lw - 56, 124, 26);
                RoomUI.Txt(done.transform, room.IsClosed ? "Bài giao đã đóng" : "Em đã làm đủ số lần.\nXem hạng của em bên phải nhé!", 26, RoomUI.Soft, TextAnchor.MiddleCenter, 0, 0, lw - 56, 124, true);
            }

            RoomUI.Head(_dyn, "Bảng xếp hạng", 640, -164);
            int rank = RoomUI.Ranking(_dyn, room, 640, -214, 1152, 642);
            if (rank > 0 && used > 0) RoomUI.Txt(_dyn, $"Hạng của em: {rank} / {room.ActiveCount}", 26, RoomUI.GoldText, TextAnchor.MiddleRight, 1292, -164, 500, 40, true);
        }
    }

    /// <summary>
    /// Chọn file đề Word / Excel ngay trong game, không qua trình duyệt:
    ///  • App Android: trình chọn file của máy (Plugins/Android/FilePickerActivity.java).
    ///  • Bản web: hộp chọn file của trình duyệt hoặc kéo thả file vào khung game (Plugins/WebGL/RuneFilePicker.jslib).
    ///  • Unity Editor: hộp chọn file của máy tính.
    /// Máy khác: Supported = false → dùng trang tải file trên trình duyệt như trước.
    /// </summary>
    public static class NativeFilePicker
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void RuneFileInit();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void RuneFileArm();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void RuneFileAcceptDrop(int on);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int RuneFileState();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern string RuneFileName();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern string RuneFileBase64();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void RuneFileClear();
        public static bool Supported => true;
        public static bool CanDrop => !Application.isMobilePlatform;
#elif UNITY_ANDROID && !UNITY_EDITOR
        public static bool Supported => true;
        public static bool CanDrop => false;
#elif UNITY_EDITOR
        public static bool Supported => true;
        public static bool CanDrop => false;
#else
        public static bool Supported => false;
        public static bool CanDrop => false;
#endif

        /// <summary>Gắn vào nút Chọn file. Bản web: hộp chọn file chỉ được mở trong lúc đang bấm → mở ngay lúc NHẤN nút.</summary>
        public static void PrepareButton(GameObject button)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            RuneFileInit();
            var trig = button.GetComponent<UnityEngine.EventSystems.EventTrigger>() ?? button.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            var e = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerDown };
            e.callback.AddListener(_ => RuneFileArm());
            trig.triggers.Add(e);
#endif
        }

        /// <summary>Bản web: bật / tắt nhận file kéo thả (chỉ khi đang mở màn nhập đề).</summary>
        public static void AcceptDrop(bool on)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            RuneFileInit();
            RuneFileAcceptDrop(on ? 1 : 0);
            if (!on && RuneFileState() == 2) RuneFileClear();
#endif
        }

        /// <summary>Bản web: lấy file vừa kéo thả. bytes = null + name = lý do khi file lỗi.</summary>
        public static bool TakeDropped(out byte[] bytes, out string name)
        {
            bytes = null; name = null;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (RuneFileState() != 2) return false;
            return TakeWeb(out bytes, out name);
#else
            return false;
#endif
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        static bool TakeWeb(out byte[] bytes, out string name)
        {
            bytes = null;
            name = RuneFileName();
            string b64 = RuneFileBase64();
            RuneFileClear();
            if (name.StartsWith("!")) { name = name.Substring(1); return true; }
            try { bytes = Convert.FromBase64String(b64); } catch { name = "Không đọc được tệp."; }
            return true;
        }
#endif

        /// <summary>Mở trình chọn file. done(nội dung, tên file); nội dung null: tên = lý do lỗi, hoặc null nếu bỏ chọn.</summary>
        public static void Pick(MonoBehaviour host, Action<byte[], string> done)
        {
#if UNITY_EDITOR
            string path = UnityEditor.EditorUtility.OpenFilePanelWithFilters("Chọn file đề", "", new[] { "Word, Excel", "docx,xlsx", "Tất cả", "*" });
            if (string.IsNullOrEmpty(path)) { done(null, null); return; }
            try { done(System.IO.File.ReadAllBytes(path), System.IO.Path.GetFileName(path)); }
            catch (Exception e) { done(null, "Không đọc được file: " + e.Message); }
#elif UNITY_ANDROID
            host.StartCoroutine(PickAndroid(done));
#elif UNITY_WEBGL
            host.StartCoroutine(PickWeb(done));
#else
            done(null, "Máy này chưa hỗ trợ chọn file trong game.");
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static System.Collections.IEnumerator PickAndroid(Action<byte[], string> done)
        {
            AndroidJavaClass picker;
            try
            {
                picker = new AndroidJavaClass("com.nhom5.runemathmage.FilePickerActivity");
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    picker.CallStatic("pick", activity);
            }
            catch (Exception e) { done(null, "Không mở được trình chọn file: " + e.Message); yield break; }
            string r = "busy";
            while (r == "busy") { yield return null; r = picker.CallStatic<string>("poll"); }
            picker.CallStatic("clear");
            picker.Dispose();
            if (r.StartsWith("ok|"))
            {
                var parts = r.Split(new[] { '|' }, 3);
                byte[] data = null; string err = null;
                try { data = System.IO.File.ReadAllBytes(parts[1]); System.IO.File.Delete(parts[1]); }
                catch (Exception e) { err = "Không đọc được file: " + e.Message; }
                done(data, data != null ? parts[2] : err);
            }
            else if (r.StartsWith("error|")) done(null, r.Substring(6));
            else done(null, null);   // bỏ chọn
        }
#endif

#if UNITY_WEBGL && !UNITY_EDITOR
        static System.Collections.IEnumerator PickWeb(Action<byte[], string> done)
        {
            // Hộp chọn file mở ở lúc nhả nút (RuneFileArm): chờ trạng thái chuyển sang "đang chọn" rồi "đã có file"
            float t = 0f;
            while (RuneFileState() == 0 && t < 1.5f) { t += Time.unscaledDeltaTime; yield return null; }
            while (RuneFileState() == 1) yield return null;
            if (RuneFileState() != 2) { done(null, null); yield break; }
            TakeWeb(out var bytes, out var name);
            done(bytes, name);
        }
#endif
    }
}
