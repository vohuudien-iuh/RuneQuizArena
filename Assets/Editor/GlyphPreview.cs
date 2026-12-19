using System.IO;
using RuneMathMage.Battle;
using RuneMathMage.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RuneMathMage.EditorTools
{
    /// <summary>
    /// Chụp thử nét ấn chú lúc đánh boss: map Đảo bay, nhân vật thật (mặc định Hoả Long), khối boss,
    /// vẽ một ấn chú xoắn bằng AirGlyph và đặt đúng chỗ như WorldController.UpdateGlyphAnchor, camera như CameraRig.BattleView.
    /// Ảnh ra: Logs/GlyphPreview/glyph_&lt;nhânvật&gt;_&lt;màu&gt;.png
    /// Dòng lệnh: -executeMethod RuneMathMage.EditorTools.GlyphPreview.RunFromCommandLine
    /// </summary>
    public static class GlyphPreview
    {
        const string OutDir = "Logs/GlyphPreview";

        [MenuItem("Rune Math Mage/Chụp thử nét ấn chú lúc đánh", priority = 60)]
        public static void Run()
        {
            Directory.CreateDirectory(OutDir);
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (go.GetComponent<Camera>() == null && go.GetComponent<Light>() == null) go.SetActive(false);
            GameObject world = new GameObject("GlyphPreviewWorld");
            try
            {
                FairyBuilder.MapIndex = 2;
                var bosses = GameConfig.CreateBosses(4, 20);
                var layout = SkyBuilder.Build(world.transform, WorldController.BossThemes(bosses));
                Light sun = null;
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) { sun = l; break; }
                if (sun == null) sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional; sun.intensity = 1.35f; sun.color = new Color(1f, 0.96f, 0.9f);
                sun.transform.rotation = Quaternion.Euler(42f, -30f, 0f); sun.shadows = LightShadows.Soft;
                RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogDensity = 0.0019f;
                RenderSettings.fogColor = FairyBuilder.FogColor;
                FairyBuilder.ApplyAmbient();
                var volGo = new GameObject("PostFX"); volGo.transform.SetParent(world.transform);
                var vol = volGo.AddComponent<UnityEngine.Rendering.Volume>(); vol.isGlobal = true; vol.priority = 50;
                var prof = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
                var bloom = prof.Add<UnityEngine.Rendering.Universal.Bloom>(true); bloom.threshold.Override(1f); bloom.intensity.Override(0.9f); bloom.scatter.Override(0.72f);
                var tone = prof.Add<UnityEngine.Rendering.Universal.Tonemapping>(true); tone.mode.Override(UnityEngine.Rendering.Universal.TonemappingMode.Neutral);
                var col = prof.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true); col.postExposure.Override(0.05f); col.saturation.Override(26f); col.contrast.Override(22f);
                vol.sharedProfile = prof;

                var cam = Camera.main != null ? Camera.main : new GameObject("Cam").AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = FairyBuilder.FogColor;
                cam.nearClipPlane = 0.1f; cam.farClipPlane = 200f; cam.fieldOfView = 50f;
                var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                if (data == null) data = cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                cam.targetTexture = rt;

                var a = layout.arenas[0];
                var boss = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                boss.transform.SetParent(world.transform); boss.transform.localScale = new Vector3(2.6f, 2.2f, 2.6f);
                boss.transform.position = a.bossSpot + Vector3.up * 1.2f;
                boss.GetComponent<Renderer>().sharedMaterial = WorldKit.Lit(new Color(0.5f, 0.95f, 0.4f));

                var fwd = a.bossSpot - a.playerSpot; fwd.y = 0f; fwd.Normalize();
                var right = Vector3.Cross(Vector3.up, fwd);
                string who = System.Environment.GetEnvironmentVariable("RMM_GLYPH_CHAR");
                if (string.IsNullOrEmpty(who)) who = "HoaLong";
                var holder = new GameObject("Mage").transform;
                holder.SetParent(world.transform); holder.position = a.playerSpot; holder.rotation = Quaternion.LookRotation(fwd);
                ModelKit.Spawn("Chars/" + who, holder, 1.9f);

                var glyph = AirGlyph.Create(world.transform);
                glyph.aspect = 1f;
                CameraRig.BattleView(a.playerSpot, a.bossSpot, 3f, out var cpos, out var clook, 1.05f);
                cam.transform.position = cpos; cam.transform.LookAt(clook);
                glyph.transform.position = a.playerSpot + fwd * 1.7f + right * 0.85f + Vector3.up * 1.7f;   // như UpdateGlyphAnchor
                glyph.transform.rotation = cam.transform.rotation;
                // ấn chú xoắn ốc (giống hình người chơi vẽ)
                for (int i = 0; i <= 90; i++)
                {
                    float t = i / 90f, ang = 1.2f + t * 9.5f, r = 0.42f * (1f - t * 0.82f);
                    var uv = new Vector2(0.5f + Mathf.Cos(ang) * r, 0.5f - Mathf.Sin(ang) * r);
                    if (i == 0) glyph.BeginStroke(uv); else glyph.AddPoint(uv);
                }
                for (int w = 0; w < 3; w++) cam.Render();
                foreach (var (c, nm) in new[] { (new Color(0.45f, 0.9f, 1f), "bang"), (new Color(1f, 0.45f, 0.2f), "lua"), (new Color(1f, 0.85f, 0.25f), "set") })
                {
                    glyph.SetColor(c);
                    Save(cam, rt, $"glyph_{who}_{nm}");
                }
                cam.targetTexture = null; rt.Release();
            }
            finally { Object.DestroyImmediate(world); }
        }

        static void Save(Camera cam, RenderTexture rt, string name)
        {
            if (SkyDome.Instance != null) SkyDome.Instance.Follow(cam);
            cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        public static void RunFromCommandLine()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
