namespace Game.Data
{
    // 保留 boss 的波次、奖励与成长结算。关卡选择外形和招式，练习场独立选择领主。
    public enum BossForm { Lord, Colossus, Matriarch, Priest }

    public enum BossMove { Sweep, Quake, Meteor, Hammer, Charge, Furnace, Web, Pounce, Hatch, FireWheel, Ritual, Cinderfall }

    public static class BossRoster
    {
        public const string Egg = "brood_egg";
        public const string Hatchling = "brood_spider";
        public const string Pillar = "sun_pillar";

        public static BossForm ForLevel(string id) => id switch
        {
            "L1" => BossForm.Colossus,
            "L2" => BossForm.Matriarch,
            "L3" => BossForm.Priest,
            _ => BossForm.Lord
        };

        public static string Name(BossForm form) => form switch
        {
            BossForm.Colossus => "灰烬巨像",
            BossForm.Matriarch => "裂隙蛛后",
            BossForm.Priest => "熔冠祭司",
            _ => "余烬领主"
        };

        public static string EncounterLabel(LevelConfig level)
        {
            if (!level || level.Waves == null) return "";
            int count = 0;
            foreach (var wave in level.Waves)
            {
                if (wave == null || wave.Composition == null) continue;
                foreach (var group in wave.Composition)
                    if (group != null && group.EnemyId == "boss" && group.Count > 0) count += group.Count;
            }
            if (count == 0) return "";
            string title = Name(ForLevel(level.LevelId));
            return count == 1 ? title : $"{title} ×{count}";
        }

        public static string Brief(BossForm form) => form switch
        {
            BossForm.Colossus => "侧闪冲锋，震地后集火炉心",
            BossForm.Matriarch => "突进脱网，格挡扑击，优先破卵",
            BossForm.Priest => "贴近躲火线，破柱断法，出圈避陨雨",
            _ => "金光亮起时格挡"
        };
    }
}
