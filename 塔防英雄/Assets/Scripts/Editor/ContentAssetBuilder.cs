using System;
using System.Collections.Generic;
using System.IO;
using Game.Data;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Timeline;

namespace Game.Editor
{
    /// <summary>
    /// 内容资产生成器：把内容表（策划案数值）落成工程内的真实资产。
    /// 生成物：ScriptableObject 数值资产、PBR 材质、程序化 WAV 音效、
    /// 英雄动画状态机、开场 Timeline（镜头 / 动画 / 音效三轨）。
    /// 全部可重复执行（幂等），便于改数值后一键重建。
    /// </summary>
    // @trace NUM-002, NUM-003, NUM-004, NUM-006, LEV-001, ART-003, AUD-001, AUD-002, MECH-020
    public static class ContentAssetBuilder
    {
        public const string SettingsDir = "Assets/Settings";
        public const string MaterialDir = "Assets/Art/Materials";
        public const string AudioDir = "Assets/Audio";
        public const string AnimationDir = "Assets/Animations";
        public const string TemplateMaterialPath = MaterialDir + "/EW_MaterialTemplate.mat";

        /// <summary>音效清单：id → 时长（秒），与策划案 §10.1 一致。</summary>
        private static readonly Dictionary<string, float> SfxDurations = new Dictionary<string, float>
        {
            { "sfx_hit_flesh", 0.15f },
            { "sfx_hit_armor", 0.15f },
            { "sfx_hit_crit", 0.20f },
            { "sfx_skill_nova", 0.60f },
            { "sfx_skill_bulwark", 0.80f },
            { "sfx_build_tower", 0.40f },
            { "sfx_upgrade_tower", 0.40f },
            { "sfx_enemy_death", 0.30f },
            { "sfx_enemy_spawn", 0.50f },
            { "sfx_leak_base", 1.00f },
            { "sfx_hero_step", 0.15f },
            { "sfx_hero_hurt", 0.20f },
            { "sfx_hero_down", 1.20f },
            { "sfx_pickup_shard", 0.25f },
            { "sfx_switch_resonante", 0.70f },
            { "sfx_ui_click", 0.10f },
            { "sfx_ui_denied", 0.20f },
            { "sfx_boss_roar", 1.50f },
            { "sfx_cutscene_rumble", 3.00f },
            { "sfx_amb_wind_loop", 2.00f }
        };

        /// <summary>生成全部内容资产，返回便于校验的摘要。</summary>
        public static string CreateAll()
        {
            EnsureFolders();

            var summary = new List<string>();
            summary.Add(CreateDataAssets());
            summary.Add(CreateMaterials());
            summary.Add(CreateAudio());
            summary.Add(CreateAnimatorController());
            summary.Add(CreateTimeline());

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string result = string.Join("\n", summary);
            Debug.Log("[ContentAssetBuilder] 内容资产生成完成:\n" + result);
            return result;
        }

        private static void EnsureFolders()
        {
            EnsureFolder("Assets/Settings");
            EnsureFolder("Assets/Art");
            EnsureFolder(MaterialDir);
            EnsureFolder("Assets/Audio");
            EnsureFolder("Assets/Animations");
            EnsureFolder("Assets/Scenes");
            EnsureFolder("Assets/Prefabs");
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }
            AssetDatabase.CreateFolder(parent, leaf);
        }

        // ------------------------------------------------------------------
        // 数值资产
        // ------------------------------------------------------------------

