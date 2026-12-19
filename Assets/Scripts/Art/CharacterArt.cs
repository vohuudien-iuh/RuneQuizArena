using System;
using System.Collections.Generic;
using UnityEngine;

namespace RuneMathMage.Art
{
    /// <summary>
    /// Art nhân vật vẽ thủ tục (bản 2): mỗi bộ phận là một SDF riêng, tô bằng FillShaded
    /// (đổ bóng nổi khối + viền tối) và vẽ từ sau ra trước như hoạ sĩ.
    /// </summary>
    public static partial class ArtLibrary
    {
        // Toạ độ chuẩn hoá → UV trong texture (dùng để gắn hiệu ứng vào đúng điểm trên sprite)
        public static Vector2 UV(Vector2 p, int w, int h, float zoom)
        {
            float aspect = (float)w / h;
            return new Vector2((p.x / zoom / aspect + 1f) * 0.5f, (p.y / zoom + 1f) * 0.5f);
        }

        const int MageW = 512, MageH = 768;
        const float MageZoom = 1.06f;
        public static readonly Vector2 MageOrbPoint = new Vector2(0.47f, 0.70f);
        public static Vector2 MageOrbUV => UV(MageOrbPoint, MageW, MageH, MageZoom);

        public static Sprite Mage() => Get("mage", MakeMage);
        public static Sprite MagePortrait() => Get("mage_portrait", MakeMagePortrait);

        static Vector2 V(float x, float y) => new Vector2(x, y);
        static Func<Vector2, Color> Grad(Color bottom, Color top, float y0, float y1) =>
            v => Color.Lerp(bottom, top, Mathf.InverseLerp(y0, y1, v.y));

