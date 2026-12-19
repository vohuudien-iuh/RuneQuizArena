using UnityEngine;

namespace RuneMathMage.AI
{
    /// <summary>
    /// Tiền xử lý nét vẽ thành tensor [1,1,28,28] theo đúng quy trình chuẩn hoá của MNIST:
    ///  1) Dò khung bao (Bounding Box) các pixel có mực.
    ///  2) Cắt và thu nhỏ giữ tỉ lệ sao cho cạnh dài nhất = 20 px (lấy mẫu trung bình vùng → khử răng cưa).
    ///  3) Đặt vào khung 28×28 sao cho trọng tâm khối lượng (Center of Mass) nằm ở tâm (14,14).
    /// Script Python khi sinh dữ liệu cho ấn kí phải dùng cùng quy trình này.
    /// </summary>
    public static class DrawingPreprocessor
    {
        public const int Size = Glyphs.InputSize; // 28
        public const int FitSize = 20;
        const float InkThreshold = 0.05f;

        public struct Info
        {
            public bool empty;
            public RectInt boundingBox; // trên canvas gốc
            public Vector2 centerOfMass; // trên ảnh 28×28 trước khi dịch
        }

        /// <param name="canvas">Ảnh gốc w×h, hàng 0 ở trên, giá trị 0..1.</param>
        public static float[] Process(float[] canvas, int w, int h, out Info info)
        {
            info = default;
            var output = new float[Size * Size];

            // 1) Bounding box
            int minX = w, minY = h, maxX = -1, maxY = -1;
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    if (canvas[row + x] > InkThreshold)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }
            if (maxX < 0)
            {
                info.empty = true;
                return output;
            }
            int bw = maxX - minX + 1, bh = maxY - minY + 1;
            info.boundingBox = new RectInt(minX, minY, bw, bh);

            // 2) Thu nhỏ giữ tỉ lệ, cạnh dài = 20
            float scale = (float)FitSize / Mathf.Max(bw, bh);
            int sw = Mathf.Max(1, Mathf.RoundToInt(bw * scale));
            int sh = Mathf.Max(1, Mathf.RoundToInt(bh * scale));
            var small = new float[sw * sh];
            float stepX = (float)bw / sw, stepY = (float)bh / sh;
            for (int ty = 0; ty < sh; ty++)
            {
                int y0 = minY + Mathf.FloorToInt(ty * stepY);
                int y1 = Mathf.Max(y0 + 1, minY + Mathf.FloorToInt((ty + 1) * stepY));
                for (int tx = 0; tx < sw; tx++)
                {
                    int x0 = minX + Mathf.FloorToInt(tx * stepX);
                    int x1 = Mathf.Max(x0 + 1, minX + Mathf.FloorToInt((tx + 1) * stepX));
                    float sum = 0f; int n = 0;
                    for (int y = y0; y < y1 && y <= maxY; y++)
                        for (int x = x0; x < x1 && x <= maxX; x++) { sum += canvas[y * w + x]; n++; }
                    small[ty * sw + tx] = n > 0 ? sum / n : 0f;
                }
            }

            // Tăng tương phản nhẹ: nét bút sau khi thu nhỏ hơi mờ, MNIST có lõi nét gần 1.0
            for (int i = 0; i < small.Length; i++) small[i] = Mathf.Clamp01(small[i] * 1.6f);

            // 3) Căn trọng tâm khối lượng về (14,14)
            float mass = 0f, cx = 0f, cy = 0f;
            for (int y = 0; y < sh; y++)
                for (int x = 0; x < sw; x++)
                {
                    float v = small[y * sw + x];
                    mass += v; cx += v * (x + 0.5f); cy += v * (y + 0.5f);
                }
            if (mass > 0f) { cx /= mass; cy /= mass; } else { cx = sw / 2f; cy = sh / 2f; }

            int offX = Mathf.RoundToInt(Size / 2f - cx);
            int offY = Mathf.RoundToInt(Size / 2f - cy);
            offX = Mathf.Clamp(offX, 0, Size - sw);
            offY = Mathf.Clamp(offY, 0, Size - sh);
            info.centerOfMass = new Vector2(cx + offX, cy + offY);

            for (int y = 0; y < sh; y++)
                for (int x = 0; x < sw; x++)
                    output[(y + offY) * Size + (x + offX)] = small[y * sw + x];

            return output;
        }

        /// <summary>Hiển thị tensor 28×28 lên Texture2D (để xem "AI nhìn thấy gì").</summary>
        public static void WriteToTexture(float[] tensor, Texture2D tex)
        {
            var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    byte v = (byte)(Mathf.Clamp01(tensor[y * Size + x]) * 255f);
                    px[(Size - 1 - y) * Size + x] = new Color32(v, v, v, 255); // texture: hàng 0 ở dưới
                }
            tex.SetPixels32(px);
            tex.Apply(false);
        }
    }
}
