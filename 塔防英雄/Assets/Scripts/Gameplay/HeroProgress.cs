using UnityEngine;
using Game.Data;

namespace Game.Gameplay
{
    // The indices are stable save slots. New skills must be appended.
    public enum ArtId { Quake, Frost, Sunfall, Renewal }

    public readonly struct ArtStats
    {
        public readonly float Power, Radius, Cooldown, Duration;
        public ArtStats(float power,float radius,float cooldown,float duration=0)
        {
            Power=power;
            Radius=radius;
            Cooldown=cooldown;
            Duration=duration;
        }
    }

    public sealed class HeroProgress
    {
        public const int Count=4, MaxRank=3, LevelCap=10, HealthStep=20, AttackStep=2;
        public static readonly string[] Names={"裂地","霜环","落日","回春"};
        public static readonly KeyCode[] Keys={KeyCode.Q,KeyCode.Z,KeyCode.X,KeyCode.T};
        static readonly int[] Tuition={0,30,50,40};
        public const int GearCap=3;
        public static readonly string[] GearNames={"日曜剑","守望甲","破势符"};
        public static readonly int[] GearSteps={2,20,12};

        [System.Serializable]
        sealed class Record
        {
            public int level=1, xp;
            public int[] ranks={1,0,0,0};
            public int[] gear=new int[GearNames.Length];
            public Medal[] medals;
            public DefenseRecord[] defenses;
        }

        [System.Serializable]
        sealed class DefenseRecord
        {
            public string levelId;
            public int endless;
            public bool challenge;
        }

        [System.Serializable]
        sealed class Medal
        {
            public string levelId;
            public int stars;
        }

        readonly string key;
        Record data;
        bool dirty;
        public int XP => data.xp;
        /// <summary>本存档使用的数据键（与存档位一一对应）。</summary>
        public string SaveKey => key;
        /// <summary>导出当前进度的序列化数据，用于写入另一个存档位（覆盖）。</summary>
        public string ExportJson() => JsonUtility.ToJson(data);

        /// <summary>某个存档位的进度摘要，供设置界面展示，不改动任何存档数据。</summary>
        public readonly struct Summary
        {
            public readonly bool Exists;
            public readonly int Level, XP, Cleared, Stars;
            public Summary(bool exists, int level, int xp, int cleared, int stars)
            {
                Exists = exists;
                Level = level;
                XP = xp;
                Cleared = cleared;
                Stars = stars;
            }
        }

        /// <summary>只读窥探指定存档键的进度，不写回、不迁移。</summary>
        public static Summary Peek(string saveKey)
        {
            if (string.IsNullOrEmpty(saveKey) || !PlayerPrefs.HasKey(saveKey))
                return new Summary(false, 1, 0, 0, 0);
            string json = PlayerPrefs.GetString(saveKey, "");
            if (json.Length == 0) return new Summary(false, 1, 0, 0, 0);
            Record record = null;
            try { record = JsonUtility.FromJson<Record>(json); }
            catch (System.ArgumentException) { return new Summary(false, 1, 0, 0, 0); }
            if (record == null) return new Summary(false, 1, 0, 0, 0);

            int cleared = 0, stars = 0;
            if (record.medals != null)
            {
                foreach (var medal in record.medals)
                {
                    if (medal == null) continue;
                    cleared++;
                    stars += Mathf.Clamp(medal.stars, 0, 3);
                }
            }
            return new Summary(true, Mathf.Clamp(record.level, 1, LevelCap), Mathf.Max(0, record.xp), cleared, stars);
        }
        public int SessionEarned { get; private set; }
        public int Level => data.level;
        public int LevelCost => Level>=LevelCap ? -1 : 40+20*(Level-1);
        public int Rank(int slot) => data.ranks[slot];
        public int RecentReward {get; private set;}
        public float RewardUntil {get; private set;}
        public int Cost(int slot)
        {
            int rank=Rank(slot);
            if(rank>=MaxRank) return -1;
            return rank==0 ? Tuition[slot] : 65*rank;
        }

        /// <summary>
        /// 读取指定存档键的进度。saveKey 留空时使用当前存档位的键（多存档位接入前的默认值即旧版单存档键，
        /// 旧存档继续可读）。
        /// </summary>
        public HeroProgress(string saveKey=null)
        {
            key=saveKey ?? SaveSlots.ActiveKey;
            string json=PlayerPrefs.GetString(key,"");
            if(json.Length>0)
            {
                try { data=JsonUtility.FromJson<Record>(json); }
                catch(System.ArgumentException) { Debug.LogWarning("英雄记录无法读取"); }
            }
            if(data==null) data=new Record();
            data.level=Mathf.Clamp(data.level,1,LevelCap);
            data.xp=Mathf.Max(0,data.xp);
            System.Array.Resize(ref data.ranks,Count);
            System.Array.Resize(ref data.gear,GearNames.Length);
            for(int i=0;i<data.gear.Length;i++) data.gear[i]=Mathf.Clamp(data.gear[i],0,GearCap);
            for(int i=0;i<Count;i++) data.ranks[i]=Mathf.Clamp(data.ranks[i],i==0?1:0,MaxRank);
        }

        public bool InTrial { get; }
        public bool IsTemporary => key == null;

        // 自动试玩使用独立内存记录，保留经验与升级逻辑，既不加载也不覆写战役。
        public static HeroProgress Simulation() => new HeroProgress(new Record(), false);