        // =====================================================================
        //  PHÁP SƯ (nhìn từ phía sau – góc qua vai)
        // =====================================================================
        static Texture2D MakeMage()
        {
            var p = new Painter(MageW, MageH, MageZoom);
            var cape = new Color(0.16f, 0.18f, 0.5f);
            var capeHi = new Color(0.38f, 0.45f, 0.95f);
            var capeLo = new Color(0.05f, 0.05f, 0.18f);
            var gold = new Color(1f, 0.78f, 0.32f);
            var goldLo = new Color(0.55f, 0.32f, 0.08f);
            var skin = new Color(0.95f, 0.75f, 0.6f);
            var magic = new Color(0.45f, 0.9f, 1f);

            // --- Gậy phép (sau lưng tay phải) ---
            var staff = p.Field(v => Sdf.Segment(v, V(0.44f, -0.86f), V(0.47f, 0.6f)) - 0.028f);
            p.FillShaded(staff, Grad(new Color(0.3f, 0.17f, 0.08f), new Color(0.55f, 0.34f, 0.17f), -0.9f, 0.6f),
                new Color(0.8f, 0.6f, 0.35f), new Color(0.15f, 0.08f, 0.03f), 0.03f, 0.008f);
            // Vòng trăng khuyết ôm pha lê
            var crescent = p.Field(v => Sdf.Subtract(Sdf.Circle(v, MageOrbPoint, 0.11f), Sdf.Circle(v, MageOrbPoint + V(0.03f, 0.03f), 0.09f)));
            p.FillShaded(crescent, v => gold, new Color(1f, 0.95f, 0.7f), goldLo, 0.02f, 0.006f);

            // --- Áo choàng ---
            var capePts = new[]
            {
                V(-0.17f, 0.33f), V(0.17f, 0.33f), V(0.36f, 0.05f), V(0.46f, -0.5f), V(0.55f, -0.93f),
                V(0.38f, -0.88f), V(0.2f, -0.97f), V(0.0f, -0.9f), V(-0.2f, -0.98f), V(-0.38f, -0.89f), V(-0.56f, -0.95f),
                V(-0.47f, -0.5f), V(-0.36f, 0.05f)
            };
            var capeF = p.Field(v => Sdf.Polygon(v, capePts));
            p.FillShaded(capeF, v =>
            {
                // Nếp gấp: dải sáng/tối dọc theo áo
                float fold = Mathf.Sin((v.x + v.y * 0.15f) * 22f) * 0.5f + 0.5f;
                var c = Color.Lerp(capeLo, cape, Mathf.InverseLerp(-1f, 0.3f, v.y));
                return Color.Lerp(c, c * 1.35f, fold * Mathf.InverseLerp(0.3f, -0.9f, v.y) * 0.6f);
            }, capeHi, capeLo, 0.12f, 0.014f);
            // Viền vàng gấu áo
            var hem = new List<Vector2>();
            for (int i = 4; i <= 10; i++) hem.Add(capePts[i] + V(0f, 0.04f));
            var hemF = p.Field(v => Sdf.Polyline(v, hem, false));
            p.Stroke(hemF, 0.022f, gold).Stroke(hemF, 0.008f, new Color(1f, 0.95f, 0.7f));
            // Biểu tượng ấn kí sau lưng
            var sigilPts = RuneShapes.Get(AI.GlyphClass.Triangle, 0.2f).ConvertAll(q => q + V(0f, -0.3f));
            var sigil = p.Field(v => Mathf.Min(Sdf.Polyline(v, sigilPts, false), Mathf.Abs(Sdf.Circle(v, V(0f, -0.31f), 0.17f))));
            p.Glow(sigil, 0.025f, magic, 0.55f).Stroke(sigil, 0.012f, Color.Lerp(magic, Color.white, 0.4f));

            // --- Tay trái (buông, hơi dang ra) ---
            var sleeveL = p.Field(v => Sdf.Polygon(v, new[] { V(-0.16f, 0.28f), V(-0.3f, 0.24f), V(-0.44f, -0.06f), V(-0.33f, -0.1f), V(-0.2f, 0.1f) }));
            p.FillShaded(sleeveL, Grad(capeLo, cape * 1.2f, -0.1f, 0.3f), capeHi, capeLo, 0.06f, 0.012f);
            var cuffL = p.Field(v => Sdf.Segment(v, V(-0.45f, -0.05f), V(-0.32f, -0.1f)) - 0.02f);
            p.FillShaded(cuffL, v => gold, Color.white, goldLo, 0.02f, 0.006f);
            var handL = p.Field(v => Sdf.Circle(v, V(-0.4f, -0.14f), 0.045f));
            p.FillShaded(handL, v => skin, Color.white, new Color(0.6f, 0.4f, 0.3f), 0.04f, 0.008f);

            // --- Tay phải (giơ lên cầm gậy) ---
            var sleeveR = p.Field(v => Sdf.Polygon(v, new[] { V(0.16f, 0.28f), V(0.3f, 0.26f), V(0.46f, 0.16f), V(0.44f, 0.05f), V(0.24f, 0.08f) }));
            p.FillShaded(sleeveR, Grad(capeLo, cape * 1.2f, 0f, 0.3f), capeHi, capeLo, 0.06f, 0.012f);
            var cuffR = p.Field(v => Sdf.Segment(v, V(0.43f, 0.17f), V(0.45f, 0.04f)) - 0.02f);
            p.FillShaded(cuffR, v => gold, Color.white, goldLo, 0.02f, 0.006f);
            var handR = p.Field(v => Sdf.Ellipse(v, V(0.47f, 0.1f), V(0.045f, 0.05f)));
            p.FillShaded(handR, v => skin, Color.white, new Color(0.6f, 0.4f, 0.3f), 0.04f, 0.008f);

            // --- Vai giáp ---
            for (int s = -1; s <= 1; s += 2)
            {
                float sx = s;
                var pad = p.Field(v => Sdf.Ellipse(v, V(0.19f * sx, 0.27f), V(0.13f, 0.08f)));
                p.FillShaded(pad, Grad(new Color(0.2f, 0.22f, 0.45f), new Color(0.35f, 0.4f, 0.75f), 0.2f, 0.35f), capeHi, capeLo, 0.06f, 0.012f);
                var rim = p.Field(v => Sdf.Ellipse(v, V(0.19f * sx, 0.27f), V(0.13f, 0.08f)));
                p.Stroke(rim, 0.01f, gold);
            }

            // --- Tóc (lộ dưới vành mũ) ---
            var hair = p.Field(v => Sdf.SmoothUnion(Sdf.Ellipse(v, V(0f, 0.42f), V(0.12f, 0.1f)),
                Sdf.Polygon(v, new[] { V(-0.12f, 0.43f), V(0.12f, 0.43f), V(0.06f, 0.32f), V(0f, 0.36f), V(-0.07f, 0.31f) }), 0.03f));
            p.FillShaded(hair, v => new Color(0.18f, 0.1f, 0.08f), new Color(0.45f, 0.28f, 0.18f), new Color(0.05f, 0.02f, 0.02f), 0.05f, 0.01f);

            // --- Mũ phù thuỷ ---
            var hatCone = p.Field(v => Sdf.SmoothUnion(
                Sdf.Polygon(v, new[] { V(-0.15f, 0.5f), V(0.15f, 0.5f), V(0.1f, 0.72f), V(0.02f, 0.84f), V(-0.06f, 0.72f) }),
                Sdf.Segment(v, V(0.02f, 0.82f), V(0.16f, 0.93f)) - 0.025f, 0.04f));
            p.FillShaded(hatCone, Grad(new Color(0.1f, 0.1f, 0.3f), new Color(0.22f, 0.2f, 0.5f), 0.5f, 0.9f), new Color(0.4f, 0.4f, 0.85f), new Color(0.03f, 0.03f, 0.1f), 0.07f, 0.012f);
            var band = p.Field(v => Sdf.Box(v, V(0f, 0.535f), V(0.145f, 0.025f), 0.01f));
            p.FillShaded(band, v => gold, Color.white, goldLo, 0.02f, 0.006f);
            var brim = p.Field(v => Sdf.Ellipse(v, V(0f, 0.49f), V(0.3f, 0.06f)));
            p.FillShaded(brim, Grad(new Color(0.08f, 0.08f, 0.24f), new Color(0.25f, 0.24f, 0.55f), 0.44f, 0.54f), new Color(0.4f, 0.4f, 0.85f), new Color(0.03f, 0.03f, 0.1f), 0.04f, 0.012f);
            var star = p.Field(v => Sdf.Polyline(v, RuneShapes.Get(AI.GlyphClass.Star, 0.05f).ConvertAll(q => q + V(0.04f, 0.65f)), false));
            p.Glow(star, 0.015f, gold, 0.5f).Stroke(star, 0.008f, gold);

            // --- Ủng ---
            for (int s = -1; s <= 1; s += 2)
            {
                float sx = s;
                var boot = p.Field(v => Sdf.Ellipse(v, V(0.12f * sx, -0.96f), V(0.07f, 0.035f)));
                p.FillShaded(boot, v => new Color(0.2f, 0.12f, 0.08f), new Color(0.45f, 0.3f, 0.2f), new Color(0.05f, 0.03f, 0.02f), 0.03f, 0.008f);
            }

            // --- Pha lê đầu gậy ---
            var crystal = p.Field(v => Sdf.Polygon(v, new[] { MageOrbPoint + V(0f, 0.08f), MageOrbPoint + V(0.045f, 0f), MageOrbPoint + V(0f, -0.07f), MageOrbPoint + V(-0.045f, 0f) }));
            p.Glow(crystal, 0.05f, magic, 0.9f, true);
            p.FillShaded(crystal, v => Color.Lerp(magic, Color.white, 0.3f), Color.white, new Color(0.1f, 0.4f, 0.7f), 0.03f, 0.006f, new Color(0.1f, 0.3f, 0.5f));
            return p.ToTexture("mage");
        }

