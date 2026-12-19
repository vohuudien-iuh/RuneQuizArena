using System.IO;
using RuneMathMage.Battle;
using RuneMathMage.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RuneMathMage.EditorTools
{
    /// <summary>
    /// Chụp ảnh xem trước bản đồ Vùng đất thần tiên mà không cần bấm Play: dựng thế giới y như trong game
    /// (WorldController + FairyBuilder, cùng ánh sáng và hậu kỳ), rồi đặt pháp sư dọc đường và chụp đúng góc camera khi đi,
    /// thêm vài góc toàn cảnh và góc đấu trường. Ảnh lưu ở Logs/MapPreview.
    /// Dòng lệnh: -executeMethod RuneMathMage.EditorTools.MapPreview.RunFromCommandLine
    /// </summary>
    public static class MapPreview
    {
        const string OutDir = "Logs/MapPreview";

        [MenuItem("Rune Math Mage/Chụp xem trước bản đồ thần tiên", priority = 40)]
        public static void Run()
        {
            if (Directory.Exists(OutDir)) Directory.Delete(OutDir, true);
            Directory.CreateDirectory(OutDir);
            // Nhập lại ảnh bảng màu Kenney để áp thiết lập mới (đọc được, lọc điểm) trước khi dựng
            foreach (var t in new[] { "colormap.png", "variation-a.png" })
                AssetDatabase.ImportAsset("Assets/ThirdParty/Kenney/Resources/FantasyTown/Textures/" + t, ImportAssetOptions.ForceUpdate);
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            int prevMap = PlayerPrefs.GetInt(FairyBuilder.PrefKey, 0);
            int.TryParse(System.Environment.GetEnvironmentVariable("RMM_PREVIEW_MAP"), out int mapSel);
            bool sky = mapSel == 2;
            FairyBuilder.MapIndex = sky ? 2 : 1;
            GameObject world = null;
            try
            {
                // Ẩn mọi thứ có sẵn trong Scene (bản đồ hầm ngục...) trừ camera và đèn, như WorldController làm trong game
                foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (go.GetComponent<Camera>() == null && go.GetComponent<Light>() == null) go.SetActive(false);
                int.TryParse(System.Environment.GetEnvironmentVariable("RMM_PREVIEW_BOSSES"), out int nb);
                var bosses = GameConfig.CreateBosses(nb >= 1 && nb <= 7 ? nb : 7, 30);
                world = new GameObject("MapPreviewWorld");
                var layout = sky ? SkyBuilder.Build(world.transform, WorldController.BossThemes(bosses)) : FairyBuilder.Build(world.transform, WorldController.BossThemes(bosses));
                foreach (var r in world.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials)
                        if (m == null || m.shader == null || !m.shader.name.StartsWith("Universal Render Pipeline") && !m.shader.name.StartsWith("Sprites"))
                            Debug.Log("[MapPreview] Vật liệu lạ: " + r.name + " / " + (m == null ? "null" : m.shader.name) + " @ " + r.transform.position);
                // Ánh sáng + sương + hậu kỳ giống WorldController ở bản đồ thần tiên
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
                var vig = prof.Add<UnityEngine.Rendering.Universal.Vignette>(true); vig.intensity.Override(0.14f);
                var tone = prof.Add<UnityEngine.Rendering.Universal.Tonemapping>(true); tone.mode.Override(UnityEngine.Rendering.Universal.TonemappingMode.Neutral);
                var col = prof.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true); col.postExposure.Override(0.05f); col.saturation.Override(26f); col.contrast.Override(22f);
                vol.sharedProfile = prof;
                var cam = Camera.main != null ? Camera.main : new GameObject("Cam").AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = FairyBuilder.FogColor;
                cam.nearClipPlane = 0.1f; cam.farClipPlane = 200f;
                var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                if (data == null) data = cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                // Hình nhân thay pháp sư (cao 1,8 m) để thấy tỉ lệ
                var mage = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                mage.transform.SetParent(world.transform); mage.transform.localScale = new Vector3(0.8f, 0.9f, 0.8f);
                Object.DestroyImmediate(mage.GetComponent<Collider>());
                var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                cam.targetTexture = rt;
                float endZ = layout.arenas[layout.arenas.Count - 1].maxZ;
                Physics.SyncTransforms();

                // Khung nháp: để shader nạp xong (khung đầu bị tô hồng tạm khi shader chưa sẵn sàng)
                cam.transform.position = new Vector3(0f, 6f, -8f); cam.transform.LookAt(Vector3.zero);
                for (int w = 0; w < 3; w++) cam.Render();
                Simulate(layout, cam, rt, mage, world.transform);
                if (sky)
                {
                    // Cận cảnh: từng đầu cầu (cột cầu phải đứng trên cỏ) và lối đá sát đất (đá vừa chạm cỏ, không lơ lửng)
                    int e = 0;
                    foreach (var (end, inward) in SkyBuilder.BridgeEnds)
                    {
                        var side = Vector3.Cross(Vector3.up, inward);
                        foreach (var sgn in new[] { 1f, -1f })
                        {
                            cam.transform.position = end + inward * 4.5f + side * 3.5f * sgn + Vector3.up * 3.2f;
                            cam.transform.LookAt(end + Vector3.up * 0.3f);
                            cam.fieldOfView = 55f;
                            Save(cam, rt, $"close_bridge_{e}{(sgn > 0 ? "a" : "b")}");
                        }
                        // ngang tầm mắt, nhìn từ bên hông: thấy rõ có khe hở giữa đầu cầu và mép đảo không
                        cam.transform.position = end + side * 4.5f - inward * 1.2f + Vector3.up * 0.5f;
                        cam.transform.LookAt(end - inward * 0.6f);
                        Save(cam, rt, $"close_bridge_{e}c");
                        e++;
                    }
                    // nhìn thẳng từ trên xuống từng cầu / bậc thang: thấy rõ 2 bên có đều, cột có trên cỏ không
                    int tb = 0;
                    var spans = new System.Collections.Generic.List<(Vector3, Vector3)>();
                    for (int k = 0; k + 1 < SkyBuilder.BridgeEnds.Count; k += 2) spans.Add((SkyBuilder.BridgeEnds[k].end, SkyBuilder.BridgeEnds[k + 1].end));
                    spans.AddRange(SkyBuilder.StairEnds);
                    foreach (var (sa, sb) in spans)
                    {
                        var mid = (sa + sb) * 0.5f; float L = (sb - sa).magnitude;
                        var f = sb - sa; f.y = 0f; f.Normalize();
                        cam.transform.position = mid + Vector3.up * (L * 0.95f + 6f);
                        cam.transform.rotation = Quaternion.LookRotation(Vector3.down, f);
                        cam.fieldOfView = 55f;
                        Save(cam, rt, $"top_{tb++}");
                    }
                    // KHỚP NỐI cận cảnh: chân cột cầu, đỉnh + chân bậc thang
                    int jn = 0;
                    foreach (var (end, inward) in SkyBuilder.BridgeEnds)
                    {
                        var side = Vector3.Cross(Vector3.up, inward);
                        cam.transform.position = end + side * 2.4f - inward * 1.0f + Vector3.up * 1.1f;
                        cam.transform.LookAt(end + side * 0.8f + Vector3.up * 0.2f);
                        cam.fieldOfView = 55f;
                        Save(cam, rt, $"joint_bridge_{jn++}");
                    }
                    int js = 0;
                    foreach (var (sa, sb) in SkyBuilder.StairEnds)
                    {
                        var f = sb - sa; f.y = 0f; f.Normalize();
                        var sd = Vector3.Cross(Vector3.up, f);
                        cam.transform.position = sb + sd * 4f + f * 1.5f + Vector3.up * 1.8f; cam.transform.LookAt(sb); cam.fieldOfView = 55f;
                        Save(cam, rt, $"joint_stairs_{js}top");
                        cam.transform.position = sa + sd * 4.5f - f * 1.5f + Vector3.up * 1.6f; cam.transform.LookAt(sa + Vector3.up * 0.4f);
                        Save(cam, rt, $"joint_stairs_{js}foot");
                        cam.transform.position = (sa + sb) * 0.5f - sd * 7f + Vector3.up * 1.5f - f * 1f; cam.transform.LookAt((sa + sb) * 0.5f - Vector3.up * 0.5f);
                        Save(cam, rt, $"joint_stairs_{js}side");
                        js++;
                    }
                    // lối đá vào từng đầu cầu / thang, nhìn từ trên (đá phải thẳng hàng với cầu)
                    int ap = 0;
                    var ends = new System.Collections.Generic.List<(Vector3, Vector3)>(SkyBuilder.BridgeEnds);
                    foreach (var (sa2, sb2) in SkyBuilder.StairEnds) { var f2 = sb2 - sa2; f2.y = 0f; f2.Normalize(); ends.Add((sa2, -f2)); ends.Add((sb2, f2)); }
                    foreach (var (end, inward) in ends)
                    {
                        cam.transform.position = end + inward * 3f + Vector3.up * 9f;
                        cam.transform.rotation = Quaternion.LookRotation(Vector3.down, -inward);
                        cam.fieldOfView = 55f;
                        Save(cam, rt, $"approach_{ap++:00}");
                    }
                    int st = 0;
                    foreach (var (sa, sb) in SkyBuilder.StairEnds)
                    {
                        var f = sb - sa; f.y = 0f; f.Normalize();
                        var sd = Vector3.Cross(Vector3.up, f);
                        var mid = (sa + sb) * 0.5f;
                        foreach (var sgn in new[] { 1f, -1f })
                        {
                            cam.transform.position = mid + sd * 9f * sgn - f * 2f + Vector3.up * 2.5f;
                            cam.transform.LookAt(mid - Vector3.up * 0.8f);
                            cam.fieldOfView = 55f;
                            Save(cam, rt, $"close_stairs_{st}{(sgn > 0 ? "a" : "b")}");
                        }
                        st++;
                    }
                    int c = 0;
                    for (float z = 2f; z < endZ; z += 18f)
                    {
                        var p = layout.PointAt(z);
                        var f = layout.PointAt(z + 1f) - p; f.y = 0f; f.Normalize();
                        var sd = Vector3.Cross(Vector3.up, f);
                        cam.transform.position = p + sd * 2.6f + Vector3.up * 0.6f - f * 1.5f;
                        cam.transform.LookAt(p + f * 2.5f + Vector3.up * 0.05f);
                        cam.fieldOfView = 55f;
                        Save(cam, rt, $"close_stones_{c++}");
                    }
                }
                // Góc toàn cảnh giống ảnh tham chiếu: cao, chéo xuống, quảng trường tiền cảnh, lâu đài giữa hậu cảnh
                cam.transform.position = sky ? new Vector3(16f, 20f, -24f) : new Vector3(3f, 17f, -30f);
                cam.transform.LookAt(sky ? new Vector3(0f, 2f, 45f) : new Vector3(4f, 9f, 50f));
                cam.fieldOfView = 58f;
                Save(cam, rt, "hero");
                cam.transform.position = new Vector3(-30f, 45f, -30f);
                cam.transform.LookAt(new Vector3(0f, 0f, endZ * 0.35f));
                cam.fieldOfView = 55f;
                Save(cam, rt, "overview_start");
                cam.transform.position = new Vector3(0f, 75f, endZ * 0.45f);
                cam.transform.LookAt(new Vector3(0f, 8f, endZ * 0.85f));
                Save(cam, rt, "overview_end");
                // Góc camera LÚC ĐÁNH BOSS (y như CameraRig), có ẩn vật chắn như trong game
                var occ = WorldController.OccluderCandidates(layout.root);
                var hidden = new System.Collections.Generic.HashSet<Renderer>();
                var bossCap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                bossCap.transform.SetParent(world.transform); bossCap.transform.localScale = new Vector3(1.6f, 1.5f, 1.6f);
                Object.DestroyImmediate(bossCap.GetComponent<Collider>());
                for (int i = 0; i < layout.arenas.Count; i++)
                {
                    var a = layout.arenas[i];
                    mage.transform.position = a.playerSpot + Vector3.up * 0.85f;
                    bossCap.transform.position = a.bossSpot + Vector3.up * 1.5f;
                    CameraRig.BattleView(a.playerSpot, a.bossSpot, 3f, out var bpos, out var blook, 1.05f);
                    cam.transform.position = bpos; cam.transform.LookAt(blook); cam.fieldOfView = 50f;
                    WorldController.HideBetween(occ, hidden, bpos, new[] { a.playerSpot + Vector3.up * 1.1f, a.playerSpot + Vector3.up * 1.8f, a.bossSpot + Vector3.up * 1.5f, a.bossSpot + Vector3.up * 0.3f });
                    Save(cam, rt, $"battle_{i}");
                }
                foreach (var r in hidden) if (r != null) r.enabled = true;
                hidden.Clear();
                Object.DestroyImmediate(bossCap);
                cam.targetTexture = null;
                rt.Release();
                Debug.Log("[MapPreview] Đã chụp " + Directory.GetFiles(OutDir).Length + " ảnh vào " + OutDir);
            }
            finally
            {
                PlayerPrefs.SetInt(FairyBuilder.PrefKey, prevMap);
                PlayerPrefs.Save();
                if (world != null) Object.DestroyImmediate(world);
            }
        }

        /// <summary>
        /// BÀI TEST MÔ PHỎNG: pháp sư thật sự tự đi (CharacterController + trọng lực + tường vô hình, đúng logic HandleAutoWalk / WalkTo),
        /// từ điểm xuất phát qua từng boss tới cuối map. Mỗi giây chụp một ảnh bằng camera sau lưng (giống CameraRig) có ẩn vật chắn,
        /// mỗi boss chụp góc đánh. Ghi log [Sim] khi bị kẹt, rơi, hoặc ẩn nhầm vật không thuộc danh sách được ẩn.
        /// </summary>
        static void Simulate(WorldLayout layout, Camera cam, RenderTexture rt, GameObject mageVis, Transform world)
        {
            var go = new GameObject("SimMage");
            go.transform.SetParent(world);
            go.transform.position = layout.spawn;
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.4f; cc.center = new Vector3(0f, 0.95f, 0f); cc.stepOffset = 0.3f;
            Physics.SyncTransforms();
            var occ = WorldController.OccluderCandidates(layout.root);
            var hidden = new System.Collections.Generic.HashSet<Renderer>();
            var everHidden = new System.Collections.Generic.HashSet<string>();
            var bossCap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            bossCap.transform.SetParent(world); bossCap.transform.localScale = new Vector3(1.6f, 1.5f, 1.6f);
            Object.DestroyImmediate(bossCap.GetComponent<Collider>());
            const float dt = 1f / 30f;
            Vector3 facing = Vector3.forward, heading = Vector3.forward;
            float vy = 0f, nextShot = 0f, t = 0f;
            int arena = 0, shot = 0, stuck = 0, fell = 0;
            bool toSpot = false;
            var hist = new System.Collections.Generic.Queue<(float t, Vector3 p)>();
            for (int step = 0; step < 30 * 400 && arena < layout.arenas.Count; step++, t += dt)
            {
                var p = go.transform.position;
                var a = layout.arenas[arena];
                bossCap.transform.position = a.bossSpot + Vector3.up * 1.5f;
                Vector3 dir;
                if (!toSpot && p.z > a.triggerZ) toSpot = true;
                if (toSpot)
                {
                    var d = a.playerSpot - p; d.y = 0f;
                    if (d.magnitude < 0.25f)
                    {
                        mageVis.transform.position = p + Vector3.up * 0.95f;
                        CameraRig.BattleView(p, a.bossSpot, 3f, out var bpos, out var blook, 1.05f);
                        cam.transform.position = bpos; cam.transform.LookAt(blook); cam.fieldOfView = 50f;
                        WorldController.HideBetween(occ, hidden, bpos, new[] { p + Vector3.up * 1.1f, p + Vector3.up * 1.8f, a.bossSpot + Vector3.up * 1.5f, a.bossSpot + Vector3.up * 0.3f });
                        foreach (var r in hidden) everHidden.Add(r.name);
                        Save(cam, rt, $"sim_battle_{arena}");
                        Debug.Log($"[Sim] Boss {arena + 1}: tới chỗ đánh sau {t:0.0}s tại {p}");
                        arena++; toSpot = false; hist.Clear();
                        continue;
                    }
                    dir = d.normalized * Mathf.Clamp01(d.magnitude);
                }
                else
                {
                    var aim = a.playerSpot.z - p.z > 3f ? layout.PointAt(p.z + 3f) : a.playerSpot;
                    dir = aim - p; dir.y = 0f;
                    dir = dir.sqrMagnitude > 0.01f ? dir.normalized * 0.75f : Vector3.zero;
                }
                vy = cc.isGrounded ? -1f : vy - 20f * dt;
                cc.Move((dir * 5.5f + Vector3.up * vy) * dt);
                if (dir.sqrMagnitude > 0.01f) facing = Vector3.Slerp(facing, dir.normalized, 12f * dt).normalized;
                heading = Vector3.Slerp(heading, facing, 2.2f * dt).normalized;
                p = go.transform.position;
                mageVis.transform.position = p + Vector3.up * 0.95f;

                // kẹt: 2 giây đi chưa được 0,6 m
                hist.Enqueue((t, p));
                while (hist.Count > 0 && hist.Peek().t < t - 2f) hist.Dequeue();
                if (hist.Count > 50 && (p - hist.Peek().p).magnitude < 0.6f)
                {
                    stuck++;
                    Debug.LogWarning($"[Sim] KẸT tại {p} (boss {arena + 1}, t={t:0.0}s)");
                    Save(cam, rt, $"sim_STUCK_{stuck}");
                    hist.Clear();
                    if (stuck > 5) break;
                }
                if (p.y < layout.PointAt(p.z).y - 2.5f) { fell++; Debug.LogWarning($"[Sim] RƠI tại {p}"); if (fell > 3) break; }

                if (t >= nextShot)
                {
                    nextShot = t + 1f;
                    CameraRig.ChaseView(p, heading, out var pos, out var look);
                    var head = p + Vector3.up * 1.6f; var to = pos - head;
                    if (Physics.SphereCast(head, 0.35f, to.normalized, out var hit, to.magnitude, ~(1 << FairyBuilder.WallLayer), QueryTriggerInteraction.Ignore)
                        && !hit.transform.IsChildOf(go.transform))
                        pos = head + to.normalized * Mathf.Max(1.5f, hit.distance - 0.2f);
                    cam.transform.position = pos; cam.transform.LookAt(look); cam.fieldOfView = 60f;
                    WorldController.HideBetween(occ, hidden, pos, new[] { p + Vector3.up * 1.1f, p + Vector3.up * 1.8f });
                    foreach (var r in hidden) everHidden.Add(r.name);
                    Save(cam, rt, $"sim_{shot++:000}");
                }
            }
            foreach (var r in hidden) if (r != null) r.enabled = true;
            Debug.Log($"[Sim] KẾT QUẢ: qua {arena}/{layout.arenas.Count} boss, kẹt {stuck} lần, rơi {fell} lần, {t:0.0}s, {shot} ảnh. Vật từng bị ẩn: {string.Join(", ", everHidden)}");
            Object.DestroyImmediate(bossCap);
            Object.DestroyImmediate(go);
        }

        /// <summary>Bảng mẫu: các model Kenney xếp lưới để chọn mảnh đẹp (Logs/MapPreview/gallery_*.png).</summary>
        public static void Gallery(string[] names, string file, float scale = 2.6f)
        {
            var root = new GameObject("Gallery");
            int cols = 6;
            for (int i = 0; i < names.Length; i++)
            {
                var pos = new Vector3((i % cols) * 9f, 0f, -(i / cols) * 9f);
                KenneyKit.Place(names[i], root.transform, pos, 30f, scale);
            }
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.SetParent(root.transform); ground.transform.position = new Vector3(22f, 0f, -12f); ground.transform.localScale = Vector3.one * 10f;
            var cam = Camera.main;
            var rt = new RenderTexture(1800, 1200, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            int rows = (names.Length + cols - 1) / cols;
            cam.transform.position = new Vector3(22f, 14f + rows * 3f, 12f);
            cam.transform.LookAt(new Vector3(22f, 2f, -(rows - 1) * 4.5f));
            cam.fieldOfView = 50f;
            Save(cam, rt, file);
            cam.targetTexture = null; rt.Release();
            Object.DestroyImmediate(root);
        }

        public static void GalleryFromCommandLine()
        {
            try
            {
                Directory.CreateDirectory(OutDir);
                EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
                foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (go.GetComponent<Camera>() == null && go.GetComponent<Light>() == null) go.SetActive(false);
                RenderSettings.fog = false;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.6f, 0.62f, 0.7f);
                Gallery(new[] { "wall", "wall-wood", "wall-block", "wall-rounded", "wall-detail-cross", "wall-window-stone",
                                "wall-arch", "wall-arch-top", "wall-arch-top-detail", "wall-doorway-round", "wall-curved", "wall-corner-detail",
                                "roof", "roof-gable", "roof-high", "roof-point", "roof-high-point", "roof-corner-round" }, "gallery_walls");
                Gallery(new[] { "tree", "tree-high", "tree-high-round", "tree-crooked", "tree-high-crooked", "rock-large",
                                "rock-small", "rock-wide", "hedge", "hedge-large", "hedge-curved", "fence",
                                "fountain-round", "stall-red", "stall-green", "cart", "lantern", "pillar-stone",
                                "pillar-wood", "banner-red", "stairs-stone", "watermill", "windmill", "overhang" }, "gallery_props");
                EditorApplication.Exit(0);
            }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static void Save(Camera cam, RenderTexture rt, string name)
        {
            if (RuneMathMage.World.SkyDome.Instance != null) RuneMathMage.World.SkyDome.Instance.Follow(cam);
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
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
