using RuneMathMage.Art;
using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>Cấu hình một hệ hạt (particle) tạo bằng code.</summary>
    public class ParticleSpec
    {
        public Color color = Color.white;
        public Color? colorB;               // nếu có: màu ngẫu nhiên giữa color và colorB
        public float rate = 20f;
        public int burst;                   // > 0: phát một loạt rồi thôi
        public float lifetime = 1f;
        public float speed = 1f;
        public float size = 0.2f;
        public float gravity;
        public ParticleSystemShapeType shape = ParticleSystemShapeType.Cone;
        public float radius = 0.3f;
        public float angle = 20f;
        public Vector3 boxSize = Vector3.one; // kích thước vùng phát khi shape = Box (trục cục bộ)
        public Vector3 euler = new Vector3(-90f, 0f, 0f); // mặc định: hướng lên trời
        public bool loop = true;
        public bool worldSpace = true;
        public int sortingOrder = 30;
        public int maxParticles = 400;
    }

    /// <summary>Tiện ích dựng thế giới 3D bằng code: material URP, khối hình học, sprite, đèn, hạt.</summary>
    public static class WorldKit
    {
        static Material _sprite, _flash, _particle;

        static Shader FindShader(params string[] names)
        {
            foreach (var n in names)
            {
                var s = Shader.Find(n);
                if (s != null) return s;
            }
            return null;
        }

        public static Shader LitShader => FindShader("Universal Render Pipeline/Lit", "Standard");

        /// <summary>Material cho sprite/line/particle: không chịu ánh sáng, có alpha, vẽ cả hai mặt.</summary>
        public static Material SpriteMat => _sprite ? _sprite : (_sprite = new Material(FindShader("Sprites/Default")) { name = "RMM_Sprite" });

        /// <summary>Material tô đặc theo alpha của texture (dùng làm hiệu ứng loé trắng/đỏ khi trúng đòn).</summary>
        public static Material FlashMat => _flash ? _flash : (_flash = new Material(FindShader("GUI/Text Shader", "Sprites/Default")) { name = "RMM_Flash" });

        static readonly System.Collections.Generic.Dictionary<Texture, Material> _spriteMats = new System.Collections.Generic.Dictionary<Texture, Material>();

        /// <summary>
        /// Material riêng cho từng texture. Nếu nhiều SpriteRenderer dùng chung MỘT material, URP có thể gộp batch
        /// và vẽ tất cả bằng texture của sprite đầu tiên (lỗi "nhân vật bị lấp bằng hoa văn pháp trận").
        /// </summary>
        public static Material SpriteMatFor(Texture tex)
        {
            if (tex == null) return SpriteMat;
            if (_spriteMats.TryGetValue(tex, out var m) && m != null) return m;
            m = new Material(SpriteMat) { name = "RMM_Sprite_" + tex.name, mainTexture = tex };
            _spriteMats[tex] = m;
            return m;
        }

        public static Material ParticleMat
        {
            get
            {
                if (_particle) return _particle;
                _particle = new Material(SpriteMat) { name = "RMM_Particle", mainTexture = ArtLibrary.SoftDot().texture };
                return _particle;
            }
        }

        public static Material Lit(Color color, Texture2D tex = null, Vector2? tiling = null, Color? emission = null,
            float smoothness = 0.15f, float metallic = 0f)
        {
            var m = new Material(LitShader);
            m.SetColor("_BaseColor", color);
            m.color = color;
            if (tex != null)
            {
                m.SetTexture("_BaseMap", tex);
                m.mainTexture = tex;
                var t = tiling ?? Vector2.one;
                m.SetTextureScale("_BaseMap", t);
                m.mainTextureScale = t;
            }
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (tex != null) m.SetTexture("_EmissionMap", tex);
            }
            return m;
        }

        public static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale,
            Material mat, bool collider = true, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (euler.HasValue) go.transform.localRotation = Quaternion.Euler(euler.Value);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider)
            {
                var col = go.GetComponent<Collider>();
                if (Application.isPlaying) Object.Destroy(col); else Object.DestroyImmediate(col); // chạy được cả khi dựng trong Editor
            }
            return go;
        }

        public static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool collider = true, Vector3? euler = null) =>
            Prim(PrimitiveType.Cube, name, parent, pos, size, mat, collider, euler);

        public static SpriteRenderer Sprite(string name, Transform parent, Sprite sprite, Vector3 localPos, float scale,
            Color color, int order = 0, bool flat = false, Material mat = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * scale;
            if (flat) go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            sr.sharedMaterial = mat != null ? mat : SpriteMatFor(sprite != null ? sprite.texture : null);
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;
            return sr;
        }

        public static Light PointLight(Transform parent, Vector3 pos, Color color, float intensity, float range, bool flicker = false)
        {
            var go = new GameObject("PointLight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            if (flicker) go.AddComponent<Flicker>().baseIntensity = intensity;
            return l;
        }

        public static ParticleSystem Particles(string name, Transform parent, Vector3 localPos, ParticleSpec spec)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(spec.euler);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = spec.loop;
            main.duration = spec.loop ? 1f : Mathf.Max(0.05f, 0.1f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(spec.lifetime * 0.6f, spec.lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(spec.speed * 0.5f, spec.speed);
            main.startSize = new ParticleSystem.MinMaxCurve(spec.size * 0.5f, spec.size);
            main.startColor = spec.colorB.HasValue
                ? new ParticleSystem.MinMaxGradient(spec.color, spec.colorB.Value)
                : new ParticleSystem.MinMaxGradient(spec.color);
            main.gravityModifier = spec.gravity;
            main.simulationSpace = spec.worldSpace ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.maxParticles = spec.maxParticles;

            var em = ps.emission;
            em.rateOverTime = spec.burst > 0 ? 0f : spec.rate;
            if (spec.burst > 0) em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)spec.burst) });

            var sh = ps.shape;
            sh.shapeType = spec.shape;
            sh.radius = spec.radius;
            sh.angle = spec.angle;
            if (spec.shape == ParticleSystemShapeType.Box) sh.scale = spec.boxSize;
            main.scalingMode = ParticleSystemScalingMode.Shape;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = ParticleMat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortingOrder = spec.sortingOrder;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            ps.Play();
            return ps;
        }

        public static void SetRate(ParticleSystem ps, float rate)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.rateOverTime = rate;
        }
    }

}