        /// <summary>Chân dung trực diện cho HUD (khuôn mặt + mũ).</summary>
        static Texture2D MakeMagePortrait()
        {
            var p = new Painter(256, 256, 1f);
            var gold = new Color(1f, 0.78f, 0.32f);
            var goldLo = new Color(0.55f, 0.32f, 0.08f);
            p.Shade(v => new Color(0.1f, 0.12f, 0.3f, 1f));
            var collar = p.Field(v => Sdf.Polygon(v, new[] { V(-0.8f, -1.1f), V(0.8f, -1.1f), V(0.6f, -0.55f), V(0f, -0.75f), V(-0.6f, -0.55f) }));
            p.FillShaded(collar, v => new Color(0.18f, 0.2f, 0.55f), new Color(0.4f, 0.45f, 0.95f), new Color(0.05f, 0.05f, 0.18f), 0.1f, 0.02f);
            var face = p.Field(v => Sdf.SmoothUnion(Sdf.Ellipse(v, V(0f, -0.15f), V(0.36f, 0.44f)), Sdf.Circle(v, V(0f, -0.48f), 0.2f), 0.1f));
            p.FillShaded(face, v => new Color(0.96f, 0.78f, 0.64f), new Color(1f, 0.92f, 0.85f), new Color(0.7f, 0.45f, 0.38f), 0.15f, 0.02f);
            var hair = p.Field(v => Sdf.Subtract(Sdf.Ellipse(v, V(0f, 0.08f), V(0.42f, 0.32f)), Sdf.Polygon(v, new[] { V(-0.32f, -0.15f), V(-0.2f, 0.12f), V(0.05f, 0.02f), V(0.28f, 0.14f), V(0.36f, -0.2f), V(0f, -0.5f) })));
            p.FillShaded(hair, v => new Color(0.18f, 0.1f, 0.08f), new Color(0.5f, 0.3f, 0.2f), new Color(0.05f, 0.02f, 0.02f), 0.08f, 0.02f);
            for (int s = -1; s <= 1; s += 2)
            {
                float sx = s;
                var eye = p.Field(v => Sdf.Ellipse(v, V(0.15f * sx, -0.2f), V(0.07f, 0.09f)));
                p.Fill(eye, new Color(0.1f, 0.15f, 0.35f));
                var iris = p.Field(v => Sdf.Circle(v, V(0.15f * sx, -0.21f), 0.05f));
                p.Fill(iris, new Color(0.3f, 0.75f, 1f));
                var glint = p.Field(v => Sdf.Circle(v, V(0.15f * sx - 0.02f, -0.17f), 0.018f));
                p.Fill(glint, Color.white);
                var brow = p.Field(v => Sdf.Segment(v, V(0.08f * sx, -0.07f), V(0.23f * sx, -0.09f)) - 0.015f);
                p.Fill(brow, new Color(0.2f, 0.1f, 0.08f));
            }
            var mouth = p.Field(v => Sdf.Segment(v, V(-0.07f, -0.47f), V(0.07f, -0.46f)) - 0.012f);
            p.Fill(mouth, new Color(0.55f, 0.25f, 0.25f));
            var brim = p.Field(v => Sdf.Ellipse(v, V(0f, 0.22f), V(0.75f, 0.13f)));
            p.FillShaded(brim, v => new Color(0.14f, 0.13f, 0.4f), new Color(0.4f, 0.4f, 0.85f), new Color(0.03f, 0.03f, 0.1f), 0.06f, 0.02f);
            var cone = p.Field(v => Sdf.Polygon(v, new[] { V(-0.42f, 0.26f), V(0.42f, 0.26f), V(0.2f, 0.75f), V(0.45f, 1.05f), V(0.0f, 0.9f) }));
            p.FillShaded(cone, v => new Color(0.16f, 0.15f, 0.45f), new Color(0.4f, 0.4f, 0.85f), new Color(0.03f, 0.03f, 0.1f), 0.1f, 0.02f);
            var band = p.Field(v => Sdf.Box(v, V(0f, 0.33f), V(0.4f, 0.05f), 0.02f));
            p.FillShaded(band, v => gold, Color.white, goldLo, 0.03f, 0.012f);
            return p.ToTexture("mage_portrait", false);
        }

