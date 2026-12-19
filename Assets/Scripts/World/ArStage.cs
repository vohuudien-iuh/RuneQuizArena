using System.Collections;
using System.Collections.Generic;
using RuneMathMage.UI;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace RuneMathMage.World
{
    /// <summary>
    /// Chế độ AR (ARCore): quét mặt phẳng thật, chạm để đặt đấu trường, pháp sư và boss hiện ra trên mặt bàn.
    ///
    /// Mẹo chính: KHÔNG thu nhỏ thế giới game (toàn bộ code trận đấu vẫn dùng toạ độ mét cũ),
    /// mà phóng to XR Origin lên <see cref="Scale"/> lần → mọi thứ trong game trông nhỏ đi bấy nhiêu lần.
    /// Mỗi khung, Origin được dời sao cho "tâm trận đấu" (giữa pháp sư và boss) luôn nằm đúng điểm đã chạm.
    /// </summary>
    public class ArStage : MonoBehaviour
    {
        // Thế giới game trông nhỏ đi Scale lần. Pháp sư cao ~1,8 m trong game → Nhỏ 7 cm, Vừa 11 cm, Lớn 18 cm, Rất lớn 30 cm
        static readonly float[] Scales = { 24f, 16f, 10f, 6f };
        static readonly string[] ScaleNames = { "Nhỏ", "Vừa", "Lớn", "Rất lớn (sàn nhà)" };
        const float MinScale = 4f, MaxScale = 40f;

        public Camera Camera { get; private set; }
        public bool Placed { get; private set; }
        public float Scale => _scale;
        float _scale = 16f;     // mặc định "Vừa"
        float _pinchPrev;

        WorldController _world;
        XROrigin _origin;
        ARSession _session;
        ARPlaneManager _planes;
        ARRaycastManager _raycaster;
        ARPointCloudManager _points;
        ARAnchorManager _anchors;
        ARAnchor _anchor;          // anchor ARCore gắn vào mặt phẳng thật nơi đặt đấu trường
        Text _status;              // dòng trạng thái ARCore (đang theo dõi, số mặt phẳng, diện tích)
        float _logT;
        GameObject _sessionGo;
        Camera _oldMain;
        InputAction _posAction, _rotAction;
        bool _oldMainEnabled;

        // Điểm neo trong toạ độ phiên AR (mét thật) — không đổi khi Origin bị dời/phóng to
        Vector3 _anchorPos;
        Quaternion _anchorRot = Quaternion.identity;
        Vector3 _heading = Vector3.forward;

        // UI
        RectTransform _ui;
        Text _prompt;
        Image _promptBg;
        Button _resetBtn, _sizeBtn;
        Transform _reticle;
        SpriteRenderer _reticleGlow;
        bool _hasAim;
        Pose _aim;
        // Thứ tự ưu tiên khi dò điểm đặt: trong vùng mặt phẳng đã quét → mở rộng vô hạn theo mặt phẳng đó
        // CHỈ nhận điểm nằm TRONG vùng mặt phẳng ARCore đã quét được (không kéo dài vô hạn) → không thể đặt vào chỗ chưa nhận diện
        const TrackableType AimType = TrackableType.PlaneWithinPolygon;
        /// <summary>Mặt phẳng phải rộng tối thiểu chừng này (m²) mới cho đặt đấu trường.</summary>
        const float MinPlaneArea = 0.04f;

        readonly List<ARRaycastHit> _hits = new List<ARRaycastHit>();
        readonly Dictionary<Renderer, bool> _hiddenAll = new Dictionary<Renderer, bool>();
        readonly List<Dictionary<Renderer, bool>> _bossHidden = new List<Dictionary<Renderer, bool>>();
        static Material _planeMat;

        /// <summary>Kiểm tra máy có hỗ trợ ARCore không (gọi ở sảnh trước khi bật chế độ AR).</summary>
        public static IEnumerator CheckSupport(System.Action<bool> done)
        {
            if (ARSession.state == ARSessionState.None || ARSession.state == ARSessionState.CheckingAvailability)
                yield return ARSession.CheckAvailability();
            done(ARSession.state != ARSessionState.Unsupported);
        }

        public static ArStage Create(WorldController world, RectTransform uiParent)
        {
            var go = new GameObject("RMM_AR");
            var stage = go.AddComponent<ArStage>();
            stage.Build(world, uiParent);
            return stage;
        }

        void Build(WorldController world, RectTransform uiParent)
        {
            _world = world;

            // Camera cũ của Scene nhường chỗ (bỏ tag để Camera.main trỏ sang camera AR)
            _oldMain = Camera.main;
            if (_oldMain != null)
            {
                _oldMainEnabled = _oldMain.enabled;
                _oldMain.enabled = false;
                _oldMain.tag = "Untagged";
            }

            // --- AR Session ---
            _sessionGo = new GameObject("AR Session");
            _sessionGo.SetActive(false);
            _sessionGo.transform.SetParent(transform, false);
            _session = _sessionGo.AddComponent<ARSession>();
            _session.attemptUpdate = true; // máy chưa có "Google Play Services for AR" sẽ được hỏi cài
            _sessionGo.AddComponent<ARInputManager>();

            // --- XR Origin + camera AR ---
            var originGo = new GameObject("XR Origin");
            originGo.SetActive(false);
            originGo.transform.SetParent(transform, false);
            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(originGo.transform, false);
            var camGo = new GameObject("AR Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(offset.transform, false);
            Camera = camGo.AddComponent<Camera>();
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = Color.black;
            Camera.nearClipPlane = 0.2f;
            Camera.farClipPlane = 400f;
            var camMgr = camGo.AddComponent<ARCameraManager>();
            camMgr.autoFocusRequested = true; // lấy nét tự động: mặt bàn gần rõ nét → ARCore bắt điểm đặc trưng nhanh hơn
            camGo.AddComponent<ARCameraBackground>();
            var pose = camGo.AddComponent<TrackedPoseDriver>();
            var posAction = new InputAction("ArCamPos", InputActionType.PassThrough, "<HandheldARInputDevice>/devicePosition", expectedControlType: "Vector3");
            posAction.AddBinding("<XRHMD>/centerEyePosition");
            var rotAction = new InputAction("ArCamRot", InputActionType.PassThrough, "<HandheldARInputDevice>/deviceRotation", expectedControlType: "Quaternion");
            rotAction.AddBinding("<XRHMD>/centerEyeRotation");
            pose.positionInput = new InputActionProperty(posAction);
            pose.rotationInput = new InputActionProperty(rotAction);
            posAction.Enable();
            rotAction.Enable();
            _posAction = posAction; _rotAction = rotAction;

            _origin = originGo.AddComponent<XROrigin>();
            _origin.Camera = Camera;
            _origin.CameraFloorOffsetObject = offset;
            _origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.NotSpecified;
            _planes = originGo.AddComponent<ARPlaneManager>();
            _planes.requestedDetectionMode = PlaneDetectionMode.Horizontal;
            // Mẫu mặt phẳng dựng sẵn (cách chuẩn của AR Foundation): lưới + viền luôn nở theo đúng vùng ARCore nhận diện
            _planes.planePrefab = PlaneTemplate(transform);
            _planes.trackablesChanged.AddListener(OnPlanesChanged);
            _raycaster = originGo.AddComponent<ARRaycastManager>();
            // Point Cloud (như bài trên lớp): chấm sáng ở các điểm đặc trưng ARCore đang nhận ra → người chơi biết đang quét đúng
            _points = originGo.AddComponent<ARPointCloudManager>();
            _points.trackablesChanged.AddListener(OnPointsChanged);
            _anchors = originGo.AddComponent<ARAnchorManager>();

            originGo.transform.localScale = Vector3.one * Scale;
            originGo.SetActive(true);
            _sessionGo.SetActive(true);

            BuildReticle();
            BuildArenaVisuals();
            BuildUi(uiParent);
            HideAll(true);
            HideMap(); // bản đồ dựng sẵn trong Scene không nằm dưới World → phải ẩn riêng ngay từ đầu
        }

        // ---------------- Hiển thị ----------------
        void BuildReticle()
        {
            // Vòng ngắm: bám theo mặt phẳng ở giữa màn hình, chạm bất kỳ đâu để đặt đấu trường tại đây
            _reticle = new GameObject("AR_Reticle").transform;
            _reticle.SetParent(transform, false);
            _reticleGlow = WorldKit.Sprite("Ring", _reticle, UIKit.Ring, Vector3.zero, 1f, new Color(1f, 0.85f, 0.35f, 0.95f), 10, true);
            WorldKit.Sprite("Dot", _reticle, UIKit.Circle, Vector3.zero, 0.25f, new Color(1f, 0.85f, 0.35f, 0.9f), 11, true);
            _reticle.gameObject.SetActive(false);
        }

        void BuildUi(RectTransform parent)
        {
            _ui = UIKit.Node("ArUi", parent).GetComponent<RectTransform>();
            UIKit.Stretch(_ui);

            _promptBg = UIKit.Panel(_ui, "ArPrompt", new Color(0.06f, 0.07f, 0.13f, 0.82f));
            UIKit.Place(_promptBg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 160f), new Vector2(1100f, 120f));
            _promptBg.raycastTarget = false;
            _prompt = UIKit.Label(_promptBg.transform, "", 34, Palette.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(_prompt.rectTransform, 20, 20, 10, 10);
            _prompt.raycastTarget = false;

            _status = UIKit.Label(_ui, "", 20, new Color(0.75f, 1f, 0.85f), TextAnchor.UpperRight, FontStyle.Bold);
            UIKit.Place(_status.rectTransform, new Vector2(1f, 1f), new Vector2(-40f, -130f), new Vector2(620f, 60f), new Vector2(1f, 1f));
            _status.raycastTarget = false;
            _status.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.85f);

            _resetBtn = UIKit.Button(_ui, "Đặt lại đấu trường", ResetPlacement, new Color(0.12f, 0.45f, 0.42f, 0.92f), 18);
            UIKit.Place((RectTransform)_resetBtn.transform, new Vector2(0f, 0f), new Vector2(34, 120), new Vector2(230, 40), new Vector2(0f, 0f));
            _sizeBtn = UIKit.Button(_ui, "", CycleSize, new Color(0.12f, 0.45f, 0.42f, 0.92f), 18);
            UIKit.Place((RectTransform)_sizeBtn.transform, new Vector2(0f, 0f), new Vector2(34, 168), new Vector2(340, 40), new Vector2(0f, 0f));
            RefreshButtons();
        }

        void RefreshButtons()
        {
            _resetBtn.gameObject.SetActive(Placed);
            _sizeBtn.gameObject.SetActive(Placed);
            UIKit.SetButtonText(_sizeBtn, "Cỡ: " + ScaleNames[NearestPreset()] + " · chụm 2 ngón");
        }

        void SetPrompt(string text)
        {
            // chống chớp: lời nhắc mới phải giữ ~0,5 s mới thay (trừ khi ẩn/hiện lần đầu)
            if (text != _promptWant) { _promptWant = text; _promptSince = Time.time; }
            bool apply = _promptShown == null || text == null || Time.time - _promptSince > 0.5f;
            if (!apply || text == _promptShown) return;
            _promptShown = text;
            _promptBg.gameObject.SetActive(!string.IsNullOrEmpty(text));
            _prompt.text = text;
        }

        /// <summary>Ẩn/hiện mọi thứ của thế giới game (trước khi đặt đấu trường thì không hiện gì).</summary>
        void HideAll(bool hide)
        {
            if (hide)
            {
                foreach (var r in _world.GetComponentsInChildren<Renderer>(true))
                    if (!r.transform.IsChildOf(transform) && !_hiddenAll.ContainsKey(r)) { _hiddenAll[r] = r.enabled; r.enabled = false; }
            }
            else
            {
                foreach (var kv in _hiddenAll) if (kv.Key != null) kv.Key.enabled = kv.Value;
                _hiddenAll.Clear();
                HideMap();
            }
        }

        // ---------------- Đấu trường trên bàn thật ----------------
        /// <summary>
        /// Điểm đặt (vòng vàng) = giữa pháp sư và boss: pháp sư đứng phía gần camera (to, nhìn qua vai),
        /// boss phía xa. Khi chạm quá gần chân, đấu trường tự lùi ra để pháp sư không rơi xuống dưới máy.
        /// </summary>
        public const float FocusAhead = 4.3f;
        /// <summary>Khoảng pháp sư → tâm vòng phép (≈ giữa pháp sư và boss khi đánh).</summary>
        const float CircleAhead = 4.3f;
        const float MinMageDistance = 0.3f;
        Transform _circle, _mageShadow, _bossShadow;
        bool[] _bossShown;

        /// <summary>Bản đồ hầm ngục ẩn hẳn trong AR: chỉ giữ nhân vật, hiệu ứng và khung cảnh thật.</summary>
        void HideMap()
        {
            var root = _world.Layout.root;
            if (root == null) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) { if (!_mapOrig.ContainsKey(r)) _mapOrig[r] = r.enabled; r.enabled = false; }
            foreach (var l in root.GetComponentsInChildren<Light>(true)) { if (!_mapOrig.ContainsKey(l)) _mapOrig[l] = l.enabled; l.enabled = false; }
        }

        // Trạng thái gốc của bản đồ (bản đồ dựng sẵn trong Scene còn dùng lại ở ván thường sau)
        readonly Dictionary<Component, bool> _mapOrig = new Dictionary<Component, bool>();

        void RestoreMap()
        {
            foreach (var kv in _mapOrig)
            {
                if (kv.Key is Renderer r && r != null) r.enabled = kv.Value;
                else if (kv.Key is Light l && l != null) l.enabled = kv.Value;
            }
            _mapOrig.Clear();
        }

        void BuildArenaVisuals()
        {
            // Vòng phép mỏng, trong suốt: đủ thấy "đấu trường" mà không che mặt bàn thật
            _circle = new GameObject("AR_Circle").transform;
            _circle.SetParent(transform, false);
            WorldKit.Sprite("Ring", _circle, UIKit.Ring, new Vector3(0f, 0.02f, 0f), 4.8f, new Color(0.55f, 0.85f, 1f, 0.35f), -19, true);
            WorldKit.Sprite("Inner", _circle, UIKit.Ring, new Vector3(0f, 0.02f, 0f), 1.6f, new Color(1f, 0.85f, 0.45f, 0.22f), -19, true);
            // Bóng mờ dưới chân: nhân vật trông như đứng thật trên mặt bàn
            _mageShadow = WorldKit.Sprite("MageShadow", transform, UIKit.Circle, Vector3.zero, 1.3f, new Color(0f, 0f, 0f, 0.4f), -18, true).transform;
            _bossShadow = WorldKit.Sprite("BossShadow", transform, UIKit.Circle, Vector3.zero, 2.5f, new Color(0f, 0f, 0f, 0.4f), -18, true).transform;
            _circle.gameObject.SetActive(false);
            _mageShadow.gameObject.SetActive(false);
            _bossShadow.gameObject.SetActive(false);
        }

        void SetArenaVisuals(bool on)
        {
            _circle.gameObject.SetActive(on);
            _mageShadow.gameObject.SetActive(on);
            _bossShadow.gameObject.SetActive(false);
        }

        /// <summary>
        /// Boss chỉ hiện khi trận với nó bắt đầu (trồi lên kèm chùm hạt), không hiện lơ lửng từ xa lúc đang đi.
        /// Trạng thái bật/tắt gốc của từng renderer được cất lại để trả về đúng khi hiện.
        /// </summary>
        void UpdateBosses()
        {
            int n = _world.Bosses.Count;
            if (_bossShown == null || _bossShown.Length != n) { _bossShown = new bool[n]; for (int i = 0; i < n; i++) _bossShown[i] = true; }
            while (_bossHidden.Count < n) _bossHidden.Add(new Dictionary<Renderer, bool>());
            BossActor current = null;
            for (int i = 0; i < n; i++)
            {
                var boss = _world.Bosses[i];
                if (boss == null) continue;
                // Rig.mode = Battle chỉ trong trận (EnterBattle → ExitBattle), không tính lúc giải câu đố cổng/rương
                bool show = i == _world.ActiveArena && _world.Rig != null && _world.Rig.mode == CameraRig.Mode.Battle;
                if (show) current = boss;
                if (show == _bossShown[i]) continue;
                _bossShown[i] = show;
                var saved = _bossHidden[i];
                if (show)
                {
                    foreach (var kv in saved) if (kv.Key != null) kv.Key.enabled = kv.Value;
                    saved.Clear();
                    _world.Burst(boss.CenterPosition, new Color(0.7f, 0.85f, 1f), 70, 6f, 0.35f, 1f); // boss trồi lên
                }
                else
                {
                    foreach (var r in boss.GetComponentsInChildren<Renderer>(true)) { saved[r] = r.enabled; r.enabled = false; }
                }
            }

            var m = _world.Mage.transform.position;
            _mageShadow.position = new Vector3(m.x, m.y + 0.03f, m.z);
            _bossShadow.gameObject.SetActive(current != null);
            if (current != null)
            {
                var b = current.transform.position;
                _bossShadow.position = new Vector3(b.x, b.y + 0.03f, b.z);
                _bossShadow.localScale = Vector3.one * Mathf.Max(1.6f, current.Footprint * 1.1f);
            }
        }

        /// <summary>Tạm hiện riêng pháp sư để chụp chân dung HUD trong lúc đang ẩn chờ đặt đấu trường.</summary>
        public void WithMageVisible(System.Action action)
        {
            var mageRs = _world.Mage.GetComponentsInChildren<Renderer>(true);
            var restore = new List<Renderer>();
            foreach (var r in mageRs)
                if (_hiddenAll.TryGetValue(r, out bool orig) && orig && !r.enabled) { r.enabled = true; restore.Add(r); }
            try { action(); }
            finally { foreach (var r in restore) r.enabled = false; }
        }

        // ---------------- Mặt phẳng ----------------
        void OnPlanesChanged(ARTrackablesChangedEventArgs<ARPlane> args)
        {
            foreach (var plane in args.added) { DecoratePlane(plane); if (Placed) ShowPlane(plane, false); }
        }

        static Material _lineMat;

        static void EnsurePlaneMats()
        {
            if (_planeMat != null) return;
            // Lưới ô vuông ~10 cm phủ lên đúng vùng ARCore đã nhận diện: nhìn là biết máy đang thật sự "thấy" mặt bàn/sàn
            // Mặt phẳng trơn, vàng nhạt trong mờ + viền tối (kiểu mẫu AR Foundation): không có hoạ tiết nên không bị "trượt" khi mặt phẳng nở ra
            _planeMat = new Material(Shader.Find("Sprites/Default")) { name = "RMM_ArPlane", color = new Color(1f, 0.9f, 0.45f, 0.45f) };
            _lineMat = new Material(Shader.Find("Sprites/Default")) { name = "RMM_ArPlaneLine" };
        }

        /// <summary>Mẫu cho ARPlaneManager.planePrefab: đặt dưới một object tắt nên bản mẫu không hiện, bản sao vẫn bật.</summary>
        static GameObject PlaneTemplate(Transform parent)
        {
            EnsurePlaneMats();
            var holder = new GameObject("AR_PlaneTemplateHolder");
            holder.SetActive(false);
            holder.transform.SetParent(parent, false);
            var go = new GameObject("AR_Plane");
            go.transform.SetParent(holder.transform, false);
            go.AddComponent<ARPlane>();
            go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _planeMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            // Không vẽ viền: đường viền LineRenderer luôn quay về camera nên nhìn chéo thành dải đen dày và chớp khi ARCore chỉnh mép
            go.AddComponent<ARPlaneMeshVisualizer>();
            return go;
        }

        static void DecoratePlane(ARPlane plane)
        {
            if (plane.GetComponent<ARPlaneMeshVisualizer>() != null) return;
            EnsurePlaneMats();
            plane.gameObject.AddComponent<MeshFilter>();
            plane.gameObject.AddComponent<MeshRenderer>().sharedMaterial = _planeMat;
            // Không vẽ viền: đường viền LineRenderer luôn quay về camera nên nhìn chéo thành dải đen dày và chớp khi ARCore chỉnh mép
            plane.gameObject.AddComponent<ARPlaneMeshVisualizer>();
        }

        static Texture2D GridTexture()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "RMM_ArGrid" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    bool edge = x < 3 || y < 3;
                    bool dot = (x - 32) * (x - 32) + (y - 32) * (y - 32) < 9;
                    px[y * n + x] = edge ? new Color32(255, 255, 255, 235) : dot ? new Color32(255, 230, 120, 220) : new Color32(70, 190, 255, 115);
                }
            tex.SetPixels32(px); tex.Apply(true);
            return tex;
        }

        /// <summary>Số mặt phẳng đang theo dõi và tổng diện tích (m²) — hiển thị cho người chơi/giáo viên thấy ARCore đang nhận diện thật.</summary>
        (int count, float area) PlaneStats()
        {
            int c = 0; float a = 0f;
            foreach (var p in _planes.trackables)
            {
                if (p.trackingState != TrackingState.Tracking || p.subsumedBy != null) continue;
                c++; a += p.size.x * p.size.y;
            }
            return (c, a);
        }

        void SetPlanesVisible(bool visible)
        {
            _planes.enabled = visible; // đặt xong thì ngừng dò để đỡ tốn pin
            foreach (var p in _planes.trackables) ShowPlane(p, visible);
            _points.enabled = visible;
            foreach (var pc in _points.trackables)
                foreach (var r in pc.GetComponents<Renderer>()) r.enabled = visible;
        }

        /// <summary>Bật/tắt hẳn lưới một mặt phẳng (tắt cả ARPlaneMeshVisualizer, nếu không nó tự bật lại renderer).</summary>
        static void ShowPlane(ARPlane p, bool on)
        {
            if (p.TryGetComponent<ARPlaneMeshVisualizer>(out var viz)) viz.enabled = on;
            foreach (var r in p.GetComponents<Renderer>()) r.enabled = on;
        }

        /// <summary>Lúc đang quét: chỉ vẽ mặt phẳng ARCore còn theo dõi được (mặt phẳng đã mất dấu / bị gộp thì ẩn lưới cũ).</summary>
        void RefreshPlaneVisibility()
        {
            foreach (var p in _planes.trackables)
            {
                bool ok = p.trackingState == TrackingState.Tracking && p.subsumedBy == null;
                if (ok) _planeLost.Remove(p);
                else if (!_planeLost.ContainsKey(p)) _planeLost[p] = Time.time;
                // chống chớp: chỉ ẩn khi mất dấu liên tục > 0,6 s; gộp vào mặt khác thì ẩn ngay
                bool on = ok || (p.subsumedBy == null && Time.time - _planeLost[p] < 0.6f);
                if (p.TryGetComponent<MeshRenderer>(out var mr) && mr.enabled != on) ShowPlane(p, on);
            }
        }

        void OnPointsChanged(ARTrackablesChangedEventArgs<ARPointCloud> args)
        {
            foreach (var cloud in args.added) DecoratePointCloud(cloud);
        }

        static void DecoratePointCloud(ARPointCloud cloud)
        {
            if (cloud.GetComponent<ARPointCloudParticleVisualizer>() != null) return;
            var ps = cloud.gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startSize = 0.02f;                           // ~2 cm thật (nhân theo tỉ lệ của Origin)
            main.startColor = new Color(1f, 0.9f, 0.45f, 0.9f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 2000;
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var pr = cloud.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = WorldKit.ParticleMat;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            cloud.gameObject.AddComponent<ARPointCloudParticleVisualizer>();
        }

        // ---------------- Đặt / đặt lại ----------------
        void ResetPlacement()
        {
            Placed = false;
            if (_anchor != null) { Destroy(_anchor.gameObject); _anchor = null; }
            SetArenaVisuals(false);
            HideAll(true);
            SetPlanesVisible(true);
            RefreshButtons();
        }

        int NearestPreset()
        {
            int best = 0;
            for (int i = 1; i < Scales.Length; i++)
                if (Mathf.Abs(Mathf.Log(Scales[i] / _scale)) < Mathf.Abs(Mathf.Log(Scales[best] / _scale))) best = i;
            return best;
        }

        void CycleSize()
        {
            _scale = Scales[(NearestPreset() + 1) % Scales.Length];
            RefreshButtons();
        }

        /// <summary>Chụm/mở 2 ngón tay để thu nhỏ/phóng to đấu trường (như các app AR).</summary>
        void HandlePinch()
        {
            var ts = Touchscreen.current;
            if (ts == null) { _pinchPrev = 0f; return; }
            int n = 0; Vector2 a = default, b = default;
            foreach (var t in ts.touches)
            {
                if (!t.press.isPressed) continue;
                if (n == 0) a = t.position.ReadValue(); else if (n == 1) b = t.position.ReadValue();
                n++;
            }
            if (n < 2 || WorldController.OverUI(a) || WorldController.OverUI(b)) { _pinchPrev = 0f; return; }
            float d = (a - b).magnitude;
            if (_pinchPrev > 1f && d > 1f)
            {
                _scale = Mathf.Clamp(_scale * _pinchPrev / d, MinScale, MaxScale); // mở ngón → Scale giảm → nhân vật to ra
                RefreshButtons();
            }
            _pinchPrev = d;
        }

        /// <summary>Dò mặt phẳng ở giữa màn hình và đặt vòng ngắm lên đó.</summary>
        void UpdateAim()
        {
            bool found = false; Pose pose = default; ARPlane fp = null; int kind = 0;
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            // CHỈ điểm nằm trong vùng mặt phẳng ARCore đã nhận diện (như mẫu chuẩn AR Foundation) → đặt đâu đứng đó, không nhảy
            if (_raycaster.Raycast(center, _hits, AimType))
                foreach (var h in _hits)
                {
                    var plane = _planes.GetPlane(h.trackableId);
                    if (plane == null || plane.trackingState != TrackingState.Tracking || plane.size.x * plane.size.y < MinPlaneArea) continue;
                    pose = h.pose; fp = plane; kind = 0; found = true; break;
                }
            if (found) { _aim = pose; _aimPlane = fp; _aimKind = kind; _aimExact = kind == 0; _aimLostAt = -10f; }
            else if (_aimLostAt < 0f) _aimLostAt = Time.time;
            // Chống chớp: mất dấu ngắn (< AimHold) vẫn giữ vòng ngắm ở chỗ cũ
            _hasAim = found || (_aimLostAt > 0f && Time.time - _aimLostAt < AimHold && _reticleInit);
            if (!found && !_hasAim) { _reticleInit = false; _aimPlane = null; }
            _reticle.gameObject.SetActive(_hasAim);
            if (!_hasAim) return;
            var target = _aim.position + _aim.up * 0.01f * Scale;
            _reticleSmooth = _reticleInit ? Vector3.Lerp(_reticleSmooth, target, 1f - Mathf.Exp(-Time.deltaTime * 18f)) : target;
            _reticleInit = true;
            _reticle.position = _reticleSmooth;
            _reticle.rotation = Quaternion.FromToRotation(Vector3.up, _aim.up); // nằm áp đúng mặt phẳng đã nhận diện
            _reticleGlow.color = _aimKind == 0 ? new Color(0.45f, 1f, 0.55f, 0.95f) : _aimKind == 1 ? new Color(1f, 0.85f, 0.35f, 0.95f) : new Color(0.45f, 0.85f, 1f, 0.95f);
            // Vòng ngắm rộng ~12 cm thật (thế giới đang bị phóng to Scale lần) và nhịp nhẹ cho dễ thấy
            float pulse = 1f + 0.08f * Mathf.Sin(Time.time * 5f);
            _reticle.localScale = Vector3.one * (0.12f * Scale / 2.56f) * pulse;
        }

        ARPlane _aimPlane;
        bool _aimExact;
        int _aimKind;               // 0 = trong lưới, 1 = gần lưới, 2 = độ sâu (Depth)
        float _aimLostAt = -10f;    // chống chớp: mất dấu một chút vẫn giữ vòng ngắm
        Vector3 _reticleSmooth; bool _reticleInit;
        const float AimHold = 0.35f;
        readonly Dictionary<ARPlane, float> _planeLost = new Dictionary<ARPlane, float>();
        string _promptWant, _promptShown; float _promptSince;
        /// <summary>Cho đặt cách mép vùng mặt phẳng đã quét tối đa chừng này (m thật).</summary>
        const float NearPlane = 0.6f;

        void UpdatePlaneLines()
        {
            // Độ dày viền tính bằng đơn vị thế giới: ~5 mm thật
            foreach (var p in _planes.trackables)
                if (p.TryGetComponent<LineRenderer>(out var line)) line.widthMultiplier = 0.004f * Scale;
        }

        void TryPlace()
        {
            var pointer = Pointer.current;
            if (!_hasAim || pointer == null || !pointer.press.wasPressedThisFrame) return;
            if (WorldController.OverUI(pointer.position.ReadValue())) return;

            var hit = _aim;
            var t = _origin.transform;
            // Đổi về toạ độ phiên AR (không phụ thuộc Origin đang bị dời/phóng to)
            _anchorPos = t.InverseTransformPoint(hit.position);
            var fwd = t.InverseTransformDirection(Camera.transform.forward);
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            // Nhìn thẳng từ sau lưng pháp sư về phía boss (như góc máy chế độ thường)
            _anchorRot = Quaternion.LookRotation(fwd, Vector3.up);
            // Pháp sư (lệch FocusAhead về phía camera) phải nằm trước camera ít nhất MinMageDistance mét thật
            var camLocal = t.InverseTransformPoint(Camera.transform.position);
            var mageLocal = _anchorPos - fwd * (FocusAhead / Scale);
            var toMage = mageLocal - camLocal; toMage.y = 0f;
            float along = Vector3.Dot(toMage, fwd);
            if (along < MinMageDistance) _anchorPos += fwd * (MinMageDistance - along);

            // Anchor ARCore gắn vào mặt phẳng: ARCore tự hiệu chỉnh vị trí khi hiểu thêm về căn phòng → đấu trường không trôi
            if (_anchor != null) Destroy(_anchor.gameObject);
            if (_aimPlane != null) _anchor = _anchors.AttachAnchor(_aimPlane, new Pose(hit.position, Quaternion.identity));
            else
            {
                // điểm đo bằng Depth (chưa có mặt phẳng): anchor tự do tại điểm đó
                var ag = new GameObject("AR_Anchor");
                ag.transform.SetParent(_origin.TrackablesParent, false);
                ag.transform.SetPositionAndRotation(hit.position, Quaternion.identity);
                _anchor = ag.AddComponent<ARAnchor>();
            }
            Debug.Log($"[AR] Đặt đấu trường ({(_aimKind == 0 ? "trong lưới" : _aimKind == 1 ? "gần lưới" : "Depth")}) trên mặt phẳng {(_aimPlane != null ? _aimPlane.trackableId.ToString() : "-")} " +
                      $"({(_aimPlane != null ? _aimPlane.size.x.ToString("0.00") + "×" + _aimPlane.size.y.ToString("0.00") : "?")} m), anchor={(_anchor != null ? "OK" : "không")}");

            Placed = true;
            _reticle.gameObject.SetActive(false);
            _heading = _world.ArHeading;
            HideAll(false);
            SetArenaVisuals(true);
            SetPlanesVisible(false);
            RefreshButtons();
        }

        void Update()
        {
            if (ARSession.state == ARSessionState.Unsupported) { SetPrompt("Máy này không hỗ trợ AR (ARCore). Hãy tắt chế độ AR trong Cài đặt."); return; }
            if (ARSession.state == ARSessionState.Installing || ARSession.state == ARSessionState.NeedsInstall) { SetPrompt("Đang cài Dịch vụ Google Play cho AR..."); return; }

            var (pc, pa) = PlaneStats();
            bool tracking = ARSession.state == ARSessionState.SessionTracking;
            _status.text = tracking
                ? $"ARCore: đang theo dõi · {pc} mặt phẳng · {pa:0.00} m²" + (Placed ? (_anchor != null ? " · đã neo" : "") : "")
                : $"ARCore: {ARSession.state} ({ARSession.notTrackingReason})";
            if ((_logT -= Time.deltaTime) <= 0f)
            {
                _logT = 2f;
                var sb = new System.Text.StringBuilder();
                foreach (var pl in _planes.trackables)
                {
                    var mf = pl.GetComponent<MeshFilter>(); var mr = pl.GetComponent<MeshRenderer>();
                    sb.Append($" [{pl.size.x:0.00}x{pl.size.y:0.00} {pl.trackingState} sub={(pl.subsumedBy != null)} verts={(mf != null && mf.sharedMesh != null ? mf.sharedMesh.vertexCount : -1)} vis={(mr != null && mr.enabled)}]");
                }
                Debug.Log($"[AR] state={ARSession.state} reason={ARSession.notTrackingReason} planes={pc} area={pa:0.00}m² aim={_hasAim}{(_hasAim ? (_aimKind == 0 ? "(lưới)" : _aimKind == 1 ? "(gần lưới)" : "(Depth)") : "")} placed={Placed}{sb}");
            }
            if (!tracking && ARSession.state != ARSessionState.SessionInitializing)
            {
                SetPrompt(ARSession.notTrackingReason == NotTrackingReason.InsufficientLight ? "Phòng quá tối, hãy bật đèn"
                        : ARSession.notTrackingReason == NotTrackingReason.ExcessiveMotion ? "Di chuyển máy chậm lại"
                        : "Đang khởi động camera AR...");
                if (!Placed) _reticle.gameObject.SetActive(false);
                return;
            }

            if (!Placed)
            {
                RefreshPlaneVisibility();
                UpdatePlaneLines();
                UpdateAim();
                SetPrompt(_hasAim
                    ? "Đã nhận diện mặt phẳng! Chạm màn hình để đặt đấu trường vào vòng ngắm"
                    : pc > 0
                        ? "Hướng vòng ngắm vào vùng lưới (mặt phẳng đã nhận diện)\n<size=24>Quét thêm để vùng lưới rộng ra</size>"
                        : "Quét chậm mặt bàn/sàn nhà, nghiêng máy xuống một chút\n<size=24>Chấm vàng = điểm ARCore nhận ra; lưới xanh hiện ra = đã tìm thấy mặt phẳng</size>");
                TryPlace();
                return;
            }
            SetPrompt(null);
            HandlePinch();
            UpdateBosses();
        }

        void LateUpdate()
        {
            if (!Placed || _world == null) return;
            // Pháp sư đứng yên tại chỗ đã đặt: tâm trận = pháp sư + hướng nhìn × FocusAhead (không trượt theo nữa).
            // Hướng nhìn xoay mượt (đổi khúc đường / quay về phía boss) → thế giới xoay quanh pháp sư, pháp sư vẫn quay lưng về camera.
            var want = _world.ArHeading;
            _heading = Vector3.Slerp(_heading, want, 1f - Mathf.Exp(-Time.deltaTime * 3f));
            _heading.y = 0f;
            _heading = _heading.sqrMagnitude > 1e-4f ? _heading.normalized : Vector3.forward;
            var mage = _world.Mage.transform.position;
            var focus = mage + _heading * FocusAhead;

            // Origin = Pose(tâm trận, hướng nhìn) × nghịch đảo(Pose neo × tỉ lệ): điểm neo trùng tâm, hướng neo trùng hướng nhìn
            var t = _origin.transform;
            // ARCore hiệu chỉnh anchor → cập nhật điểm neo theo anchor (toạ độ phiên AR, đổi trước khi dời Origin khung này)
            if (_anchor != null && _anchor.trackingState == TrackingState.Tracking)
                _anchorPos = Vector3.Lerp(_anchorPos, t.InverseTransformPoint(_anchor.transform.position), 1f - Mathf.Exp(-Time.deltaTime * 2f)); // hiệu chỉnh mượt, không giật
            float s = Scale;
            var rot = Quaternion.LookRotation(_heading, Vector3.up) * Quaternion.Inverse(_anchorRot);
            t.localScale = Vector3.one * s;
            t.rotation = rot;
            t.position = focus - rot * (_anchorPos * s);
            _circle.position = new Vector3(focus.x, mage.y, focus.z);
            _circle.rotation = Quaternion.LookRotation(_heading, Vector3.up);
        }

        void OnDestroy()
        {
            if (_ui != null) Destroy(_ui.gameObject);
            RestoreMap();
            _posAction?.Dispose();
            _rotAction?.Dispose();
            if (_oldMain != null)
            {
                _oldMain.tag = "MainCamera";
                _oldMain.enabled = _oldMainEnabled;
            }
        }
    }
}
