using UnityEditor;

namespace RuneMathMage.EditorTools
{
    /// <summary>
    /// Hình minh hoạ câu hỏi (Assets/Resources/QuestionBank/Images) tự nhập dạng Sprite, không mipmap,
    /// nén chất lượng cao, tối đa 1024 px: chữ và nét kẻ trong bảng số liệu, đồng hồ vẫn rõ trên điện thoại.
    /// </summary>
    public class QuestionImageImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            var path = assetPath.Replace('\\', '/');
            if (path.Contains("/Resources/UI/"))
            {
                // Ảnh nền sảnh: giữ đúng kích thước gốc (không kéo về luỹ thừa 2), không mipmap, nén chất lượng cao
                var bg = (TextureImporter)assetImporter;
                bg.textureType = TextureImporterType.Default;
                bg.mipmapEnabled = false;
                bg.npotScale = TextureImporterNPOTScale.None;
                bg.maxTextureSize = 2048;
                bg.textureCompression = TextureImporterCompression.CompressedHQ;
                bg.wrapMode = UnityEngine.TextureWrapMode.Clamp;
                return;
            }
            if (path.Contains("/Resources/FantasyTown/Textures/"))
            {
                // Ảnh bảng màu Kenney: mỗi ô một màu phẳng, tắt mipmap + lọc điểm để màu không bị trộn lem khi nhìn xa
                var cm = (TextureImporter)assetImporter;
                cm.mipmapEnabled = false;
                cm.filterMode = UnityEngine.FilterMode.Point;
                cm.textureCompression = TextureImporterCompression.Uncompressed;
                cm.isReadable = true; // KenneyKit đổi màu bảng màu lúc chạy (tường kem, mái cam, lá xanh)
                return;
            }
            if (!path.Contains("/Resources/QuestionBank/Images/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.maxTextureSize = 1024;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.npotScale = TextureImporterNPOTScale.None;
        }
    }
}
