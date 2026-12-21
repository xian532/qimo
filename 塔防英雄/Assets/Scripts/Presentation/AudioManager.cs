using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>
    /// 音频管理：音效分通道播放并做并发限流，音乐淡入淡出切换。
    /// 音效资源为程序化生成的占位 WAV，便于后期替换为正式素材。
    /// </summary>
    // @trace AUD-001
    public sealed class AudioManager : MonoBehaviour
    {
        [SerializeField] private AudioSource _sfxSource;
        [SerializeField] private AudioSource _musicSource;
        [SerializeField] private int _maxConcurrentSfx = 4;

        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private readonly Dictionary<string, float> _lastPlayedTime = new Dictionary<string, float>();
        private readonly List<AudioSource> _sfxSources = new List<AudioSource>();

        private void Awake()
        {
            if (_sfxSource == null)
            {
                _sfxSource = gameObject.AddComponent<AudioSource>();
                _sfxSource.playOnAwake = false;
            }

            if (_musicSource == null)
            {
                _musicSource = gameObject.AddComponent<AudioSource>();
                _musicSource.playOnAwake = false;
                _musicSource.loop = true;
            }

            for (int i = 0; i < Mathf.Max(1, _maxConcurrentSfx); i++)
            {
                var go = new GameObject($"SfxVoice_{i}");
                go.transform.SetParent(transform, false);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                _sfxSources.Add(source);
            }
        }

        /// <summary>注册音效资源。</summary>
        public void RegisterClip(string id, AudioClip clip)
        {
            if (string.IsNullOrEmpty(id) || clip == null) return;
            _clips[id] = clip;
        }

        public void RegisterClips(Dictionary<string, AudioClip> clips)
        {
            if (clips == null) return;
            foreach (var pair in clips) _clips[pair.Key] = pair.Value;
        }

        /// <summary>播放音效。同一音效短时间重复触发做限流，防止叠加爆音。</summary>
        public void PlaySfx(string id, float volume = 1f)
        {
            if (!_clips.TryGetValue(id, out var clip)) return;

            float now = Time.unscaledTime;
            if (_lastPlayedTime.TryGetValue(id, out var last) && now - last < 0.04f) return;
            _lastPlayedTime[id] = now;

            var source = GetAvailableSource();
            if (source == null) return;

            source.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        private AudioSource GetAvailableSource()
        {
            for (int i = 0; i < _sfxSources.Count; i++)
            {
                if (!_sfxSources[i].isPlaying) return _sfxSources[i];
            }
            return _sfxSources.Count > 0 ? _sfxSources[0] : null;
        }

        /// <summary>音乐切换：淡出旧曲再淡入新曲，避免硬切。</summary>
        public void PlayMusic(AudioClip clip, float fadeSeconds = 0.8f)
        {
            if (_musicSource == null || clip == null) return;
            if (_musicSource.clip == clip && _musicSource.isPlaying) return;

            StartCoroutine(FadeMusic(clip, fadeSeconds));
        }

        private System.Collections.IEnumerator FadeMusic(AudioClip clip, float fadeSeconds)
        {
            if (_musicSource.clip != null && _musicSource.isPlaying)
            {
                float elapsed = 0f;
                float startVolume = _musicSource.volume;
                while (elapsed < fadeSeconds)
                {
                    elapsed += Time.unscaledDeltaTime;
                    _musicSource.volume = startVolume * (1f - elapsed / fadeSeconds);
                    yield return null;
                }
            }

            _musicSource.clip = clip;
            _musicSource.volume = 0f;
            _musicSource.Play();

            float fadeIn = 0f;
            while (fadeIn < fadeSeconds)
            {
                fadeIn += Time.unscaledDeltaTime;
                _musicSource.volume = Mathf.Clamp01(fadeIn / fadeSeconds);
                yield return null;
            }
            _musicSource.volume = 1f;
        }

        /// <summary>统一暂停（暂停界面用）。</summary>
        public void PauseAll()
        {
            foreach (var source in _sfxSources) source.Pause();
            if (_musicSource != null) _musicSource.Pause();
        }

        public void ResumeAll()
        {
            foreach (var source in _sfxSources) source.UnPause();
            if (_musicSource != null) _musicSource.UnPause();
        }
    }
}
