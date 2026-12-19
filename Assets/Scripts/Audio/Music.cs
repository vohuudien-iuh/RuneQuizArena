using System.Collections;
using UnityEngine;

namespace RuneMathMage.Audio
{
    /// <summary>
    /// Nhạc nền ở sảnh và các màn phòng học (Resources/Music/LobbyMusic, nhạc nhóm tự chọn).
    /// Phát lặp, vào trận thì nhỏ dần rồi dừng, ra sảnh thì phát lại (nhỏ dần lên). Âm lượng lưu trong PlayerPrefs.
    /// Dùng thời gian thật (unscaled) vì lúc tạm dừng trận Time.timeScale = 0.
    /// </summary>
    public static class Music
    {
        public const string VolumeKey = "rmm_music_volume";
        const float FadeSeconds = 1.2f;

        static AudioSource _src;
        static Runner _runner;
        static float _volume = -1f;
        static bool _wanted;
        static Coroutine _fade;

        class Runner : MonoBehaviour { }

        /// <summary>Âm lượng nhạc nền 0–1 (mặc định 0,5 để không át hiệu ứng).</summary>
        public static float Volume
        {
            get { if (_volume < 0f) _volume = PlayerPrefs.GetFloat(VolumeKey, 0.5f); return _volume; }
            set
            {
                _volume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(VolumeKey, _volume);
                if (_src != null && _wanted && _fade == null) _src.volume = _volume;
                if (_src != null && _wanted && _volume > 0f && !_src.isPlaying) _src.Play();
            }
        }

        static bool Ensure()
        {
            if (_src != null) return true;
            var clip = Resources.Load<AudioClip>("Music/LobbyMusic");
            if (clip == null) { Debug.LogWarning("[Music] Thiếu Resources/Music/LobbyMusic"); return false; }
            var host = new GameObject("RMM_Music");
            Object.DontDestroyOnLoad(host);
            _runner = host.AddComponent<Runner>();
            _src = host.AddComponent<AudioSource>();
            _src.clip = clip;
            _src.loop = true;
            _src.playOnAwake = false;
            _src.spatialBlend = 0f;
            _src.priority = 0;
            _src.volume = 0f;
            return true;
        }

        /// <summary>Phát nhạc sảnh (đang phát thì giữ nguyên, không phát lại từ đầu).</summary>
        public static void PlayLobby()
        {
            if (_wanted && _src != null && _src.isPlaying) return;
            if (!Ensure()) return;
            _wanted = true;
            if (_src.clip.loadState != AudioDataLoadState.Loaded)
            {
                // bản web giải mã nhạc bất đồng bộ: chờ nạp xong rồi mới phát, kẻo im lặng
                _src.clip.LoadAudioData();
                _runner.StartCoroutine(PlayWhenLoaded());
                return;
            }
            _src.UnPause();                      // vừa tạm dừng lúc vào trận → phát tiếp chỗ cũ
            if (!_src.isPlaying) _src.Play();
            FadeTo(Volume, false);
        }

        static IEnumerator PlayWhenLoaded()
        {
            float wait = 0f;
            while (_src.clip.loadState == AudioDataLoadState.Loading || _src.clip.loadState == AudioDataLoadState.Unloaded)
            {
                wait += Time.unscaledDeltaTime;
                if (wait > 20f) yield break;
                yield return null;
            }
            if (_src.clip.loadState != AudioDataLoadState.Loaded) { Debug.LogWarning("[Music] Không nạp được nhạc nền"); yield break; }
            if (!_wanted) yield break;
            if (!_src.isPlaying) _src.Play();
            FadeTo(Volume, false);
        }

        /// <summary>Nhỏ dần rồi dừng (vào trận).</summary>
        public static void Stop()
        {
            _wanted = false;
            if (_src == null || !_src.isPlaying) return;
            FadeTo(0f, true);
        }

        static void FadeTo(float target, bool stopAtEnd)
        {
            if (_fade != null) _runner.StopCoroutine(_fade);
            _fade = _runner.StartCoroutine(Fade(target, stopAtEnd));
        }

        static IEnumerator Fade(float target, bool stopAtEnd)
        {
            float start = _src.volume, t = 0f;
            while (t < FadeSeconds)
            {
                t += Time.unscaledDeltaTime;
                float goal = stopAtEnd ? target : Volume;   // kéo thanh âm lượng trong lúc đang nhỏ dần lên vẫn đúng
                _src.volume = Mathf.Lerp(start, goal, t / FadeSeconds);
                yield return null;
            }
            _src.volume = stopAtEnd ? 0f : Volume;
            if (stopAtEnd) _src.Pause();
            _fade = null;
        }
    }
}
