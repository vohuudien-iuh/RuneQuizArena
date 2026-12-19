using System.Collections.Generic;
using RuneMathMage.Art;
using RuneMathMage.Data;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RuneMathMage.World
{
    /// <summary>
    /// Sân khấu 3D của sảnh. Dựng ở một góc khuất của thế giới (layer riêng), quay bằng camera riêng ra RenderTexture.
    /// - environment = true: cả đại sảnh bằng bộ dungeon CC0 (sàn, tường, cổng vòm, cột, đuốc, cờ, bếp lửa, pha lê),
    ///   ánh sáng + sương + hậu kỳ giống trong trận. Dùng làm nền toàn màn hình của trang chủ.
    /// - environment = false: chỉ nhân vật trên nền trong suốt.
    /// Cũng dùng để chụp ảnh chân dung cho thẻ chọn nhân vật.
    /// </summary>
    public class CharacterStage
    {
        const int Layer = 30;
        static readonly Vector3 Origin = new Vector3(0f, -500f, 0f);
        const float ModelHeight = 2f;

        // Khung hình: camera nhìn thẳng vào nhân vật; ảnh được dời bằng ma trận chiếu để nhân vật nằm ở khoảng trống
        // giữa cột nút trái và bảng phải (-185 px trên 1920 px). Khi ẩn nhân vật, camera lùi ra nhìn cả sảnh và cổng.
        static readonly Vector3 CamCharacter = new Vector3(0f, 1.5f, 7.2f), LookCharacter = new Vector3(0f, 1.2f, 0f);
        static readonly Vector3 CamWide = new Vector3(0f, 2.1f, 8.6f), LookWide = new Vector3(0f, 2.3f, -4f);
        const float ShiftCharacter = 185f / 960f; // dời theo trục ngang, đơn vị NDC

        // Lòng cổng vòm (đo theo ảnh chụp mảnh Arch của bộ dungeon, scale 1.05 × 1.15)
        const float PortalZ = -9.35f, PortalWidth = 3.3f, PortalCenterY = 2.05f;

        readonly GameObject _root;
        readonly Camera _cam;
        readonly RenderTexture _rt;
        readonly Transform _turntable, _circle;
        readonly bool _environment;
        GameObject _model;
        Volume _volume;
        float _t, _focus = 1f;

        // Xoay bằng tay (bấm giữ rồi kéo) + động tác đặc trưng khi đứng yên một lúc
        const float SpecialEvery = 10f;
        const float DefaultYaw = -15f;   // quay sang phải màn hình một chút: model đứng hơi nghiêng, góc này nhìn chính diện
        CharacterDef _def;
        ClipPlayer _player;
        ParticleSystem _burst;
        float _yaw = DefaultYaw, _yawVel, _nextSpecial, _burstAt = -1f;
        bool _dragging, _inSpecial;

        // Thiết lập ánh sáng toàn cục được đổi khi có sảnh 3D, trả lại khi huỷ
        Color _savedAmbient, _savedFog;
        AmbientMode _savedAmbientMode;
        bool _savedFogOn;
        float _savedFogDensity;
        FogMode _savedFogMode;

        public Texture Texture => _rt;
        /// <summary>Vị trí chân và đỉnh đầu nhân vật trên ảnh vẽ ra (0..1), để đặt ảnh nhân vật đúng lên bục của ảnh nền.</summary>
        public Vector3 FeetViewport => _cam.WorldToViewportPoint(Origin);
        public Vector3 HeadViewport => _cam.WorldToViewportPoint(Origin + Vector3.up * (ModelHeight + 0.2f));
        /// <summary>1 = đang xem nhân vật, 0 = nhân vật ẩn, camera nhìn cả sảnh.</summary>
        public bool ShowCharacter { get; set; } = true;

        /// <summary>
        /// environment: dựng cả đại sảnh 3D. backdrop: chỉ vẽ nhân vật trên nền trong suốt (không bệ, không sảnh)
        /// để đặt chồng lên ảnh nền 2D của sảnh.
        /// </summary>
        public CharacterStage(int width, int height, bool environment = false, bool backdrop = false)
        {
            _environment = environment && !backdrop;
            environment = _environment;
            _root = new GameObject("RMM_CharacterStage");
            _root.transform.position = Origin;
            _rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { name = "CharacterStageRT", antiAliasing = 4 };
            _cam = NewCamera(_root.transform, _rt, environment);

            var pedestalTop = environment ? 0.32f : 0f;
            if (!backdrop) BuildPedestal(pedestalTop);
            _circle = _root.transform.Find("Circle");
            _turntable = new GameObject("Turntable").transform;
            _turntable.SetParent(_root.transform, false);
            _turntable.localPosition = new Vector3(0f, pedestalTop, 0f);

            if (environment)
            {
                BuildHall();
                SetupAtmosphere();
                PlaceCamera(1f);
            }
            else if (backdrop)
            {
                // Nhìn ngang tầm ngực, hơi từ trên xuống như người xem đứng trước bục; ánh sáng ban ngày hợp ảnh nền trời xanh
                _cam.transform.position = Origin + new Vector3(0f, 1.6f, 8.6f);
                _cam.transform.LookAt(Origin + new Vector3(0f, 1.05f, 0f));
                _cam.fieldOfView = 22f;
                AddLight(new Vector3(2.2f, 3.6f, 3.4f), new Color(1f, 0.97f, 0.9f), 24f, 14f);
                AddLight(new Vector3(-2.8f, 1.8f, 2.6f), new Color(0.75f, 0.85f, 1f), 15f, 12f);
                AddLight(new Vector3(0f, 1.2f, 4.2f), new Color(1f, 0.95f, 0.9f), 10f, 10f);   // đèn chính diện làm sáng mặt
                AddLight(new Vector3(0f, 2.8f, -2.6f), new Color(0.75f, 0.85f, 1f), 12f, 12f);
            }
            else
            {
                _cam.transform.position = Origin + new Vector3(0f, 1.5f, 8.6f);
                _cam.transform.LookAt(Origin + new Vector3(0f, 0.86f, 0f));
                _cam.fieldOfView = 24f;
                AddLight(new Vector3(1.8f, 3.2f, 3.2f), new Color(1f, 0.96f, 0.88f), 13f, 12f);
                AddLight(new Vector3(-2.6f, 1.6f, 2.6f), new Color(0.72f, 0.82f, 1f), 7f, 12f);
                AddLight(new Vector3(0f, 2.6f, -2.4f), new Color(1f, 0.85f, 0.6f), 6f, 12f);
            }
            SetLayer(_root);
        }

        public void Show(CharacterDef def)
        {
            if (_model != null) Object.Destroy(_model.transform.parent.gameObject);
            _model = SpawnCharacter(def, _turntable);
            if (_model == null) return;
            var anim = _model.GetComponentInChildren<Animator>();
            if (anim == null) anim = _model.AddComponent<Animator>();
            var player = _model.AddComponent<ClipPlayer>();
            player.Init(anim, def.modelPath);
            player.Play(def.idle, 0f);
            CharacterFx.Attach(_model, def);
            SetLayer(_model);                    // hạt hiệu ứng vừa thêm cũng vào layer sân khấu
            _def = def; _player = player; _inSpecial = false; _burstAt = -1f;
            _yaw = DefaultYaw; _yawVel = 0f;   // đổi nhân vật: quay lại nhìn chính diện
            _nextSpecial = _t + SpecialEvery;
            // Hoả Long: tia lửa bắn ra lúc ngọn lửa bùng lên
            // Đạo cụ trên tay (lửa Hoả Long, bông tuyết Băng Tâm, quả cầu Hắc Đế): tia sáng màu đặc trưng bắn ra lúc phồng to;
            // gậy liền thân (Mộc Linh, Nhật Ly): đốm sáng bung từ đầu gậy
            _burst = null;
            var fire = ModelKit.FindDeep(_model.transform, "Fire");
            var tip = ModelKit.FindDeep(_model.transform, "StaffTip");
            if (fire != null && fire.name == "Fire")
                _burst = WorldKit.Particles("FireBurst", fire, Vector3.zero, new ParticleSpec
                {
                    color = def.accent, colorB = Color.Lerp(def.accent, Color.white, 0.55f), burst = 46, lifetime = 0.9f, speed = 2.4f,
                    size = 0.16f, gravity = -0.25f, shape = ParticleSystemShapeType.Sphere, radius = 0.12f, loop = false, worldSpace = true
                });
            else if (tip != null)   // gậy liền thân (Mộc Linh, Nhật Ly): đốm sáng màu đặc trưng của nhân vật bung từ đầu gậy
                _burst = WorldKit.Particles("TipBurst", tip, Vector3.zero, new ParticleSpec
                {
                    color = def.accent, colorB = Color.Lerp(def.accent, Color.white, 0.6f), burst = 40, lifetime = 1.2f, speed = 1.8f,
                    size = 0.14f, gravity = 0.15f, shape = ParticleSystemShapeType.Sphere, radius = 0.15f, loop = false, worldSpace = true
                });
            if (_burst != null) SetLayer(_burst.gameObject);
        }

        public float Yaw => _yaw;

        /// <summary>Bấm giữ rồi kéo ngang để xoay nhân vật (kiểu sảnh Free Fire); thả tay thì trôi chậm dần rồi đứng yên.</summary>
        public void BeginDrag() { _dragging = true; _yawVel = 0f; }

        public void Drag(float degrees, float dt)
        {
            _yaw += degrees;
            if (dt > 0f) _yawVel = Mathf.Lerp(_yawVel, degrees / dt, 0.5f);
        }

        public void EndDrag()
        {
            _dragging = false;
            _yawVel = Mathf.Clamp(_yawVel, -600f, 600f);
            _nextSpecial = Mathf.Max(_nextSpecial, _t + 4f);   // vừa xoay xong thì chờ thêm rồi mới làm động tác
        }

        void TickSpecial()
        {
            if (_player == null || _def == null) return;
            if (_burstAt > 0f && _t >= _burstAt) { _burstAt = -1f; if (_burst != null) _burst.Play(); }
            if (_inSpecial || _dragging || _t < _nextSpecial || (_model != null && !_model.activeInHierarchy)) return;
            var def = _def; var player = _player;
            _inSpecial = player.Play(def.Special, 0.15f, false, 1f, () =>
            {
                _inSpecial = false;
                _nextSpecial = _t + SpecialEvery;
                if (player != null && _player == player) player.Play(def.idle, 0.3f);
            }, true);
            if (_inSpecial) _burstAt = _t + 0.85f;     // khung 20/24 giây: lúc lửa bùng to
            else _nextSpecial = _t + SpecialEvery;
        }

        /// <summary>Gọi mỗi khung: xoay theo tay kéo, động tác đặc trưng, chuyển khung hình, rồi vẽ ra RenderTexture.</summary>
        public void Tick(float dt)
        {
            _t += dt;
            // Không tự xoay: chỉ xoay khi người chơi kéo; thả tay thì trôi theo đà rồi dừng
            if (!_dragging)
            {
                _yaw += _yawVel * dt;
                _yawVel *= Mathf.Exp(-5f * dt);
                if (Mathf.Abs(_yawVel) < 1f) _yawVel = 0f;
            }
            _turntable.localRotation = Quaternion.Euler(0f, _yaw, 0f);
            TickSpecial();
            if (_circle != null) _circle.localRotation = Quaternion.Euler(90f, _t * 28f, 0f);
            if (_environment)
            {
                _focus = Mathf.MoveTowards(_focus, ShowCharacter ? 1f : 0f, dt * 2.2f);
                PlaceCamera(Mathf.SmoothStep(0f, 1f, _focus));
                if (_model != null) _model.SetActive(_focus > 0.35f);
            }
            _cam.Render();
        }

        void PlaceCamera(float k)
        {
            // Trôi nhẹ để sảnh có cảm giác sống
            var sway = new Vector3(Mathf.Sin(_t * 0.23f) * 0.06f, Mathf.Sin(_t * 0.31f) * 0.03f, 0f);
            _cam.transform.position = Origin + Vector3.Lerp(CamWide, CamCharacter, k) + sway;
            _cam.transform.LookAt(Origin + Vector3.Lerp(LookWide, LookCharacter, k));
            _cam.fieldOfView = Mathf.Lerp(36f, 30f, k);
            var proj = Matrix4x4.Perspective(_cam.fieldOfView, (float)_rt.width / _rt.height, _cam.nearClipPlane, _cam.farClipPlane);
            proj[0, 2] = ShiftCharacter * k; // điểm camera nhìn vào hiện lệch trái một đoạn ShiftCharacter
            _cam.projectionMatrix = proj;
        }

        /// <summary>Đặt ngay khung hình theo ShowCharacter, không chuyển cảnh.</summary>
        public void SnapFocus()
        {
            _focus = ShowCharacter ? 1f : 0f;
            if (_environment) PlaceCamera(_focus);
        }

        public void Dispose()
        {
            if (_environment)
            {
                RenderSettings.ambientMode = _savedAmbientMode; RenderSettings.ambientLight = _savedAmbient;
                RenderSettings.fog = _savedFogOn; RenderSettings.fogColor = _savedFog;
                RenderSettings.fogDensity = _savedFogDensity; RenderSettings.fogMode = _savedFogMode;
            }
            if (_volume != null && _volume.profile != null) Object.Destroy(_volume.profile);
            Object.Destroy(_root);
            _rt.Release();
            Object.Destroy(_rt);
        }

        // ---------------------------- Đại sảnh ----------------------------
        void BuildPedestal(float top)
        {
            var root = _root.transform;
            var stone = WorldKit.Lit(new Color(0.62f, 0.6f, 0.68f), ArtLibrary.StoneTiles(), new Vector2(1, 1), smoothness: 0.35f);
            var dark = WorldKit.Lit(new Color(0.18f, 0.16f, 0.22f), smoothness: 0.5f, metallic: 0.4f);
            var glow = WorldKit.Lit(Color.black, emission: new Color(1f, 0.72f, 0.3f) * 1.6f);
            if (_environment)
            {
                // Bệ hai tầng bằng đá, viền đồng phát sáng nhẹ
                WorldKit.Prim(PrimitiveType.Cylinder, "PedestalBase", root, new Vector3(0f, 0.08f, 0f), new Vector3(3.1f, 0.08f, 3.1f), dark, false);
                WorldKit.Prim(PrimitiveType.Cylinder, "Pedestal", root, new Vector3(0f, 0.22f, 0f), new Vector3(2.5f, 0.1f, 2.5f), stone, false);
                WorldKit.Prim(PrimitiveType.Cylinder, "PedestalGlow", root, new Vector3(0f, 0.17f, 0f), new Vector3(2.58f, 0.012f, 2.58f), glow, false);
            }
            else
            {
                var trim = WorldKit.Lit(new Color(0.95f, 0.72f, 0.28f), emission: new Color(0.3f, 0.18f, 0.03f), smoothness: 0.6f, metallic: 0.5f);
                WorldKit.Prim(PrimitiveType.Cylinder, "Pedestal", root, new Vector3(0f, -0.2f, 0f), new Vector3(2.3f, 0.2f, 2.3f), stone, false);
                WorldKit.Prim(PrimitiveType.Cylinder, "PedestalRim", root, new Vector3(0f, -0.34f, 0f), new Vector3(2.55f, 0.1f, 2.55f), trim, false);
            }
            WorldKit.Sprite("Circle", root, ArtLibrary.ArcaneCircle(), new Vector3(0f, top + 0.02f, 0f), 2.15f, new Color(0.55f, 0.85f, 1f, 0.9f), 1, true);
        }

        void BuildHall()
        {
            var root = _root.transform;
            var rng = new System.Random(7);
            var warm = new Color(1f, 0.62f, 0.25f);
            var arcane = new Color(0.45f, 0.75f, 1f);
            bool kit = DungeonKit.Available;

            // Sàn đá + nền tối bên dưới (che khe giữa các viên gạch)
            WorldKit.Box("FloorBase", root, new Vector3(0f, -0.2f, -4f), new Vector3(30f, 0.2f, 30f), WorldKit.Lit(new Color(0.12f, 0.11f, 0.15f)), false);
            if (kit) DungeonKit.Floor(root, 0f, -3f, 20f, 18f, rng);
            else WorldKit.Box("Floor", root, new Vector3(0f, -0.05f, -3f), new Vector3(20f, 0.1f, 18f), WorldKit.Lit(new Color(0.4f, 0.38f, 0.45f), ArtLibrary.StoneTiles(), new Vector2(5, 5)), false);

            // Tường sau với cổng vòm ở giữa, tường hai bên chếch vào
            if (kit)
            {
                DungeonKit.WallLine(root, new Vector3(-10f, 0f, -9f), new Vector3(10f, 0f, -9f), 4, 10f, 2.1f);
                DungeonKit.Place("Arch", root, new Vector3(0f, 0f, -9f), 0f, new Vector3(1.05f, 1.15f, 1f));
                // Lấp phần tường phía trên vòm (đoạn trống của WallLine cao hết 4 hàng)
                foreach (float x in new[] { -1f, 1f })
                {
                    DungeonKit.Place("Wall_Modular", root, new Vector3(x, 7f, -9f)); // hàng 6–8 m; dưới 6 m đã có khối vòm
                    DungeonKit.Place("WallCover_Modular", root, new Vector3(x, 9f, -9f));
                }
                DungeonKit.WallLine(root, new Vector3(-10f, 0f, 4f), new Vector3(-10f, 0f, -9f), 4);
                DungeonKit.WallLine(root, new Vector3(10f, 0f, -9f), new Vector3(10f, 0f, 4f), 4);
            }
            else
            {
                var wall = WorldKit.Lit(new Color(0.42f, 0.4f, 0.52f), ArtLibrary.Bricks(), new Vector2(6, 2));
                WorldKit.Box("WallBack", root, new Vector3(0f, 3f, -9.4f), new Vector3(20f, 6f, 0.8f), wall, false);
            }

            // Cổng phép trong lòng vòm: lớp sáng hình vòm + hai lớp xoáy quay ngược chiều + vòng ấn chú mờ
            var glowSprite = WorldKit.Sprite("PortalGlow", root, PortalArchSprite(), new Vector3(0f, PortalCenterY, PortalZ), PortalWidth, Color.white, 1);
            var swirlA = WorldKit.Sprite("PortalSwirl", root, PortalSwirlSprite(), new Vector3(0f, PortalCenterY + 0.25f, PortalZ + 0.05f), PortalWidth * 1.05f, new Color(0.55f, 0.85f, 1f, 0.22f), 2);
            swirlA.gameObject.AddComponent<Spin>().degreesPerSecond = -18f;
            var swirlB = WorldKit.Sprite("PortalSwirl2", root, PortalSwirlSprite(), new Vector3(0f, PortalCenterY + 0.25f, PortalZ + 0.1f), PortalWidth * 0.7f, new Color(0.85f, 0.7f, 1f, 0.16f), 3);
            swirlB.gameObject.AddComponent<Spin>().degreesPerSecond = 30f;
            var runes = WorldKit.Sprite("PortalRunes", root, ArtLibrary.ArcaneCircle(), new Vector3(0f, PortalCenterY + 0.25f, PortalZ + 0.15f), PortalWidth * 0.82f, new Color(1f, 0.88f, 0.6f, 0.22f), 4);
            runes.gameObject.AddComponent<Spin>().degreesPerSecond = 8f;
            _ = glowSprite;
            Lamp(new Vector3(0f, PortalCenterY, PortalZ + 1.4f), arcane, 10f, 10f);
            WorldKit.Particles("PortalMotes", root, new Vector3(0f, PortalCenterY + 0.2f, PortalZ + 0.3f), new ParticleSpec
            {
                color = arcane, colorB = Color.white, rate = 22, lifetime = 2.6f, speed = 0.3f, size = 0.06f,
                shape = ParticleSystemShapeType.Circle, radius = PortalWidth * 0.45f, angle = 0f, euler = Vector3.zero
            });
            BuildMagicWorld(root);

            // Vệt sáng hắt ra sàn trước cổng
            WorldKit.Sprite("PortalSpill", root, ArtLibrary.SoftDot(), new Vector3(0f, 0.03f, PortalZ + 2.2f), 5.5f, new Color(0.4f, 0.7f, 1f, 0.35f), 1, true);

            // Hàng cột hai bên, đuốc trên tường, cờ treo
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 0; k < 3; k++)
                {
                    float z = -6.5f + k * 3.6f;
                    if (kit) DungeonKit.Place(k % 2 == 0 ? "Column" : "Column2", root, new Vector3(side * 6.2f, 0f, z), 0f, new Vector3(1.2f, 1.45f, 1.2f));
                    else WorldKit.Prim(PrimitiveType.Cylinder, "Column", root, new Vector3(side * 6.2f, 3f, z), new Vector3(0.9f, 3f, 0.9f), WorldKit.Lit(new Color(0.4f, 0.38f, 0.48f)), false);
                }
                if (kit)
                {
                    DungeonKit.Place("Banner_wall", root, new Vector3(side * 3.6f, 0.6f, -8.75f), 0f, new Vector3(1.1f, 1.1f, 1f), side < 0 ? new Color(0.35f, 0.45f, 0.95f) : new Color(0.85f, 0.3f, 0.35f));
                    DungeonKit.Place("Torch", root, new Vector3(side * 2.3f, 2.4f, -8.7f));
                }
                Lamp(new Vector3(side * 2.3f, 3.3f, -8.1f), warm, 5f, 7f, true);
                Flame(new Vector3(side * 2.3f, 3.05f, -8.55f), warm);

                // Bếp lửa phía trước, pha lê và đồ đạc ở góc
                Brazier(new Vector3(side * 3.4f, 0f, -2.6f), warm);
                Crystal(new Vector3(side * 7.6f, 0f, -6.8f), side < 0 ? arcane : new Color(0.75f, 0.5f, 1f), 1.3f);
                if (kit)
                {
                    DungeonKit.Place(side < 0 ? "Chest_Gold" : "Chest", root, new Vector3(side * 5.2f, 0f, -7.6f), side * -20f);
                    DungeonKit.Place("Barrel", root, new Vector3(side * 8.2f, 0f, -4.2f), 30f);
                    DungeonKit.Place("Vase", root, new Vector3(side * 4.8f, 0f, -5.2f), 0f);
                    DungeonKit.Place("Crate", root, new Vector3(side * 8.4f, 0f, -2.2f), 15f * side);
                }
            }

            // Ánh sáng chính: đèn trước ấm chiếu nhân vật, đèn ven xanh phía sau tạo viền
            Lamp(new Vector3(1.6f, 3.4f, 3.6f), new Color(1f, 0.93f, 0.82f), 11f, 12f);
            Lamp(new Vector3(-2.4f, 2.2f, 2.4f), new Color(0.7f, 0.8f, 1f), 5f, 10f);
            Lamp(new Vector3(0f, 2.8f, -1.6f), new Color(0.55f, 0.75f, 1f), 7f, 6f);

            // Bụi sáng lơ lửng trong sảnh
            WorldKit.Particles("Dust", root, new Vector3(0f, 2.5f, -3f), new ParticleSpec
            {
                color = new Color(1f, 0.9f, 0.7f, 0.6f), colorB = arcane, rate = 14, lifetime = 7f, speed = 0.12f, size = 0.05f,
                shape = ParticleSystemShapeType.Box, boxSize = new Vector3(14f, 6f, 10f), maxParticles = 160
            });
        }

        /// <summary>
        /// Thế giới phép thuật nhìn qua cổng: bầu trời hoàng hôn tím có cực quang và sao, núi xa có tháp phát sáng,
        /// các đảo đá lơ lửng mang pha lê, bậc đá dẫn ra từ cổng. Đặt sau bức tường nên chỉ thấy qua lòng vòm.
        /// </summary>
        void BuildMagicWorld(Transform root)
        {
            WorldKit.Sprite("MagicSky", root, MagicSkySprite(), new Vector3(0f, 7f, -46f), 44f, Color.white, -10);
            var rock = WorldKit.Lit(new Color(0.32f, 0.3f, 0.42f), ArtLibrary.StoneTiles(), new Vector2(1, 1), smoothness: 0.2f);
            var grass = WorldKit.Lit(new Color(0.3f, 0.75f, 0.6f), emission: new Color(0.02f, 0.12f, 0.1f));
            // Bậc đá nổi dẫn từ cổng ra xa
            for (int i = 0; i < 5; i++)
            {
                float z = -11.5f - i * 2.4f;
                var step = WorldKit.Box("FloatStep", root, new Vector3(Mathf.Sin(i * 1.3f) * 0.6f, 0.1f - i * 0.15f, z), new Vector3(1.8f, 0.35f, 1.4f), rock, false, new Vector3(0f, i * 11f, 0f));
                step.AddComponent<Bob>().Init(0.12f, 0.6f + i * 0.17f);
            }
            // Đảo lơ lửng: khối đá vát + mặt cỏ + pha lê
            var islands = new[]
            {
                (new Vector3(-4.2f, 3.4f, -20f), 1.6f, new Color(0.45f, 0.8f, 1f)),
                (new Vector3(4.6f, 4.6f, -24f), 2f, new Color(0.8f, 0.55f, 1f)),
                (new Vector3(0.8f, 6.8f, -30f), 1.3f, new Color(1f, 0.75f, 0.45f)),
                (new Vector3(-7f, 6f, -32f), 2.4f, new Color(0.45f, 1f, 0.75f)),
            };
            for (int i = 0; i < islands.Length; i++)
            {
                var (pos, size, glow) = islands[i];
                var isl = new GameObject("Island").transform;
                isl.SetParent(root, false);
                isl.localPosition = pos;
                WorldKit.Prim(PrimitiveType.Cylinder, "Top", isl, new Vector3(0f, 0f, 0f), new Vector3(size * 2f, 0.12f, size * 2f), grass, false);
                WorldKit.Prim(PrimitiveType.Cylinder, "Rock", isl, new Vector3(0f, -size * 0.45f, 0f), new Vector3(size * 1.9f, size * 0.42f, size * 1.9f), rock, false);
                WorldKit.Prim(PrimitiveType.Cylinder, "RockTip", isl, new Vector3(0f, -size * 1.15f, 0f), new Vector3(size * 0.9f, size * 0.4f, size * 0.9f), rock, false, new Vector3(0f, 0f, 4f));
                Crystal(isl, new Vector3(size * 0.3f, 0.08f, 0f), glow, size * 0.55f);
                isl.gameObject.AddComponent<Bob>().Init(0.25f, 0.35f + i * 0.13f);
            }
            Lamp(new Vector3(0f, 6f, -18f), new Color(0.6f, 0.5f, 1f), 14f, 30f);
            Lamp(new Vector3(-3f, 3f, -13f), new Color(0.4f, 0.9f, 1f), 6f, 12f);
            WorldKit.Particles("MagicStars", root, new Vector3(0f, 5f, -22f), new ParticleSpec
            {
                color = new Color(1f, 0.95f, 0.8f), colorB = new Color(0.6f, 0.85f, 1f), rate = 16, lifetime = 5f, speed = 0.15f, size = 0.09f,
                shape = ParticleSystemShapeType.Box, boxSize = new Vector3(18f, 16f, 10f), maxParticles = 200
            });
        }

        /// <summary>Tranh nền xa: trời hoàng hôn tím xanh, cực quang, sao, trăng, dãy núi và tháp phát sáng.</summary>
        static Sprite MagicSkySprite()
        {
            if (_magicSky != null) return _magicSky;
            const int w = 1024, h = 512;
            var px = new Color32[w * h];
            var top = new Color(0.06f, 0.05f, 0.22f); var mid = new Color(0.36f, 0.18f, 0.55f); var low = new Color(0.98f, 0.55f, 0.55f); var hor = new Color(1f, 0.82f, 0.6f);
            var rng = new System.Random(3);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w, v = y / (float)h;
                    var c = v > 0.55f ? Color.Lerp(mid, top, (v - 0.55f) / 0.45f) : v > 0.3f ? Color.Lerp(low, mid, (v - 0.3f) / 0.25f) : Color.Lerp(hor, low, v / 0.3f);
                    // Cực quang: dải xanh lơ uốn lượn
                    float band = Mathf.Exp(-Mathf.Pow((v - (0.72f + 0.08f * Mathf.Sin(u * 9f) + 0.04f * Mathf.Sin(u * 23f))) / 0.05f, 2f));
                    c = Color.Lerp(c, new Color(0.35f, 1f, 0.85f), band * 0.55f * (0.6f + 0.4f * Mathf.Sin(u * 40f)));
                    // Trăng
                    float moon = Vector2.Distance(new Vector2(u * 2f, v), new Vector2(1.36f, 0.68f));
                    c = Color.Lerp(c, new Color(1f, 0.97f, 0.9f), Mathf.Clamp01((0.075f - moon) * 60f));
                    c = Color.Lerp(c, new Color(0.9f, 0.85f, 1f), Mathf.Clamp01(0.18f - moon) * 1.6f);
                    // Dãy núi xa (tím) và gần (chàm)
                    float m1 = 0.28f + 0.08f * Mathf.PerlinNoise(u * 6f, 1.3f) + 0.05f * Mathf.Sin(u * 17f);
                    if (v < m1) c = Color.Lerp(new Color(0.38f, 0.25f, 0.5f), new Color(0.6f, 0.42f, 0.6f), v / m1 * 0.6f);
                    float m2 = 0.18f + 0.07f * Mathf.PerlinNoise(u * 9f + 5f, 2.1f);
                    if (v < m2) c = new Color(0.16f, 0.12f, 0.3f);
                    // Tháp pháp sư phát sáng trên núi
                    float tx = Mathf.Abs(u - 0.62f);
                    if (tx < 0.006f && v < m1 + 0.16f && v > m2) c = new Color(0.25f, 0.2f, 0.42f);
                    if (tx < 0.012f && Mathf.Abs(v - (m1 + 0.165f)) < 0.012f) c = new Color(0.6f, 0.95f, 1f);
                    px[y * w + x] = c;
                }
            for (int i = 0; i < 700; i++) // sao
            {
                int x = rng.Next(w), y = h / 2 + rng.Next(h / 2);
                byte b = (byte)rng.Next(150, 256);
                px[y * w + x] = new Color32(b, b, (byte)255, 255);
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "MagicSky" };
            tex.SetPixels32(px);
            tex.Apply();
            return _magicSky = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w);
        }

        void Brazier(Vector3 pos, Color fire)
        {
            var b = new GameObject("Brazier").transform;
            b.SetParent(_root.transform, false);
            b.localPosition = pos;
            if (DungeonKit.Available) DungeonKit.Place("Woodfire", b, Vector3.zero, 0f, new Vector3(1.2f, 1.2f, 1.2f));
            Flame(pos + new Vector3(0f, 0.25f, 0f), fire, 1.6f);
            Lamp(pos + new Vector3(0f, 1.4f, 0f), fire, 4.5f, 7f, true);
        }

        void Flame(Vector3 pos, Color fire, float scale = 1f)
        {
            var core = Color.Lerp(fire, Color.white, 0.5f);
            WorldKit.Particles("Flame", _root.transform, pos, new ParticleSpec
            {
                color = fire, colorB = core, rate = 30 * scale, lifetime = 0.7f, speed = 1f * scale, size = 0.32f * scale,
                shape = ParticleSystemShapeType.Cone, radius = 0.1f * scale, angle = 8f
            });
            WorldKit.Particles("Embers", _root.transform, pos + Vector3.up * 0.2f, new ParticleSpec
            {
                color = core, rate = 4 * scale, lifetime = 2f, speed = 1.2f, size = 0.05f, radius = 0.15f, angle = 25f
            });
        }

        void Crystal(Vector3 pos, Color color, float scale) => Crystal(_root.transform, pos, color, scale);

        void Crystal(Transform parent, Vector3 pos, Color color, float scale)
        {
            var c = new GameObject("Crystals").transform;
            c.SetParent(parent, false);
            c.localPosition = pos;
            var mat = WorldKit.Lit(color * 0.45f, emission: color * 1.3f, smoothness: 0.9f);
            var rng = new System.Random(Mathf.RoundToInt(pos.x * 10f));
            for (int i = 0; i < 5; i++)
            {
                float h = (1f + i * 0.3f) * scale;
                var rot = new Vector3((float)rng.NextDouble() * 36f - 18f, (float)rng.NextDouble() * 90f, (float)rng.NextDouble() * 36f - 18f);
                var off = new Vector3((float)rng.NextDouble() - 0.5f, h / 2f, (float)rng.NextDouble() - 0.5f);
                WorldKit.Box("Shard", c, off, new Vector3(0.32f * scale, h, 0.32f * scale), mat, false, rot);
            }
            var l = WorldKit.PointLight(c, new Vector3(0f, 1.4f * scale, 0.6f), color, 3.5f, 6f);
            l.cullingMask = 1 << Layer; l.shadows = LightShadows.None;
        }

        void SetupAtmosphere()
        {
            _savedAmbientMode = RenderSettings.ambientMode; _savedAmbient = RenderSettings.ambientLight;
            _savedFogOn = RenderSettings.fog; _savedFog = RenderSettings.fogColor;
            _savedFogDensity = RenderSettings.fogDensity; _savedFogMode = RenderSettings.fogMode;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.3f, 0.3f, 0.42f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.09f, 0.09f, 0.17f);
            RenderSettings.fogDensity = 0.028f;

            // Hậu kỳ chỉ áp lên layer của sảnh: bloom cho lửa và phép, tông màu ACES, vignette
            var volGo = new GameObject("LobbyPostFX");
            volGo.transform.SetParent(_root.transform, false);
            _volume = volGo.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 40;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f); bloom.intensity.Override(0.9f); bloom.scatter.Override(0.7f);
            profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.32f); vig.smoothness.Override(0.5f);
            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.55f); color.saturation.Override(12f); color.contrast.Override(8f);
            _volume.profile = profile;
        }

        // ---------------------------- Texture cổng phép ----------------------------
        static Sprite _portalArch, _portalSwirl, _magicSky;

        /// <summary>Lòng cổng hình vòm: tâm trắng xanh, ra mép chuyển chàm, mép mờ dần, có vân xoáy nhẹ.</summary>
        static Sprite PortalArchSprite()
        {
            if (_portalArch != null) return _portalArch;
            const int w = 256, h = 320;
            float cx = w / 2f, top = h - w / 2f;
            var px = new Color32[w * h];
            var deep = new Color(0.08f, 0.1f, 0.42f); var mid = new Color(0.2f, 0.55f, 1f); var core = new Color(0.85f, 0.95f, 1f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    // khoảng cách vào trong mép vòm (dương = bên trong)
                    float edge = fy <= top ? Mathf.Min(cx - Mathf.Abs(fx - cx), fy) : Mathf.Min(w / 2f - Vector2.Distance(new Vector2(fx, fy), new Vector2(cx, top)), fy);
                    if (edge <= 0f) { px[y * w + x] = new Color32(0, 0, 0, 0); continue; }
                    var c = new Vector2(cx, h * 0.55f);
                    float r = Vector2.Distance(new Vector2(fx, fy), c) / (w * 0.62f);
                    float ang = Mathf.Atan2(fy - c.y, fx - c.x);
                    float swirl = 0.5f + 0.5f * Mathf.Sin(ang * 3f + r * 11f);
                    var col = Color.Lerp(core, mid, Mathf.SmoothStep(0f, 0.55f, r));
                    col = Color.Lerp(col, deep, Mathf.SmoothStep(0.45f, 1.05f, r));
                    col = Color.Lerp(col, Color.white, swirl * 0.18f * (1f - r));
                    // Viền sáng đậm, vào trong mờ dần thành màn sương mỏng để thấy thế giới phía sau
                    float rim = Mathf.Exp(-edge / 16f);
                    float a = Mathf.SmoothStep(0f, 6f, edge) * Mathf.Clamp01(rim * 1.1f + 0.1f + swirl * 0.06f);
                    col = Color.Lerp(col, new Color(0.6f, 0.9f, 1f), rim);
                    px[y * w + x] = new Color(col.r, col.g, col.b, a);
                }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "PortalArch" };
            tex.SetPixels32(px);
            tex.Apply();
            return _portalArch = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w);
        }

        /// <summary>Xoáy tròn: các nhánh cong sáng mờ dần ra mép (tô màu bằng SpriteRenderer.color).</summary>
        static Sprite PortalSwirlSprite()
        {
            if (_portalSwirl != null) return _portalSwirl;
            const int s = 256;
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    if (r >= 1f) { px[y * s + x] = new Color32(255, 255, 255, 0); continue; }
                    float ang = Mathf.Atan2(v, u);
                    float arms = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(ang * 4f - Mathf.Log(r + 0.05f) * 5f), 2.5f);
                    float a = arms * Mathf.SmoothStep(1f, 0.35f, r) * Mathf.SmoothStep(0f, 0.12f, r) + Mathf.Exp(-r * r * 30f) * 0.9f;
                    px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "PortalSwirl" };
            tex.SetPixels32(px);
            tex.Apply();
            return _portalSwirl = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
        }

        // ---------------------------- Chân dung ----------------------------
        static readonly Dictionary<string, Texture2D> Portraits = new Dictionary<string, Texture2D>();

        /// <summary>Ảnh chân dung (nền trong suốt) của nhân vật, chụp một lần rồi lưu lại.</summary>
        public static Texture2D Portrait(CharacterDef def, int size = 256)
        {
            if (Portraits.TryGetValue(def.id, out var cached) && cached != null) return cached;
            var root = new GameObject("RMM_PortraitRig");
            root.transform.position = Origin + Vector3.right * 40f;
            var model = SpawnCharacter(def, root.transform);
            if (model == null) { Object.Destroy(root); return null; }

            var head = ModelKit.FindDeep(model.transform, "Head");
            var b = ModelKit.Bounds(model);
            var headPos = head != null ? head.position : new Vector3(b.center.x, b.max.y - b.size.y * 0.2f, b.center.z);
            // Xương "Head" nằm ở cổ; nhân vật chibi đầu to → nhắm vào giữa đầu để thấy trọn đầu + mặt (không cắt tóc / sừng)
            float headTop = Mathf.Min(b.max.y, headPos.y + 0.45f * b.size.y);
            var aim = new Vector3(headPos.x, headPos.y + (headTop - headPos.y) * 0.1f, headPos.z);
            var rt = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32);
            var cam = NewCamera(root.transform, rt, false);
            cam.fieldOfView = 26f;
            cam.transform.position = aim + new Vector3(0.25f, 0.12f, 3f);
            cam.transform.LookAt(aim);
            AddLightAt(root.transform, headPos + new Vector3(0.8f, 1f, 2f), new Color(1f, 0.97f, 0.9f), 9f, 12f);
            AddLightAt(root.transform, headPos + new Vector3(-1.2f, 0.2f, 1.5f), new Color(0.75f, 0.85f, 1f), 4f, 12f);
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false; // sương của sảnh không được phủ lên ảnh chân dung
            cam.Render();
            RenderSettings.fog = fog;

            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Portrait_" + def.id };
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            root.SetActive(false);
            Object.Destroy(root);
            Portraits[def.id] = tex;
            return tex;
        }

        // ---------------------------- Tiện ích ----------------------------
        /// <summary>Nạp model + texture đúng của nhân vật, đặt vào layer riêng của sân khấu.</summary>
        static GameObject SpawnCharacter(CharacterDef def, Transform parent)
        {
            var model = ModelKit.Spawn(def.modelPath, parent, ModelHeight);
            if (model == null) return null;
            ModelKit.EnsureUrpMaterials(model, 0.2f);
            ModelKit.ApplyTexture(model, def.bodyTexture, skipRendererContaining: def.weaponKeyword);
            if (def.weaponKeyword != null) ModelKit.ApplyTexture(model, def.weaponTexture, onlyRendererContaining: def.weaponKeyword);
            SetLayer(model);
            return model;
        }

        static Camera NewCamera(Transform parent, RenderTexture rt, bool scene)
        {
            var go = new GameObject("StageCamera");
            go.transform.SetParent(parent, false);
            var cam = go.AddComponent<Camera>();
            cam.enabled = false;              // tự gọi Render() để chỉ vẽ khi cần
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = scene ? new Color(0.07f, 0.07f, 0.14f, 1f) : new Color(0f, 0f, 0f, 0f);
            cam.cullingMask = 1 << Layer;
            cam.nearClipPlane = 0.1f; cam.farClipPlane = scene ? 60f : 30f;
            cam.allowHDR = scene;
            cam.targetTexture = rt;
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null)
            {
                data.renderPostProcessing = scene;
                data.renderShadows = false;
                data.antialiasing = scene ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None;
            }
            return cam;
        }

        Light Lamp(Vector3 offset, Color c, float intensity, float range, bool flicker = false)
        {
            var l = WorldKit.PointLight(_root.transform, offset, c, intensity, range, flicker);
            l.cullingMask = 1 << Layer;
            l.shadows = LightShadows.None;
            return l;
        }

        void AddLight(Vector3 offset, Color c, float intensity, float range) => AddLightAt(_root.transform, Origin + offset, c, intensity, range);

        static void AddLightAt(Transform parent, Vector3 pos, Color c, float intensity, float range)
        {
            var go = new GameObject("StageLight");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range;
            l.shadows = LightShadows.None;
            l.cullingMask = 1 << Layer;
        }

        static void SetLayer(GameObject go)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
        }
    }

    /// <summary>Phập phồng nhẹ (bong bóng khiên quanh nhân vật).</summary>
    public class Pulse : MonoBehaviour
    {
        float _amp, _speed;
        Vector3 _base;

        public void Init(float amplitude, float speed)
        {
            _amp = amplitude; _speed = speed;
            _base = transform.localScale;
        }

        void Update() => transform.localScale = _base * (1f + Mathf.Sin(Time.time * _speed) * _amp);
    }
}
