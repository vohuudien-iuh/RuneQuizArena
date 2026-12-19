using System.Collections.Generic;
using System.IO;
using System.Reflection;
using RuneMathMage.Core;
using RuneMathMage.Data;
using RuneMathMage.Room;
using UnityEditor;
using UnityEngine;

namespace RuneMathMage.EditorTools
{
    /// <summary>
    /// Chụp thử toàn bộ luồng Phòng học (bản giả lập) trong Play mode: sảnh, thư viện đề, phòng giáo viên (chờ / đang chơi / kết thúc),
    /// màn nhập mã, phòng chờ học sinh, đếm ngược, sau trận. Ảnh lưu ở Logs/RoomPreview.
    /// Dòng lệnh (KHÔNG chạy khi Editor đang mở chính project này): -executeMethod RuneMathMage.EditorTools.RoomUiPreview.RunFromCommandLine
    /// </summary>
    [InitializeOnLoad]
    public static class RoomUiPreview
    {
        const string OutDir = "Logs/RoomPreview", Flag = "rmm_room_preview";
        static float _wait;
        static int _step;
        static double _last;
        static readonly List<System.Action> Steps = new List<System.Action>();

        static RoomUiPreview()
        {
            if (!SessionState.GetBool(Flag, false)) return;
            EditorApplication.update += Tick;
        }

        [MenuItem("Rune Math Mage/Chụp thử giao diện Phòng học", priority = 61)]
        public static void Run()
        {
            if (Directory.Exists(OutDir)) Directory.Delete(OutDir, true);
            Directory.CreateDirectory(OutDir);
            SessionState.SetBool(Flag, true);
            StashRooms(true);
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            EditorApplication.EnterPlaymode();
        }

        public static void RunFromCommandLine() => Run();

        static GameApp App => GameApp.Instance;

        static string RoomsFile => Path.Combine(Application.persistentDataPath, "class_rooms.json");

        /// <summary>Cất danh sách phòng thật của máy sang bên cạnh để ảnh chụp bắt đầu từ trạng thái trống; xong thì trả lại.</summary>
        static void StashRooms(bool stash)
        {
            string bak = RoomsFile + ".preview_bak";
            if (stash) { if (File.Exists(RoomsFile)) File.Copy(RoomsFile, bak, true); if (File.Exists(RoomsFile)) File.Delete(RoomsFile); }
            else { if (File.Exists(RoomsFile)) File.Delete(RoomsFile); if (File.Exists(bak)) File.Move(bak, RoomsFile); }
        }