        // =====================================================================
        //  BOSS 1 – VUA SLIME HỖN SỐ
        // =====================================================================
        static Texture2D MakeSlime()
        {
            var p = new Painter(640, 640, 1.15f);
            var g = new Color(0.25f, 0.8f, 0.38f);
            var gHi = new Color(0.75f, 1f, 0.7f);
            var gLo = new Color(0.03f, 0.28f, 0.14f);
            var outline = new Color(0.02f, 0.15f, 0.06f);
            var gold = new Color(1f, 0.8f, 0.3f);

            var body = p.Field(v =>
            {
                float d = Sdf.Ellipse(v, V(0f, -0.5f), V(0.86f, 0.44f));
                d = Sdf.SmoothUnion(d, Sdf.Circle(v, V(0f, -0.08f), 0.56f), 0.35f);
                for (int i = -3; i <= 3; i++)
                    d = Sdf.SmoothUnion(d, Sdf.Ellipse(v, V(i * 0.24f, -0.9f - (i % 2 == 0 ? 0.03f : 0f)), V(0.09f, 0.08f)), 0.12f);
                return d;
            });
            p.Glow(body, 0.06f, new Color(0.4f, 1f, 0.6f), 0.5f, true);
            p.FillShaded(body, v =>
            {
                var c = Color.Lerp(gLo, g, Mathf.InverseLerp(-0.95f, 0.2f, v.y));
                // Lõi trong suốt sáng hơn ở giữa
                float core = Mathf.Exp(-(v - V(0f, -0.35f)).sqrMagnitude / 0.18f);
                c = Color.Lerp(c, new Color(0.5f, 1f, 0.6f), core * 0.35f);
                c.a = 1f;
                return c;
            }, gHi, gLo, 0.3f, 0.02f, outline);

            // Bong bóng & mảnh "số" lơ lửng trong thân (ám chỉ hỗn số)
            var bubbles = p.Field(v => Mathf.Min(Mathf.Min(Sdf.Circle(v, V(0.48f, -0.5f), 0.07f), Sdf.Circle(v, V(-0.52f, -0.58f), 0.05f)),
                Mathf.Min(Sdf.Circle(v, V(0.38f, -0.72f), 0.035f), Sdf.Circle(v, V(-0.35f, -0.78f), 0.04f))));
            p.Stroke(bubbles, 0.012f, new Color(0.85f, 1f, 0.85f, 0.8f));
            var frac = p.Field(v => Mathf.Min(Sdf.Segment(v, V(-0.62f, -0.36f), V(-0.5f, -0.36f)),
                Mathf.Min(Sdf.Circle(v, V(-0.56f, -0.29f), 0.02f), Sdf.Circle(v, V(-0.56f, -0.43f), 0.02f))));
            p.Stroke(frac, 0.015f, new Color(0.1f, 0.4f, 0.2f, 0.7f));

            // Đốm sáng phản chiếu (bóng bẩy)
            var spec = p.Field(v => Sdf.Ellipse(v, V(-0.27f, 0.22f), V(0.13f, 0.07f)));
            p.Fill(spec, new Color(1f, 1f, 1f, 0.75f), 6f);
            var spec2 = p.Field(v => Sdf.Circle(v, V(-0.1f, 0.3f), 0.03f));
            p.Fill(spec2, new Color(1f, 1f, 1f, 0.8f));

            // Mắt giận dữ
            for (int s = -1; s <= 1; s += 2)
            {
                float sx = s;
                var eye = p.Field(v => Sdf.Subtract(Sdf.Ellipse(v, V(0.22f * sx, -0.08f), V(0.14f, 0.16f)),
                    Sdf.Polygon(v, new[] { V(0.02f * sx, 0.02f), V(0.4f * sx, 0.15f), V(0.4f * sx, 0.4f), V(0.02f * sx, 0.4f) })));
                p.FillShaded(eye, v => Color.white, Color.white, new Color(0.75f, 0.85f, 0.8f), 0.06f, 0.016f, outline);
                var pupil = p.Field(v => Sdf.Circle(v, V(0.18f * sx, -0.13f), 0.065f));
                p.Fill(pupil, new Color(0.05f, 0.08f, 0.05f));
                var glint = p.Field(v => Sdf.Circle(v, V(0.18f * sx - 0.025f, -0.1f), 0.02f));
                p.Fill(glint, Color.white);
                var brow = p.Field(v => Sdf.Segment(v, V(0.06f * sx, 0.02f), V(0.38f * sx, 0.13f)) - 0.03f);
                p.FillShaded(brow, v => new Color(0.05f, 0.25f, 0.1f), g, gLo, 0.03f, 0.01f, outline);
            }

            // Miệng cười nhe nanh
            var mouth = p.Field(v => Sdf.Subtract(Sdf.Ellipse(v, V(0f, -0.38f), V(0.3f, 0.15f)), Sdf.Box(v, V(0f, -0.18f), V(0.5f, 0.14f))));
            p.Fill(mouth, new Color(0.15f, 0.03f, 0.08f));
            var tongue = p.Field(v => Sdf.Ellipse(v, V(0.05f, -0.48f), V(0.13f, 0.05f)));
            p.Fill(tongue, new Color(0.9f, 0.35f, 0.45f));
            for (int s = -1; s <= 1; s += 2)
            {
                float sx = s;
                var fang = p.Field(v => Sdf.Polygon(v, new[] { V(0.1f * sx, -0.32f), V(0.2f * sx, -0.32f), V(0.15f * sx, -0.42f) }));
                p.FillShaded(fang, v => Color.white, Color.white, new Color(0.7f, 0.7f, 0.75f), 0.02f, 0.006f, outline);
            }
            p.Stroke(mouth, 0.016f, outline);

            // Vương miện
            var crown = p.Field(v => Sdf.Polygon(v, new[]
            {
                V(-0.26f, 0.43f), V(0.26f, 0.43f), V(0.3f, 0.66f), V(0.17f, 0.54f), V(0.08f, 0.74f), V(0f, 0.56f),
                V(-0.09f, 0.76f), V(-0.17f, 0.55f), V(-0.31f, 0.67f)
            }));
            p.FillShaded(crown, v => gold, new Color(1f, 0.97f, 0.75f), new Color(0.6f, 0.35f, 0.05f), 0.06f, 0.014f, new Color(0.3f, 0.15f, 0f));
            foreach (var gp in new[] { V(-0.17f, 0.49f), V(0f, 0.49f), V(0.17f, 0.49f) })
            {
                var gem = p.Field(v => Sdf.Circle(v, gp, 0.035f));
                p.FillShaded(gem, v => new Color(0.9f, 0.15f, 0.3f), new Color(1f, 0.7f, 0.75f), new Color(0.4f, 0f, 0.1f), 0.03f, 0.006f);
            }
            return p.ToTexture("boss_slime");
        }

