using System;
using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace Game.Presentation
{
    // 新音色优先，场景原有的音频引用仍可作后备。各声部独占一个 AudioSource。
    public sealed class AudioManager : MonoBehaviour
    {
        public static AudioManager Active { get; private set; }
        [SerializeField] AudioSource _sfxSource;
        [SerializeField] AudioSource _musicSource;
        [SerializeField, Range(4, 12)] int _maxConcurrentSfx = 8;

        const float EffectsGain = .50f, UiGain = .59f, MusicGain = .315f;
        const string MusicVolumeKey = "EmberWatch.Audio.Music.v1";
        const string SfxVolumeKey = "EmberWatch.Audio.Sfx.v1";
        sealed class Sound
        {
            public AudioClip main, alternate;
            public float nextAt;
            public int take;
        }

        sealed class Voice
        {
            public AudioSource source;
            public int priority;
            public int frame = -1;
            public float began = -1;
        }

        readonly Dictionary<string, Sound> clips = new Dictionary<string, Sound>();
        Voice[] voices;
        AudioClip score, pendingMusic;
        float musicLevel, duck = 1f, duckUntil, musicFade = .8f;
        float contactUntil;
        int clearFrame = -1;
        bool paused, holdTails;
        float musicVolume = 1f, sfxVolume = 1f;

        public float MusicVolume => musicVolume;
        public float SfxVolume => sfxVolume;

        void Awake()
        {
            Active = this;
            musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey, 1f));
            sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumeKey, 1f));
            if (!_musicSource) _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.playOnAwake = false;
            _musicSource.loop = true;
            if (!_sfxSource) _sfxSource = NewSource("UI");
            voices = new Voice[Mathf.Clamp(_maxConcurrentSfx, 4, 12)];
            for (int i = 0; i < voices.Length; i++)
                voices[i] = new Voice { source = NewSource("SfxVoice_" + i) };

            // 导入顺序不固定。先到的第二条录音也应留在同一个声部。
            foreach (var clip in Resources.LoadAll<AudioClip>("WatchAudio"))
            {
                string name = clip.name;
                if (name == "ew_watch") { score = clip; continue; }
                if (!name.StartsWith("ew_sfx_", StringComparison.Ordinal)) continue;
                bool alt = name.EndsWith("_b", StringComparison.Ordinal);
                string id = name.Substring(3, name.Length - (alt ? 5 : 3));
                var sound = Entry(id);
                if (alt) sound.alternate = clip;
                else sound.main = clip;
            }
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
        }

        /// <summary>设置音乐音量，使用平方曲线让低音量段更容易精确调整。</summary>
        public void SetMusicVolume(float value, bool persist = true)
        {
            musicVolume = Mathf.Clamp01(value);
            if (persist) { PlayerPrefs.SetFloat(MusicVolumeKey, musicVolume); PlayerPrefs.Save(); }
            ApplyMusicVolume();
        }

        /// <summary>设置战斗和界面音效音量。</summary>
        public void SetSfxVolume(float value, bool persist = true)
        {
            sfxVolume = Mathf.Clamp01(value);
            if (persist) { PlayerPrefs.SetFloat(SfxVolumeKey, sfxVolume); PlayerPrefs.Save(); }
        }

        AudioSource NewSource(string label)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            return source;
        }

        Sound Entry(string id)
        {
            if (!clips.TryGetValue(id, out Sound sound)) clips.Add(id, sound = new Sound());
            return sound;
        }

        public void RegisterClip(string id, AudioClip clip)
        {
            if (string.IsNullOrEmpty(id) || !clip) return;
            var sound = Entry(id);
            if (!sound.main) sound.main = clip;
        }

        public void RegisterClips(Dictionary<string, AudioClip> collection)
        {
            if (collection == null) return;
            foreach (var item in collection) RegisterClip(item.Key, item.Value);
        }

        void OnEnable()
        {
            GameEvents.MeleeSwing += Slash;
            GameEvents.HeroAbilityUsed += Ability;
            GameEvents.HeroDeathEffect += HeroDown;
            GameEvents.CombatCue += Cue;
            GameEvents.WaveCleared += WaveCleared;
        }

        void OnDisable()
        {
            GameEvents.MeleeSwing -= Slash;
            GameEvents.HeroAbilityUsed -= Ability;
            GameEvents.HeroDeathEffect -= HeroDown;
            GameEvents.CombatCue -= Cue;
            GameEvents.WaveCleared -= WaveCleared;
        }

        void WaveCleared(int index) => clearFrame = Time.frameCount;
        void HeroDown(Vector3 point) => Play("sfx_hero_down", .83f, 4, .45f);

        void Slash(Vector3 point, Vector3 forward, int stage)
        {
            // 命中事件和扣血在同一帧。避免再叠普通受击声或重复播放反击、终结技。
            contactUntil = Time.unscaledTime + .061f;
            string id = stage == 4 ? "sfx_counter" : stage == 3 ? "sfx_sweep" :
                stage == 2 ? "sfx_blade2" : "sfx_blade1";
            Play(id, stage == 4 ? .89f : .79f, stage == 4 ? 4 : 3, .04f, Pan(point));
        }

        void Ability(string id)
        {
            switch (id)
            {
                case "parry":  Play("sfx_parry", .93f, 4, .095f); break;
                case "block":  Play("sfx_block", .69f, 3, .13f); break;
                case "windup": Play("sfx_windup", .71f, 3, .19f); break;
                case "slam":   Play("sfx_slam", .76f, 3, .15f); break;
                case "fury":   Play("sfx_fury", .76f, 3, .32f); break;
                case "frost":  Play("sfx_frost", .85f, 3, .14f); break;
                case "heal":   Play("sfx_heal", .72f, 3, .14f); break;
                case "sun":    Play("sfx_sun", .84f, 3, .14f); break;
                case "nova":   Play("sfx_skill_nova", .77f, 3, .14f); break;
            }
        }

        void Cue(string id, Vector3 point)
        {
            switch (id)
            {
                case "hurt":   Play("sfx_hero_hurt", .67f, 3, .19f); break;
                case "gold":   Play("sfx_gold", .79f, 4, .15f); break;
                case "arc":    Play("sfx_arc", .53f, 2, .14f, Pan(point)); break;
                case "cannon": Play("sfx_cannon", .58f, 2, .15f, Pan(point)); break;
                case "blast":  Play("sfx_blast", .48f, 1, .15f, Pan(point)); break;
                case "ignite": Play("sfx_ignite", .31f, 1, .21f, Pan(point)); break;
            }
        }

        static float Pan(Vector3 point)
        {
            var rig = CameraRig.Active;
            if (!rig) return 0;
            float lateral = Vector3.Dot(point - rig.transform.position, rig.transform.right);
            return Mathf.Clamp(lateral * (rig.Mode == CameraMode.Tactical ? .024f : .072f), -.36f, .36f);
        }

        public void PlaySfx(string id, float volume = 1f)
        {
            switch (id)
            {
                case "sfx_hit_flesh":
                    if (Time.unscaledTime >= contactUntil) Play(id, volume, 0, .13f);
                    break;
                case "sfx_enemy_death": Play(id, volume, 1, .14f); break;
                case "sfx_boon": case "sfx_evolve": case "sfx_ui_click": case "sfx_ui_denied":
                    Play(id, volume, 2, .05f, ui: true);
                    break;
                case "sfx_victory": case "sfx_leak_base":
                    Play(id, volume, 4, .35f);
                    break;
                default: Play(id, volume, 2, .06f); break;
            }
        }

        void Play(string id, float volume, int priority, float interval, float pan = 0, bool ui = false)
        {
            if ((!ui && paused) || !isActiveAndEnabled || string.IsNullOrEmpty(id) || volume <= 0 ||
                !clips.TryGetValue(id, out Sound sound) || !sound.main) return;
            float now = Time.unscaledTime;
            if (now < sound.nextAt) return;
            var source = ui ? _sfxSource : Acquire(priority);
            if (!source) return;
            sound.nextAt = now + interval;
            int n = sound.take++;
            bool vary = sound.alternate;
            var clip = vary && (n & 1) != 0 ? sound.alternate : sound.main;
            // 局部轮换，不消耗掉落、选牌和战斗随机数。单次变调不超过半个半音。
            source.pitch = vary ? 1f + (((n * 5 + 3) & 7) - 3.5f) * .0075f : 1f;
            source.panStereo = pan;
            float category = ui ? UiGain : EffectsGain * Headroom(now, priority);
            source.volume = Mathf.Clamp01(volume) * category * sfxVolume * sfxVolume;
            source.clip = clip;
            source.Play();
            if (priority >= 4) duckUntil = now + (clip.length > 1f ? .7f : .22f);
        }

        // 45 毫秒内的连续触发共用峰值余量。普通组合与同帧首领命中、格挡保留原动态。
        float Headroom(float now, int priority)
        {
            int recent = 0;
            foreach (var item in voices)
                if (now - item.began < .045f) recent++;
            if (recent <= 2) return 1f;
            return Mathf.Max(priority >= 4 ? .71f : .45f, 2f / recent);
        }

        AudioSource Acquire(int priority)
        {
            Voice slot = null;
            foreach (var item in voices)
            {
                if (!item.source.isPlaying && item.frame != Time.frameCount) { slot = item; break; }
                if (item.priority >= priority) continue;
                if (slot == null || item.priority < slot.priority ||
                    (item.priority == slot.priority && item.frame < slot.frame)) slot = item;
            }
            if (slot == null) return null;
            slot.began = Time.unscaledTime;
            slot.frame = Time.frameCount;
            slot.priority = priority;
            return slot.source;
        }

        public void PlayMusic(AudioClip clip, float fadeSeconds = .8f)
        {
            if (!clip) return;
            if (score && clip.name == "bgm_ember_watch") clip = score;
            if (_musicSource.clip == clip && (_musicSource.isPlaying || paused))
            {
                pendingMusic = null;
                return;
            }
            musicFade = Mathf.Max(.001f, fadeSeconds);
            pendingMusic = clip;
            if (!_musicSource.clip || !_musicSource.isPlaying) StartTrack();
        }

        void StartTrack()
        {
            _musicSource.clip = pendingMusic;
            pendingMusic = null;
            musicLevel = _musicSource.volume = 0;
            _musicSource.Play();
            if (paused) _musicSource.Pause();
        }

        void Update()
        {
            if (paused || !_musicSource.clip) return;
            float dt = Time.unscaledDeltaTime;
            musicLevel = Mathf.MoveTowards(musicLevel, pendingMusic ? 0f : 1f, dt / musicFade);
            if (pendingMusic && musicLevel <= 0) StartTrack();
            bool dip = Time.unscaledTime < duckUntil;
            duck = Mathf.MoveTowards(duck, dip ? .63f : 1f, dt * (dip ? 10f : 1.15f));
            ApplyMusicVolume();
        }

        void ApplyMusicVolume()
        {
            if (_musicSource) _musicSource.volume = MusicGain * musicLevel * duck * musicVolume * musicVolume;
        }

        public void PauseAll()
        {
            if (paused) return;
            paused = true;
            _musicSource.Pause();
            // 清波后立即选卡，最后一击可自然衰减，避免选完再听到上一波的死亡声。
            holdTails = clearFrame != Time.frameCount;
            if (holdTails) foreach (var item in voices) item.source.Pause();
        }

        public void ResumeAll()
        {
            if (!paused) return;
            paused = false;
            _musicSource.UnPause();
            if (holdTails) foreach (var item in voices) item.source.UnPause();
            holdTails = false;
        }

        public void ResetForLevel()
        {
            foreach (var item in voices)
            {
                item.source.Stop();
                item.frame = -1;
                item.began = -1;
            }
            _sfxSource.Stop();
            foreach (var sound in clips.Values) sound.nextAt = 0;
            paused = holdTails = false;
            clearFrame = -1;
            contactUntil = duckUntil = 0;
            duck = 1;
            _musicSource.UnPause();
            ApplyMusicVolume();
        }
    }
}