        static void Build()
        {
            Steps.Clear();
            void Do(System.Action a, float waitAfter) { Steps.Add(() => { a(); _wait = waitAfter; }); }
            void Shot(string name) => Steps.Add(() => { Capture(name); _wait = 0.2f; });
            var root = (RectTransform)App.UIRoot;
            QuestionSet bankSet = null;
            RoomInfo live = null, assign = null;

            Do(FixCanvas, 4f);   // giữ khung vẽ đúng 1920×1080 suốt lượt chụp (batchmode mặc định 640×480 làm bố cục lệch)
            Shot("01_sanh");
            Do(() => App.ShowRoomHub(), 1f);
            Shot("02_phong_hoc");
            Do(() => ServerDialog.Open(App, root, null), 0.6f);
            Shot("02b_chon_may_chu");
            Do(() => { var o = root.Find("ServerOverlay"); if (o != null) Object.DestroyImmediate(o.gameObject); }, 0.3f);
            Do(() => { MyRoomsScreen.FromRoomHub = true; App.ShowMyRooms(); }, 1f);
            Shot("03_phong_cua_toi_trong");
            Do(() => NewRoomFlow.Begin(App, root), 0.8f);
            Shot("04_tao_phong_buoc1");
            object picker = null;
            Do(() =>
            {
                Object.Destroy(root.Find("NewRoomPicker")?.gameObject);
                picker = new BankPicker(root, s => { bankSet = s; App.ShowRoomEditor(s, EditorMode.NewRoom); });
            }, 0.8f);
            Shot("04b_ngan_hang_4_o");
            Do(() =>
            {
                Debug.Log("[RoomUiPreview] canvas rect " + root.rect + " screen " + Screen.width + "x" + Screen.height);
                var drops = root.Find("BankPicker").GetComponentsInChildren<UnityEngine.UI.Button>();
                int k = 0;
                foreach (var d in drops) if (d.name == "Dropdown" && ++k == 3) { d.onClick.Invoke(); break; }
            }, 0.8f);
            Shot("04c_so_xuong_chuong");
            Do(() =>
            {
                var list = root.Find("DropdownList");
                var opts = list.GetComponentsInChildren<UnityEngine.UI.Button>();
                foreach (var o in opts)
                {
                    if (o.name != "Option") continue;
                    bool hit = false;
                    foreach (var t in o.GetComponentsInChildren<UnityEngine.UI.Text>()) hit |= t.text.StartsWith("Chủ đề 2");
                    if (hit) { o.onClick.Invoke(); break; }
                }
            }, 0.8f);
            Shot("04d_da_chon_chuong");
            Do(() => Call(picker, "Pick"), 1f);
            Shot("05_soan_cau_hoi");
            Do(() => App.ShowRoomEditor(null, EditorMode.NewRoom), 1f);
            Do(() => Call(Current(), "Submit"), 1f);
            Shot("05b_soan_moi_bao_loi");
            Do(() => App.ShowRoomSetup(bankSet), 1f);
            Shot("06_cai_dat_truc_tiep");
            Do(() =>
            {
                var last = (RoomSettings)typeof(RoomSetupScreen).GetField("Last", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
                last.kind = RoomKind.Assignment; Call(Current(), "Rebuild");
            }, 1f);
            Shot("06b_cai_dat_giao_bai");
            Do(() => App.Rooms.Create(bankSet, new RoomSettings { title = "Toán 3A · Ôn chủ đề 1", teacher = "Cô Lan", kind = RoomKind.Live, bossCount = 3 },
                (r, e) => { live = r; App.ShowRoomDetail(r, RoomTab.Overview, "Đã tạo phòng. Mã phòng: " + r.CodeSpaced); }), 1.5f);
            Shot("07_chi_tiet_moi_tao");
            Do(() => { }, 13f);
            Shot("08_cho_hoc_sinh");
            Do(() => App.Rooms.StartMatch(), 20f);
            Shot("09_dang_thi_dau");
            Do(() => App.Rooms.EndMatch(), 1.2f);
            Shot("10_ket_thuc_van");
            Do(() => App.ShowRoomDetail(live, RoomTab.Ranking), 1f);
            Shot("11_tab_bang_xep_hang");
            Do(() => App.ShowRoomDetail(live, RoomTab.Stats), 1f);
            Shot("12_tab_thong_ke");
            Do(() => App.ShowRoomDetail(live, RoomTab.Questions), 1f);
            Shot("13_tab_cau_hoi");
            Do(() => App.Rooms.Create(bankSet, new RoomSettings { title = "Bài về nhà · Toán 3", teacher = "Cô Lan", kind = RoomKind.Assignment, days = 3, attemptLimit = 3 },
                (r, e) => { assign = r; App.ShowRoomDetail(r, RoomTab.Overview); }), 24f);
            Shot("14_giao_bai_dang_mo");
            Do(() => App.ShowMyRooms(), 1f);
            Shot("15_danh_sach_phong");
            Do(() => { App.Rooms.CloseRoom(assign); App.ShowRoomDetail(assign, RoomTab.Overview); }, 1f);
            Shot("16_phong_da_dong");
            Do(() => { App.Rooms.StopHosting(); App.ShowJoinRoom(); }, 1f);
            Shot("17_hs_nhap_ma");
            Do(() => App.Rooms.Join(MockRoomService.AssignCode, "Bảo", e => App.ShowWaitRoom()), 2.5f);
            Shot("18_hs_bai_giao");
            Do(() => App.Rooms.BeginAttempt(), 5f);
            Shot("19_hs_lam_bai");
            Do(() => App.ShowMenu(), 1.5f);   // bỏ giữa chừng → về phòng
            Shot("20_hs_sau_lam_bai");
            Do(() => { App.Rooms.Leave(); App.Rooms.Join(MockRoomService.DemoCode, "Bảo", e => App.ShowWaitRoom()); }, 4f);
            Shot("21_hs_cho_truc_tiep");
            Do(() => { App.Rooms.Leave(); App.ShowMenu(); }, 0.5f);
        }

        static object Current() => typeof(GameApp).GetField("_current", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(App);

        static void Set(object o, string field, object v) =>
            o.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(o, v);

        static void Call(object o, string method, params object[] args) =>
            o.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public).Invoke(o, args);

        static void Tick()
        {
            if (!EditorApplication.isPlaying || App == null) { _last = EditorApplication.timeSinceStartup; return; }
            if (Steps.Count == 0) { Build(); _step = 0; _wait = 0f; }
            double now = EditorApplication.timeSinceStartup;
            _wait -= (float)(now - _last); _last = now;
            if (_wait > 0f) return;
            if (_step >= Steps.Count)
            {
                SessionState.SetBool(Flag, false);
                EditorApplication.update -= Tick;
                StashRooms(false);
                Debug.Log("[RoomUiPreview] Xong " + Directory.GetFiles(OutDir).Length + " ảnh");
                EditorApplication.Exit(0);
                return;
            }
            try { Steps[_step++](); }
            catch (System.Exception e) { Debug.LogException(e); Capture($"LOI_{_step:00}"); }
        }

        static Camera _cam;

        static void FixCanvas()
        {
            var canvas = App.UIRoot.GetComponent<Canvas>();
            _cam = new GameObject("PreviewCam").AddComponent<Camera>();
            _cam.transform.position = new Vector3(0f, -20000f, 0f);   // tránh cảnh 3D chen vào ảnh, chỉ chụp giao diện
            _cam.farClipPlane = 10f;
            _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0.1f, 0.12f, 0.2f);
            _cam.targetTexture = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = _cam; canvas.planeDistance = 1f;
        }

        static void Capture(string name)
        {
            if (_cam != null)
            {
                var c = App.UIRoot.GetComponent<Canvas>();
                if (c.worldCamera != _cam) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = _cam; c.planeDistance = 1f; }
                Canvas.ForceUpdateCanvases();
                _cam.Render();
                var prev0 = RenderTexture.active; RenderTexture.active = _cam.targetTexture;
                var t0 = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                t0.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); t0.Apply();
                RenderTexture.active = prev0;
                File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), t0.EncodeToPNG());
                Object.DestroyImmediate(t0);
                return;
            }
            var canvas = App.UIRoot.GetComponent<Canvas>();
            var cam = new GameObject("CapCam").AddComponent<Camera>();
            cam.transform.position = new Vector3(0f, -20000f, 0f);   // tránh cảnh 3D chen vào ảnh, chỉ chụp giao diện
            cam.farClipPlane = 10f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.1f, 0.12f, 0.2f);
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var mode = canvas.renderMode;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            canvas.renderMode = mode; canvas.worldCamera = null;
            cam.targetTexture = null; rt.Release(); Object.Destroy(cam.gameObject);
        }
    }
}
