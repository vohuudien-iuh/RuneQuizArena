using System.IO;
using UnityEditor;
using UnityEngine;

namespace RuneMathMage.EditorTools
{
    /// <summary>
    /// Nhập nhân vật làm từ model Tripo (gắn xương + hoạt ảnh bằng Tools/Blender/build_hoalong.py, build_moclinh.py):
    /// Hoả Long, Mộc Linh, Nhật Ly, Băng Tâm, Hắc Diệt Đế Vương.
    ///  • Chép &lt;Tên&gt;.fbx vào Resources/Chars (game nạp "Chars/&lt;Tên&gt;"), 4 texture vào Art/Characters/Textures.
    ///  • Vật liệu URP Lit M_&lt;Tên&gt;: màu, normal, kim loại+độ bóng, vùng phát sáng (mặt nạ Emission).
    ///  • Hoạt ảnh Generic, giữ tên xương (IK tay phải, lò xo áo choàng Cape_* / tóc Hair_*), lặp Idle/Run/Channel.
    /// Dòng lệnh: -executeMethod RuneMathMage.EditorTools.HoaLongSetup.RunFromCommandLine
    /// </summary>
    public static class HoaLongSetup
    {
        const string TexDir = "Assets/Art/Characters/Textures";
        static readonly string[] LoopClips = { "Idle", "Run", "Channel" };
        // tên → hệ số màu phát sáng (lửa ấm / lá xanh)
        // tên → hệ số màu phát sáng, có dải hào quang bay quanh người (mảnh Aura_*) không — chỉ Băng Tâm giữ; các nhân vật khác dùng hạt CharacterFx
        static readonly (string name, Color glow, bool aura)[] Chars =
        {
            ("HoaLong", new Color(1.6f, 1.25f, 1.0f), false),
            ("MocLinh", new Color(1.1f, 1.5f, 1.1f), false),
            ("NhatLy", new Color(1.5f, 1.35f, 1.0f), false),
            ("BangTam", new Color(1.0f, 1.3f, 1.6f), true),
            ("HacDe", new Color(1.4f, 1.0f, 1.7f), false),
        };

        [MenuItem("Rune Math Mage/Nhập nhân vật Tripo (Hoả Long, Mộc Linh, Nhật Ly, Băng Tâm, Hắc Đế)", priority = 45)]
        public static void Run()
        {
            foreach (var (name, glow, aura) in Chars) Setup(name, glow, aura);
        }

        static void Setup(string n, Color glow, bool aura)
        {
            string srcFbx = $"Tools/Blender/out/chars/{n}.fbx", srcTex = $"Tools/Blender/out/chars/{n}_tex";
            string fbx = $"Assets/Art/Characters/Resources/Chars/{n}.fbx", matPath = $"Assets/Art/Characters/Materials/M_{n}.mat";
            if (!File.Exists(srcFbx)) { Debug.LogWarning("[Tripo] Thiếu " + srcFbx + " — chạy Blender trước"); return; }
            Directory.CreateDirectory(TexDir);
            Directory.CreateDirectory(Path.GetDirectoryName(matPath));
            File.Copy(srcFbx, fbx, true);
            if (Directory.Exists(srcTex))
                foreach (var f in Directory.GetFiles(srcTex, n + "_*.png")) File.Copy(f, Path.Combine(TexDir, Path.GetFileName(f)), true);
            AssetDatabase.Refresh();

            Tex(n + "_Base", srgb: true, normal: false);
            Tex(n + "_Normal", srgb: false, normal: true);
            Tex(n + "_MetalSmooth", srgb: false, normal: false);
            Tex(n + "_Emission", srgb: true, normal: false);

            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, matPath); }
            m.shader = lit;
            m.SetTexture("_BaseMap", Load(n + "_Base"));
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BumpMap", Load(n + "_Normal"));
            m.SetFloat("_BumpScale", 1f);
            m.EnableKeyword("_NORMALMAP");
            m.SetTexture("_MetallicGlossMap", Load(n + "_MetalSmooth"));
            m.SetFloat("_Metallic", 1f);
            m.SetFloat("_Smoothness", 0.6f);
            m.SetFloat("_SmoothnessTextureChannel", 0f);
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetTexture("_EmissionMap", Load(n + "_Emission"));
            m.SetColor("_EmissionColor", glow);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetFloat("_Cull", 0f);   // áo choàng / váy / tóc là mặt mỏng: vẽ cả hai mặt
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();

            var mi = AssetImporter.GetAtPath(fbx) as ModelImporter;
            if (mi == null) { Debug.LogError("[Tripo] Không đọc được " + fbx); return; }
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.optimizeGameObjects = false;
            mi.importBlendShapes = false;
            mi.importCameras = false; mi.importLights = false;
            mi.isReadable = false;
            mi.meshCompression = ModelImporterMeshCompression.Medium;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "M_" + n), m);
            if (aura) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), $"M_{n}_Aura"), AuraMaterial(n, glow));
            mi.SaveAndReimport();
            var clips = mi.defaultClipAnimations;
            foreach (var c in clips)
            {
                string tail = c.name.Substring(c.name.LastIndexOf('|') + 1);
                c.loopTime = System.Array.IndexOf(LoopClips, tail) >= 0;
            }
            mi.clipAnimations = clips;
            mi.SaveAndReimport();
            Debug.Log($"[Tripo] {n}: {clips.Length} clip");
        }

        /// <summary>Mảnh hào quang bay quanh người: Unlit trong suốt ~55%, tông màu nhân vật, hai mặt, không ghi chiều sâu.</summary>
        static Material AuraMaterial(string n, Color glow)
        {
            string path = $"Assets/Art/Characters/Materials/M_{n}_Aura.mat";
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(unlit); AssetDatabase.CreateAsset(m, path); }
            m.shader = unlit;
            m.SetTexture("_BaseMap", Load(n + "_Base"));
            m.SetColor("_BaseColor", new Color(Mathf.Min(1f, glow.r * 0.8f), Mathf.Min(1f, glow.g * 0.8f), Mathf.Min(1f, glow.b * 0.8f), 0.55f));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 10;
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            return m;
        }

        static Texture2D Load(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{n}.png");

        static void Tex(string n, bool srgb, bool normal)
        {
            var ti = AssetImporter.GetAtPath($"{TexDir}/{n}.png") as TextureImporter;
            if (ti == null) return;
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = srgb;
            ti.maxTextureSize = 1024;
            ti.mipmapEnabled = true;
            ti.alphaSource = n.EndsWith("MetalSmooth") ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.SaveAndReimport();
        }

        public static void RunFromCommandLine()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
