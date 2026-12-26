using System;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// 多存档位索引：只负责「有哪些槽位、哪个是当前槽位、每个槽位的数据键与最近保存时间」。
    /// 英雄成长数据仍由 <see cref="HeroProgress"/> 按原有方式写入 PlayerPrefs，只是键随槽位变化。
    /// 当前槽位只会被 <see cref="TrySwitch"/> 改动，而 TrySwitch 只由玩家在设置里显式点击触发，
    /// 任何流程（新建、覆盖、删除、启动）都不会自动切换存档。
    /// </summary>
    // @trace SAVE-001, SAVE-002, SAVE-003, SAVE-004
    public static class SaveSlots
    {
        /// <summary>存档位数量上限。</summary>
        public const int Capacity = 6;
        /// <summary>存档名称长度上限。</summary>
        public const int NameLimit = 16;
        /// <summary>旧版单存档使用的键；1 号槽位固定沿用它，保证老存档继续可读。</summary>
        public const string LegacyKey = "EmberWatch.Hero.v1";
        const string IndexKey = "EmberWatch.SaveSlots.Index.v1";

        [Serializable]
        public sealed class Slot
        {
            public int number;
            public string name;
            public string key;
            public long savedAtTicks;
            public bool occupied;
        }

        [Serializable]
        sealed class Index
        {
            public Slot[] slots;
            public int activeNumber;
        }

        static Index index;

        /// <summary>取指定槽位（1 起）；越界返回 null。</summary>
        public static Slot Get(int number)
        {
            Ensure();
            return number >= 1 && number <= Capacity ? index.slots[number - 1] : null;
        }

        /// <summary>当前槽位；索引损坏且没有任何占用槽位时为 null。</summary>
        public static Slot Active => Get(index == null ? 0 : index.activeNumber);

        /// <summary>当前槽位的数据键；没有当前槽位时回退到旧键，避免出现无处可写的情况。</summary>
        public static string ActiveKey
        {
            get
            {
                Ensure();
                var slot = Active;
                return slot != null ? slot.key : LegacyKey;
            }
        }

        public static bool IsActive(int number)
        {
            Ensure();
            return index.activeNumber == number;
        }

        /// <summary>首次使用时建立索引，并把旧版单存档原样接管为 1 号槽位。</summary>
        public static void Ensure()
        {
            if (index != null) return;

            string json = PlayerPrefs.GetString(IndexKey, "");
            if (json.Length > 0)
            {
                try { index = JsonUtility.FromJson<Index>(json); }
                catch (ArgumentException) { Debug.LogWarning("[SaveSlots] 存档位索引无法读取，已重建。"); index = null; }
            }

            if (index == null || index.slots == null || index.slots.Length != Capacity)
            {
                index = new Index { slots = new Slot[Capacity], activeNumber = 1 };
                for (int i = 0; i < Capacity; i++)
                    index.slots[i] = new Slot { number = i + 1, name = "存档 " + (i + 1), key = KeyFor(i + 1) };
                // 兼容旧版：原键原样接管为 1 号槽位，老存档不动、不迁移。
                var legacy = index.slots[0];
                legacy.key = LegacyKey;
                legacy.occupied = true;
                legacy.savedAtTicks = PlayerPrefs.HasKey(LegacyKey) ? DateTime.Now.Ticks : 0;
                index.activeNumber = 1;
                Persist();
                return;
            }

            for (int i = 0; i < Capacity; i++)
            {
                var slot = index.slots[i];
                if (slot == null) slot = index.slots[i] = new Slot();
                slot.number = i + 1;
                if (string.IsNullOrEmpty(slot.key)) slot.key = KeyFor(i + 1);
                if (string.IsNullOrEmpty(slot.name)) slot.name = "存档 " + slot.number;
            }
            // 1 号槽位永远使用旧键，旧存档不会被挪到别的键下。
            index.slots[0].key = LegacyKey;

            // 索引被外部改坏时的兜底：只保证「有槽位可写」，不改动任何已有存档数据。
            if (index.activeNumber < 1 || index.activeNumber > Capacity || !index.slots[index.activeNumber - 1].occupied)
            {
                int fallback = 0;
                for (int i = 0; i < Capacity && fallback == 0; i++)
                    if (index.slots[i].occupied) fallback = i + 1;
                if (fallback == 0)
                {
                    index.slots[0].occupied = true;
                    fallback = 1;
                }
                index.activeNumber = fallback;
                Persist();
            }
        }

        static string KeyFor(int number) => number == 1 ? LegacyKey : "EmberWatch.Hero.Slot" + number + ".v1";

        static void Persist()
        {
            PlayerPrefs.SetString(IndexKey, JsonUtility.ToJson(index));
            PlayerPrefs.Save();
        }

        /// <summary>在第一个空槽位新建存档。不会切换当前存档。</summary>
        public static bool TryCreate(string name, out string message)
        {
            Ensure();
            int free = 0;
            for (int i = 0; i < Capacity && free == 0; i++)
                if (!index.slots[i].occupied) free = i + 1;
            if (free == 0)
            {
                message = "存档位已满（最多 " + Capacity + " 个），请先删除一个不用的存档";
                return false;
            }

            var slot = index.slots[free - 1];
            string trimmed = (name ?? "").Trim();
            if (trimmed.Length > NameLimit) trimmed = trimmed.Substring(0, NameLimit);
            slot.name = trimmed.Length > 0 ? trimmed : "存档 " + free;
            slot.key = KeyFor(free);
            slot.occupied = true;
            slot.savedAtTicks = 0;
            PlayerPrefs.DeleteKey(slot.key); // 新槽位从空进度开始
            Persist();
            message = "已新建「" + slot.name + "」，点击「切换」后才会使用，不会自动切换";
            return true;
        }

        /// <summary>删除存档位。当前正在使用的存档不允许删除，避免出现「被自动切到别的存档」的情况。</summary>
        public static bool TryDelete(int number, out string message)
        {
            Ensure();
            var slot = Get(number);
            if (slot == null || !slot.occupied)
            {
                message = "该存档位为空";
                return false;
            }
            if (number == index.activeNumber)
            {
                message = "当前正在使用的存档不能删除，请先切换到其他存档";
                return false;
            }
            string removed = slot.name;
            PlayerPrefs.DeleteKey(slot.key);
            slot.occupied = false;
            slot.name = "存档 " + number;
            slot.savedAtTicks = 0;
            Persist();
            message = "已删除「" + removed + "」";
            return true;
        }

        /// <summary>显式切换当前存档。只应由玩家的点击触发。</summary>
        public static bool TrySwitch(int number, out string message)
        {
            Ensure();
            var slot = Get(number);
            if (slot == null || !slot.occupied)
            {
                message = "该存档位为空，无法切换";
                return false;
            }
            if (number == index.activeNumber)
            {
                message = "「" + slot.name + "」已经是当前存档";
                return false;
            }
            index.activeNumber = number;
            Persist();
            message = "已切换到「" + slot.name + "」";
            return true;
        }

        /// <summary>把一份进度数据写入指定槽位（覆盖）。不会切换当前存档。</summary>
        public static bool TryWrite(int number, string json, out string message)
        {
            Ensure();
            var slot = Get(number);
            if (slot == null || !slot.occupied)
            {
                message = "该存档位为空，无法覆盖";
                return false;
            }
            PlayerPrefs.SetString(slot.key, json ?? "");
            PlayerPrefs.Save();
            slot.savedAtTicks = DateTime.Now.Ticks;
            Persist();
            message = "已用当前进度覆盖「" + slot.name + "」";
            return true;
        }

        /// <summary>由 <see cref="HeroProgress"/> 在落盘后调用，更新对应槽位的最近保存时间。</summary>
        public static void Touch(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            Ensure();
            for (int i = 0; i < Capacity; i++)
            {
                var slot = index.slots[i];
                if (slot == null || !slot.occupied || slot.key != key) continue;
                slot.savedAtTicks = DateTime.Now.Ticks;
                Persist();
                return;
            }
        }

        /// <summary>该槽位是否已经存过进度。</summary>
        public static bool HasData(Slot slot) => slot != null && slot.occupied && PlayerPrefs.HasKey(slot.key);

        /// <summary>最近保存时间的显示文本。</summary>
        public static string FormatTime(long ticks)
        {
            if (ticks <= 0) return "尚未保存";
            return new DateTime(ticks).ToString("yyyy-MM-dd HH:mm");
        }
    }
}