        DefenseRecord Defense(string id)
        {
            if(data.defenses!=null)
                foreach(var entry in data.defenses)
                    if(entry!=null && entry.levelId==id)return entry;
            return null;
        }
        public int BestEndless(string id) => Defense(id)?.endless ?? 0;
        public bool ChallengeWon(string id) => Defense(id)?.challenge ?? false;

        // 独立于战役奖章，存档摘要仍只统计战役通关。
        public void RecordDefense(string id,DefenseMode mode,int cleared)
        {
            if(InTrial || string.IsNullOrEmpty(id) || cleared<=0 || mode==DefenseMode.Campaign)return;
            var entry=Defense(id);
            if(entry==null)
            {
                entry=new DefenseRecord {levelId=id};
                int count=data.defenses?.Length ?? 0;
                System.Array.Resize(ref data.defenses,count+1);
                data.defenses[count]=entry;
            }
            if(mode==DefenseMode.Endless && cleared>entry.endless){entry.endless=cleared;dirty=true;}
            if(mode==DefenseMode.Challenge && !entry.challenge){entry.challenge=true;dirty=true;}
            Save();
        }

        public int BestStars(string levelId)
        {
            if (data.medals == null || string.IsNullOrEmpty(levelId)) return 0;
            foreach (var m in data.medals)
                if (m != null && m.levelId == levelId) return Mathf.Clamp(m.stars, 0, 3);
            return 0;
        }

        public static int Score(bool won, int leaks) => !won ? 0 : leaks <= 0 ? 3 : leaks <= 3 ? 2 : 1;

        public bool RecordVictory(string levelId, int leaks)
        {
            if (InTrial || string.IsNullOrEmpty(levelId)) return false;
            int stars = Score(true, leaks);
            if (BestStars(levelId) >= stars) return false;
            var medals = data.medals ?? System.Array.Empty<Medal>();
            int i = System.Array.FindIndex(medals, m => m != null && m.levelId == levelId);
            if (i < 0)
            {
                i = medals.Length;
                System.Array.Resize(ref medals, i + 1);
            }
            medals[i] = new Medal {levelId = levelId, stars = stars};
            data.medals = medals;
            dirty = true;
            return true;
        }

        // 固定试炼配置只驻留内存，不读写战役的经验和技能。
        private HeroProgress(Record record, bool trial=true) { data=record; InTrial=trial; }
        public static HeroProgress Trial() => new HeroProgress(new Record {
            level=5, xp=0, ranks=new[]{2,2,2,2}
        });

        public void Save()
        {
            if(IsTemporary || !dirty) return;
            PlayerPrefs.SetString(key,JsonUtility.ToJson(data));
            PlayerPrefs.Save();
            dirty=false;
            // 落盘后同步该存档位的最近保存时间，供设置界面展示。
            SaveSlots.Touch(key);
        }

        /// <summary>把当前进度强制写入指定存档位（覆盖），不改变当前存档，也不切换。</summary>
        public bool OverwriteSlot(int slotNumber, out string message)
        {
            if (IsTemporary)
            {
                message = "当前进度不在存档中，无法覆盖";
                return false;
            }
            return SaveSlots.TryWrite(slotNumber, ExportJson(), out message);
        }

        public void Reward(string enemyId)
        {
            if(InTrial)return;
            int amount=enemyId=="boss"?80:enemyId=="brute"?12:enemyId=="runner"?5:4;
            RecentReward=(Time.time<RewardUntil?RecentReward:0)+amount;
            RewardUntil=Time.time+1.25f;
            AddExperience(amount);
        }

        internal void AddExperience(int amount)
        {
            if(InTrial || amount<=0)return;
            data.xp+=amount;
            SessionEarned+=amount;
            dirty=true;
        }

        internal bool LevelUp()
        {
            int price=LevelCost;
            if(price<=0 || XP<price)return false;
            data.xp-=price;
            data.level++;
            dirty=true;
            Save();
            return true;
        }

        public int GearRank(int slot) => data.gear[slot];
        public int GearBonus(int slot) => GearRank(slot)*GearSteps[slot];
        public int GearCost(int slot) => GearRank(slot)>=GearCap ? -1 : 30*(GearRank(slot)+1);

        public bool Forge(int slot)
        {
            if(InTrial || slot<0 || slot>=data.gear.Length)return false;
            int cost=GearCost(slot);
            if(cost<=0 || XP<cost)return false;
            data.xp-=cost;
            data.gear[slot]++;
            dirty=true;
            Save();
            return true;
        }

        public bool Train(int slot)
        {
            if(slot<0 || slot>=Count)return false;
            int price=Cost(slot);
            if(price<=0 || XP<price)return false;
            data.xp-=price;
            data.ranks[slot]++;
            dirty=true;
            Save();
            return true;
        }

        public static ArtStats Stats(HeroConfig config,int slot,int rank)
        {
            int step=Mathf.Clamp(rank,1,MaxRank)-1;
            switch((ArtId)slot)
            {
                case ArtId.Frost: return new ArtStats(18+12*step,4+step*.5f,12-step,3+step);
                case ArtId.Sunfall: return new ArtStats(84+38*step,2.2f+.4f*step,12-step);
                case ArtId.Renewal: return new ArtStats(60+30*step,0,24-3*step);
                default:
                    var q=config.GetAbilityLevel(AbilityKind.Nova,step+1);
                    return new ArtStats(q.Damage,q.Radius,q.Cooldown);
            }
        }
    }
}
