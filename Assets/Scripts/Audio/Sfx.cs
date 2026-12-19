using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RuneMathMage.Audio
{
    /// <summary>
    /// Trình phát hiệu ứng âm thanh dùng chung (Assets/Audio/Resources/SFX, nguồn & giấy phép: Assets/Audio/CREDITS.txt).
    /// - Một nhóm AudioSource dùng xoay vòng (nhiều âm chồng lên nhau được: sấm + điện giật + nổ).
    /// - Mỗi lần phát lệch cao độ ngẫu nhiên ±4% để nghe không bị lặp máy móc.
    /// - Âm 2D (không suy giảm theo khoảng cách) để học sinh nghe rõ ở mọi vị trí camera.
    /// </summary>
    public static class Sfx
    {
        public static float MasterVolume = 1f;
        const int PoolSize = 24;

        static GameObject _host;
        static readonly List<AudioSource> _pool = new List<AudioSource>();
        static readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        static int _next;
        static Runner _runner;

        class Runner : MonoBehaviour { }

        static void Ensure()
        {
            if (_host != null) return;
            _host = new GameObject("RMM_Sfx");
            Object.DontDestroyOnLoad(_host);
            _runner = _host.AddComponent<Runner>();
            _pool.Clear();
            for (int i = 0; i < PoolSize; i++)
            {
                var s = _host.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                _pool.Add(s);
            }
        }

        static AudioClip Clip(string name)
        {
            if (_clips.TryGetValue(name, out var c)) return c;
            c = Resources.Load<AudioClip>("SFX/" + name);
            if (c == null) Debug.LogWarning("[Sfx] Thiếu âm thanh: " + name);
            _clips[name] = c;
            return c;
        }

        static AudioSource Next()
        {
            Ensure();
            // ưu tiên nguồn đang rảnh, nếu hết thì dùng nguồn cũ nhất
            for (int i = 0; i < _pool.Count; i++)
            {
                var s = _pool[(_next + i) % _pool.Count];
                if (!s.isPlaying) { _next = (_next + i + 1) % _pool.Count; return s; }
            }
            var o = _pool[_next]; _next = (_next + 1) % _pool.Count; return o;
        }

        /// <summary>Phát một lần. maxSeconds > 0: tự giảm dần và tắt sau ngần ấy giây (cắt âm dài).</summary>
        public static AudioSource Play(string name, float volume = 1f, float pitch = 1f, float delay = 0f, float maxSeconds = 0f)
        {
            var clip = Clip(name);
            if (clip == null) return null;
            var s = Next();
            s.Stop();
            s.clip = clip;
            s.loop = false;
            s.volume = Mathf.Clamp01(volume * MasterVolume);
            s.pitch = pitch * Random.Range(0.96f, 1.04f);
            if (delay > 0f) s.PlayDelayed(delay); else s.Play();
            if (maxSeconds > 0f) _runner.StartCoroutine(FadeStop(s, clip, delay + maxSeconds, 0.25f));
            return s;
        }

        /// <summary>Phát lặp (tiếng điện xẹt, lửa cháy…) — gọi Stop(handle) để tắt dần.</summary>
        public static AudioSource Loop(string name, float volume = 1f, float pitch = 1f)
        {
            var clip = Clip(name);
            if (clip == null) return null;
            var s = Next();
            s.Stop();
            s.clip = clip; s.loop = true;
            s.volume = Mathf.Clamp01(volume * MasterVolume); s.pitch = pitch;
            s.Play();
            return s;
        }

        public static void Stop(AudioSource s, float fade = 0.3f)
        {
            if (s == null || _runner == null) return;
            _runner.StartCoroutine(FadeStop(s, s.clip, 0f, fade));
        }

        static IEnumerator FadeStop(AudioSource s, AudioClip clip, float wait, float fade)
        {
            if (wait > 0f) yield return new WaitForSeconds(wait);
            if (s == null || s.clip != clip) yield break; // nguồn đã được dùng cho âm khác
            float v0 = s.volume;
            for (float t = 0; t < fade; t += Time.deltaTime)
            {
                if (s.clip != clip) yield break;
                s.volume = v0 * (1f - t / fade);
                yield return null;
            }
            if (s.clip == clip) { s.Stop(); s.loop = false; }
        }
    }
}
