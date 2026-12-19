using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RuneMathMage.UI
{
    /// <summary>
    /// Đồ hoạ cho các bảng thông báo trận đấu kiểu game phép thuật (theo mẫu): ruy băng tím viền vàng có đuôi gấp,
    /// chữ vàng chuyển sắc viền tím đậm, sao lấp lánh 4 cánh, quầng sáng, kiếm bắt chéo, cánh trang trí, icon tim / đồng hồ / kiếm.
    /// Tất cả sinh bằng code (không cần ảnh ngoài).
    /// </summary>
    public static class BattleBanners
    {
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static readonly Color GoldTop = new Color(1f, 0.97f, 0.72f);
        public static readonly Color GoldBottom = new Color(1f, 0.66f, 0.16f);
        public static readonly Color InkPurple = new Color(0.2f, 0.08f, 0.42f);

        // ---------------------------------------------------------------- vẽ
        static Sprite Paint(string key, int w, int h, Func<float, float, Color> px, Vector4 border = default)
        {
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Banner_" + key };
            var cols = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    cols[y * w + x] = px(x + 0.5f, y + 0.5f);
            tex.SetPixels(cols);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            Cache[key] = s;
            return s;
        }

        static float Cov(float d) => Mathf.Clamp01(0.5f - d); // độ phủ khử răng cưa từ khoảng cách có dấu

        static Color Over(Color dst, Color src, float a)
        {
            a *= src.a;
            float outA = a + dst.a * (1f - a);
            if (outA < 1e-5f) return new Color(0, 0, 0, 0);
            var c = (src * a + dst * dst.a * (1f - a)) / outA;
            c.a = outA;
            return c;
        }

        static float Seg(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t) - r;
        }

        static float Box(Vector2 p, Vector2 c, Vector2 half, float r)
        {
            var q = new Vector2(Mathf.Abs(p.x - c.x) - half.x + r, Mathf.Abs(p.y - c.y) - half.y + r);
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }

        // ---------------------------------------------------------------- ruy băng
        /// <summary>Thân ruy băng: tím chuyển sắc (sáng trên, đậm dưới), 2 viền vàng, vân sáng giữa. Kéo giãn ngang (9-slice).</summary>
        public static Sprite Ribbon => Paint("ribbon", 256, 160, (x, y) =>
        {
            float t = y / 160f; // 0 dưới → 1 trên
            var top = new Color(0.66f, 0.46f, 1f); var mid = new Color(0.45f, 0.27f, 0.88f); var bot = new Color(0.25f, 0.12f, 0.6f);
            var c = t > 0.5f ? Color.Lerp(mid, top, (t - 0.5f) * 2f) : Color.Lerp(bot, mid, t * 2f);
            // dải sáng mềm phía trên
            c = Color.Lerp(c, Color.white, Mathf.Clamp01(1f - Mathf.Abs(t - 0.78f) / 0.08f) * 0.18f);
            // viền vàng trên + dưới
            float gTop = Mathf.Clamp01(1f - Mathf.Abs(y - 147f) / 3.2f), gBot = Mathf.Clamp01(1f - Mathf.Abs(y - 13f) / 3.2f);
            c = Color.Lerp(c, new Color(1f, 0.85f, 0.4f), Mathf.Max(gTop, gBot));
            // mép ngoài tối
            float edge = Mathf.Min(y, 160f - y);
            c *= Mathf.Lerp(0.75f, 1f, Mathf.Clamp01(edge / 8f));
            c.a = Mathf.Clamp01(edge - 0.5f) * Mathf.Clamp01(Mathf.Min(x, 256f - x));
            return c;
        }, new Vector4(40, 0, 40, 0));

        /// <summary>Đuôi ruy băng (bên trái; lật ngang cho bên phải): tím đậm, khía chữ V ở mép ngoài, viền vàng.</summary>
        public static Sprite RibbonEnd => Paint("ribbonEnd", 192, 144, (x, y) =>
        {
            float notch = 46f * (1f - Mathf.Abs(y - 72f) / 72f);
            float d = notch - x;                       // >0: trong khía (trong suốt)
            float inner = Mathf.Min(Mathf.Min(y - 8f, 136f - y), x - notch);
            if (inner < -1f) return new Color(0, 0, 0, 0);
            float t = y / 144f;
            var c = Color.Lerp(new Color(0.2f, 0.09f, 0.48f), new Color(0.42f, 0.25f, 0.82f), t);
            float gold = Mathf.Clamp01(1f - Mathf.Abs(inner - 5f) / 2.6f);
            c = Color.Lerp(c, new Color(1f, 0.8f, 0.35f), gold);
            // nếp gấp tối gần thân
            c *= Mathf.Lerp(1f, 0.6f, Mathf.Clamp01((x - 150f) / 42f));
            c.a = Cov(-inner);
            return c;
        });

        /// <summary>Sao lấp lánh 4 cánh + quầng mờ (màu trắng, tô màu bằng Image.color).</summary>
        public static Sprite Sparkle => Paint("sparkle", 128, 128, (x, y) =>
        {
            var p = new Vector2(x - 64f, y - 64f) / 60f;
            float ax = Mathf.Abs(p.x), ay = Mathf.Abs(p.y);
            float star = Mathf.Pow(Mathf.Sqrt(ax) + Mathf.Sqrt(ay), 2f); // < 1 trong ngôi sao (đường astroid)
            float core = Mathf.Clamp01((1f - star) * 6f);
            float glow = Mathf.Clamp01(1f - p.magnitude) ;
            float a = Mathf.Max(core, glow * glow * 0.55f);
            return new Color(1f, 1f, 1f, a);
        });

        /// <summary>Quầng sáng tròn mềm (trắng, tô màu).</summary>
        public static Sprite Glow => Paint("glow", 128, 128, (x, y) =>
        {
            float d = new Vector2(x - 64f, y - 64f).magnitude / 64f;
            float a = Mathf.Clamp01(1f - d);
            return new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
        });

        /// <summary>Quầng sáng dẹt dạng elip (sau ruy băng).</summary>
        public static Sprite WideGlow => Paint("wideGlow", 256, 96, (x, y) =>
        {
            float d = new Vector2((x - 128f) / 128f, (y - 48f) / 48f).magnitude;
            float a = Mathf.Clamp01(1f - d);
            return new Color(1f, 1f, 1f, a * a);
        });

        /// <summary>Hai thanh kiếm bắt chéo (lưỡi bạc, chuôi vàng) – có màu sẵn.</summary>
        public static Sprite Swords => Paint("swords", 192, 192, (x, y) =>
        {
            var c = new Color(0, 0, 0, 0);
            var p = new Vector2(x, y);
            for (int s = 0; s < 2; s++)
            {
                float sign = s == 0 ? 1f : -1f;
                // trục kiếm từ chuôi (dưới) tới mũi (trên), nghiêng ±40°
                var dir = new Vector2(sign * Mathf.Sin(40f * Mathf.Deg2Rad), Mathf.Cos(40f * Mathf.Deg2Rad));
                var nrm = new Vector2(dir.y, -dir.x);
                var hilt = new Vector2(96f, 96f) - dir * 62f;
                var guard = hilt + dir * 30f;
                var tip = hilt + dir * 150f;
                var lp = new Vector2(Vector2.Dot(p - guard, nrm), Vector2.Dot(p - guard, dir)); // toạ độ cục bộ (ngang, dọc)
                // lưỡi: thon dần tới mũi
                float len = 118f;
                float halfW = Mathf.Lerp(9f, 1.5f, Mathf.Clamp01(lp.y / len));
                float blade = Mathf.Max(Mathf.Abs(lp.x) - halfW, Mathf.Max(-lp.y, lp.y - len));
                var outline = new Color(0.25f, 0.14f, 0.45f);
                var bladeCol = Color.Lerp(new Color(0.78f, 0.82f, 0.95f), Color.white, lp.x * sign > 0f ? 0.7f : 0.1f);
                c = Over(c, outline, Cov(blade - 2.5f));
                c = Over(c, bladeCol, Cov(blade));
                // gân giữa lưỡi
                c = Over(c, new Color(0.62f, 0.66f, 0.85f), Cov(Mathf.Max(Mathf.Abs(lp.x) - 1.2f, Mathf.Max(-lp.y + 4f, lp.y - len + 14f))));
                // chắn kiếm vàng
                float guardD = Box(lp, new Vector2(0f, 0f), new Vector2(24f, 5.5f), 4f);
                c = Over(c, outline, Cov(guardD - 2.5f));
                c = Over(c, Color.Lerp(new Color(1f, 0.72f, 0.2f), new Color(1f, 0.93f, 0.55f), lp.y > 0 ? 0.8f : 0.2f), Cov(guardD));
                // chuôi nâu
                float grip = Box(lp, new Vector2(0f, -15f), new Vector2(5f, 13f), 3f);
                c = Over(c, outline, Cov(grip - 2.5f));
                c = Over(c, new Color(0.5f, 0.3f, 0.2f), Cov(grip));
                // núm chuôi
                float pom = Vector2.Distance(lp, new Vector2(0f, -31f)) - 7f;
                c = Over(c, outline, Cov(pom - 2.5f));
                c = Over(c, new Color(1f, 0.8f, 0.3f), Cov(pom));
            }
            return c;
        });

        /// <summary>Cánh trang trí (bên trái; lật cho bên phải): 3 lông vũ xoè, màu trắng để tô.</summary>
        public static Sprite Wing => Paint("wing", 160, 120, (x, y) =>
        {
            var p = new Vector2(x, y);
            float d = 99f;
            for (int i = 0; i < 4; i++)
            {
                float ang = (20f + i * 18f) * Mathf.Deg2Rad;
                var root = new Vector2(150f, 52f);
                var tipP = root + new Vector2(-Mathf.Cos(ang), Mathf.Sin(ang)) * (130f - i * 18f);
                d = Mathf.Min(d, Seg(p, root, tipP, 13f - i * 1.5f));
            }
            float a = Cov(d);
            float shade = Mathf.Lerp(0.75f, 1f, y / 120f);
            float rim = Mathf.Clamp01(1f - Mathf.Abs(d + 2.5f) / 2f);
            var c = Color.Lerp(new Color(shade, shade, shade), new Color(1f, 0.85f, 0.45f), rim * 0.9f);
            c.a = a;
            return c;
        });

        // ---------------------------------------------------------------- icon nhỏ (trắng, tô màu)
        public static Sprite Heart => Paint("heart", 96, 96, (x, y) =>
        {
            var p = new Vector2((x - 48f) / 40f, (y - 44f) / 40f);
            // tim cổ điển: (x² + y² − 1)³ − x² y³ ≤ 0
            float xx = p.x * 1.15f, yy = p.y * 1.15f + 0.15f;
            float f = Mathf.Pow(xx * xx + yy * yy - 1f, 3f) - xx * xx * yy * yy * yy;
            return new Color(1f, 1f, 1f, Mathf.Clamp01(-f * 18f));
        });

        public static Sprite Clock => Paint("clock", 96, 96, (x, y) =>
        {
            var p = new Vector2(x, y);
            float ring = Mathf.Abs(Vector2.Distance(p, new Vector2(48, 48)) - 34f) - 6f;
            float h1 = Seg(p, new Vector2(48, 48), new Vector2(48, 72), 4.5f);
            float h2 = Seg(p, new Vector2(48, 48), new Vector2(66, 40), 4.5f);
            return new Color(1f, 1f, 1f, Cov(Mathf.Min(ring, Mathf.Min(h1, h2))));
        });

        public static Sprite Sword => Paint("swordIcon", 96, 96, (x, y) =>
        {
            var p = new Vector2(x, y);
            float blade = Seg(p, new Vector2(30, 30), new Vector2(80, 80), 6f);
            float guard = Seg(p, new Vector2(18, 42), new Vector2(42, 18), 5f);
            float grip = Seg(p, new Vector2(30, 30), new Vector2(16, 16), 5f);
            return new Color(1f, 1f, 1f, Cov(Mathf.Min(blade, Mathf.Min(guard, grip))));
        });

        public static Sprite Bolt() => UiIcons.Bolt;

        public static Sprite Shield => Paint("shieldIcon", 96, 96, (x, y) =>
        {
            var p = new Vector2(x - 48f, y - 48f);
            float top = Box(p, new Vector2(0, 12), new Vector2(32, 26), 8f);
            float bottom = Mathf.Abs(p.x) / 32f + (-p.y) / 40f - 1f; // tam giác nhọn phía dưới
            float d = Mathf.Min(top, Mathf.Max(bottom * 30f, p.y - 12f));
            return new Color(1f, 1f, 1f, Cov(d));
        });

        // ---------------------------------------------------------------- tiện ích dựng
        /// <summary>Chữ vàng chuyển sắc, viền tím đậm dày + bóng đổ (kiểu tiêu đề game).</summary>
        public static Text GoldTitle(Transform parent, string text, int size, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var t = UIKit.Label(parent, text, size, Color.white, align, FontStyle.Bold);
            var g = t.gameObject.AddComponent<TextGradient>();
            g.top = GoldTop; g.bottom = GoldBottom;
            var o1 = t.gameObject.AddComponent<Outline>(); o1.effectColor = InkPurple; o1.effectDistance = new Vector2(3.5f, -3.5f);
            var o2 = t.gameObject.AddComponent<Outline>(); o2.effectColor = InkPurple; o2.effectDistance = new Vector2(-2.5f, 2.5f);
            var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0.08f, 0.02f, 0.2f, 0.75f); sh.effectDistance = new Vector2(0f, -7f);
            return t;
        }

        /// <summary>Rải sao lấp lánh nhấp nháy.</summary>
        public static void Sparkles(Transform parent, (Vector2 pos, float size)[] list)
        {
            for (int k = 0; k < list.Length; k++)
            {
                var st = UIKit.Image(parent, "Sparkle", new Color(1f, 0.93f, 0.7f, 1f), Sparkle);
                UIKit.Place(st.rectTransform, new Vector2(0.5f, 0.5f), list[k].pos, Vector2.one * list[k].size);
                st.raycastTarget = false;
                var tw = st.gameObject.AddComponent<Twinkle>(); tw.phase = k * 1.3f; tw.speed = 3f + k * 0.4f;
            }
        }

        /// <summary>Viên "chip" bo tròn: icon + chữ.</summary>
        public static RectTransform Chip(Transform parent, Sprite icon, string text, Color bg, Color fg, int fontSize = 26)
        {
            var img = KidUI.Block(parent, "Chip", bg, 22f, true);
            var rt = img.rectTransform;
            KidUI.Stroke(img.transform, new Color(1f, 0.86f, 0.5f, 0.75f), 2.5f);
            var le = img.gameObject.AddComponent<LayoutElement>();
            var label = UIKit.Label(img.transform, text, fontSize, fg, TextAnchor.MiddleLeft, FontStyle.Bold);
            var sh = label.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.35f); sh.effectDistance = new Vector2(0, -2);
            float hgt = fontSize + 28f, isz = fontSize + 6f;
            float iconW = icon != null ? isz + 10f : 0f;
            float w = label.preferredWidth + 40f + iconW;
            le.preferredWidth = w; le.preferredHeight = hgt;
            rt.sizeDelta = new Vector2(w, hgt);
            if (icon != null)
            {
                var ic = UIKit.Image(img.transform, "Icon", fg, icon);
                UIKit.Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(isz, isz), new Vector2(0f, 0.5f));
                ic.raycastTarget = false;
            }
            UIKit.Stretch(label.rectTransform, 18f + iconW, 14f, 0f, 0f);
            return rt;
        }
    }

    /// <summary>Khung thông báo lớn (TRẬN ĐẤU BẮT ĐẦU / CHIẾN THẮNG / đếm ngược).</summary>
    public class NoticeView
    {
        public RectTransform root;
        public GameObject deco, subPill;
        public Image ribbon;
        public Text title, sub;
        public CanvasGroup group;

        public static NoticeView Build(Transform parent)
        {
            var v = new NoticeView();
            v.root = UIKit.Node("Notice", parent).GetComponent<RectTransform>();
            UIKit.Place(v.root, new Vector2(0.5f, 0.5f), new Vector2(0, 110), new Vector2(1500, 340));
            v.deco = UIKit.Node("Deco", v.root);
            UIKit.Stretch(v.deco.GetComponent<RectTransform>());
            var d = v.deco.transform;
            var glow = UIKit.Image(d, "Glow", new Color(0.65f, 0.45f, 1f, 0.55f), BattleBanners.WideGlow);
            UIKit.Place(glow.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1700, 420));
            foreach (var sd in new[] { -1f, 1f })
            {
                var end = UIKit.Image(d, "RibbonEnd", Color.white, BattleBanners.RibbonEnd);
                UIKit.Place(end.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(sd * 610f, -22f), new Vector2(230, 172));
                end.rectTransform.localScale = new Vector3(sd < 0 ? 1f : -1f, 1f, 1f);
            }
            v.ribbon = UIKit.Image(d, "Ribbon", Color.white, BattleBanners.Ribbon);
            v.ribbon.type = Image.Type.Sliced;
            UIKit.Place(v.ribbon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1180, 176));
            var swords = UIKit.Image(d, "Swords", Color.white, BattleBanners.Swords);
            UIKit.Place(swords.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 128), new Vector2(150, 150));
            BattleBanners.Sparkles(d, new (Vector2, float)[] { (new Vector2(-560, 40), 96), (new Vector2(560, 40), 96), (new Vector2(-470, -70), 54), (new Vector2(480, -66), 54), (new Vector2(-120, 110), 40), (new Vector2(140, 104), 40) });
            foreach (var g in v.deco.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
            v.title = BattleBanners.GoldTitle(v.root, "", 96);
            UIKit.Place(v.title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 4), new Vector2(1120, 150));
            v.title.resizeTextForBestFit = true; v.title.resizeTextMinSize = 40; v.title.resizeTextMaxSize = 96;
            var pill = KidUI.Block(v.root, "SubPill", new Color(0.16f, 0.08f, 0.36f, 0.88f), 26f, true);
            v.subPill = pill.gameObject;
            UIKit.Place(pill.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -132), new Vector2(1000, 58));
            KidUI.Stroke(pill.transform, new Color(1f, 0.82f, 0.4f, 0.8f), 2.5f);
            v.sub = UIKit.Label(pill.transform, "", 28, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(v.sub.rectTransform, 20, 20, 0, 0);
            v.sub.resizeTextForBestFit = true; v.sub.resizeTextMinSize = 18; v.sub.resizeTextMaxSize = 28;
            v.group = v.root.gameObject.AddComponent<CanvasGroup>();
            v.group.blocksRaycasts = false;
            return v;
        }

        /// <summary>Đặt nội dung. Tiêu đề 1–2 ký tự (đếm ngược) chỉ hiện số lớn; danger = ruy băng ngả đỏ.</summary>
        public void Set(string t, string s, bool danger)
        {
            bool number = t.Length <= 2;
            deco.SetActive(!number);
            subPill.SetActive(!number && !string.IsNullOrEmpty(s));
            title.resizeTextMaxSize = number ? 200 : 96;
            title.fontSize = number ? 200 : 96;
            title.text = t;
            title.color = danger ? new Color(1f, 0.7f, 0.72f) : Color.white;
            ribbon.color = danger ? new Color(0.78f, 0.55f, 0.6f) : Color.white;
            sub.text = s;
        }
    }

    /// <summary>Bảng tên boss trên cùng: thẻ "BOSS n", chân dung tròn viền vàng, tên chữ vàng, dòng nhiệm vụ, cánh hai bên.</summary>
    public class BossPlate
    {
        public RectTransform root;
        public Text tag, name, sub;
        public Image portrait, portraitBg;
        public Text initial;

        public static BossPlate Build(Transform parent)
        {
            // Gọn (rộng ~600) và CĂN GIỮA tuyệt đối để không đè lên khung máu pháp sư ở góc trái trên
            var v = new BossPlate();
            v.root = UIKit.Node("BossPlate", parent).GetComponent<RectTransform>();
            UIKit.Place(v.root, new Vector2(0.5f, 1f), new Vector2(0, -12), new Vector2(600, 168), new Vector2(0.5f, 1f));
            var t = v.root.transform;
            var top = new Vector2(0.5f, 1f);
            var glow = UIKit.Image(t, "Glow", new Color(0.6f, 0.4f, 1f, 0.3f), BattleBanners.WideGlow);
            UIKit.Place(glow.rectTransform, top, new Vector2(0, -84), new Vector2(700, 190));
            foreach (var sd in new[] { -1f, 1f })
            {
                var w = UIKit.Image(t, "Wing", new Color(0.74f, 0.62f, 1f), BattleBanners.Wing);
                UIKit.Place(w.rectTransform, top, new Vector2(sd * 250f, -80), new Vector2(116, 88));
                w.rectTransform.localScale = new Vector3(sd < 0 ? 1f : -1f, 1f, 1f);
            }
            var plate = KidUI.Block(t, "Plate", new Color(0.32f, 0.2f, 0.66f, 0.97f), 30f, true);
            UIKit.Place(plate.rectTransform, top, new Vector2(0, -38), new Vector2(440, 82), new Vector2(0.5f, 1f));
            KidUI.Stroke(plate.transform, new Color(1f, 0.82f, 0.4f), 3f);
            // chân dung nằm gọn ở đầu trái tấm bảng
            var ring = UIKit.Image(plate.transform, "PortraitRing", new Color(1f, 0.8f, 0.35f), UIKit.Circle);
            UIKit.Place(ring.rectTransform, new Vector2(0f, 0.5f), new Vector2(-14, 0), new Vector2(100, 100), new Vector2(0f, 0.5f));
            v.portraitBg = UIKit.Image(ring.transform, "PortraitBg", new Color(0.28f, 0.16f, 0.55f), UIKit.Circle);
            UIKit.Stretch(v.portraitBg.rectTransform, 6, 6, 6, 6);
            v.portraitBg.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            v.portrait = UIKit.Image(v.portraitBg.transform, "Portrait", Color.white);
            UIKit.Stretch(v.portrait.rectTransform);
            v.portrait.preserveAspect = true;
            v.initial = BattleBanners.GoldTitle(v.portraitBg.transform, "", 46);
            UIKit.Stretch(v.initial.rectTransform);
            // thẻ BOSS n
            var tagBg = KidUI.Block(t, "Tag", new Color(0.2f, 0.1f, 0.46f), 18f, true);
            UIKit.Place(tagBg.rectTransform, top, new Vector2(0, -2), new Vector2(170, 42), new Vector2(0.5f, 1f));
            KidUI.Stroke(tagBg.transform, new Color(1f, 0.82f, 0.4f), 2.5f);
            v.tag = BattleBanners.GoldTitle(tagBg.transform, "", 26);
            UIKit.Stretch(v.tag.rectTransform);
            // tên: căn giữa phần còn lại bên phải chân dung
            v.name = BattleBanners.GoldTitle(plate.transform, "", 42);
            UIKit.Stretch(v.name.rectTransform, 96, 22, 6, 0);
            v.name.resizeTextForBestFit = true; v.name.resizeTextMinSize = 24; v.name.resizeTextMaxSize = 42;
            // dòng nhiệm vụ
            var subBg = KidUI.Block(t, "SubPill", new Color(0.12f, 0.07f, 0.3f, 0.88f), 18f, true);
            UIKit.Place(subBg.rectTransform, top, new Vector2(0, -124), new Vector2(400, 40), new Vector2(0.5f, 1f));
            KidUI.Stroke(subBg.transform, new Color(1f, 0.82f, 0.4f, 0.6f), 2f);
            var star = UIKit.Image(subBg.transform, "Star", new Color(1f, 0.82f, 0.3f), UiIcons.Star);
            UIKit.Place(star.rectTransform, new Vector2(0f, 0.5f), new Vector2(16, 0), new Vector2(26, 26), new Vector2(0f, 0.5f));
            v.sub = UIKit.Label(subBg.transform, "", 22, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(v.sub.rectTransform, 46, 16, 0, 0);
            v.sub.resizeTextForBestFit = true; v.sub.resizeTextMinSize = 14; v.sub.resizeTextMaxSize = 22;
            foreach (var g in v.root.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
            return v;
        }

        public void Set(string tagText, string bossName, string subText, Texture2D shot, Color theme)
        {
            tag.text = tagText; name.text = bossName; sub.text = subText;
            // Tên boss luôn một dòng: dài thì thu nhỏ chữ cho vừa bảng (không xuống dòng tràn ra ngoài)
            name.resizeTextForBestFit = false;
            name.horizontalOverflow = HorizontalWrapMode.Overflow;
            name.fontSize = 42;
            float avail = name.rectTransform.rect.width > 10f ? name.rectTransform.rect.width : 380f;
            float pref = name.preferredWidth;
            if (pref > avail) name.fontSize = Mathf.Max(20, Mathf.FloorToInt(42f * avail / pref));
            portraitBg.color = Color.Lerp(theme, new Color(0.2f, 0.1f, 0.4f), 0.55f);
            if (shot != null)
            {
                portrait.sprite = Sprite.Create(shot, new Rect(0, 0, shot.width, shot.height), new Vector2(0.5f, 0.5f));
                portrait.enabled = true; initial.text = "";
            }
            else { portrait.enabled = false; initial.text = string.IsNullOrEmpty(bossName) ? "?" : bossName.Substring(0, 1); }
        }
    }

    /// <summary>Thẻ thông báo giữa màn hình (giới thiệu boss / hạ boss): nền tím viền vàng, ruy băng tiêu đề, chân dung, các chip, nút vàng.</summary>
    public class BattleCard
    {
        public RectTransform root, panel, row1, row2;
        public Text title, body;
        public Button button;
        public GameObject portraitFrame;
        public Image portrait, portraitBg;
        public Text initial;

        public static BattleCard Build(Transform parent, UnityEngine.Events.UnityAction onClick)
        {
            var v = new BattleCard();
            var dim = UIKit.Image(parent, "Overlay", new Color(0.04f, 0.02f, 0.12f, 0.55f));
            v.root = dim.rectTransform; UIKit.Stretch(v.root);
            var panel = KidUI.Block(v.root, "Card", new Color(0.25f, 0.15f, 0.55f, 0.97f), 40f, true);
            v.panel = panel.rectTransform;
            UIKit.Place(v.panel, new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(1200, 560));
            KidUI.Stroke(panel.transform, new Color(1f, 0.82f, 0.4f), 4f);
            var inner = KidUI.Block(panel.transform, "Inner", new Color(0.14f, 0.07f, 0.34f, 0.55f), 30f, false);
            UIKit.Stretch(inner.rectTransform, 22, 22, 90, 150);
            var p = v.panel.transform;
            // ruy băng tiêu đề vắt ngang mép trên
            foreach (var sd in new[] { -1f, 1f })
            {
                var end = UIKit.Image(p, "RibbonEnd", Color.white, BattleBanners.RibbonEnd);
                UIKit.Place(end.rectTransform, new Vector2(0.5f, 1f), new Vector2(sd * 450f, -14f), new Vector2(190, 140));
                end.rectTransform.localScale = new Vector3(sd < 0 ? 1f : -1f, 1f, 1f);
            }
            var rib = UIKit.Image(p, "Ribbon", Color.white, BattleBanners.Ribbon);
            rib.type = Image.Type.Sliced;
            UIKit.Place(rib.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, 8), new Vector2(980, 140));
            BattleBanners.Sparkles(p, new (Vector2, float)[] { (new Vector2(-450, 262), 70), (new Vector2(450, 262), 70), (new Vector2(-540, -222), 44), (new Vector2(540, -222), 44) });
            v.title = BattleBanners.GoldTitle(rib.transform, "", 54);
            UIKit.Stretch(v.title.rectTransform, 60, 60, 10, 10);
            v.title.resizeTextForBestFit = true; v.title.resizeTextMinSize = 28; v.title.resizeTextMaxSize = 54;
            // chân dung (chỉ khi giới thiệu boss)
            var ring = UIKit.Image(p, "PortraitRing", new Color(1f, 0.8f, 0.35f), UIKit.Circle);
            v.portraitFrame = ring.gameObject;
            UIKit.Place(ring.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-440, 75), new Vector2(190, 190));
            v.portraitBg = UIKit.Image(ring.transform, "PortraitBg", new Color(0.28f, 0.16f, 0.55f), UIKit.Circle);
            UIKit.Stretch(v.portraitBg.rectTransform, 8, 8, 8, 8);
            v.portraitBg.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            v.portrait = UIKit.Image(v.portraitBg.transform, "Portrait", Color.white);
            UIKit.Stretch(v.portrait.rectTransform);
            v.portrait.preserveAspect = true;
            v.initial = BattleBanners.GoldTitle(v.portraitBg.transform, "", 64);
            UIKit.Stretch(v.initial.rectTransform);
            // 2 hàng chip
            v.row1 = Row(p, new Vector2(110, 100));
            v.row2 = Row(p, new Vector2(110, 10));
            // nội dung
            v.body = UIKit.Label(p, "", 34, Palette.Text, TextAnchor.UpperCenter, FontStyle.Bold);
            v.body.lineSpacing = 1.15f;
            var bs = v.body.gameObject.AddComponent<Shadow>(); bs.effectColor = new Color(0, 0, 0, 0.4f); bs.effectDistance = new Vector2(0, -2);
            // nút vàng
            v.button = UIKit.Button(p, "", onClick, KidUI.Yellow, 38);
            var bimg = (Image)v.button.targetGraphic;
            bimg.sprite = KidUI.Candy; KidUI.Round(bimg, 40f); bimg.color = new Color(1f, 0.78f, 0.22f);
            KidUI.Stroke(v.button.transform, new Color(0.62f, 0.34f, 0.05f), 3.5f);
            var bt = v.button.GetComponentInChildren<Text>();
            bt.color = new Color(0.3f, 0.14f, 0.02f); bt.fontStyle = FontStyle.Bold;
            var bsh = bt.gameObject.AddComponent<Shadow>(); bsh.effectColor = new Color(1f, 1f, 1f, 0.45f); bsh.effectDistance = new Vector2(0, -2);
            UIKit.Place((RectTransform)v.button.transform, new Vector2(0.5f, 0f), new Vector2(0, 42), new Vector2(480, 100), new Vector2(0.5f, 0f));
            foreach (var g in v.panel.GetComponentsInChildren<Graphic>()) if (g != bimg) g.raycastTarget = false;
            v.SetBossMode(false);
            return v;
        }

        static RectTransform Row(Transform p, Vector2 pos)
        {
            var r = UIKit.Node("ChipRow", p).GetComponent<RectTransform>();
            UIKit.Place(r, new Vector2(0.5f, 0.5f), pos, new Vector2(820, 72));
            var h = r.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 14; h.childAlignment = TextAnchor.MiddleCenter; h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            return r;
        }

        /// <summary>Chế độ giới thiệu boss (chân dung + 2 hàng chip, chữ thấp xuống) hay thẻ thường.</summary>
        /// <summary>Thẻ kết quả hạ boss: 1 hàng chip giữa (thời gian, máu, điểm), chỗ cho 3 sao, 1 dòng ngắn.</summary>
        public void SetResultMode()
        {
            portraitFrame.SetActive(false);
            row1.gameObject.SetActive(true); row2.gameObject.SetActive(false);
            UIKit.Place(row1, new Vector2(0.5f, 0.5f), new Vector2(0, 105), new Vector2(1000, 72));
            UIKit.Place(body.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -62), new Vector2(1080, 60), new Vector2(0.5f, 1f));
        }

        public void SetBossMode(bool boss)
        {
            portraitFrame.SetActive(boss);
            row1.gameObject.SetActive(boss); row2.gameObject.SetActive(boss);
            UIKit.Place(row1, new Vector2(0.5f, 0.5f), new Vector2(110, 100), new Vector2(820, 72));
            UIKit.Place(body.rectTransform, new Vector2(0.5f, 0.5f), boss ? new Vector2(110, -55) : new Vector2(0, 150), new Vector2(boss ? 820 : 1080, boss ? 70 : 200), new Vector2(0.5f, 1f));
        }

        public void ClearChips()
        {
            for (int i = row1.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(row1.GetChild(i).gameObject);
            for (int i = row2.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(row2.GetChild(i).gameObject);
        }

        /// <summary>Xoá chip ngay (dùng trong chế độ biên tập).</summary>
        public void ClearChipsImmediate()
        {
            for (int i = row1.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(row1.GetChild(i).gameObject);
            for (int i = row2.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(row2.GetChild(i).gameObject);
        }

        public void SetPortrait(Texture2D shot, Color theme, string name)
        {
            portraitBg.color = Color.Lerp(theme, new Color(0.2f, 0.1f, 0.4f), 0.55f);
            if (shot != null) { portrait.sprite = Sprite.Create(shot, new Rect(0, 0, shot.width, shot.height), new Vector2(0.5f, 0.5f)); portrait.enabled = true; initial.text = ""; }
            else { portrait.enabled = false; initial.text = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1); }
        }
    }

    /// <summary>Chuyển sắc dọc cho chữ uGUI (trên → dưới). Gắn TRƯỚC Outline/Shadow để viền giữ màu riêng.</summary>
    public class TextGradient : BaseMeshEffect
    {
        public Color top = Color.white, bottom = Color.gray;
        static readonly List<UIVertex> Verts = new List<UIVertex>();

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            Verts.Clear();
            vh.GetUIVertexStream(Verts);
            float min = float.MaxValue, max = float.MinValue;
            foreach (var v in Verts) { min = Mathf.Min(min, v.position.y); max = Mathf.Max(max, v.position.y); }
            float h = Mathf.Max(1f, max - min);
            for (int i = 0; i < Verts.Count; i++)
            {
                var v = Verts[i];
                var c = Color.Lerp(bottom, top, (v.position.y - min) / h);
                c.a *= v.color.a / 255f;
                v.color = c;
                Verts[i] = v;
            }
            vh.Clear();
            vh.AddUIVertexTriangleStream(Verts);
        }
    }

    /// <summary>Nhấp nháy: phóng to / mờ theo nhịp (sao lấp lánh).</summary>
    public class Twinkle : MonoBehaviour
    {
        public float speed = 3f, phase;
        Vector3 _base;
        Graphic _g;
        float _a;
        void Awake() { _base = transform.localScale; _g = GetComponent<Graphic>(); _a = _g != null ? _g.color.a : 1f; }
        void Update()
        {
            float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * speed + phase);
            transform.localScale = _base * (0.7f + 0.45f * k);
            transform.localRotation = Quaternion.Euler(0f, 0f, k * 25f);
            if (_g != null) { var c = _g.color; c.a = _a * (0.55f + 0.45f * k); _g.color = c; }
        }
    }
}
