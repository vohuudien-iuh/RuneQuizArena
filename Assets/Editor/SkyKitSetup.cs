using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RuneMathMage.EditorTools
{
    /// <summary>
    /// Cài đặt asset cho map "Đảo bay":
    ///  • Quaternius Stylized Nature MegaKit (CC0): tạo vật liệu URP Lit THẬT (file .mat) cho lá/hoa (cắt alpha, 2 mặt), vỏ cây, đá, nấm…
    ///    rồi gán lại vào các FBX theo tên vật liệu — vật liệu là file trong project nên biến thể shader cắt alpha được giữ khi build Android.
    ///  • SkyKit (Blender, Tools/Blender/build_skykit.py): vật liệu màu M_&lt;Tên&gt; cho đảo, cầu, phế tích, đèn lồng.
    /// Dòng lệnh: -executeMethod RuneMathMage.EditorTools.SkyKitSetup.RunFromCommandLine
    /// </summary>
    public static class SkyKitSetup
    {
        const string QRoot = "Assets/ThirdParty/Quaternius";
        const string QModels = QRoot + "/Resources/QNature";
        const string SkyModels = "Assets/Art/SkyKit/Resources/SkyKit";

        // tên vật liệu trong FBX → (ảnh, cắt alpha)
        static readonly Dictionary<string, (string tex, bool cutout)> QMats = new Dictionary<string, (string, bool)>
        {
            { "Leaves_TwistedTree", ("Leaves_TwistedTree_C", true) },
            { "Leaves_NormalTree", ("Leaves_NormalTree_C", true) },
            { "Leaves_Pine", ("Leaf_Pine_C", true) },
            { "Leaves", ("Leaves", true) },
            { "Flowers", ("Flowers", true) },
            { "Material", ("Leaves_NormalTree_C", true) },
            { "Grass", ("Grass", false) },
            { "Bark_NormalTree", ("Bark_NormalTree", false) },
            { "Bark_TwistedTree", ("Bark_TwistedTree", false) },
            { "Bark_DeadTree", ("Bark_DeadTree", false) },
            { "Mushrooms", ("Mushrooms", false) },
            { "PathRocks", ("PathRocks_Diffuse", false) },
            { "Rocks", ("Rocks_Diffuse", false) },
        };

        // vật liệu màu của SkyKit (khớp bảng màu Blender, chỉnh đậm hơn cho ánh sáng Unity)
        static readonly Dictionary<string, (Color c, float emit)> SkyMats = new Dictionary<string, (Color, float)>
        {
            { "IslandGrass", (new Color(0.38f, 0.6f, 0.24f), 0f) }, { "IslandGrassDark", (new Color(0.24f, 0.44f, 0.18f), 0f) },
            { "RockLight", (new Color(0.46f, 0.49f, 0.6f), 0f) }, { "RockMid", (new Color(0.3f, 0.33f, 0.46f), 0f) }, { "RockDeep", (new Color(0.19f, 0.21f, 0.32f), 0f) },
            { "Vine", (new Color(0.22f, 0.46f, 0.18f), 0f) }, { "Moss", (new Color(0.36f, 0.6f, 0.22f), 0f) },
            { "RuinStone", (new Color(0.6f, 0.62f, 0.68f), 0f) }, { "RuinStoneDark", (new Color(0.43f, 0.45f, 0.53f), 0f) },
            { "LanternGlow", (new Color(1f, 0.78f, 0.38f), 1.8f) },
            { "WoodDark", (new Color(0.34f, 0.2f, 0.11f), 0f) }, { "Wood1", (new Color(0.56f, 0.32f, 0.16f), 0f) },
            { "Wood2", (new Color(0.64f, 0.38f, 0.19f), 0f) }, { "Wood3", (new Color(0.5f, 0.28f, 0.14f), 0f) },
            { "Rope", (new Color(0.72f, 0.56f, 0.32f), 0f) },
            { "Cloud", (new Color(0.97f, 0.98f, 1f), 0.35f) }, { "Water", (new Color(0.4f, 0.75f, 1f), 0.25f) }, { "Waterfall", (new Color(0.78f, 0.92f, 1f), 0.45f) },
        };

        [MenuItem("Rune Math Mage/Cài đặt asset map Đảo bay", priority = 43)]
        public static void Run()
        {
            AssetDatabase.Refresh();
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            // Ảnh Quaternius: tối đa 1024, có alpha trong suốt
            foreach (var path in Directory.GetFiles(QRoot + "/Textures", "*.png"))
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
                if (ti == null) continue;
                ti.maxTextureSize = 1024; ti.alphaIsTransparency = true; ti.mipmapEnabled = true;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
            }
            Directory.CreateDirectory(QRoot + "/Materials");
            var qMat = new Dictionary<string, Material>();
            foreach (var kv in QMats)
            {
                string mp = $"{QRoot}/Materials/Q_{kv.Key}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
                if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, mp); }
                m.shader = lit;
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{QRoot}/Textures/{kv.Value.tex}.png");
                m.SetTexture("_BaseMap", tex); m.mainTexture = tex;
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Smoothness", 0.08f);
                m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                if (kv.Value.cutout)
                {
                    m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.45f); m.EnableKeyword("_ALPHATEST_ON");
                    m.SetFloat("_Cull", 0f); m.doubleSidedGI = true;
                    m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                }
                else
                {
                    m.SetFloat("_AlphaClip", 0f); m.DisableKeyword("_ALPHATEST_ON");
                    m.SetFloat("_Cull", kv.Key == "Grass" ? 0f : 2f);
                    m.renderQueue = -1;
                }
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
                qMat[kv.Key] = m;
            }
            Directory.CreateDirectory("Assets/Art/SkyKit/Resources/SkyKitMats"); // trong Resources: map dựng bằng code nạp được lúc chạy
            var sMat = new Dictionary<string, Material>();
            foreach (var kv in SkyMats)
            {
                string mp = $"Assets/Art/SkyKit/Resources/SkyKitMats/M_{kv.Key}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
                if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, mp); }
                m.shader = lit;
                m.SetColor("_BaseColor", kv.Value.c);
                m.SetFloat("_Smoothness", 0.06f);
                m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                if (kv.Value.emit > 0f)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", kv.Value.c * kv.Value.emit);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
                sMat[kv.Key] = m;
            }
            AssetDatabase.SaveAssets();
            Remap(QModels, name => qMat.TryGetValue(StripSuffix(name), out var m) ? m : null);
            Remap(SkyModels, name =>
            {
                string n = StripSuffix(name);
                if (n.StartsWith("M_")) n = n.Substring(2);
                return sMat.TryGetValue(n, out var m) ? m : null;
            });
            AssetDatabase.SaveAssets();
            Debug.Log("[SkyKitSetup] Xong: " + qMat.Count + " vật liệu Quaternius, " + sMat.Count + " vật liệu SkyKit.");
        }

        static string StripSuffix(string n)
        {
            int dot = n.IndexOf('.');
            return dot >= 0 ? n.Substring(0, dot) : n;
        }

        static void Remap(string folder, System.Func<string, Material> pick)
        {
            foreach (var path in Directory.GetFiles(folder, "*.fbx"))
            {
                var p = path.Replace('\\', '/');
                var mi = (ModelImporter)AssetImporter.GetAtPath(p);
                if (mi == null) continue;
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                mi.importAnimation = false; mi.importCameras = false; mi.importLights = false;
                mi.isReadable = Path.GetFileName(p).StartsWith("Island"); // đảo cần đọc được lưới để làm va chạm dò mặt cỏ lúc dựng map
                bool changed = false;
                // tên vật liệu gốc trong FBX
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                var names = new HashSet<string>();
                if (go != null) foreach (var r in go.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) if (m != null) names.Add(m.name);
                foreach (var id in mi.GetExternalObjectMap().Keys) if (id.type == typeof(Material)) names.Add(id.name);
                foreach (var n in names)
                {
                    if (n.StartsWith("Q_") || (n.StartsWith("M_") && AssetDatabase.FindAssets(n + " t:Material").Length > 0 && !p.Contains("SkyKit") )) continue; // tên vật liệu đã gán lại từ lần chạy trước
                    var target = pick(n);
                    if (target == null) { Debug.LogWarning($"[SkyKitSetup] {Path.GetFileName(p)}: chưa có vật liệu cho '{n}'"); continue; }
                    mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), n), target);
                    changed = true;
                }
                if (changed) mi.SaveAndReimport();
            }
        }

        public static void RunFromCommandLine()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
