using UnityEngine;

namespace Game.Data
{
    /// <summary>
    /// 内容表：策划案里全部可调数值的唯一出处。
    /// 编辑器工具据此生成 Assets/Settings 下的 ScriptableObject 数据资产；
    /// 运行期只读资产，玩法脚本不写死数字。
    ///
    /// 数值口径与策划案 §7.2 / §8 一一对应，威胁值 T = HP × 速度 ÷ 10。
    /// </summary>
    // @trace NUM-002, NUM-003, NUM-004, NUM-005, NUM-006, LEV-001, LEV-002, LEV-003, LEV-004
    public static class ContentTables
    {
        /// <summary>难度系数 D 的统一基准：L1 首波总威胁值 6 × 12.0 = 72.0（策划案 §7.2）。</summary>
        public const float DifficultyBaseline = 72f;

        // ---------------------------------------------------------------
        // 敌人
        // ---------------------------------------------------------------
        public struct EnemyRow
        {
            public string Id;
            public string DisplayName;
            public int MaxHealth;
            public float MoveSpeed;
            public float Armor;
            public int AttackDamage;
            public float AttackInterval;
            public float AttackRange;
            public int GoldReward;
            public int CrystalChancePercent;
            public int CrystalAmount;
            public int BaseDamage;
            public float AggroRadius;
            public float FleeHealthRatio;
            public float FleeDistance;
            public Vector3 VisualScale;
            public Color BodyColor;

            public float ThreatValue => MaxHealth * MoveSpeed / 10f;
        }

        public static readonly EnemyRow[] Enemies =
        {
            new EnemyRow
            {
                Id = "grunt", DisplayName = "小怪",
                MaxHealth = 60, MoveSpeed = 2.0f, Armor = 0f,
                AttackDamage = 8, AttackInterval = 1.0f, AttackRange = 1.2f,
                GoldReward = 5, CrystalChancePercent = 0, CrystalAmount = 0, BaseDamage = 1,
                AggroRadius = 0f, FleeHealthRatio = 0f, FleeDistance = 6f,
                VisualScale = new Vector3(1.0f, 1.2f, 1.0f),
                BodyColor = new Color32(0x4A, 0x6F, 0xA5, 0xFF)
            },
            new EnemyRow
            {
                Id = "runner", DisplayName = "疾行者",
                MaxHealth = 40, MoveSpeed = 3.6f, Armor = 1f,
                AttackDamage = 6, AttackInterval = 0.8f, AttackRange = 1.0f,
                GoldReward = 6, CrystalChancePercent = 0, CrystalAmount = 0, BaseDamage = 1,
                AggroRadius = 4.5f, FleeHealthRatio = 0.3f, FleeDistance = 6f,
                VisualScale = new Vector3(0.7f, 0.9f, 0.7f),
                BodyColor = new Color32(0x3F, 0xD8, 0xC8, 0xFF)
            },
            new EnemyRow
            {
                Id = "brute", DisplayName = "石卫",
                MaxHealth = 160, MoveSpeed = 1.3f, Armor = 6f,
                AttackDamage = 18, AttackInterval = 1.4f, AttackRange = 1.6f,
                GoldReward = 14, CrystalChancePercent = 40, CrystalAmount = 2, BaseDamage = 2,
                AggroRadius = 5.5f, FleeHealthRatio = 0f, FleeDistance = 6f,
                VisualScale = new Vector3(1.6f, 1.6f, 1.6f),
                BodyColor = new Color32(0xD9, 0x43, 0x2F, 0xFF)
            },
            new EnemyRow
            {
                Id = "boss", DisplayName = "余烬领主",
                MaxHealth = 900, MoveSpeed = 1.0f, Armor = 12f,
                AttackDamage = 35, AttackInterval = 1.6f, AttackRange = 2.2f,
                GoldReward = 120, CrystalChancePercent = 100, CrystalAmount = 8, BaseDamage = 10,
                AggroRadius = 6f, FleeHealthRatio = 0f, FleeDistance = 6f,
                VisualScale = new Vector3(2.6f, 3.0f, 2.6f),
                BodyColor = new Color32(0xE8, 0x83, 0x3A, 0xFF)
            }
        };