        // =====================================================================
        //  BOSS 2 – GOLEM ĐÁ PHÂN SỐ (lõi dung nham)
        // =====================================================================
        static Texture2D MakeGolem()
        {
            var p = new Painter(640, 640, 1.15f);
            var stone = new Color(0.34f, 0.27f, 0.3f);
            var stoneHi = new Color(0.62f, 0.54f, 0.55f);
            var stoneLo = new Color(0.1f, 0.07f, 0.09f);
            var lava = new Color(1f, 0.5f, 0.1f);
            var lavaHot = new Color(1f, 0.9f, 0.5f);
            var outline = new Color(0.05f, 0.02f, 0.03f);
            var crystal = new Color(0.7f, 0.45f, 1f);
            Func<Vector2, Color> rock = v => Color.Lerp(stone * 0.8f, stone * 1.1f, Mathf.InverseLerp(-1f, 0.9f, v.y));

            void Rock(Func<Vector2, float> sdf)
            {
                var f = p.Field(sdf);
                p.FillShaded(f, rock, stoneHi, stoneLo, 0.09f, 0.016f, outline);
            }
            void Crack(params Vector2[] pts)
            {
                var f = p.Field(v => Sdf.Polyline(v, pts, false));
                p.Glow(f, 0.03f, lava, 0.9f).Stroke(f, 0.022f, lava).Stroke(f, 0.008f, lavaHot);
            }

            p.Glow(p.Field(v => Sdf.Ellipse(v, V(0f, 0f), V(0.7f, 0.8f))), 0.15f, lava, 0.25f, true);

            // Chân
            for (int s = -1; s <= 1; s += 2) { float sx = s; Rock(v => Sdf.Polygon(v, new[] { V(0.1f * sx, -0.5f), V(0.38f * sx, -0.5f), V(0.42f * sx, -0.97f), V(0.08f * sx, -0.97f) })); }
            // Thân
            Rock(v => Sdf.Polygon(v, new[] { V(-0.45f, 0.42f), V(0.45f, 0.42f), V(0.38f, -0.1f), V(0.28f, -0.55f), V(-0.28f, -0.55f), V(-0.38f, -0.1f) }));
            Crack(V(-0.05f, 0.38f), V(-0.12f, 0.2f), V(0.03f, 0.05f), V(-0.06f, -0.15f), V(0.05f, -0.45f));
            Crack(V(-0.35f, 0.3f), V(-0.2f, 0.12f), V(-0.28f, -0.2f));
            Crack(V(0.36f, 0.28f), V(0.22f, 0.05f), V(0.3f, -0.3f));
            // Lõi dung nham
            var core = p.Field(v => Sdf.Circle(v, V(0f, 0.12f), 0.1f));
            p.Glow(core, 0.12f, lava, 1f, true).FillShaded(core, v => lavaHot, Color.white, lava, 0.08f, 0.012f, outline);
            // Tay: bắp tay, cẳng tay, nắm đấm
            for (int s = -1; s <= 1; s += 2)
            {
                float sx = s;
                Rock(v => Sdf.Segment(v, V(0.6f * sx, 0.3f), V(0.76f * sx, -0.05f)) - 0.13f);
                Rock(v => Sdf.Segment(v, V(0.78f * sx, -0.05f), V(0.84f * sx, -0.38f)) - 0.12f);
                Rock(v => Sdf.Polygon(v, new[] { V(0.68f * sx, -0.38f), V(0.98f * sx, -0.4f), V(1.02f * sx, -0.66f), V(0.9f * sx, -0.78f), V(0.68f * sx, -0.72f), V(0.62f * sx, -0.55f) }));
                Crack(V(0.72f * sx, -0.45f), V(0.86f * sx, -0.55f), V(0.8f * sx, -0.7f));
                // Vai: tảng đá lớn + pha lê tím
                Rock(v => Sdf.Polygon(v, new[] { V(0.35f * sx, 0.55f), V(0.62f * sx, 0.62f), V(0.8f * sx, 0.42f), V(0.7f * sx, 0.18f), V(0.4f * sx, 0.2f) }));
                for (int k = 0; k < 3; k++)
                {
                    float bx = (0.5f + k * 0.09f) * sx, by = 0.58f + (k == 1 ? 0.05f : 0f);
                    float h = 0.18f + (k == 1 ? 0.1f : 0f);
                    float lean = (k - 1) * 0.06f * sx;
                    var shard = p.Field(v => Sdf.Polygon(v, new[] { V(bx - 0.04f, by), V(bx + 0.04f, by), V(bx + lean + 0.01f, by + h), V(bx + lean - 0.01f, by + h) }));
                    p.Glow(shard, 0.03f, crystal, 0.5f, true);
                    p.FillShaded(shard, v => crystal, new Color(0.95f, 0.85f, 1f), new Color(0.3f, 0.1f, 0.5f), 0.03f, 0.01f, new Color(0.15f, 0.05f, 0.25f));
                }
            }
            // Đầu
            Rock(v => Sdf.Polygon(v, new[] { V(-0.17f, 0.42f), V(0.17f, 0.42f), V(0.22f, 0.6f), V(0.12f, 0.75f), V(-0.12f, 0.75f), V(-0.22f, 0.6f) }));
            for (int s = -1; s <= 1; s += 2)
            {
                float sx = s;
                var eye = p.Field(v => Sdf.Polygon(v, new[] { V(0.03f * sx, 0.6f), V(0.15f * sx, 0.63f), V(0.13f * sx, 0.57f), V(0.04f * sx, 0.56f) }));
                p.Glow(eye, 0.04f, lava, 1f, true).Fill(eye, lavaHot);
            }
            var jaw = p.Field(v => Sdf.Segment(v, V(-0.08f, 0.48f), V(0.08f, 0.48f)) - 0.012f);
            p.Glow(jaw, 0.02f, lava, 0.7f).Fill(jaw, lava);
            return p.ToTexture("boss_golem");
        }

