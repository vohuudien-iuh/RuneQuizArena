using UnityEngine;

namespace RuneMathMage.Art
{
    /// <summary>Tranh nền sáng cho sảnh game: trời xanh, mây, núi xa, lâu đài và đồi cỏ — vẽ hoàn toàn bằng code.</summary>
    public static class LobbyArt
    {
        static Sprite _backdrop;

        public static Sprite Backdrop()
        {
            if (_backdrop != null) return _backdrop;
            const int W = 1280, H = 720;
            var px = new Color32[W * H];
            var skyTop = new Color(0.22f, 0.55f, 0.95f);
            var skyLow = new Color(0.72f, 0.9f, 1f);
            var far = new Color(0.55f, 0.68f, 0.92f);
            var mid = new Color(0.42f, 0.62f, 0.72f);
            var castle = new Color(0.62f, 0.6f, 0.82f);
            var roof = new Color(0.86f, 0.36f, 0.42f);
            var hillA = new Color(0.45f, 0.78f, 0.38f);
            var hillB = new Color(0.32f, 0.66f, 0.3f);

            for (int y = 0; y < H; y++)
            {
                float v = y / (float)H;
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)W;
                    var c = Color.Lerp(skyLow, skyTop, Mathf.SmoothStep(0.35f, 1f, v));

                    // Mặt trời ấm + quầng sáng
                    float sun = new Vector2((u - 0.38f) * 1.78f, v - 0.74f).magnitude;
                    c = Color.Lerp(c, new Color(1f, 0.96f, 0.75f), Mathf.Clamp01(0.55f - sun * 1.5f));
                    if (sun < 0.075f) c = new Color(1f, 0.98f, 0.82f);

                    // Mây
                    float n = Mathf.PerlinNoise(u * 5f + 3f, v * 11f) * 0.65f + Mathf.PerlinNoise(u * 13f, v * 25f + 7f) * 0.35f;
                    float band = Mathf.Clamp01(1f - Mathf.Abs(v - 0.74f) / 0.24f);
                    c = Color.Lerp(c, Color.white, Mathf.SmoothStep(0.5f, 0.68f, n) * band * 0.95f);

                    // Núi xa
                    float h1 = 0.46f + 0.1f * Ridge(u * 3.1f + 0.4f) + 0.035f * Mathf.Sin(u * 21f);
                    if (v < h1) c = Color.Lerp(far, skyLow, Mathf.Clamp01((v - h1 + 0.2f) / 0.2f) * 0.35f);
                    float h2 = 0.37f + 0.07f * Ridge(u * 5.3f + 1.7f);
                    if (v < h2) c = mid;

                    // Lâu đài trên đồi (bên phải giữa)
                    Castle(u, v, castle, roof, ref c);

                    // Đồi cỏ gần
                    float h3 = 0.27f + 0.055f * Mathf.Sin(u * 5.2f + 0.8f) + 0.02f * Mathf.Sin(u * 15f);
                    if (v < h3) c = hillA;
                    float h4 = 0.145f + 0.05f * Mathf.Sin(u * 3.6f + 2.4f);
                    if (v < h4) c = hillB;

                    px[y * W + x] = c;
                }
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "LobbyBackdrop", wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply();
            _backdrop = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
            return _backdrop;
        }

        static float Ridge(float x) => 1f - Mathf.Abs(Mathf.Sin(x * 2.1f) * 0.6f + Mathf.Sin(x * 4.7f + 1f) * 0.4f);

        static void Castle(float u, float v, Color wall, Color roof, ref Color c)
        {
            // (tâm x, nửa rộng, đỉnh tường) của từng tháp
            float[,] towers = { { 0.5f, 0.016f, 0.47f }, { 0.545f, 0.022f, 0.54f }, { 0.595f, 0.018f, 0.5f }, { 0.635f, 0.015f, 0.455f } };
            const float bottom = 0.3f;
            if (u > 0.5f && u < 0.635f && v > bottom && v < 0.425f) c = wall * 0.95f;
            for (int i = 0; i < towers.GetLength(0); i++)
            {
                float d = Mathf.Abs(u - towers[i, 0]), hw = towers[i, 1], top = towers[i, 2];
                if (d < hw && v > bottom && v < top) c = Color.Lerp(wall, Color.white, 0.12f - d * 3f);
                float roofH = hw * 3.4f;
                if (v >= top && v < top + roofH && d < hw * 1.35f * (1f - (v - top) / roofH)) c = roof;
            }
        }
    }
}