        // ---------------------------------------------------------------
        // 塔
        // ---------------------------------------------------------------
        public struct TowerRow
        {
            public string Id;
            public string DisplayName;
            public TowerConfig.TowerKind Kind;
            public int BuildCost;
            public float DamageBase;
            public float AttackInterval;
            public float AttackRange;
            public int MaxLevel;
            public float SplashRadius;
            public float SplashFallbackRatio;
            public float SlowPercent;
            public float SlowDuration;
            public Vector3 VisualScale;
            public Color BodyColor;
        }

        public static readonly TowerRow[] Towers =
        {
            new TowerRow
            {
                Id = "arrow", DisplayName = "箭塔", Kind = TowerConfig.TowerKind.Arrow,
                BuildCost = 100, DamageBase = 12f, AttackInterval = 1.0f, AttackRange = 8f,
                MaxLevel = 3, SplashRadius = 0f, SplashFallbackRatio = 0.5f,
                SlowPercent = 0f, SlowDuration = 1.5f,
                VisualScale = new Vector3(1f, 2f, 1f),
                BodyColor = new Color32(0xE8, 0x83, 0x3A, 0xFF)
            },
            new TowerRow
            {
                Id = "cannon", DisplayName = "炮塔", Kind = TowerConfig.TowerKind.Cannon,
                BuildCost = 160, DamageBase = 18f, AttackInterval = 1.6f, AttackRange = 7f,
                MaxLevel = 3, SplashRadius = 2.5f, SplashFallbackRatio = 0.5f,
                SlowPercent = 0f, SlowDuration = 1.5f,
                VisualScale = new Vector3(1.3f, 1.6f, 1.3f),
                BodyColor = new Color32(0xD9, 0x43, 0x2F, 0xFF)
            },
            new TowerRow
            {
                Id = "frost", DisplayName = "冰霜塔", Kind = TowerConfig.TowerKind.Frost,
                BuildCost = 140, DamageBase = 6f, AttackInterval = 0.8f, AttackRange = 7f,
                MaxLevel = 3, SplashRadius = 0f, SplashFallbackRatio = 0.5f,
                SlowPercent = 0.3f, SlowDuration = 1.5f,
                VisualScale = new Vector3(0.9f, 1.8f, 0.9f),
                BodyColor = new Color32(0x3F, 0xD8, 0xC8, 0xFF)
            }
        };

        // ---------------------------------------------------------------
        // 英雄
        // ---------------------------------------------------------------
        public struct HeroRow
        {
            public int MaxHealth;
            public float MoveSpeed;
            public float TurnSpeedDegrees;
            public float KnockbackSpeed;
            public float RegenDelay;
            public float RegenPerSecond;
            public float HitStunSeconds;
            public float RespawnSeconds;
            public float AttackDamage;
            public float AttackInterval;
            public float AttackRange;
            public float AuraRadius;
            public float AuraAttackReduction;
            public Vector3 VisualScale;
            public Color BodyColor;
            public HeroConfig.AbilityLevel[] NovaLevels;
            public HeroConfig.AbilityLevel[] BulwarkLevels;
        }

        public static readonly HeroRow Hero = new HeroRow
        {
            MaxHealth = 200,
            MoveSpeed = 5.5f,
            TurnSpeedDegrees = 720f,
            KnockbackSpeed = 7f,
            RegenDelay = 4f,
            RegenPerSecond = 3f,
            HitStunSeconds = 0.15f,
            RespawnSeconds = 5f,
            AttackDamage = 16f,
            AttackInterval = 0.6f,
            AttackRange = 2.2f,
            AuraRadius = 6f,
            AuraAttackReduction = 0.15f,
            VisualScale = new Vector3(0.9f, 1.8f, 0.9f),
            BodyColor = new Color32(0xE8, 0x83, 0x3A, 0xFF),
            // Q 裂地冲击：半径 / 伤害 / 冷却 / 晶石花费 / 持续
            NovaLevels = new[]
            {
                new HeroConfig.AbilityLevel(2.5f, 22f, 8f, 0, 0f),
                new HeroConfig.AbilityLevel(3.2f, 30f, 8f, 6, 0f),
                new HeroConfig.AbilityLevel(3.8f, 38f, 6.5f, 12, 0f)
            },
            // W 守护壁垒：半径 / 伤害 / 冷却 / 晶石花费 / 持续
            BulwarkLevels = new[]
            {
                new HeroConfig.AbilityLevel(0f, 0f, 20f, 0, 4f),
                new HeroConfig.AbilityLevel(0f, 0f, 20f, 8, 4f),
                new HeroConfig.AbilityLevel(0f, 0f, 18f, 14, 5f)
            }
        };

