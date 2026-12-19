using RuneMathMage.Battle;
using RuneMathMage.World;
using UnityEditor;
using UnityEngine;

namespace RuneMathMage.EditorTools
{
    /// <summary>
    /// Dựng map Đảo bay / Học viện ra Scene đang mở để xem, xoay, phóng to bằng Scene view (không cần bấm Play).
    /// Bản xem trước KHÔNG được lưu vào Scene (HideFlags.DontSave) và tự xoá khi bấm Play, nên không đè lên map dựng lúc chơi.
    /// </summary>
    [InitializeOnLoad]
    public static class MapScenePreview
    {
        const string RootName = "MAP_XEM_TRUOC (không lưu)";

        // Bản đồ hầm ngục dựng sẵn trong Scene: tạm ẩn khi xem trước để 2 map không chồng lên nhau
        static readonly System.Collections.Generic.List<GameObject> _hidden = new System.Collections.Generic.List<GameObject>();

        static MapScenePreview()
        {
            EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.ExitingEditMode) Clear(); };
            // Lưu Scene lúc đang xem trước: hiện lại bản đồ hầm ngục trước khi lưu (không lưu trạng thái ẩn), lưu xong ẩn lại
            UnityEditor.SceneManagement.EditorSceneManager.sceneSaving += (scene, path) => { foreach (var g in _hidden) if (g != null) g.SetActive(true); };
            UnityEditor.SceneManagement.EditorSceneManager.sceneSaved += scene => { if (GameObject.Find(RootName) != null) foreach (var g in _hidden) if (g != null) g.SetActive(false); };
            // Mở Unity lên: Scene tự hiện map Đảo bay (map chính) thay cho bản đồ hầm ngục dựng sẵn — mỗi phiên Unity một lần
            EditorApplication.delayCall += AutoShowOnOpen;
        }

        const string AutoKey = "RMM_AutoSkyShown";

        static void AutoShowOnOpen()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (SessionState.GetBool(AutoKey, false)) return;
            SessionState.SetBool(AutoKey, true);
            if (GameObject.Find(RootName) != null || !SkyBuilder.Available) return;
            if (Object.FindAnyObjectByType<SkyMapScene>(FindObjectsInactive.Include) != null) return; // đã có map Đảo bay thật trong Scene
            if (Object.FindAnyObjectByType<MapLayout>() == null) return; // chỉ ở Scene game (có bản đồ dựng sẵn)
            Show(true);
        }

        [MenuItem("Rune Math Mage/Xem map trong Scene/Đảo bay", priority = 30)]
        public static void ShowSky() => Show(true);

        [MenuItem("Rune Math Mage/Xem map trong Scene/Học viện", priority = 31)]
        public static void ShowAcademy() => Show(false);

        public const string BakedName = "BanDo_DaoBay";

        /// <summary>
        /// Dựng Đảo bay thành object THẬT trong Scene (lưu được bằng Cmd+S, sửa tay được, chơi xong vẫn còn).
        /// Bản đồ hầm ngục dựng sẵn bị tắt hẳn (lưu tắt). Khi chơi map Đảo bay, game dùng chính map này.
        /// Chạy lại lệnh = dựng mới từ đầu (mất những chỗ đã sửa tay ở bản cũ).
        /// </summary>
        [MenuItem("Rune Math Mage/Dựng Đảo bay vào Scene (lưu được)", priority = 29)]
        public static void BakeSky()
        {
            if (!SkyBuilder.Available) { EditorUtility.DisplayDialog("Đảo bay", "Chưa có model. Chạy: Rune Math Mage → Cài đặt asset map Đảo bay.", "OK"); return; }
            if (!Application.isBatchMode && Object.FindAnyObjectByType<SkyMapScene>(FindObjectsInactive.Include) != null &&
                !EditorUtility.DisplayDialog("Đảo bay", "Scene đã có map Đảo bay. Dựng lại từ đầu sẽ MẤT những chỗ bạn đã sửa tay. Tiếp tục?", "Dựng lại", "Huỷ")) return;
            Clear();
            foreach (var old in Object.FindObjectsByType<SkyMapScene>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(old.gameObject);
            foreach (var ml in Object.FindObjectsByType<MapLayout>(FindObjectsInactive.Include, FindObjectsSortMode.None)) ml.gameObject.SetActive(false);
            var root = new GameObject(BakedName);
            SkyBuilder.Build(root.transform, WorldController.BossThemes(GameConfig.CreateBosses(4, 20)));
            foreach (var dome in root.GetComponentsInChildren<SkyDome>(true)) Object.DestroyImmediate(dome.gameObject);
            var sms = root.AddComponent<SkyMapScene>();
            SkyBuilder.SnapshotRoute(sms.route, sms.kinds);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
            Selection.activeGameObject = root;
            Debug.Log("[MapScenePreview] Đã dựng Đảo bay vào Scene (" + sms.route.Count + " điểm đường đi). Nhớ Cmd+S để lưu.");
        }

        /// <summary>Dòng lệnh: mở SampleScene, dựng Đảo bay vào Scene rồi lưu.</summary>
        public static void BakeFromCommandLine()
        {
            try
            {
                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
                BakeSky();
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                EditorApplication.Exit(0);
            }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        [MenuItem("Rune Math Mage/Xem map trong Scene/Xoá bản xem trước", priority = 32)]
        public static void Clear()
        {
            var old = GameObject.Find(RootName);
            while (old != null) { Object.DestroyImmediate(old); old = GameObject.Find(RootName); }
            foreach (var g in _hidden) if (g != null) g.SetActive(true);
            _hidden.Clear();
            // sau khi Unity biên dịch lại, danh sách trên bị mất: bật lại mọi bản đồ dựng sẵn đang bị ẩn
            foreach (var ml in Object.FindObjectsByType<MapLayout>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!ml.gameObject.activeSelf) ml.gameObject.SetActive(true);
        }

        static void Show(bool sky)
        {
            Clear();
            if (sky && !SkyBuilder.Available)
            {
                EditorUtility.DisplayDialog("Đảo bay", "Chưa có model SkyKit / Quaternius trong Resources.\nChạy: Rune Math Mage → Cài đặt asset map Đảo bay.", "OK");
                return;
            }
            foreach (var ml in Object.FindObjectsByType<MapLayout>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (ml.gameObject.activeSelf) { ml.gameObject.SetActive(false); _hidden.Add(ml.gameObject); }
            var root = new GameObject(RootName);
            var themes = WorldController.BossThemes(GameConfig.CreateBosses(4, 20));
            var layout = sky ? SkyBuilder.Build(root.transform, themes) : FairyBuilder.Build(root.transform, themes);
            // Vòm trời chỉ đi theo camera lúc chơi; trong Scene view nó sẽ thành quả cầu che cảnh → bỏ
            foreach (var dome in root.GetComponentsInChildren<SkyDome>(true)) Object.DestroyImmediate(dome.gameObject);
            // Đánh dấu chỗ boss đứng (khối màu) để dễ hình dung trận đấu
            for (int i = 0; i < layout.arenas.Count; i++)
            {
                var a = layout.arenas[i];
                var mark = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                mark.name = $"Boss{i + 1}_vi_tri";
                mark.transform.SetParent(root.transform, false);
                mark.transform.position = a.bossSpot + Vector3.up * 1.5f;
                mark.transform.localScale = new Vector3(1.6f, 1.5f, 1.6f);
                Object.DestroyImmediate(mark.GetComponent<Collider>());
                var mr = mark.GetComponent<MeshRenderer>();
                mr.sharedMaterial = WorldKit.Lit(a.theme);
            }
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.DontSave;
            // Đưa Scene view tới góc toàn cảnh
            var sv = SceneView.lastActiveSceneView;
            if (sv != null)
            {
                var start = layout.spawn;
                var end = layout.arenas.Count > 0 ? layout.arenas[layout.arenas.Count - 1].bossSpot : start + Vector3.forward * 100f;
                var mid = (start + end) * 0.5f;
                sv.LookAt(mid, Quaternion.Euler(35f, -25f, 0f), (end - start).magnitude * 0.75f);
                sv.Repaint();
            }
            Selection.activeGameObject = root;
            Debug.Log($"[MapScenePreview] Đã dựng {(sky ? "Đảo bay" : "Học viện")} vào Scene (không lưu, tự xoá khi bấm Play).");
        }
    }
}
