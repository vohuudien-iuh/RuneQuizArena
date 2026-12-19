using System.Collections.Generic;
using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>
    /// Chất liệu vẽ tay sinh bằng code cho bản đồ thần tiên (không cần ảnh ngoài): cỏ loang hai sắc + đốm hoa,
    /// vách đá phân tầng có vết nứt dọc, nền đá lát viên không đều. Ảnh lặp liền mạch.
    /// UV được tính theo toạ độ thế giới khi đặt khối (LowPoly.Obj) nên mọi bề mặt dùng chung tỉ lệ, không bị kéo giãn.
    /// </summary>
    public static class FairyTextures
    {
        /// <summary>Vật liệu cần UV theo toạ độ thế giới (mặt trên: xz, mặt bên: ngang–y), mỗi ô ảnh = TileSize mét.</summary>
        public static readonly Dictionary<Material, float> WorldUV = new Dictionary<Material, float>();

        static Texture2D _grass, _rock, _paving, _stone, _plaster;

        const int N = 256;

        // ---- Nhiễu giá trị lặp liền mạch ----
        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        static float Noise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int Px(int v) => ((v % period) + period) % period;
            float a = Hash(Px(x0), Px(y0), seed), b = Hash(Px(x0 + 1), Px(y0), seed);
            float c = Hash(Px(x0), Px(y0 + 1), seed), d = Hash(Px(x0 + 1), Px(y0 + 1), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>Nhiễu nhiều tầng, u v trong [0,1), lặp liền mạch.</summary>
        static float Fbm(float u, float v, int baseFreq, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int f = baseFreq;
            for (int o = 0; o < octaves; o++)
            {
                sum += Noise(u * f, v * f, f, seed + o * 17) * amp;
                norm += amp; amp *= 0.5f; f *= 2;
            }
            return sum / norm;
        }

        static Texture2D Make(string name, System.Func<float, float, Color> px)
        {
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var cols = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                    cols[y * N + x] = px((x + 0.5f) / N, (y + 0.5f) / N);
            t.SetPixels(cols);
            t.Apply(true, true);
            return t;
        }

        /// <summary>Cỏ: hai sắc xanh loang mềm, vệt tối nhỏ như bóng ngọn cỏ, rải đốm hoa hồng/trắng/vàng.</summary>
        public static Texture2D Grass => _grass != null ? _grass : (_grass = Make("RMM_Tri_Grass", (u, v) =>
        {
            float big = Fbm(u, v, 3, 3, 11);
            float fine = Fbm(u, v, 24, 2, 23);
            var dark = new Color(0.22f, 0.56f, 0.36f);
            var light = new Color(0.46f, 0.80f, 0.40f);
            var c = Color.Lerp(dark, light, Mathf.SmoothStep(0.25f, 0.75f, big));
            c *= 0.9f + 0.2f * fine;
            // đốm hoa
            float cell = 18f;
            int cx = Mathf.FloorToInt(u * cell), cy = Mathf.FloorToInt(v * cell);
            float h = Hash(cx, cy, 77);
            if (h > 0.86f)
            {
                float ox = (Hash(cx, cy, 78) * 0.6f + 0.2f), oy = (Hash(cx, cy, 79) * 0.6f + 0.2f);
                float d = new Vector2(u * cell - cx - ox, v * cell - cy - oy).magnitude;
                if (d < 0.11f)
                {
                    Color f = h > 0.95f ? new Color(1f, 0.97f, 0.92f) : h > 0.9f ? new Color(1f, 0.6f, 0.82f) : new Color(1f, 0.86f, 0.42f);
                    c = Color.Lerp(c, f, Mathf.SmoothStep(0.11f, 0.05f, d));
                }
            }
            c.a = 1f;
            return c;
        }));

        /// <summary>Vách đá: các tầng đá nằm ngang (mép trên sáng), vết nứt dọc, sắc tím xám như tranh.</summary>
        public static Texture2D Rock => _rock != null ? _rock : (_rock = Make("RMM_Tri_Rock", (u, v) =>
        {
            float warp = Fbm(u, v, 4, 3, 5) * 0.12f;
            float band = (v + warp) * 4f;
            float f = band - Mathf.Floor(band);                       // vị trí trong một tầng (0 đáy → 1 đỉnh)
            float layerId = Mathf.Floor(band);
            float tone = Hash((int)layerId, 0, 91) * 0.12f;
            var baseC = Color.Lerp(new Color(0.5f, 0.45f, 0.52f), new Color(0.66f, 0.6f, 0.64f), 0.35f + tone * 3f); // xám ấm hơi tím như vách đá trong tranh
            float ledge = Mathf.SmoothStep(0.78f, 0.95f, f);          // mép trên tầng đá bắt sáng
            float under = Mathf.SmoothStep(0.12f, 0f, f);             // khe tối dưới mép
            var c = Color.Lerp(baseC, new Color(0.82f, 0.77f, 0.78f), ledge * 0.55f);
            c = Color.Lerp(c, new Color(0.28f, 0.24f, 0.32f), under * 0.75f);
            // vết nứt dọc
            float crackN = Fbm(u * 1f, v * 0.25f, 8, 2, 33);
            float crack = Mathf.Abs(Mathf.Sin((u * 10f + crackN * 2.5f) * Mathf.PI));
            c = Color.Lerp(c, new Color(0.3f, 0.27f, 0.44f), Mathf.SmoothStep(0.06f, 0f, crack) * 0.65f);
            c *= 0.92f + 0.16f * Fbm(u, v, 16, 2, 41);
            // rêu xanh rải rác trên mép đá
            float moss = Fbm(u, v, 6, 2, 55);
            c = Color.Lerp(c, new Color(0.3f, 0.58f, 0.32f), Mathf.Max(ledge, 0.35f) * Mathf.SmoothStep(0.5f, 0.72f, moss) * 0.85f);
            c.a = 1f;
            return c;
        }));

        /// <summary>Đá lát: viên đá không đều (Voronoi) màu kem hồng, mạch vữa tím nhạt, mỗi viên lệch sắc nhẹ.</summary>
        public static Texture2D Paving => _paving != null ? _paving : (_paving = Make("RMM_Tri_Paving", (u, v) =>
        {
            const int cells = 5;
            float x = u * cells, y = v * cells;
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float d1 = 9f, d2 = 9f; int best = 0;
            for (int oy = -1; oy <= 1; oy++)
                for (int ox = -1; ox <= 1; ox++)
                {
                    int cx = ix + ox, cy = iy + oy;
                    int wx = ((cx % cells) + cells) % cells, wy = ((cy % cells) + cells) % cells;
                    var p = new Vector2(cx + 0.2f + Hash(wx, wy, 3) * 0.6f, cy + 0.2f + Hash(wx, wy, 4) * 0.6f);
                    float d = (new Vector2(x, y) - p).magnitude;
                    if (d < d1) { d2 = d1; d1 = d; best = wy * cells + wx; }
                    else if (d < d2) d2 = d;
                }
            float edge = d2 - d1;
            float shade = Hash(best, 0, 9);
            var stone = Color.Lerp(new Color(0.78f, 0.7f, 0.78f), new Color(0.95f, 0.89f, 0.88f), shade);
            stone *= 0.93f + 0.1f * Fbm(u, v, 12, 2, 61);
            var mortar = new Color(0.5f, 0.44f, 0.6f);
            var c = Color.Lerp(mortar, stone, Mathf.SmoothStep(0.03f, 0.1f, edge));
            // viền sáng nhẹ phía trong mỗi viên (vát cạnh)
            c = Color.Lerp(c, Color.white, Mathf.SmoothStep(0.1f, 0.16f, edge) * (1f - Mathf.SmoothStep(0.16f, 0.3f, edge)) * 0.12f);
            c.a = 1f;
            return c;
        }));

        /// <summary>Đá xây: khối đá chữ nhật so le, mạch tối, mỗi khối lệch sắc + vân nhẹ (cầu, bậc thang, lan can, tường đá).</summary>
        public static Texture2D Stone => _stone != null ? _stone : (_stone = Make("RMM_Tri_Stone", (u, v) =>
        {
            const int rows = 4;
            float y = v * rows;
            int row = Mathf.FloorToInt(y);
            float fy = y - row;
            float x = u * 2f + (row % 2) * 0.5f;
            int col = Mathf.FloorToInt(x);
            float fx = x - col;
            int wc = ((col % 2) + 2) % 2;
            float shade = Hash(wc + row * 7, row, 13);
            var c = Color.Lerp(new Color(0.84f, 0.78f, 0.84f), new Color(0.96f, 0.92f, 0.92f), shade);
            c *= 0.9f + 0.14f * Fbm(u, v, 10, 3, 71);
            float edge = Mathf.Min(Mathf.Min(fx, 1f - fx) * 2f, Mathf.Min(fy, 1f - fy));
            c = Color.Lerp(new Color(0.55f, 0.5f, 0.62f), c, Mathf.SmoothStep(0.02f, 0.07f, edge));
            c = Color.Lerp(c, c * 1.06f, Mathf.SmoothStep(0.07f, 0.12f, edge) * (1f - Mathf.SmoothStep(0.12f, 0.25f, edge)));
            c.a = 1f;
            return c;
        }));

        /// <summary>Tường vữa kem: loang nhẹ + vài vết đá lộ (nhà, lâu đài).</summary>
        public static Texture2D Plaster => _plaster != null ? _plaster : (_plaster = Make("RMM_Tri_Plaster", (u, v) =>
        {
            float n = Fbm(u, v, 4, 4, 81);
            var c = Color.Lerp(new Color(0.9f, 0.84f, 0.78f), new Color(1f, 0.96f, 0.9f), n);
            float patch = Fbm(u, v, 3, 2, 83);
            if (patch > 0.68f) c = Color.Lerp(c, new Color(0.78f, 0.72f, 0.74f), Mathf.SmoothStep(0.68f, 0.74f, patch) * 0.5f);
            c.a = 1f;
            return c;
        }));

        /// <summary>Đổi UV của lưới theo toạ độ (đã phóng + xoay + dời) để ảnh phủ đều theo mét.</summary>
        public static Mesh BakeWorldUV(Mesh src, Vector3 pos, Quaternion rot, Vector3 scale, float tile)
        {
            var m = Object.Instantiate(src);
            m.name = src.name + "_wuv";
            var v = m.vertices;
            var n = m.normals;
            var uv = new Vector2[v.Length];
            var inv = new Vector3(1f / Mathf.Max(1e-4f, scale.x), 1f / Mathf.Max(1e-4f, scale.y), 1f / Mathf.Max(1e-4f, scale.z));
            for (int i = 0; i < v.Length; i++)
            {
                var w = rot * Vector3.Scale(v[i], scale) + pos;
                var nw = (rot * Vector3.Scale(n.Length > i ? n[i] : Vector3.up, inv)).normalized;
                if (Mathf.Abs(nw.y) > 0.6f) uv[i] = new Vector2(w.x, w.z) / tile;
                else
                {
                    var t = Vector3.Cross(Vector3.up, nw).normalized;
                    uv[i] = new Vector2(Vector3.Dot(w, t), w.y) / tile;
                }
            }
            m.uv = uv;
            return m;
        }
    }
}