        private static string CreateDataAssets()
        {
            var enemyAssets = new Dictionary<string, EnemyConfig>();
            foreach (var row in ContentTables.Enemies)
            {
                var config = LoadOrCreate<EnemyConfig>($"{SettingsDir}/EnemyConfig_{row.Id}.asset");
                config.Configure(row.Id, row.DisplayName, row.MaxHealth, row.MoveSpeed, row.Armor,
                    row.AttackDamage, row.AttackInterval, row.AttackRange, row.GoldReward,
                    row.CrystalChancePercent, row.CrystalAmount, row.BaseDamage,
                    row.AggroRadius, row.FleeHealthRatio, row.FleeDistance,
                    row.VisualScale, row.BodyColor);
                EditorUtility.SetDirty(config);
                enemyAssets[row.Id] = config;
            }

            var towerAssets = new Dictionary<string, TowerConfig>();
            foreach (var row in ContentTables.Towers)
            {
                var config = LoadOrCreate<TowerConfig>($"{SettingsDir}/TowerConfig_{row.Id}.asset");
                config.Configure(row.Id, row.DisplayName, row.Kind, row.BuildCost,
                    row.DamageBase, row.AttackInterval, row.AttackRange, row.MaxLevel,
                    row.SplashRadius, row.SplashFallbackRatio, row.SlowPercent, row.SlowDuration,
                    row.VisualScale, row.BodyColor);
                EditorUtility.SetDirty(config);
                towerAssets[row.Id] = config;
            }

            var heroConfig = LoadOrCreate<HeroConfig>($"{SettingsDir}/HeroConfig.asset");
            heroConfig.Configure(ContentTables.Hero.MaxHealth, ContentTables.Hero.MoveSpeed,
                ContentTables.Hero.TurnSpeedDegrees, ContentTables.Hero.KnockbackSpeed,
                ContentTables.Hero.RegenDelay, ContentTables.Hero.RegenPerSecond,
                ContentTables.Hero.HitStunSeconds, ContentTables.Hero.RespawnSeconds,
                ContentTables.Hero.AttackDamage, ContentTables.Hero.AttackInterval,
                ContentTables.Hero.AttackRange, ContentTables.Hero.AuraRadius,
                ContentTables.Hero.AuraAttackReduction, ContentTables.Hero.NovaLevels,
                ContentTables.Hero.BulwarkLevels, ContentTables.Hero.VisualScale,
                ContentTables.Hero.BodyColor);
            EditorUtility.SetDirty(heroConfig);

            var levelAssets = new List<LevelConfig>();
            foreach (var row in ContentTables.Levels)
            {
                var waves = new WaveDefinition[row.Waves.Length];
                for (int i = 0; i < row.Waves.Length; i++)
                {
                    var wave = row.Waves[i];
                    var compositions = new WaveComposition[wave.Composition.Length];
                    for (int j = 0; j < wave.Composition.Length; j++)
                    {
                        var c = wave.Composition[j];
                        compositions[j] = new WaveComposition(c.EnemyId, c.Count, c.SpawnInterval, c.FirstDelay);
                    }
                    waves[i] = new WaveDefinition(wave.Label, compositions, wave.IsBreather, wave.IsBoss);
                }

                var level = LoadOrCreate<LevelConfig>($"{SettingsDir}/LevelConfig_{row.LevelId}.asset");
                level.Configure(row.LevelId, row.DisplayName, row.PathPoints, row.BuildSlots,
                    row.BasePosition, row.HeroSpawnPosition, row.GroundSize,
                    row.BaseMaxHealth, row.StartingGold, row.WavePreviewSeconds, waves);
                EditorUtility.SetDirty(level);
                levelAssets.Add(level);
            }

            return $"数值资产：敌人 {enemyAssets.Count} / 塔 {towerAssets.Count} / 英雄 1 / 关卡 {levelAssets.Count}";
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        /// <summary>材质不是 ScriptableObject，需要单独走 new Material + CreateAsset。</summary>
        private static Material LoadOrCreateMaterial(string path, Shader shader)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;

            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // ------------------------------------------------------------------
        // 材质
        // ------------------------------------------------------------------

        private static string CreateMaterials()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null)
            {
                Debug.LogError("[ContentAssetBuilder] 未找到 URP/Lit 或 Standard 着色器。");
                return "材质：跳过（着色器缺失）";
            }

            var template = LoadOrCreateMaterial(TemplateMaterialPath, shader);
            template.shader = shader;
            if (template.HasProperty("_BaseColor")) template.SetColor("_BaseColor", Color.white);
            if (template.HasProperty("_Metallic")) template.SetFloat("_Metallic", 0.1f);
            if (template.HasProperty("_Smoothness")) template.SetFloat("_Smoothness", 0.35f);
            EditorUtility.SetDirty(template);

            CreatePaletteMaterial("EW_Ground", new Color32(0x4E, 0x55, 0x63, 0xFF), 0.05f, 0.15f, shader);
            CreatePaletteMaterial("EW_Path", new Color32(0x8A, 0x7A, 0x6C, 0xFF), 0.10f, 0.25f, shader);
            CreatePaletteMaterial("EW_Hero", new Color32(0xE8, 0x83, 0x3A, 0xFF), 0.10f, 0.35f, shader);
            CreatePaletteMaterial("EW_Enemy", new Color32(0x4A, 0x6F, 0xA5, 0xFF), 0.00f, 0.25f, shader);
            CreatePaletteMaterial("EW_Base", new Color32(0x3F, 0xD8, 0xC8, 0xFF), 0.20f, 0.95f, shader);
            CreatePaletteMaterial("EW_Effect", new Color32(0xE8, 0xC8, 0x8A, 0xFF), 0.00f, 0.70f, shader);