        // =====================================================================
        //  BOSS 3 – HẮC LONG MA TRẬN
        // =====================================================================
        static Texture2D MakeDragon()
        {
            var p = new Painter(640, 640, 1.15f);
            var hide = new Color(0.3f, 0.14f, 0.45f);
            var hideHi = new Color(0.65f, 0.45f, 0.95f);
            var hideLo = new Color(0.07f, 0.02f, 0.14f);
            var belly = new Color(0.75f, 0.6f, 0.8f);
            var energy = new Color(1f, 0.3f, 0.75f);
            var outline = new Color(0.04f, 0.0f, 0.08f);
            var horn = new Color(0.9f, 0.85f, 0.75f);

            // Cánh (màng + xương)
            for (int s = -1; s <= 1; s += 2)
            {
                float sx = s;
                var wing = p.Field(v => Sdf.Polygon(v, new[]
                {
                    V(0.22f * sx, 0.25f), V(0.5f * sx, 0.7f), V(0.92f * sx, 0.9f), V(0.86f * sx, 0.5f), V(0.95f * sx, 0.15f),
                    V(0.78f * sx, 0.05f), V(0.82f * sx, -0.25f), V(0.6f * sx, -0.2f), V(0.56f * sx, -0.45f), V(0.3f * sx, -0.1f)
                }));
                p.Glow(wing, 0.04f, energy, 0.35f, true);
                p.FillShaded(wing, v => Color.Lerp(hideLo, new Color(0.45f, 0.12f, 0.45f), Mathf.InverseLerp(-0.5f, 0.9f, v.y)), new Color(0.75f, 0.35f, 0.75f), hideLo, 0.08f, 0.014f, outline);
                var bones = p.Field(v => Mathf.Min(Mathf.Min(Sdf.Segment(v, V(0.25f * sx, 0.22f), V(0.9f * sx, 0.88f)), Sdf.Segment(v, V(0.5f * sx, 0.5f), V(0.93f * sx, 0.17f))),
                    Mathf.Min(Sdf.Segment(v, V(0.48f * sx, 0.45f), V(0.8f * sx, -0.22f)), Sdf.Segment(v, V(0.43f * sx, 0.4f), V(0.58f * sx, -0.42f)))));
                p.Stroke(bones, 0.022f, new Color(0.55f, 0.35f, 0.7f)).Stroke(bones, 0.008f, new Color(0.85f, 0.7f, 1f));
                var claw = p.Field(v => Sdf.Polygon(v, new[] { V(0.9f * sx, 0.88f), V(0.98f * sx, 0.98f), V(0.88f * sx, 0.94f) }));
                p.Fill(claw, horn);
            }

            // Thân + cổ + đầu
            var torso = p.Field(v => Sdf.SmoothUnion(Sdf.Ellipse(v, V(0f, -0.4f), V(0.4f, 0.55f)),
                Sdf.Segment(v, V(0f, -0.1f), V(0f, 0.3f)) - 0.15f, 0.12f));
            p.Glow(torso, 0.05f, energy, 0.45f, true);
            p.FillShaded(torso, Grad(hideLo, hide, -0.95f, 0.3f), hideHi, hideLo, 0.14f, 0.016f, outline);
            // Vảy bụng
            var bellyF = p.Field(v => Sdf.Ellipse(v, V(0f, -0.4f), V(0.2f, 0.45f)));
            p.FillShaded(bellyF, v => belly * (0.85f + 0.15f * Mathf.Sin(v.y * 40f)), Color.white, new Color(0.35f, 0.2f, 0.4f), 0.06f, 0.012f, outline);
            var plates = p.Field(v =>
            {
                float d = float.MaxValue;
                for (int i = 0; i < 7; i++) { float y = -0.05f - i * 0.12f; float w = 0.18f - Mathf.Abs(i - 3) * 0.015f; d = Mathf.Min(d, Sdf.Segment(v, V(-w, y), V(w, y))); }
                return d;
            });
            p.Stroke(plates, 0.01f, new Color(0.3f, 0.15f, 0.35f, 0.8f));
            // Chi trước + móng
            for (int s = -1; s <= 1; s += 2)
            {
                float sx = s;
                var arm = p.Field(v => Sdf.Segment(v, V(0.3f * sx, -0.15f), V(0.48f * sx, -0.55f)) - 0.09f);
                p.FillShaded(arm, Grad(hideLo, hide, -0.6f, 0f), hideHi, hideLo, 0.07f, 0.014f, outline);
                for (int k = -1; k <= 1; k++)
                {
                    float kx = k;
                    var talon = p.Field(v => Sdf.Polygon(v, new[] { V((0.48f + kx * 0.05f) * sx - 0.025f, -0.6f), V((0.48f + kx * 0.05f) * sx + 0.025f, -0.6f), V((0.5f + kx * 0.07f) * sx, -0.75f) }));
                    p.FillShaded(talon, v => horn, Color.white, new Color(0.4f, 0.35f, 0.3f), 0.02f, 0.008f, outline);
                }
            }
            // Sừng
            for (int s = -1; s <= 1; s += 2)
            {
                float sx = s;
                var hornF = p.Field(v => Sdf.Polygon(v, new[] { V(0.08f * sx, 0.6f), V(0.16f * sx, 0.56f), V(0.36f * sx, 0.8f), V(0.42f * sx, 1.02f), V(0.28f * sx, 0.84f) }));
                p.FillShaded(hornF, Grad(new Color(0.5f, 0.45f, 0.4f), horn, 0.55f, 1f), Color.white, new Color(0.25f, 0.2f, 0.18f), 0.04f, 0.012f, outline);
            }
            // Đầu
            var head = p.Field(v => Sdf.SmoothUnion(
                Sdf.Polygon(v, new[] { V(-0.2f, 0.62f), V(0.2f, 0.62f), V(0.24f, 0.45f), V(0.12f, 0.28f), V(-0.12f, 0.28f), V(-0.24f, 0.45f) }),
                Sdf.Ellipse(v, V(0f, 0.32f), V(0.14f, 0.08f)), 0.05f));
            p.FillShaded(head, Grad(hide, hide * 1.3f, 0.25f, 0.65f), hideHi, hideLo, 0.08f, 0.016f, outline);
            for (int s = -1; s <= 1; s += 2)
            {
                float sx = s;
                var eye = p.Field(v => Sdf.Polygon(v, new[] { V(0.05f * sx, 0.5f), V(0.19f * sx, 0.55f), V(0.17f * sx, 0.48f), V(0.07f * sx, 0.46f) }));
                p.Glow(eye, 0.05f, energy, 1f, true).Fill(eye, new Color(1f, 0.85f, 0.95f));
                var nostril = p.Field(v => Sdf.Ellipse(v, V(0.05f * sx, 0.31f), V(0.02f, 0.012f)));
                p.Fill(nostril, outline);
                var fang = p.Field(v => Sdf.Polygon(v, new[] { V(0.07f * sx, 0.27f), V(0.11f * sx, 0.27f), V(0.09f * sx, 0.2f) }));
                p.FillShaded(fang, v => Color.white, Color.white, new Color(0.6f, 0.6f, 0.65f), 0.015f, 0.006f, outline);
            }
            var brows = p.Field(v => Mathf.Min(Sdf.Segment(v, V(-0.04f, 0.58f), V(-0.22f, 0.62f)), Sdf.Segment(v, V(0.04f, 0.58f), V(0.22f, 0.62f))) - 0.012f);
            p.Fill(brows, hideLo);
            // Ngọc ma trận trên ngực
            var gem = p.Field(v => Sdf.Polygon(v, new[] { V(0f, 0.06f), V(0.09f, -0.06f), V(0f, -0.2f), V(-0.09f, -0.06f) }));
            p.Glow(gem, 0.1f, energy, 1f, true);
            p.FillShaded(gem, v => new Color(1f, 0.5f, 0.85f), Color.white, new Color(0.5f, 0.05f, 0.35f), 0.04f, 0.01f, outline);
            var grid = p.Field(v => Mathf.Min(Sdf.Segment(v, V(-0.045f, -0.07f), V(0.045f, -0.07f)), Sdf.Segment(v, V(0f, 0.02f), V(0f, -0.16f))));
            p.Stroke(grid, 0.006f, new Color(1f, 1f, 1f, 0.8f));
            return p.ToTexture("boss_dragon");
        }
    }
}
