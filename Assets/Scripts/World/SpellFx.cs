using System;
using System.Collections;
using System.Collections.Generic;
using RuneMathMage.Art;
using RuneMathMage.Audio;
using RuneMathMage.Battle;
using RuneMathMage.UI;
using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>
    /// Hiệu ứng phép thuật theo từng ấn chú. Mỗi phép gồm 2 giai đoạn:
    ///   1) KÍCH HOẠT: vòng phép xoay dưới chân pháp sư, năng lượng hội tụ vào ấn vừa vẽ, ánh sáng dâng lên.
    ///   2) TUNG CHIÊU riêng từng hệ:
    ///      ⚡ Sét  — mây giông, 3 tia sét giáng xuống, boss giật giật
    ///      ❄ Băng — tuyết rơi, mặt đất đóng sương, cột băng mọc lên đóng băng boss rồi vỡ vụn
    ///      🔥 Lửa  — tụ cầu lửa, phóng ra, nổ tung + sóng xung kích + cột lửa
    ///      🌪 Gió  — lốc xoáy cuốn boss lên, xoay tròn rồi quật xuống
    ///      ☆ Sáng — mưa sao băng rồi cột thánh quang
    ///      □ Khiên, ♡ Hồi Sinh — hiệu ứng quanh pháp sư
    /// Toàn bộ dựng bằng hạt (ParticleSystem), sprite, LineRenderer và đèn điểm — không cần asset ngoài.
    /// </summary>
    public class SpellFx
    {
        readonly WorldController _w;
        readonly Action<Color, float, float> _screenFlash; // màu, độ đậm, thời gian
        Transform Root => _w.transform;

        public SpellFx(WorldController world, Action<Color, float, float> screenFlash)
        {
            _w = world; _screenFlash = screenFlash;
        }

        public static readonly Color FireCol = new Color(1f, 0.45f, 0.12f);
        public static readonly Color BoltCol = new Color(1f, 0.92f, 0.35f);
        public static readonly Color IceCol = new Color(0.55f, 0.88f, 1f);
        public static readonly Color WindCol = new Color(0.6f, 1f, 0.75f);
        public static readonly Color StarCol = new Color(1f, 0.93f, 0.6f);

        // =====================================================================
        //  1) KÍCH HOẠT
        // =====================================================================
        public IEnumerator Activate(SpellDef spell, bool critical)
        {
            var mage = _w.Mage;
            var c = spell.color;
            _w.StartCoroutine(mage.PlayCast());
            var feet = mage.transform.position + Vector3.up * 0.06f;
            var circle = WorldKit.Sprite("CastCircle", Root, ArtLibrary.RuneCircle(spell.rune, c), Vector3.zero, 0.1f, new Color(1, 1, 1, 0), 2, true);
            circle.transform.position = feet;
            var glow = WorldKit.Sprite("CastGlow", Root, ArtLibrary.SoftDot(), Vector3.zero, 0.1f, new Color(c.r, c.g, c.b, 0f), 3, true);
            glow.transform.position = feet + Vector3.up * 0.02f;
            var glyphPos = _w.Glyph.transform.position;
            var light = WorldKit.PointLight(Root, glyphPos, c, 0f, 9f);
            // hạt hội tụ vào ấn
            var gather = WorldKit.Particles("Gather", Root, glyphPos, new ParticleSpec
            {
                color = c, colorB = Color.white, rate = 0, burst = critical ? 140 : 90, lifetime = 0.6f, speed = -5.5f, size = 0.22f,
                shape = ParticleSystemShapeType.Sphere, radius = 3.2f, loop = false, euler = Vector3.zero, sortingOrder = 52
            });
            // cột năng lượng bốc lên từ vòng phép
            var rise = WorldKit.Particles("Rise", Root, feet, new ParticleSpec
            {
                color = c, colorB = Color.white, rate = 160, lifetime = 0.8f, speed = 4f, size = 0.16f,
                shape = ParticleSystemShapeType.Circle, radius = 1.4f, angle = 0f, sortingOrder = 51
            });
            _w.Glyph.SetColor(Color.Lerp(c, Color.white, 0.3f));
            // Âm tụ lực theo hệ
            switch (spell.element)
            {
                case Element.Fire: Sfx.Play("fire_buildup", 0.9f); break;
                case Element.Water: Sfx.Play("ice_buildup", 0.9f); break;
                case Element.Lightning: Sfx.Play("elec_buildup", 0.9f, 1f, 0f, 1.0f); break;
                case Element.Wind: Sfx.Play("whoosh_in", 0.8f, 0.85f); break;
                default: Sfx.Play("charge", 0.7f, 1.1f, 0f, 0.95f); break;
            }
            const float dur = 0.75f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                float e = 1f - (1f - k) * (1f - k);
                circle.transform.localScale = Vector3.one * Mathf.Lerp(0.1f, critical ? 4.2f : 3.4f, e);
                circle.transform.rotation = Quaternion.Euler(90f, t * 160f, 0f);
                circle.color = new Color(1, 1, 1, Mathf.Clamp01(k * 3f));
                glow.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, 6f, e);
                glow.color = new Color(c.r, c.g, c.b, 0.55f * e);
                light.intensity = Mathf.Lerp(0f, critical ? 16f : 11f, e);
                yield return null;
            }
            yield return _w.Glyph.Collapse(0.18f);
            Sfx.Play("whoosh_out", 0.55f, 1.15f);
            _w.Burst(glyphPos, Color.Lerp(c, Color.white, 0.5f), 60, 6f, 0.25f);
            _w.Rig.Shake(0.15f);
            WorldKit.SetRate(rise, 0f);
            _w.StartCoroutine(FadeOut(0.9f, k =>
            {
                if (circle == null) return;
                circle.color = new Color(1, 1, 1, 1f - k);
                circle.transform.rotation = Quaternion.Euler(90f, Time.time * 160f, 0f);
                glow.color = new Color(c.r, c.g, c.b, 0.55f * (1f - k));
                light.intensity *= 0.9f;
            }, () => { Kill(circle); Kill(glow); Kill(light); Kill(rise, 1.2f); Kill(gather, 1f); }));
        }

        // =====================================================================
        //  2) TUNG CHIÊU — onImpact: gọi đúng lúc đòn trúng (hiện số sát thương)
        // =====================================================================
        public IEnumerator Unleash(SpellDef spell, BossActor boss, bool critical, Action onImpact)
        {
            switch (spell.element)
            {
                case Element.Lightning: yield return Lightning(boss, critical, onImpact); break;
                case Element.Water: yield return Ice(boss, critical, onImpact); break;
                case Element.Fire: yield return Fire(boss, critical, onImpact); break;
                case Element.Wind: yield return Wind(boss, critical, onImpact); break;
                case Element.Light: yield return Starfall(boss, critical, onImpact); break;
                default:
                    if (spell.effect == SpellEffect.Heal) yield return Heal(boss, onImpact);
                    else yield return Shield(spell, boss, onImpact);
                    break;
            }
        }

        // ---------------------------------------------------------------- ⚡ SÉT
        IEnumerator Lightning(BossActor boss, bool critical, Action onImpact)
        {
            var top = boss.transform.position + Vector3.up * (boss.Height + 7f);
            var cloud = WorldKit.Particles("StormCloud", Root, top, new ParticleSpec
            {
                color = new Color(0.25f, 0.25f, 0.35f, 0.9f), colorB = new Color(0.45f, 0.45f, 0.6f, 0.8f), rate = 70, lifetime = 1.6f,
                speed = 0.6f, size = 3.2f, shape = ParticleSystemShapeType.Sphere, radius = 3f, euler = Vector3.zero, sortingOrder = 20
            });
            _screenFlash(new Color(0.05f, 0.05f, 0.15f), 0.35f, 0.5f);
            var hum = Sfx.Loop("elec_loop", 0.45f, 0.9f);
            yield return new WaitForSeconds(0.35f);
            int strikes = critical ? 4 : 3;
            bool hit = false;
            for (int i = 0; i < strikes; i++)
            {
                var from = top + new Vector3(UnityEngine.Random.Range(-2.5f, 2.5f), 0, UnityEngine.Random.Range(-1.5f, 1.5f));
                var to = boss.CenterPosition + new Vector3(UnityEngine.Random.Range(-0.6f, 0.6f), UnityEngine.Random.Range(-0.4f, 0.8f), -0.5f);
                _w.StartCoroutine(Bolt(from, to, i == strikes - 1 ? 0.6f : 0.45f));
                Sfx.Play("thunder", i == 0 ? 1f : 0.75f, 1f - i * 0.05f, 0f, 2.2f);
                Sfx.Play("elec_hit" + (i % 3 + 1), 0.9f);
                _screenFlash(new Color(1f, 1f, 0.85f), i == 0 ? 0.4f : 0.25f, 0.14f);
                _w.FlashLight(to, BoltCol, 18f, 22f, 0.3f);
                _w.Burst(to, BoltCol, 70, 9f, 0.18f, 0.5f);
                _w.Rig.Shake(0.45f);
                if (!hit) { hit = true; _w.StartCoroutine(boss.Electrocute(critical ? 1.6f : 1.25f)); onImpact?.Invoke(); }
                yield return new WaitForSeconds(0.22f);
            }
            // tia lửa điện bám quanh boss
            var sparks = WorldKit.Particles("Sparks", Root, boss.CenterPosition, new ParticleSpec
            {
                color = BoltCol, colorB = new Color(0.6f, 0.85f, 1f), rate = 140, lifetime = 0.25f, speed = 6f, size = 0.12f,
                shape = ParticleSystemShapeType.Sphere, radius = boss.Height * 0.35f, euler = Vector3.zero, sortingOrder = 53
            });
            yield return new WaitForSeconds(0.6f);
            WorldKit.SetRate(sparks, 0f); WorldKit.SetRate(cloud, 0f);
            Sfx.Stop(hum, 0.5f);
            Kill(sparks, 0.6f); Kill(cloud, 2f);
        }

        /// <summary>Một tia sét: đường gấp khúc ngẫu nhiên, có nhánh, nhấp nháy rồi tắt.</summary>
        IEnumerator Bolt(Vector3 from, Vector3 to, float life)
        {
            var core = NewLine("BoltCore", Color.white, 0.38f);
            var outer = NewLine("BoltGlow", new Color(BoltCol.r, BoltCol.g, BoltCol.b, 0.6f), 1.6f);
            var branch = NewLine("BoltBranch", new Color(1f, 1f, 0.8f, 0.8f), 0.18f);
            float jitterT = 0f;
            for (float t = 0; t < life; t += Time.deltaTime)
            {
                jitterT -= Time.deltaTime;
                if (jitterT <= 0f)
                {
                    jitterT = 0.045f;
                    var pts = Zigzag(from, to, 16, 0.9f);
                    core.positionCount = outer.positionCount = pts.Length;
                    core.SetPositions(pts); outer.SetPositions(pts);
                    int b = UnityEngine.Random.Range(4, 10);
                    var bp = Zigzag(pts[b], pts[b] + new Vector3(UnityEngine.Random.Range(-3f, 3f), -UnityEngine.Random.Range(1.5f, 3f), 0), 6, 0.5f);
                    branch.positionCount = bp.Length; branch.SetPositions(bp);
                }
                float a = (t < 0.08f ? 1f : 1f - (t - 0.08f) / (life - 0.08f)) * (Mathf.Repeat(t * 30f, 1f) > 0.3f ? 1f : 0.4f);
                SetAlpha(core, a); SetAlpha(outer, a * 0.55f); SetAlpha(branch, a * 0.8f);
                yield return null;
            }
            Kill(core); Kill(outer); Kill(branch);
        }

        static Vector3[] Zigzag(Vector3 a, Vector3 b, int n, float amp)
        {
            var pts = new Vector3[n];
            var dir = b - a;
            var side = Vector3.Cross(dir.normalized, Vector3.forward);
            if (side.sqrMagnitude < 0.01f) side = Vector3.right;
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)(n - 1);
                float off = (i == 0 || i == n - 1) ? 0f : UnityEngine.Random.Range(-amp, amp) * Mathf.Sin(k * Mathf.PI);
                pts[i] = a + dir * k + side * off + Vector3.forward * UnityEngine.Random.Range(-0.2f, 0.2f);
            }
            return pts;
        }

        LineRenderer NewLine(string name, Color c, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Root, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = WorldKit.ParticleMat;
            lr.textureMode = LineTextureMode.Stretch;
            lr.widthMultiplier = width;
            lr.startColor = lr.endColor = c;
            lr.numCapVertices = 2;
            lr.sortingOrder = 60;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.positionCount = 0;
            return lr;
        }

        static void SetAlpha(LineRenderer lr, float a)
        {
            var c = lr.startColor; c.a = Mathf.Clamp01(a);
            lr.startColor = lr.endColor = c;
        }

        // ---------------------------------------------------------------- ❄ BĂNG
        IEnumerator Ice(BossActor boss, bool critical, Action onImpact)
        {
            var bp = boss.transform.position;
            float r = boss.Footprint * 0.75f + 0.6f;
            // 1. Tuyết rơi phủ đấu trường
            var snow = WorldKit.Particles("Snow", Root, bp + Vector3.up * (boss.Height + 5f), new ParticleSpec
            {
                color = Color.white, colorB = IceCol, rate = 480, lifetime = 2.4f, speed = 0.4f, size = 0.32f, gravity = 0.3f,
                shape = ParticleSystemShapeType.Box, boxSize = new Vector3(r * 3.2f, r * 3.2f, 0.5f), euler = new Vector3(90f, 0, 0),
                sortingOrder = 54, maxParticles = 1200
            });
            var coldLight = WorldKit.PointLight(Root, bp + Vector3.up * boss.Height, IceCol, 0f, 18f);
            var chill = Sfx.Loop("ice_loop", 0.55f, 0.9f);
            Sfx.Play("water", 0.35f, 1.3f);
            // 2. Sương giá lan trên mặt đất
            var frost = WorldKit.Sprite("Frost", Root, ArtLibrary.SoftDot(), Vector3.zero, 0.1f, new Color(0.8f, 0.95f, 1f, 0f), 1, true);
            frost.transform.position = bp + Vector3.up * 0.05f;
            var ring = WorldKit.Sprite("FrostRing", Root, UIKit.Ring, Vector3.zero, 0.1f, new Color(0.85f, 0.97f, 1f, 0f), 2, true);
            ring.transform.position = bp + Vector3.up * 0.07f;
            for (float t = 0; t < 0.9f; t += Time.deltaTime)
            {
                float k = t / 0.9f;
                frost.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, r * 4f, k);
                frost.color = new Color(0.8f, 0.95f, 1f, 0.75f * k);
                ring.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, r * 1.6f, k);
                ring.color = new Color(0.85f, 0.97f, 1f, k);
                coldLight.intensity = 8f * k;
                yield return null;
            }
            // 3. Cột băng mọc lên quanh boss → đóng băng
            var iceMat = WorldKit.Lit(new Color(0.42f, 0.78f, 1f), emission: new Color(0.05f, 0.22f, 0.45f), smoothness: 0.95f, metallic: 0.2f);
            var shards = new List<Transform>();
            var heights = new List<float>();
            var bases = new List<Vector3>();
            int n = critical ? 16 : 12;
            for (int i = 0; i < n; i++)
            {
                float ang = i / (float)n * Mathf.PI * 2f + UnityEngine.Random.Range(-0.15f, 0.15f);
                float rr = r * UnityEngine.Random.Range(0.55f, 0.95f);
                var pos = bp + new Vector3(Mathf.Cos(ang) * rr, 0, Mathf.Sin(ang) * rr);
                float h = boss.Height * UnityEngine.Random.Range(0.45f, 0.95f);
                var s = WorldKit.Box("IceShard", Root, pos, new Vector3(0.5f, 0.01f, 0.5f), iceMat, false,
                    new Vector3(UnityEngine.Random.Range(-18f, 18f), UnityEngine.Random.Range(0f, 90f), UnityEngine.Random.Range(-18f, 18f)));
                s.transform.position = pos;
                shards.Add(s.transform); heights.Add(h); bases.Add(pos);
            }
            onImpact?.Invoke();
            Sfx.Play("ice_grow", 1f, 0.9f);
            Sfx.Play("ice_impact1", 0.9f, 0.8f);
            _w.StartCoroutine(boss.Freeze(critical ? 1.7f : 1.35f, IceCol));
            _screenFlash(new Color(0.6f, 0.88f, 1f), 0.3f, 0.35f);
            _w.Rig.Shake(0.35f);
            _w.Burst(boss.CenterPosition, Color.white, 80, 5f, 0.25f);
            for (float t = 0; t < 0.35f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.35f);
                for (int i = 0; i < shards.Count; i++)
                {
                    shards[i].localScale = new Vector3(0.55f, heights[i] * k, 0.55f);
                    shards[i].position = bases[i] + shards[i].up * heights[i] * k * 0.5f; // mọc từ mặt đất lên
                }
                yield return null;
            }
            yield return new WaitForSeconds(critical ? 1.0f : 0.75f);
            // 4. Vỡ tan
            Sfx.Play("ice_shatter", 1f);
            Sfx.Play("ice_impact2", 0.8f, 1.2f);
            Sfx.Stop(chill, 0.6f);
            _w.Rig.Shake(0.6f);
            _screenFlash(Color.white, 0.35f, 0.2f);
            foreach (var s in shards)
            {
                _w.Burst(s.position + Vector3.up * s.localScale.y * 0.5f, IceCol, 18, 7f, 0.22f, 0.7f);
                UnityEngine.Object.Destroy(s.gameObject);
            }
            _w.Burst(boss.CenterPosition, Color.white, 120, 10f, 0.3f, 0.9f);
            WorldKit.SetRate(snow, 0f);
            yield return FadeOut(0.6f, k =>
            {
                frost.color = new Color(0.8f, 0.95f, 1f, 0.75f * (1f - k));
                ring.color = new Color(0.85f, 0.97f, 1f, 1f - k);
                coldLight.intensity = 8f * (1f - k);
            }, null);
            Kill(frost); Kill(ring); Kill(coldLight); Kill(snow, 2.5f);
        }

        // ---------------------------------------------------------------- 🔥 LỬA
        IEnumerator Fire(BossActor boss, bool critical, Action onImpact)
        {
            var mage = _w.Mage;
            // 1. Tụ cầu lửa trên đầu gậy
            var orb = mage.OrbPosition + Vector3.up * 0.6f;
            var ball = WorldKit.Sprite("FireCore", Root, ArtLibrary.SoftDot(), Vector3.zero, 0.2f, new Color(1f, 0.85f, 0.4f), 49);
            ball.gameObject.AddComponent<Billboard>().upright = false;
            ball.transform.position = orb;
            var swirl = WorldKit.Particles("FireSwirl", Root, orb, new ParticleSpec
            {
                color = FireCol, colorB = new Color(1f, 0.85f, 0.3f), rate = 220, lifetime = 0.35f, speed = -3f, size = 0.35f,
                shape = ParticleSystemShapeType.Sphere, radius = 1.6f, euler = Vector3.zero, sortingOrder = 50
            });
            var l = WorldKit.PointLight(Root, orb, FireCol, 0f, 12f);
            var roar = Sfx.Loop("fire_loop", 0.6f);
            float size = critical ? 2.2f : 1.7f;
            for (float t = 0; t < 0.45f; t += Time.deltaTime)
            {
                float k = t / 0.45f;
                ball.transform.localScale = Vector3.one * Mathf.Lerp(0.2f, size * 1.6f, k) * (1f + Mathf.Sin(t * 40f) * 0.06f);
                l.intensity = 14f * k;
                yield return null;
            }
            Kill(ball); Kill(l); WorldKit.SetRate(swirl, 0f); Kill(swirl, 0.6f);
            // 2. Phóng đi
            Sfx.Stop(roar, 0.2f);
            Sfx.Play("fire_launch", 1f);
            yield return _w.Projectile(orb, boss.CenterPosition, ArtLibrary.SoftDot(), FireCol, size, 0.42f, 1.2f);
            // 3. Nổ tung
            var c = boss.CenterPosition;
            onImpact?.Invoke();
            _w.StartCoroutine(boss.Burn(1.4f));
            Sfx.Play("fire_explosion", 1f, critical ? 0.9f : 1f);
            Sfx.Play("fire_impact", 0.85f);
            _w.StartCoroutine(boss.PlayHit(critical));
            _screenFlash(new Color(1f, 0.55f, 0.15f), 0.4f, 0.3f);
            _w.Rig.Shake(critical ? 0.9f : 0.7f);
            _w.FlashLight(c, FireCol, 40f, 30f, 0.8f);
            _w.Burst(c, new Color(1f, 0.85f, 0.3f), critical ? 260 : 190, 13f, 0.55f, 0.9f);
            _w.Burst(c, new Color(0.3f, 0.25f, 0.25f, 0.8f), 60, 4f, 1.4f, 1.6f); // khói
            var wave = WorldKit.Sprite("Shockwave", Root, UIKit.Ring, Vector3.zero, 0.5f, new Color(1f, 0.7f, 0.3f, 1f), 3, true);
            wave.transform.position = boss.transform.position + Vector3.up * 0.1f;
            var pillar = WorldKit.Particles("FirePillar", Root, boss.transform.position, new ParticleSpec
            {
                color = FireCol, colorB = new Color(1f, 0.9f, 0.35f), rate = 380, lifetime = 0.9f, speed = 9f, size = 1.0f,
                shape = ParticleSystemShapeType.Circle, radius = boss.Footprint * 0.45f, angle = 0f, sortingOrder = 55, maxParticles = 900
            });
            var embers = WorldKit.Particles("Embers", Root, boss.transform.position, new ParticleSpec
            {
                color = new Color(1f, 0.6f, 0.2f), colorB = Color.yellow, rate = 90, lifetime = 1.8f, speed = 3f, size = 0.1f,
                shape = ParticleSystemShapeType.Circle, radius = boss.Footprint * 0.8f, angle = 25f, sortingOrder = 56
            });
            for (float t = 0; t < 0.9f; t += Time.deltaTime)
            {
                float k = t / 0.9f;
                wave.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, boss.Footprint * 4.5f, 1f - (1f - k) * (1f - k));
                wave.color = new Color(1f, 0.7f, 0.3f, 1f - k);
                yield return null;
            }
            Kill(wave);
            WorldKit.SetRate(pillar, 0f); WorldKit.SetRate(embers, 0f);
            Kill(pillar, 1.2f); Kill(embers, 2f);
        }

        // ---------------------------------------------------------------- 🌪 GIÓ
        IEnumerator Wind(BossActor boss, bool critical, Action onImpact)
        {
            var start = Vector3.Lerp(_w.Mage.transform.position, boss.transform.position, 0.25f);
            var end = boss.transform.position;
            var go = new GameObject("Tornado");
            go.transform.SetParent(Root, false);
            go.transform.position = start;
            float h = boss.Height + 3f;
            var funnel = WorldKit.Particles("Funnel", go.transform, Vector3.zero, new ParticleSpec
            {
                color = new Color(0.85f, 1f, 0.9f, 0.85f), colorB = WindCol, rate = 700, lifetime = 1.1f, speed = h / 1.1f, size = 1.0f,
                shape = ParticleSystemShapeType.Cone, radius = 0.9f, angle = 32f, worldSpace = false, sortingOrder = 55, maxParticles = 1200
            });
            var vel = funnel.velocityOverLifetime;
            vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(critical ? 11f : 8f); // cone hướng lên (trục Z cục bộ) → xoáy quanh trục đứng
            vel.radial = new ParticleSystem.MinMaxCurve(0.4f);
            var dust = WorldKit.Particles("Dust", go.transform, Vector3.up * 0.1f, new ParticleSpec
            {
                color = new Color(0.75f, 0.7f, 0.6f, 0.7f), colorB = new Color(0.9f, 0.9f, 0.85f, 0.5f), rate = 80, lifetime = 0.9f, speed = 5f,
                size = 0.9f, shape = ParticleSystemShapeType.Circle, radius = 1.2f, angle = 80f, sortingOrder = 54
            });
            var leaves = WorldKit.Particles("Leaves", go.transform, Vector3.zero, new ParticleSpec
            {
                color = new Color(0.4f, 0.9f, 0.4f), colorB = new Color(0.9f, 1f, 0.6f), rate = 60, lifetime = 1.4f, speed = h / 1.3f, size = 0.18f,
                shape = ParticleSystemShapeType.Cone, radius = 1.2f, angle = 30f, worldSpace = false, sortingOrder = 56
            });
            var lv = leaves.velocityOverLifetime;
            lv.enabled = true; lv.space = ParticleSystemSimulationSpace.Local; lv.orbitalZ = new ParticleSystem.MinMaxCurve(6f);
            var l = WorldKit.PointLight(go.transform, Vector3.up * 2f, WindCol, 6f, 12f);
            Sfx.Play("wind", 1f, 0.9f);
            Sfx.Play("wind", 0.7f, 0.7f, 0.9f);
            // lốc lao tới boss
            for (float t = 0; t < 0.55f; t += Time.deltaTime)
            {
                go.transform.position = Vector3.Lerp(start, end, Mathf.SmoothStep(0f, 1f, t / 0.55f));
                yield return null;
            }
            onImpact?.Invoke();
            _w.Rig.Shake(0.35f);
            float dur = critical ? 1.6f : 1.3f;
            _w.StartCoroutine(boss.Lift(critical ? 2.6f : 2f, dur));
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                go.transform.position = end + new Vector3(Mathf.Sin(t * 5f) * 0.4f, 0, Mathf.Cos(t * 4f) * 0.3f);
                if (UnityEngine.Random.value < 0.08f) _w.Rig.Shake(0.08f);
                yield return null;
            }
            // quật xuống
            Sfx.Play("earth_slam", 1f);
            _w.Rig.Shake(0.75f);
            _w.Burst(end + Vector3.up * 0.3f, new Color(0.8f, 0.75f, 0.65f), 120, 9f, 0.5f, 0.9f);
            _screenFlash(new Color(0.85f, 1f, 0.9f), 0.3f, 0.2f);
            WorldKit.SetRate(funnel, 0f); WorldKit.SetRate(dust, 0f); WorldKit.SetRate(leaves, 0f);
            Kill(l);
            UnityEngine.Object.Destroy(go, 1.6f);
            yield return new WaitForSeconds(0.25f);
        }

        // ---------------------------------------------------------------- ☆ ÁNH SÁNG
        IEnumerator Starfall(BossActor boss, bool critical, Action onImpact)
        {
            int n = critical ? 9 : 6;
            bool hit = false;
            var starSprite = ArtLibrary.RuneWorld(AI.GlyphClass.Star, StarCol);
            for (int i = 0; i < n; i++)
            {
                var to = boss.CenterPosition + new Vector3(UnityEngine.Random.Range(-1.2f, 1.2f), UnityEngine.Random.Range(-0.6f, 0.8f), -0.4f);
                var from = to + new Vector3(UnityEngine.Random.Range(-5f, 5f), 14f, UnityEngine.Random.Range(-2f, 2f));
                Sfx.Play("whoosh_out", 0.35f, 1.6f);
                _w.StartCoroutine(FallingStar(starSprite, from, to, 0.38f, () =>
                {
                    Sfx.Play("ice_impact1", 0.45f, 1.7f);
                    _w.Burst(to, StarCol, 40, 6f, 0.2f, 0.6f);
                    _w.FlashLight(to, StarCol, 12f, 14f, 0.25f);
                    _w.Rig.Shake(0.18f);
                    if (!hit) { hit = true; onImpact?.Invoke(); }
                }));
                yield return new WaitForSeconds(0.11f);
            }
            yield return new WaitForSeconds(0.35f);
            // cột thánh quang
            var bp = boss.transform.position;
            var beam = WorldKit.Sprite("HolyBeam", Root, ArtLibrary.SoftDot(), Vector3.zero, 1f, new Color(1f, 0.97f, 0.8f, 0f), 57);
            beam.gameObject.AddComponent<Billboard>();
            beam.transform.position = bp + Vector3.up * 9f;
            var circle = WorldKit.Sprite("HolyCircle", Root, ArtLibrary.ArcaneCircle(), Vector3.zero, 0.1f, new Color(1f, 0.92f, 0.6f, 0f), 2, true);
            circle.transform.position = bp + Vector3.up * 0.08f;
            var motes = WorldKit.Particles("Motes", Root, bp, new ParticleSpec
            {
                color = StarCol, colorB = Color.white, rate = 200, lifetime = 1.2f, speed = 7f, size = 0.16f,
                shape = ParticleSystemShapeType.Circle, radius = boss.Footprint * 0.6f, angle = 0f, sortingOrder = 58
            });
            var l = WorldKit.PointLight(Root, bp + Vector3.up * boss.Height, StarCol, 0f, 30f);
            _screenFlash(new Color(1f, 0.97f, 0.85f), 0.4f, 0.45f);
            Sfx.Play("holy", 1f, 1f, 0f, 2.2f);
            Sfx.Play("fire_impact", 0.5f, 1.5f);
            _w.Rig.Shake(0.5f);
            _w.StartCoroutine(boss.Smite(1.1f));
            for (float t = 0; t < 1.1f; t += Time.deltaTime)
            {
                float k = t / 1.1f, a = Mathf.Sin(k * Mathf.PI);
                beam.transform.localScale = new Vector3(Mathf.Lerp(2f, 4.5f, a) * (1f + Mathf.Sin(t * 30f) * 0.05f), 22f, 1f);
                beam.color = new Color(1f, 0.97f, 0.8f, 0.85f * a);
                circle.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, boss.Footprint * 2.4f, Mathf.Min(1f, k * 3f));
                circle.transform.rotation = Quaternion.Euler(90f, t * 90f, 0f);
                circle.color = new Color(1f, 0.92f, 0.6f, a);
                l.intensity = 30f * a;
                yield return null;
            }
            Kill(beam); Kill(circle); Kill(l); WorldKit.SetRate(motes, 0f); Kill(motes, 1.3f);
        }

        IEnumerator FallingStar(Sprite sprite, Vector3 from, Vector3 to, float dur, Action onHit)
        {
            var go = new GameObject("Star");
            go.transform.SetParent(Root, false);
            var sr = WorldKit.Sprite("S", go.transform, sprite, Vector3.zero, 0.9f, Color.white, 58);
            sr.gameObject.AddComponent<Billboard>().upright = false;
            var trail = WorldKit.Particles("Trail", go.transform, Vector3.zero, new ParticleSpec
            {
                color = StarCol, colorB = Color.white, rate = 160, lifetime = 0.4f, speed = 0.2f, size = 0.35f,
                shape = ParticleSystemShapeType.Sphere, radius = 0.1f, euler = Vector3.zero, sortingOrder = 57
            });
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                go.transform.position = Vector3.Lerp(from, to, (t / dur) * (t / dur));
                sr.transform.localRotation = Quaternion.Euler(0, 0, t * 720f);
                yield return null;
            }
            onHit?.Invoke();
            trail.transform.SetParent(Root, true);
            WorldKit.SetRate(trail, 0f);
            Kill(trail, 0.6f);
            UnityEngine.Object.Destroy(go);
        }

        // ---------------------------------------------------------------- □ KHIÊN & ♡ HỒI SINH
        IEnumerator Shield(SpellDef spell, BossActor boss, Action onImpact)
        {
            var mage = _w.Mage;
            var c = spell.color;
            var runes = new List<SpriteRenderer>();
            for (int i = 0; i < 4; i++)
            {
                var r = WorldKit.Sprite("ShieldRune", Root, ArtLibrary.RuneWorld(spell.rune, c), Vector3.zero, 0.7f, Color.white, 55);
                r.gameObject.AddComponent<Billboard>().upright = false;
                runes.Add(r);
            }
            _w.StartCoroutine(_w.MageBubble(c));
            Sfx.Play("shield", 1f, 1f, 0f, 2.4f);
            onImpact?.Invoke();
            for (float t = 0; t < 1.1f; t += Time.deltaTime)
            {
                float k = t / 1.1f, rad = Mathf.Lerp(2.2f, 1.1f, k);
                for (int i = 0; i < runes.Count; i++)
                {
                    float a = t * 5f + i * Mathf.PI / 2f;
                    runes[i].transform.position = mage.ChestPosition + new Vector3(Mathf.Cos(a) * rad, Mathf.Sin(t * 3f + i) * 0.3f, Mathf.Sin(a) * rad);
                    runes[i].color = new Color(1, 1, 1, k < 0.8f ? 1f : (1f - k) / 0.2f);
                }
                yield return null;
            }
            foreach (var r in runes) Kill(r);
            _w.Burst(mage.ChestPosition, c, 60, 4f, 0.25f);
        }

        IEnumerator Heal(BossActor boss, Action onImpact)
        {
            var mage = _w.Mage;
            var pink = new Color(1f, 0.55f, 0.75f);
            var sparkle = WorldKit.Particles("HealSparkle", Root, mage.transform.position, new ParticleSpec
            {
                color = new Color(0.5f, 1f, 0.6f), colorB = pink, rate = 160, lifetime = 1.1f, speed = 3f, size = 0.2f,
                shape = ParticleSystemShapeType.Circle, radius = 1.3f, angle = 0f, sortingOrder = 55
            });
            var heartSprite = ArtLibrary.RuneWorld(AI.GlyphClass.Heart, pink);
            var hearts = new List<SpriteRenderer>();
            for (int i = 0; i < 5; i++)
            {
                var h = WorldKit.Sprite("Heart", Root, heartSprite, Vector3.zero, 0.55f, Color.white, 56);
                h.gameObject.AddComponent<Billboard>().upright = false;
                hearts.Add(h);
            }
            var l = WorldKit.PointLight(Root, mage.ChestPosition, pink, 8f, 10f);
            _w.StartCoroutine(_w.MageBubble(pink));
            Sfx.Play("heal", 1f, 1f, 0f, 2.8f);
            onImpact?.Invoke();
            for (float t = 0; t < 1.2f; t += Time.deltaTime)
            {
                float k = t / 1.2f;
                for (int i = 0; i < hearts.Count; i++)
                {
                    float a = i * 1.26f + t * 2f;
                    hearts[i].transform.position = mage.transform.position + new Vector3(Mathf.Cos(a) * 1.1f, 0.4f + k * 2.6f + i * 0.15f, Mathf.Sin(a) * 1.1f);
                    hearts[i].color = new Color(1, 1, 1, 1f - k);
                }
                yield return null;
            }
            foreach (var h in hearts) Kill(h);
            Kill(l); WorldKit.SetRate(sparkle, 0f); Kill(sparkle, 1.2f);
        }

        // =====================================================================
        static IEnumerator FadeOut(float dur, Action<float> step, Action done)
        {
            for (float t = 0; t < dur; t += Time.deltaTime) { step(t / dur); yield return null; }
            done?.Invoke();
        }

        static void Kill(Component c, float delay = 0f)
        {
            if (c != null) UnityEngine.Object.Destroy(c.gameObject, delay);
        }
    }
}