            return $"材质：模板 1 + 调色板 6（着色器 {shader.name}）";
        }

        private static void CreatePaletteMaterial(string name, Color color, float metallic, float smoothness, Shader shader)
        {
            string path = $"{MaterialDir}/{name}.mat";
            var material = LoadOrCreateMaterial(path, shader);
            material.shader = shader;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            else if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
        }

        // ------------------------------------------------------------------
        // 程序化音频
        // ------------------------------------------------------------------

        private static string CreateAudio()
        {
            int count = 0;
            foreach (var pair in SfxDurations)
            {
                string path = $"{AudioDir}/{pair.Key}.wav";
                float[] samples = Synthesize(pair.Key, pair.Value);
                File.WriteAllBytes(path, BuildWav(samples, 44100));
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer != null)
                {
                    importer.defaultSampleSettings = new AudioImporterSampleSettings
                    {
                        loadType = AudioClipLoadType.DecompressOnLoad,
                        compressionFormat = AudioCompressionFormat.Vorbis,
                        quality = 0.7f
                    };
                    importer.forceToMono = true;
                    importer.SaveAndReimport();
                }
                count++;
            }

            // 背景音乐：一条低频循环垫音
            string musicPath = $"{AudioDir}/bgm_ember_watch.wav";
            File.WriteAllBytes(musicPath, BuildWav(SynthesizeMusic(8f), 44100));
            AssetDatabase.ImportAsset(musicPath, ImportAssetOptions.ForceUpdate);
            var musicImporter = AssetImporter.GetAtPath(musicPath) as AudioImporter;
            if (musicImporter != null)
            {
                musicImporter.defaultSampleSettings = new AudioImporterSampleSettings
                {
                    loadType = AudioClipLoadType.CompressedInMemory,
                    compressionFormat = AudioCompressionFormat.Vorbis,
                    quality = 0.5f
                };
                musicImporter.forceToMono = true;
                musicImporter.SaveAndReimport();
            }

            return $"音频：音效 {count} + 音乐 1";
        }

        /// <summary>按音效 id 合成占位音频（正弦/噪声 + 包络）。</summary>
        private static float[] Synthesize(string id, float duration)
        {
            int rate = 44100;
            int count = Mathf.Max(1, Mathf.RoundToInt(rate * duration));
            var samples = new float[count];

            switch (id)
            {
                case "sfx_hit_flesh":
                    Fill(samples, rate, duration, t => Noise(t) * (1f - t) * 0.5f);
                    break;
                case "sfx_hit_armor":
                    Fill(samples, rate, duration, t => Mathf.Sin(2f * Mathf.PI * 320f * t) * (1f - t) * 0.45f);
                    break;
                case "sfx_hit_crit":
                    Fill(samples, rate, duration, t => Mathf.Sin(2f * Mathf.PI * (520f + 700f * t) * t) * (1f - t) * 0.5f);
                    break;
                case "sfx_skill_nova":
                    Fill(samples, rate, duration, t => Mathf.Sin(2f * Mathf.PI * (90f + 260f * t) * t) * (1f - t * 0.6f) * 0.6f);
                    break;
                case "sfx_skill_bulwark":
                    Fill(samples, rate, duration, t => Mathf.Sin(2f * Mathf.PI * 180f * t) * Mathf.Min(1f, t * 12f) * (1f - t) * 0.5f);
                    break;
                case "sfx_build_tower":
                    Fill(samples, rate, duration, t => (Mathf.Sin(2f * Mathf.PI * 140f * t) + Noise(t) * 0.4f) * (1f - t) * 0.5f);
                    break;
                case "sfx_upgrade_tower":
                    Fill(samples, rate, duration, t => Mathf.Sin(2f * Mathf.PI * (440f + 440f * t) * t) * (1f - t) * 0.45f);
                    break;
                case "sfx_enemy_death":
                    Fill(samples, rate, duration, t => Noise(t) * Mathf.Exp(-6f * t) * 0.55f);
                    break;
                case "sfx_enemy_spawn":
                    Fill(samples, rate, duration, t => Mathf.Sin(2f * Mathf.PI * (110f - 40f * t) * t) * Mathf.Min(1f, t * 8f) * 0.45f);
                    break;
                case "sfx_leak_base":
                    Fill(samples, rate, duration, t => (Mathf.Sin(2f * Mathf.PI * 78f * t) + Noise(t) * 0.25f) * (1f - t) * 0.6f);
                    break;
                case "sfx_hero_step":
                    Fill(samples, rate, duration, t => Noise(t) * (1f - t) * 0.22f);
                    break;
                case "sfx_hero_hurt":
                    Fill(samples, rate, duration, t => Mathf.Sin(2f * Mathf.PI * 240f * t) * (1f - t) * 0.5f);
                    break;
                case "sfx_hero_down":
                    Fill(samples, rate, duration, t => Mathf.Sin(2f * Mathf.PI * (200f - 140f * t) * t) * (1f - t) * 0.55f);
                    break;
                case "sfx_pickup_shard":
                    Fill(samples, rate, duration, t => Mathf.Sin(2f * Mathf.PI * (660f + 900f * t) * t) * (1f - t) * 0.4f);
                    break;
                case "sfx_switch_resonante":
                    Fill(samples, rate, duration, t => Mathf.Sin(2f * Mathf.PI * (300f + 420f * t) * t) * Mathf.Min(1f, t * 6f) * (1f - t) * 0.5f);
                    break;
                case "sfx_ui_click":
                    Fill(samples, rate, duration, t => Mathf.Sin(2f * Mathf.PI * 900f * t) * (1f - t) * 0.3f);
                    break;
                case "sfx_ui_denied":
                    Fill(samples, rate, duration, t => Mathf.Sin(2f * Mathf.PI * 160f * t) * (1f - t) * 0.35f);
                    break;
                case "sfx_boss_roar":
                    Fill(samples, rate, duration, t => (Mathf.Sin(2f * Mathf.PI * 62f * t) + Noise(t) * 0.45f) * Mathf.Min(1f, t * 4f) * (1f - t) * 0.7f);
                    break;
                case "sfx_cutscene_rumble":
                    Fill(samples, rate, duration, t => (Mathf.Sin(2f * Mathf.PI * 45f * t) + Noise(t) * 0.35f) * Mathf.Min(1f, t * 3f) * 0.75f);
                    break;
                case "sfx_amb_wind_loop":
                    Fill(samples, rate, duration, t => Noise(t) * 0.3f);
                    break;
                default:
                    Fill(samples, rate, duration, t => Mathf.Sin(2f * Mathf.PI * 440f * t) * (1f - t) * 0.4f);
                    break;
            }

            return samples;
        }

        private static float[] SynthesizeMusic(float duration)
        {
            int rate = 44100;
            int count = Mathf.RoundToInt(rate * duration);
            var samples = new float[count];
            float[] chord = { 110f, 138.6f, 164.8f, 220f };

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                float value = 0f;
                for (int c = 0; c < chord.Length; c++)
                {
                    float detune = 1f + 0.002f * Mathf.Sin(t * 0.7f + c);
                    value += Mathf.Sin(2f * Mathf.PI * chord[c] * detune * t);
                }
                value /= chord.Length;
                float envelope = Mathf.Min(1f, t * 2f) * Mathf.Min(1f, (duration - t) * 2f);
                samples[i] = value * envelope * 0.35f;
            }
            return samples;
        }

        private static void Fill(float[] samples, int rate, float duration, Func<float, float> generator)
        {
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate / Mathf.Max(0.001f, duration);
                samples[i] = generator(Mathf.Clamp01(t));
            }
        }

        private static float Noise(float t)
        {
            // 确定性伪随机，保证每次生成的波形一致
            float x = Mathf.Sin(t * 12.9898f) * 43758.5453f;
            return (x - Mathf.Floor(x)) * 2f - 1f;
        }

        private static byte[] BuildWav(float[] samples, int sampleRate)
        {
            int byteCount = samples.Length * 2;
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms))
                {
                    w.Write(new[] { 'R', 'I', 'F', 'F' });
                    w.Write(36 + byteCount);
                    w.Write(new[] { 'W', 'A', 'V', 'E' });
                    w.Write(new[] { 'f', 'm', 't', ' ' });
                    w.Write(16);
                    w.Write((short)1);
                    w.Write((short)1);
                    w.Write(sampleRate);
                    w.Write(sampleRate * 2);
                    w.Write((short)2);
                    w.Write((short)16);
                    w.Write(new[] { 'd', 'a', 't', 'a' });
                    w.Write(byteCount);
                    foreach (var s in samples)
                    {
                        w.Write((short)(Mathf.Clamp(s, -1f, 1f) * 32767f));
                    }
                }
                return ms.ToArray();
            }
        }

        // ------------------------------------------------------------------
        // 动画状态机
        // ------------------------------------------------------------------

        private static string CreateAnimatorController()
        {
            const string path = AnimationDir + "/Hero.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            }

            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Dead", AnimatorControllerParameterType.Bool);

            var stateMachine = controller.layers[0].stateMachine;

            var idle = GetOrAddState(stateMachine, "Idle");
            idle.motion = CreatePoseClip("Idle", 0f, 0f);

            var walk = GetOrAddState(stateMachine, "Walk");
            walk.motion = CreatePoseClip("Walk", 0.08f, 6f);

            var attack = GetOrAddState(stateMachine, "Attack");
            attack.motion = CreatePoseClip("Attack", 0.12f, 3f);

            var dead = GetOrAddState(stateMachine, "Dead");
            dead.motion = CreatePoseClip("Dead", -0.35f, 0f);

            stateMachine.defaultState = idle;

            EnsureTransition(idle, walk, "Speed", AnimatorConditionMode.Greater, 0.1f);
            EnsureTransition(walk, idle, "Speed", AnimatorConditionMode.Less, 0.1f);
            EnsureTriggerTransition(stateMachine, attack, "Attack");
            EnsureTriggerTransition(stateMachine, dead, "Dead");

            EditorUtility.SetDirty(controller);
            return "动画状态机：Idle / Walk / Attack / Dead 四态 + Speed/Attack/Dead 参数";
        }

        private static AnimatorState GetOrAddState(AnimatorStateMachine stateMachine, string name)
        {
            foreach (var child in stateMachine.states)
            {
                if (child.state != null && child.state.name == name) return child.state;
            }
            return stateMachine.AddState(name);
        }

        private static void EnsureTransition(AnimatorState from, AnimatorState to,
            string parameter, AnimatorConditionMode mode, float threshold)
        {
            foreach (var t in from.transitions)
            {
                if (t.destinationState == to) return;
            }

            var transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.duration = 0.12f;
            transition.AddCondition(mode, threshold, parameter);
        }

        private static void EnsureTriggerTransition(AnimatorStateMachine stateMachine, AnimatorState to, string trigger)
        {
            foreach (var t in stateMachine.anyStateTransitions)
            {
                if (t.destinationState == to) return;
            }

            var transition = stateMachine.AddAnyStateTransition(to);
            transition.hasExitTime = false;
            transition.duration = 0.08f;
            transition.AddCondition(AnimatorConditionMode.If, 0f, trigger);
        }

        /// <summary>
        /// 程序化姿态动画：四态片段只承担「状态载体」职责，不写任何根节点位移曲线。
        /// 根因备注：曾在片段里用 localPosition.y 做起伏，Animator 播放时会每帧覆盖根节点的
        /// localPosition（x、z 被压回 0），英雄被脚本移动后立刻弹回原点 —— 起伏表现统一交给
        /// ActorAnimatorDriver 用「增量偏移」叠加到 Y 轴，绝不触碰根节点位置曲线。
        /// </summary>
        private static AnimationClip CreatePoseClip(string name, float amplitude, float frequency)
        {
            string path = $"{AnimationDir}/{name}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }

            clip.name = name;
            clip.frameRate = 30f;
            clip.legacy = false;
            // 幂等：清掉旧版本写入的根节点位置曲线，避免残留曲线继续锁死角色位移
            clip.ClearCurves();
            clip.wrapMode = WrapMode.Loop;
            EditorUtility.SetDirty(clip);
            return clip;
        }

        // ------------------------------------------------------------------
        // 过场 Timeline：镜头 / 动画 / 音效三轨
        // ------------------------------------------------------------------

        private static string CreateTimeline()
        {
            const string path = AnimationDir + "/IntroTimeline.playable";
            var timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>(path);
            if (timeline == null)
            {
                timeline = ScriptableObject.CreateInstance<TimelineAsset>();
                AssetDatabase.CreateAsset(timeline, path);
            }

            // 清掉旧轨道，保证重复执行结果一致
            foreach (var track in timeline.GetOutputTracks())
            {
                if (track != null) timeline.DeleteTrack(track);
            }

            // 轨道一：镜头轨道（Animation Track 驱动主相机）
            var cameraTrack = timeline.CreateTrack<AnimationTrack>(null, "镜头轨道 CameraTrack");
            var cameraClip = cameraTrack.CreateClip<AnimationPlayableAsset>();
            cameraClip.displayName = "镜头推进 6s";
            ((AnimationPlayableAsset)cameraClip.asset).clip = CreateCameraMoveClip();
            ((AnimationPlayableAsset)cameraClip.asset).loop = AnimationPlayableAsset.LoopMode.UseSourceAsset;
            cameraClip.start = 0f;
            cameraClip.duration = 6f;

            // 轨道二：英雄动画轨道
            var heroTrack = timeline.CreateTrack<AnimationTrack>(null, "英雄动画轨道 HeroTrack");
            var heroClip = heroTrack.CreateClip<AnimationPlayableAsset>();
            heroClip.displayName = "英雄蓄势";
            ((AnimationPlayableAsset)heroClip.asset).clip = CreateHeroFlourishClip();
            ((AnimationPlayableAsset)heroClip.asset).loop = AnimationPlayableAsset.LoopMode.UseSourceAsset;
            heroClip.start = 0f;
            heroClip.duration = 6f;

            // 轨道三：音效轨道
            var audioTrack = timeline.CreateTrack<AudioTrack>(null, "音效轨道 AudioTrack");

            var rumble = audioTrack.CreateClip<AudioPlayableAsset>();
            rumble.displayName = "sfx_cutscene_rumble";
            ((AudioPlayableAsset)rumble.asset).clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/sfx_cutscene_rumble.wav");
            rumble.start = 0f;
            rumble.duration = 3f;

            var roar = audioTrack.CreateClip<AudioPlayableAsset>();
            roar.displayName = "sfx_boss_roar";
            ((AudioPlayableAsset)roar.asset).clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/sfx_boss_roar.wav");
            roar.start = 3.2f;
            roar.duration = 1.5f;

            EditorUtility.SetDirty(timeline);
            AssetDatabase.SaveAssets();
            return "过场 Timeline：镜头轨道 + 英雄动画轨道 + 音效轨道（6s）";
        }

        /// <summary>相机推进动画：从高处远景缓缓推近到英雄。</summary>
        private static AnimationClip CreateCameraMoveClip()
        {
            string path = AnimationDir + "/IntroCameraMove.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }

            clip.name = "IntroCameraMove";
            clip.frameRate = 30f;
            clip.legacy = false;

            // 局部位置：从 (0, 18, -22) 推到 (0, 6.5, -9)
            clip.SetCurve("", typeof(Transform), "localPosition.x",
                AnimationCurve.Linear(0f, 0f, 6f, 0f));
            clip.SetCurve("", typeof(Transform), "localPosition.y",
                AnimationCurve.EaseInOut(0f, 18f, 6f, 6.5f));
            clip.SetCurve("", typeof(Transform), "localPosition.z",
                AnimationCurve.EaseInOut(0f, -22f, 6f, -9f));
            clip.SetCurve("", typeof(Transform), "localEulerAnglesRaw.x",
                AnimationCurve.Linear(0f, 62f, 6f, 48f));
            clip.SetCurve("", typeof(Transform), "localEulerAnglesRaw.y",
                AnimationCurve.Linear(0f, 0f, 6f, 12f));
            clip.SetCurve("", typeof(Transform), "localEulerAnglesRaw.z",
                AnimationCurve.Linear(0f, 0f, 6f, 0f));

            EditorUtility.SetDirty(clip);
            return clip;
        }

        /// <summary>英雄动作：剑抬起再落下。</summary>
        private static AnimationClip CreateHeroFlourishClip()
        {
            string path = AnimationDir + "/IntroHeroFlourish.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }

            clip.name = "IntroHeroFlourish";
            clip.frameRate = 30f;
            clip.legacy = false;

            // 只做旋转动作：绝不写 localPosition 曲线 —— 否则 Timeline 播放期间会把英雄钉在 (0,*,0)，
            // 过场结束后英雄会离开关卡配置的出生点。先清空旧曲线，避免历史残留的位置曲线继续生效。
            clip.ClearCurves();
            clip.SetCurve("", typeof(Transform), "localEulerAnglesRaw.y",
                new AnimationCurve(
                    new Keyframe(0f, 0f),
                    new Keyframe(2.2f, -70f),
                    new Keyframe(4.2f, 40f),
                    new Keyframe(6f, 0f)));

            EditorUtility.SetDirty(clip);
            return clip;
        }
    }
}
