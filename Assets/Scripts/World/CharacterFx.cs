using System.Collections.Generic;
using RuneMathMage.Data;
using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>
    /// Hiệu ứng hạt riêng của từng nhân vật, dựng hoàn toàn bằng code (thay cho dải hào quang của model Tripo):
    ///  • Hoả Long: tàn lửa bay lên quanh người + tia lửa bốc từ quả cầu lửa trên tay.
    ///  • Mộc Linh: lá cây bay vòng quanh người như vệ tinh + đốm sáng xanh lá bay lên.
    ///  • Nhật Ly: sao vàng lấp lánh xoay quanh + đốm nắng bay lên.
    ///  • Băng Tâm: tuyết rơi nhẹ quanh người (bông tuyết lớn đã bay vòng bằng AuraOrbit).
    ///  • Hắc Diệt: khói tím bốc lên + tia sét nhỏ lách tách quanh quả cầu.
    /// Hoạ tiết (lá, sao, bông tuyết, khói) vẽ bằng code, không cần file ảnh. Hạt mô phỏng trong không gian của model
    /// (theo nhân vật khi chạy) và co giãn theo tỉ lệ model.
    /// </summary>
    public static class CharacterFx
    {
        public static void Attach(GameObject model, CharacterDef def)
        {
            if (model == null || def == null) return;
            var root = new GameObject("CharacterFx").transform;
            root.SetParent(model.transform, false);
            Transform prop = Find(model.transform, "Fire");
            float h = 2f;   // chiều cao model trong không gian cục bộ (đơn vị Blender sau khi xuất)
            switch (def.id)
            {
                case "hoalong":
                    // vòng lửa xoay dưới chân
                    Disc(root, "FireRing", FlameRing(), new Color(1f, 0.6f, 0.15f, 1f), new Vector3(0, 0.03f, 0), 2.5f, flat: true, spin: 40f, pulse: 0.06f);
                    Disc(root, "FireRingGlow", Dot(), new Color(1f, 0.45f, 0.1f, 0.5f), new Vector3(0, 0.02f, 0), 3.0f, flat: true, spin: 0f, pulse: 0.1f);
                    // lưỡi lửa liếm từ dưới chân lên: vàng → cam → đỏ rồi tắt
                    Emit(root, "FlameTongues", Flame(), new Color(1f, 0.85f, 0.3f), new Color(1f, 0.6f, 0.15f), rate: 30f, life: 1.0f, size: 0.6f,
                         shape: ParticleSystemShapeType.Circle, radius: 0.62f, pos: new Vector3(0, 0.05f, 0), up: 1.05f, noise: 0.25f,
                         over: Grad(new Color(1f, 0.95f, 0.55f), new Color(1f, 0.45f, 0.08f), new Color(0.8f, 0.1f, 0.05f)));
                    Emit(root, "Embers", Dot(), new Color(1f, 0.55f, 0.15f), new Color(1f, 0.85f, 0.3f), rate: 18f, life: 1.8f, size: 0.14f,
                         shape: ParticleSystemShapeType.Circle, radius: 0.45f, pos: new Vector3(0, 0.15f, 0), up: 0.55f, noise: 0.35f);
                    // 3 quả cầu lửa bay vòng quanh người, kéo vệt lửa
                    Orbiters(root, "Fireballs", 3, radius: 0.78f, height: 1.0f, speed: 130f, bob: 0.12f,
                             core: new Color(1f, 0.8f, 0.3f), trail: new Color(1f, 0.45f, 0.08f), size: 0.32f);
                    if (prop != null)
                        Emit(prop, "FireSparks", Star(), new Color(1f, 0.6f, 0.15f), new Color(1f, 0.95f, 0.5f), rate: 12f, life: 0.8f, size: 0.19f,
                             shape: ParticleSystemShapeType.Sphere, radius: 0.08f, pos: Vector3.zero, up: 0.7f, noise: 0.5f);
                    break;
                case "moclinh":
                    Emit(root, "Leaves", Leaf(), new Color(0.45f, 0.85f, 0.3f), new Color(0.75f, 1f, 0.45f), rate: 7f, life: 4.5f, size: 0.28f,
                         shape: ParticleSystemShapeType.Circle, radius: 0.78f, pos: new Vector3(0, 0.5f * h, 0), up: 0.04f, noise: 0.15f,
                         orbit: 0.9f, spin: true, height: 0.55f);
                    Emit(root, "GreenMotes", Dot(), new Color(0.55f, 1f, 0.5f), new Color(0.95f, 1f, 0.7f), rate: 12f, life: 2.2f, size: 0.17f,
                         shape: ParticleSystemShapeType.Circle, radius: 0.5f, pos: new Vector3(0, 0.1f, 0), up: 0.45f, noise: 0.3f);
                    break;
                case "nhatly":
                    // vầng mặt trời toả tia nắng xoay chậm sau đầu
                    Disc(root, "SunHalo", Sunburst(), new Color(1f, 0.88f, 0.4f, 0.8f), new Vector3(0, 0.8f * h, -0.22f), 1.5f, flat: false, spin: -14f, pulse: 0.05f);
                    Disc(root, "SunHaloGlow", Dot(), new Color(1f, 0.95f, 0.6f, 0.35f), new Vector3(0, 0.8f * h, -0.24f), 1.25f, flat: false, spin: 0f, pulse: 0.08f);
                    // vòng nắng dưới chân
                    Disc(root, "SunRing", SunRing(), new Color(1f, 0.88f, 0.35f, 1f), new Vector3(0, 0.03f, 0), 2.4f, flat: true, spin: 25f, pulse: 0.05f);
                    Disc(root, "SunRingGlow", Dot(), new Color(1f, 0.92f, 0.5f, 0.45f), new Vector3(0, 0.02f, 0), 2.8f, flat: true, spin: 0f, pulse: 0.08f);
                    // cột sáng mảnh bốc lên quanh người
                    Emit(root, "LightShafts", Shaft(), new Color(1f, 0.92f, 0.55f, 0.8f), new Color(1f, 1f, 0.85f, 0.7f), rate: 12f, life: 1.6f, size: 1.0f,
                         shape: ParticleSystemShapeType.Circle, radius: 0.55f, pos: new Vector3(0, 0.1f, 0), up: 0.6f, noise: 0.05f);
                    Emit(root, "Sparkles", Star(), new Color(1f, 0.85f, 0.35f), new Color(1f, 1f, 0.8f), rate: 12f, life: 1.6f, size: 0.32f,
                         shape: ParticleSystemShapeType.Sphere, radius: 0.75f, pos: new Vector3(0, 0.5f * h, 0), up: 0.05f, noise: 0.1f,
                         orbit: 0.6f, twinkle: true);
                    // 3 quả cầu ánh sáng bay vòng, kéo vệt lấp lánh
                    Orbiters(root, "LightOrbs", 3, radius: 0.72f, height: 1.15f, speed: -80f, bob: 0.18f,
                             core: new Color(1f, 0.97f, 0.7f), trail: new Color(1f, 0.8f, 0.25f), size: 0.3f);
                    break;
                case "bangtam":
                    Emit(root, "Snow", Snowflake(), new Color(0.75f, 0.9f, 1f), Color.white, rate: 12f, life: 3.5f, size: 0.24f,
                         shape: ParticleSystemShapeType.Circle, radius: 0.7f, pos: new Vector3(0, 1.05f * h, 0), up: -0.28f, noise: 0.2f, spin: true);
                    break;
                case "hacde":
                    Emit(root, "DarkWisps", Wisp(), new Color(0.6f, 0.3f, 1f, 0.85f), new Color(0.85f, 0.6f, 1f, 0.75f), rate: 10f, life: 2.4f, size: 0.42f,
                         shape: ParticleSystemShapeType.Circle, radius: 0.45f, pos: new Vector3(0, 0.1f, 0), up: 0.35f, noise: 0.25f);
                    Emit(root, "VoidMotes", Star(), new Color(0.75f, 0.45f, 1f), new Color(1f, 0.85f, 1f), rate: 8f, life: 1.8f, size: 0.16f,
                         shape: ParticleSystemShapeType.Circle, radius: 0.55f, pos: new Vector3(0, 0.15f, 0), up: 0.45f, noise: 0.3f, twinkle: true);
                    if (prop != null)
                        Emit(prop, "OrbSparks", Star(), new Color(0.75f, 0.45f, 1f), new Color(0.95f, 0.85f, 1f), rate: 14f, life: 0.45f, size: 0.2f,
                             shape: ParticleSystemShapeType.Sphere, radius: 0.1f, pos: Vector3.zero, up: 0f, noise: 1.2f, twinkle: true);
                    break;
            }
        }

        static Transform Find(Transform root, string n)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
            return null;
        }

        static ParticleSystem Emit(Transform parent, string name, Texture2D tex, Color a, Color b, float rate, float life, float size,
            ParticleSystemShapeType shape, float radius, Vector3 pos, float up, float noise,
            float orbit = 0f, bool spin = false, bool twinkle = false, float height = 0f, Gradient over = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);     // vòng tròn phát nằm ngang
            go.layer = parent.gameObject.layer;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.startRotation = spin ? new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f) : new ParticleSystem.MinMaxCurve(0f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 120;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = shape; sh.radius = radius; sh.radiusThickness = shape == ParticleSystemShapeType.Circle ? 0.25f : 1f;
            if (height > 0f && shape == ParticleSystemShapeType.Circle)
            {
                sh.shapeType = ParticleSystemShapeType.ConeVolume; sh.angle = 0f; sh.length = height; sh.radiusThickness = 0.2f;
                sh.position = new Vector3(0, 0, -height * 0.5f);
            }

            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
            // các trục phải cùng kiểu (hai hằng số), nếu không Unity báo lỗi
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f); vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.z = new ParticleSystem.MinMaxCurve(up * 0.7f, up * 1.3f);      // trục Z của hệ hạt = hướng lên của nhân vật
            if (orbit != 0f)
            {
                vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f); vel.orbitalY = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalZ = new ParticleSystem.MinMaxCurve(orbit * 0.8f, orbit * 1.2f);   // bay vòng quanh trục dọc nhân vật
            }
            if (noise > 0f)
            {
                var n = ps.noise; n.enabled = true; n.strength = noise; n.frequency = 0.6f; n.scrollSpeed = 0.3f; n.damping = true;
            }
            if (spin) { var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-2.5f, 2.5f); }

            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = over ?? g;
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = twinkle
                ? new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.25f, 1f), new Keyframe(0.5f, 0.45f),
                                                                         new Keyframe(0.75f, 1f), new Keyframe(1f, 0.1f)))
                : new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1f));

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = WorldKit.SpriteMatFor(tex);
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortingOrder = 28;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        /// <summary>Màu đổi dần theo đời hạt (đầu → giữa → cuối), mờ dần ở hai đầu.</summary>
        static Gradient Grad(Color a, Color b, Color c)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 0.45f), new GradientColorKey(c, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        /// <summary>Tấm hoạ tiết (vòng lửa, vầng mặt trời…) xoay tròn và phập phồng. flat = nằm trên mặt đất.</summary>
        static void Disc(Transform parent, string name, Texture2D tex, Color color, Vector3 pos, float size, bool flat, float spin, float pulse)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.localPosition = pos;
            holder.localRotation = flat ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
            holder.gameObject.layer = parent.gameObject.layer;
            var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
            var sr = WorldKit.Sprite(name + "_Img", holder, sprite, Vector3.zero, size, color, 27);
            sr.gameObject.layer = holder.gameObject.layer;
            var fx = sr.gameObject.AddComponent<FxSpinPulse>();
            fx.degreesPerSecond = spin; fx.pulse = pulse;
        }

        /// <summary>Các quả cầu bay vòng quanh trục dọc nhân vật: lõi sáng (hạt cục bộ) + vệt kéo dài (hạt trong không gian thế giới).</summary>
        static void Orbiters(Transform parent, string name, int count, float radius, float height, float speed, float bob, Color core, Color trail, float size)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = new Vector3(0, height, 0);
            pivot.gameObject.layer = parent.gameObject.layer;
            var orbit = pivot.gameObject.AddComponent<FxOrbit>();
            orbit.degreesPerSecond = speed; orbit.bob = bob;
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count;
                var ball = new GameObject(name + "_" + i).transform;
                ball.SetParent(pivot, false);
                ball.localPosition = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a * 2f) * 0.12f, Mathf.Sin(a) * radius);
                ball.gameObject.layer = pivot.gameObject.layer;
                var c = Emit(ball, "Core", Dot(), core, Color.Lerp(core, Color.white, 0.5f), rate: 30f, life: 0.25f, size: size,
                             shape: ParticleSystemShapeType.Sphere, radius: 0.02f, pos: Vector3.zero, up: 0f, noise: 0f);
                c.transform.localRotation = Quaternion.identity;
                var t = Emit(ball, "Trail", Dot(), trail, Color.Lerp(trail, core, 0.5f), rate: 55f, life: 0.45f, size: size * 0.75f,
                             shape: ParticleSystemShapeType.Sphere, radius: 0.015f, pos: Vector3.zero, up: 0f, noise: 0f);
                var tm = t.main; tm.simulationSpace = ParticleSystemSimulationSpace.World;   // để lại vệt phía sau khi bay
                var sol = t.sizeOverLifetime; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.1f));
            }
        }

        // ------------------------------------------------------------------ hoạ tiết vẽ bằng code
        static readonly Dictionary<string, Texture2D> _tex = new Dictionary<string, Texture2D>();

        static Texture2D Make(string key, System.Func<float, float, float> alpha, System.Func<float, float, float> shade = null)
        {
            if (_tex.TryGetValue(key, out var t) && t != null) return t;
            const int N = 64;
            t = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "Fx_" + key, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                    float a = Mathf.Clamp01(alpha(u, v));
                    float s = shade != null ? Mathf.Clamp01(shade(u, v)) : 1f;
                    px[y * N + x] = new Color(s, s, s, a);
                }
            t.SetPixels32(px); t.Apply();
            _tex[key] = t;
            return t;
        }

        static Texture2D Dot() => Make("dot", (u, v) => { float r = Mathf.Sqrt(u * u + v * v); return Mathf.Clamp01(1.25f - r * 1.6f) * 0.6f + Mathf.Pow(Mathf.Clamp01(1f - r), 0.8f) * 0.55f; });

        /// <summary>Sao 4 cánh lấp lánh: tâm sáng + 2 vệt chéo thon.</summary>
        static Texture2D Star() => Make("star", (u, v) =>
        {
            float r = Mathf.Sqrt(u * u + v * v);
            float core = Mathf.Pow(Mathf.Clamp01(1f - r * 2.2f), 1.5f);
            float rays = Mathf.Max(Mathf.Clamp01(1f - Mathf.Abs(u) * 14f) * Mathf.Clamp01(1f - Mathf.Abs(v)),
                                   Mathf.Clamp01(1f - Mathf.Abs(v) * 14f) * Mathf.Clamp01(1f - Mathf.Abs(u)));
            return Mathf.Max(core, rays * 0.95f);
        });

        /// <summary>Lá: hình thấu kính nhọn hai đầu, gân giữa tối hơn.</summary>
        static Texture2D Leaf() => Make("leaf", (u, v) =>
        {
            float w = 0.42f * Mathf.Pow(Mathf.Clamp01(1f - v * v), 0.85f);
            return Mathf.Clamp01((w - Mathf.Abs(u + 0.08f * v * v)) * 18f) * Mathf.Clamp01((0.98f - Mathf.Abs(v)) * 20f);
        }, (u, v) => Mathf.Abs(u + 0.08f * v * v) < 0.035f ? 0.6f : 0.85f + 0.15f * (1f - Mathf.Abs(u) * 2f));

        /// <summary>Bông tuyết 6 cánh, mỗi cánh có 2 nhánh nhỏ.</summary>
        static Texture2D Snowflake() => Make("snow", (u, v) =>
        {
            float best = 0f;
            for (int k = 0; k < 6; k++)
            {
                float ang = k * Mathf.PI / 3f, c = Mathf.Cos(ang), s = Mathf.Sin(ang);
                float along = u * c + v * s, across = -u * s + v * c;
                if (along < 0f || along > 0.92f) continue;
                float arm = Mathf.Clamp01(1f - Mathf.Abs(across) * 22f);
                float branch = 0f;
                foreach (float at in new[] { 0.45f, 0.68f })
                {
                    float d = along - at;
                    if (d > 0f && d < 0.22f) branch = Mathf.Max(branch, Mathf.Clamp01(1f - Mathf.Abs(Mathf.Abs(across) - d * 0.9f) * 22f));
                }
                best = Mathf.Max(best, Mathf.Max(arm, branch));
            }
            float r = Mathf.Sqrt(u * u + v * v);
            return Mathf.Max(best, Mathf.Clamp01(1f - r * 7f));
        });

        /// <summary>Lưỡi lửa: giọt nước lộn ngược, đáy tròn, đỉnh nhọn.</summary>
        static Texture2D Flame() => Make("flame", (u, v) =>
        {
            float t = (v + 1f) * 0.5f;                                 // 0 đáy → 1 đỉnh
            float w = 0.62f * Mathf.Sqrt(Mathf.Clamp01(1f - t)) * Mathf.Clamp01(t * 4f + 0.35f);
            float edge = Mathf.Clamp01((w - Mathf.Abs(u)) * 7f);
            return edge * Mathf.Clamp01(1.15f - t * 0.6f);
        }, (u, v) => 1f - Mathf.Abs(u) * 0.5f);

        /// <summary>Vòng lửa: vành tròn có các lưỡi lửa nhọn chĩa ra ngoài.</summary>
        static Texture2D FlameRing() => Make("flamering", (u, v) =>
        {
            float r = Mathf.Sqrt(u * u + v * v), ang = Mathf.Atan2(v, u);
            float tongue = 0.14f + 0.12f * Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 6f)), 3f) + 0.04f * Mathf.Sin(ang * 17f);
            float band = Mathf.Clamp01(1f - Mathf.Abs(r - 0.72f) / tongue);
            return Mathf.Pow(band, 1.4f) * Mathf.Clamp01((0.98f - r) * 25f);
        });

        /// <summary>Vầng mặt trời: tâm trống (không che đầu), 16 tia nắng thon dài xen tia ngắn.</summary>
        static Texture2D Sunburst() => Make("sunburst", (u, v) =>
        {
            float r = Mathf.Sqrt(u * u + v * v), ang = Mathf.Atan2(v, u);
            float k = Mathf.Abs(Mathf.Cos(ang * 8f)), k2 = Mathf.Abs(Mathf.Cos(ang * 8f + Mathf.PI / 2f));
            float ray = Mathf.Max(Mathf.Pow(k, 18f) * Mathf.Clamp01((0.98f - r) * 4f), Mathf.Pow(k2, 30f) * Mathf.Clamp01((0.72f - r) * 5f));
            float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.42f) * 22f);
            return Mathf.Max(ray, ring * 0.9f) * Mathf.Clamp01((r - 0.3f) * 8f);
        });

        /// <summary>Vòng nắng dưới chân: hai vành mảnh + chấm sáng đều quanh vành.</summary>
        static Texture2D SunRing() => Make("sunring", (u, v) =>
        {
            float r = Mathf.Sqrt(u * u + v * v), ang = Mathf.Atan2(v, u);
            float rings = Mathf.Max(Mathf.Clamp01(1f - Mathf.Abs(r - 0.84f) * 16f), Mathf.Clamp01(1f - Mathf.Abs(r - 0.6f) * 22f) * 0.85f);
            float dots = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 6f)), 40f) * Mathf.Clamp01(1f - Mathf.Abs(r - 0.74f) * 14f);
            return Mathf.Max(rings, dots);
        });

        /// <summary>Cột sáng: vệt dọc mảnh, sáng giữa, mờ hai đầu.</summary>
        static Texture2D Shaft() => Make("shaft", (u, v) =>
            Mathf.Clamp01(1f - Mathf.Abs(u) * 7f) * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(v)), 0.7f) * 0.9f);

        /// <summary>Làn khói: đốm mềm kéo dài theo chiều dọc.</summary>
        static Texture2D Wisp() => Make("wisp", (u, v) => Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(u * u * 2.2f + v * v * 0.8f)), 2f) * 0.85f);
    }

    /// <summary>Xoay quanh trục Z của chính nó + phập phồng nhẹ (vòng lửa, vầng mặt trời).</summary>
    public class FxSpinPulse : MonoBehaviour
    {
        public float degreesPerSecond, pulse;
        Vector3 _base; float _phase;
        void Start() { _base = transform.localScale; _phase = Random.value * 6f; }
        void Update()
        {
            transform.Rotate(0f, 0f, degreesPerSecond * Time.deltaTime, Space.Self);
            if (pulse > 0f) transform.localScale = _base * (1f + Mathf.Sin(Time.time * 3.1f + _phase) * pulse);
        }
    }

    /// <summary>Quay quanh trục dọc (Y) và nhấp nhô lên xuống: các quả cầu con bay vòng quanh nhân vật.</summary>
    public class FxOrbit : MonoBehaviour
    {
        public float degreesPerSecond, bob;
        Vector3 _base;
        void Start() => _base = transform.localPosition;
        void Update()
        {
            transform.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.Self);
            transform.localPosition = _base + Vector3.up * (Mathf.Sin(Time.time * 1.7f) * bob);
        }
    }
}