        // ---------------------------------------------------------------
        // 关卡
        // ---------------------------------------------------------------
        public struct LevelRow
        {
            public string LevelId;
            public string DisplayName;
            public Vector3[] PathPoints;
            public Vector3[] BuildSlots;
            public Vector3 BasePosition;
            public Vector3 HeroSpawnPosition;
            public float GroundSize;
            public int BaseMaxHealth;
            public int StartingGold;
            public float WavePreviewSeconds;
            public WaveRow[] Waves;
        }

        public struct WaveRow
        {
            public string Label;
            public bool IsBreather;
            public bool IsBoss;
            public CompositionRow[] Composition;
        }

        public struct CompositionRow
        {
            public string EnemyId;
            public int Count;
            public float SpawnInterval;
            public float FirstDelay;

            public CompositionRow(string enemyId, int count, float spawnInterval, float firstDelay)
            {
                EnemyId = enemyId;
                Count = count;
                SpawnInterval = spawnInterval;
                FirstDelay = firstDelay;
            }
        }

        private static CompositionRow[] C(params CompositionRow[] rows) => rows;

        public static readonly LevelRow[] Levels =
        {
            // ---------------- L1 余烬前哨：直角折线，5 段 ----------------
            new LevelRow
            {
                LevelId = "L1",
                DisplayName = "余烬前哨",
                PathPoints = new[]
                {
                    new Vector3(-14f, 0f, 6f),
                    new Vector3(-6f, 0f, 6f),
                    new Vector3(-6f, 0f, -4f),
                    new Vector3(2f, 0f, -4f),
                    new Vector3(2f, 0f, 5f),
                    new Vector3(13.5f, 0f, 5f)
                },
                BuildSlots = new[]
                {
                    new Vector3(-10f, 0f, 8.2f),
                    new Vector3(-8.2f, 0f, 1f),
                    new Vector3(-8.2f, 0f, -2f),
                    new Vector3(-3.8f, 0f, -6.2f),
                    new Vector3(-1f, 0f, -1.8f),
                    new Vector3(4.2f, 0f, -1f),
                    new Vector3(4.2f, 0f, 2.8f),
                    new Vector3(9f, 0f, 7.2f),
                    new Vector3(9f, 0f, 2.8f)
                },
                BasePosition = new Vector3(14.5f, 0f, 5f),
                HeroSpawnPosition = new Vector3(0f, 0f, 8.5f),
                GroundSize = 40f,
                BaseMaxHealth = 20,
                StartingGold = 220,
                WavePreviewSeconds = 3f,
                Waves = new[]
                {
                    new WaveRow
                    {
                        Label = "W1 试探", IsBreather = false, IsBoss = false,
                        Composition = C(new CompositionRow("grunt", 6, 0.9f, 0f))
                    },
                    new WaveRow
                    {
                        Label = "W2 推进", IsBreather = false, IsBoss = false,
                        Composition = C(new CompositionRow("grunt", 9, 0.8f, 0f))
                    },
                    new WaveRow
                    {
                        Label = "W3 喘息", IsBreather = true, IsBoss = false,
                        Composition = C(new CompositionRow("grunt", 6, 0.8f, 0f), new CompositionRow("runner", 2, 0.6f, 0.6f))
                    },
                    new WaveRow
                    {
                        Label = "W4 围攻", IsBreather = false, IsBoss = false,
                        Composition = C(new CompositionRow("grunt", 8, 0.7f, 0f), new CompositionRow("runner", 5, 0.5f, 0.8f))
                    },
                    new WaveRow
                    {
                        Label = "W5 喘息", IsBreather = true, IsBoss = false,
                        Composition = C(new CompositionRow("grunt", 8, 0.7f, 0f), new CompositionRow("runner", 4, 0.5f, 0.8f))
                    },
                    new WaveRow
                    {
                        Label = "W6 首领", IsBreather = false, IsBoss = true,
                        Composition = C(new CompositionRow("boss", 1, 1f, 0f), new CompositionRow("grunt", 8, 0.6f, 1.2f),
                            new CompositionRow("runner", 6, 0.45f, 0.8f), new CompositionRow("brute", 3, 1.2f, 2.4f))
                    }
                }
            },

            // ---------------- L2 断裂回廊：双回环，7 段 ----------------
            new LevelRow
            {
                LevelId = "L2",
                DisplayName = "断裂回廊",
                PathPoints = new[]
                {
                    new Vector3(-15f, 0f, 10f),
                    new Vector3(-15f, 0f, -10f),
                    new Vector3(-5f, 0f, -10f),
                    new Vector3(-5f, 0f, 10f),
                    new Vector3(5f, 0f, 10f),
                    new Vector3(5f, 0f, -10f),
                    new Vector3(15f, 0f, -10f),
                    new Vector3(15f, 0f, 8f)
                },
                BuildSlots = new[]
                {
                    new Vector3(-17.2f, 0f, 0f),
                    new Vector3(-12.8f, 0f, 6f),
                    new Vector3(-12.8f, 0f, -4f),
                    new Vector3(-7.2f, 0f, -12.2f),
                    new Vector3(-2.8f, 0f, 12.2f),
                    new Vector3(2.8f, 0f, 12.2f),
                    new Vector3(7.2f, 0f, 7.8f),
                    new Vector3(2.8f, 0f, -2f),
                    new Vector3(7.2f, 0f, -12.2f),
                    new Vector3(12.8f, 0f, -12.2f),
                    new Vector3(17.2f, 0f, 0f),
                    new Vector3(12.8f, 0f, 5.8f)
                },
                BasePosition = new Vector3(15.8f, 0f, 8f),
                HeroSpawnPosition = new Vector3(-10f, 0f, 0f),
                GroundSize = 40f,
                BaseMaxHealth = 20,
                StartingGold = 220,
                WavePreviewSeconds = 3f,
                Waves = new[]
                {
                    new WaveRow
                    {
                        Label = "W1 试探", IsBreather = false, IsBoss = false,
                        Composition = C(new CompositionRow("grunt", 10, 0.85f, 0f), new CompositionRow("runner", 4, 0.5f, 0.8f))
                    },
                    new WaveRow
                    {
                        Label = "W2 推进", IsBreather = false, IsBoss = false,
                        Composition = C(new CompositionRow("grunt", 8, 0.7f, 0f), new CompositionRow("runner", 6, 0.45f, 0.8f),
                            new CompositionRow("brute", 2, 1.1f, 1.6f))
                    },
                    new WaveRow
                    {
                        Label = "W3 喘息", IsBreather = true, IsBoss = false,
                        Composition = C(new CompositionRow("grunt", 10, 0.7f, 0f), new CompositionRow("runner", 5, 0.45f, 0.8f))
                    },
                    new WaveRow
                    {
                        Label = "W4 围攻", IsBreather = false, IsBoss = false,
                        Composition = C(new CompositionRow("grunt", 12, 0.6f, 0f), new CompositionRow("runner", 8, 0.4f, 0.8f),
                            new CompositionRow("brute", 3, 1f, 1.4f))
                    },
                    new WaveRow
                    {
                        Label = "W5 喘息", IsBreather = true, IsBoss = false,
                        Composition = C(new CompositionRow("grunt", 8, 0.65f, 0f), new CompositionRow("runner", 8, 0.4f, 0.8f),
                            new CompositionRow("brute", 3, 1f, 1.4f))
                    },
                    new WaveRow
                    {
                        Label = "W6 首领", IsBreather = false, IsBoss = true,
                        Composition = C(new CompositionRow("boss", 1, 1f, 0f), new CompositionRow("grunt", 12, 0.55f, 1.2f),
                            new CompositionRow("runner", 8, 0.4f, 0.8f), new CompositionRow("brute", 6, 0.9f, 2.4f))
                    }
                }
            },

            // ---------------- L3 熔核祭坛：螺旋收束，9 段 ----------------
            new LevelRow
            {
                LevelId = "L3",
                DisplayName = "熔核祭坛",
                PathPoints = new[]
                {
                    new Vector3(-16f, 0f, 14f),
                    new Vector3(-16f, 0f, -14f),
                    new Vector3(12f, 0f, -14f),
                    new Vector3(12f, 0f, 10f),
                    new Vector3(-10f, 0f, 10f),
                    new Vector3(-10f, 0f, -8f),
                    new Vector3(6f, 0f, -8f),
                    new Vector3(6f, 0f, 4f),
                    new Vector3(-4f, 0f, 4f),
                    new Vector3(-4f, 0f, -2f)
                },
                BuildSlots = new[]
                {
                    new Vector3(-18.2f, 0f, 0f),
                    new Vector3(-13.8f, 0f, 12f),
                    new Vector3(-13.8f,0f, -6f),
                    new Vector3(-8f, 0f, -16.2f),
                    new Vector3(8f, 0f, -16.2f),
                    new Vector3(14.2f, 0f, -4f),
                    new Vector3(14.2f, 0f, 6f),
                    new Vector3(0f, 0f, 12.2f),
                    new Vector3(-8f, 0f, 12.2f),
                    new Vector3(-12.2f, 0f, 4f),
                    new Vector3(-12.2f, 0f, -4f),
                    new Vector3(-2f, 0f, -10.2f),
                    new Vector3(4f, 0f, -10.2f),
                    new Vector3(8.2f, 0f, 0f),
                    new Vector3(-1.8f, 0f, 1.8f),
                    new Vector3(3f, 0f, 1.8f)
                },
                BasePosition = new Vector3(-4f, 0f, -2f),
                HeroSpawnPosition = new Vector3(0f, 0f, 7f),
                GroundSize = 40f,
                BaseMaxHealth = 20,
                StartingGold = 220,
                WavePreviewSeconds = 3f,
                Waves = new[]
                {
                    new WaveRow
                    {
                        Label = "W1 试探", IsBreather = false, IsBoss = false,
                        Composition = C(new CompositionRow("grunt", 12, 0.75f, 0f), new CompositionRow("runner", 6, 0.45f, 0.8f))
                    },
                    new WaveRow
                    {
                        Label = "W2 推进", IsBreather = false, IsBoss = false,
                        Composition = C(new CompositionRow("grunt", 10, 0.65f, 0f), new CompositionRow("runner", 10, 0.4f, 0.8f),
                            new CompositionRow("brute", 4, 0.9f, 1.6f))
                    },
                    new WaveRow
                    {
                        Label = "W3 喘息", IsBreather = true, IsBoss = false,
                        Composition = C(new CompositionRow("grunt", 14, 0.6f, 0f), new CompositionRow("runner", 6, 0.4f, 0.8f))
                    },
                    new WaveRow
                    {
                        Label = "W4 围攻", IsBreather = false, IsBoss = false,
                        Composition = C(new CompositionRow("grunt", 12, 0.55f, 0f), new CompositionRow("runner", 12, 0.35f, 0.8f),
                            new CompositionRow("brute", 6, 0.8f, 1.6f))
                    },
                    new WaveRow
                    {
                        Label = "W5 喘息", IsBreather = true, IsBoss = false,
                        Composition = C(new CompositionRow("grunt", 10, 0.6f, 0f), new CompositionRow("runner", 12, 0.35f, 0.8f),
                            new CompositionRow("brute", 5, 0.85f, 1.6f))
                    },
                    new WaveRow
                    {
                        Label = "W6 双首领", IsBreather = false, IsBoss = true,
                        Composition = C(new CompositionRow("boss", 2, 1.2f, 0f), new CompositionRow("grunt", 14, 0.5f, 1.2f),
                            new CompositionRow("runner", 10, 0.35f, 0.8f), new CompositionRow("brute", 8, 0.75f, 2.4f))
                    }
                }
            }
        };

        /// <summary>按敌人 id 查内容表行。</summary>
        public static bool TryGetEnemy(string enemyId, out EnemyRow row)
        {
            for (int i = 0; i < Enemies.Length; i++)
            {
                if (Enemies[i].Id == enemyId)
                {
                    row = Enemies[i];
                    return true;
                }
            }

            row = default;
            return false;
        }
    }
}
