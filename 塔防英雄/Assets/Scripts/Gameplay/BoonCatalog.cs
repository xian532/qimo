using System;
using System.Globalization;

namespace Game.Gameplay
{
    public enum Rarity { Common, Rare, Epic, Legendary }

    // 保留初版 0–11 的编号。列表次序和流派归属由目录校验，不靠编号整除推断。
    public enum BoonId
    {
        BladeFire, DeathBurst, IgniteShell, Powder,
        ArcBlade, ArcArrow, ArcCounter, Quake,
        Shockwave, Rally, Counter, Banner,
        WideSweep, Opener, BlastRadius, Execute, DirectHit, Scorch, Hunt, Finisher, Siege, Meteor,
        Arrowhead, QuickBow, QuickDash, QuickBlade, Haste, DashBolt, IceArc, Volley, Reach, Tempest,
        Plating, Regen, ParryHeal, Timing, FrostBolt, Winter, Bounty, Repair, LastStand, Siphon,
        Count
    }

    public readonly struct BoonInfo
    {
        public readonly int School;
        public readonly Rarity Quality;
        public readonly string Name, Icon, Description;
        readonly string format;
        readonly float step;
        public BoonInfo(int school,Rarity quality,string name,string icon,string description,string format,float step)
        {
            School=school; Quality=quality; Name=name; Icon=icon;
            Description=description; this.format=format; this.step=step;
        }
        public float Value(int level)=>step*level;
        public string Bonus(int level)=>string.Format(CultureInfo.InvariantCulture,format,Value(level),10*level);
    }

    public static class BoonCatalog
    {
        const Rarity C=Rarity.Common, R=Rarity.Rare, E=Rarity.Epic, L=Rarity.Legendary;
        static readonly BoonInfo[] entries=new BoonInfo[(int)BoonId.Count];
        public static ref readonly BoonInfo Get(int id)=>ref entries[id];

        static BoonCatalog()
        {
            void Add(BoonId key,int school,Rarity quality,string name,string icon,string description,string bonus,float step)
            {
                int i=(int)key;
                if(entries[i].Name!=null)throw new InvalidOperationException("重复强化 "+key);
                entries[i]=new BoonInfo(school,quality,name,icon,description,bonus,step);
            }

            Add(BoonId.BladeFire,0,C,"燃刃","fire","普攻与横扫点燃敌人\n燃烧持续 3 秒","每秒 {0} 点火伤",4);
            Add(BoonId.DeathBurst,0,E,"余烬迸裂","sun","敌人死亡时爆炸\n波及 2.5 米内的其他敌人","爆炸伤害 {0}",10);
            Add(BoonId.IgniteShell,0,R,"引燃炮弹","cannon","炮击点燃 3 秒\n引爆已燃目标并刷新燃烧","每秒 {0} 火伤  ·  引爆 {1} 伤害",4);
            Add(BoonId.Powder,0,C,"重炮装药","cannon","所有炮塔增加火药装填量\n每次炮击均生效","炮塔基础伤害 +{0}",6);
            Add(BoonId.ArcBlade,1,R,"引雷剑","sword","普攻或横扫命中主目标时\n连锁至 4 米内另外 2 名敌人","每个目标 {0} 点雷伤",6);
            Add(BoonId.ArcArrow,1,E,"跃电箭","bow","箭塔命中敌人时\n连锁至 4 米内另外 2 名敌人","每个目标 {0} 点雷伤",5);
            Add(BoonId.ArcCounter,1,R,"雷霆回击","shield","反击命中敌人时\n连锁至 4 米内另外 3 名敌人","每个目标 {0} 点雷伤",14);
            Add(BoonId.Quake,1,C,"裂地惊雷","sun","按 Q 施放裂地\n对范围内的敌人追加雷伤","裂地雷伤 +{0}",16);
            Add(BoonId.Shockwave,2,R,"震荡壁垒","shield","完美格挡时释放冲击波\n击中 4 米内的敌人","冲击波伤害 {0}",18);
            Add(BoonId.Rally,2,E,"战鼓齐鸣","wave","完美格挡时强化 6 米内的塔\n持续 5 秒","防御塔基础伤害 +{0}",5);
            Add(BoonId.Counter,2,C,"破阵一击","sword","完美格挡后追加反击伤害\n松开右键，按左键反击","反击伤害 +{0}",18);
            Add(BoonId.Banner,2,R,"守望战旗","gate","英雄存活时\n强化身边 6 米内的防御塔","防御塔基础伤害 +{0}",3);

            Add(BoonId.WideSweep,0,C,"燎原剑弧","sword","扩大英雄第三击的横扫范围","横扫半径 +{0:0.#} 米",.6f);
            Add(BoonId.Opener,0,C,"焰锋","sword","普攻与横扫命中\n生命不低于 80% 的敌人","追加 {0} 点伤害",9);
            Add(BoonId.BlastRadius,0,R,"扩散火药","cannon","扩大所有炮塔的爆炸范围\n可与熔火炮塔叠加","溅射半径 +{0:0.#} 米",.5f);
            Add(BoonId.Execute,0,E,"灰烬裁决","fire","对生命不高于 30% 的敌人\n所有伤害均得到强化","伤害 +{0}%",35);
            Add(BoonId.DirectHit,0,C,"破城弹","cannon","炮弹直接命中主目标时\n追加一次冲击伤害","主目标伤害 +{0}",12);
            Add(BoonId.Scorch,0,R,"炽热咒印","sun","英雄的伤害技能命中时\n附加火焰伤害","每个目标 +{0} 火伤",14);
            Add(BoonId.Hunt,0,E,"猎王火炬","fire","防御塔命中精英或首领时\n每个目标额外受伤","追加 {0} 点伤害",7);
            Add(BoonId.Finisher,0,C,"赤月斩","sword","第三击横扫时\n对每个目标追加伤害","横扫伤害 +{0}",10);
            Add(BoonId.Siege,0,R,"熔甲弹","cannon","防御塔攻击与炮塔溅射\n穿透目标的部分护甲","无视 {0} 点护甲",3);
            Add(BoonId.Meteor,0,L,"天火坠落","sun","每消灭 5 名敌人\n在死亡处引爆 4 米火海","爆炸伤害 {0}",42);

            Add(BoonId.Arrowhead,1,C,"雷钢箭簇","bow","提高所有箭塔的基础伤害","箭塔伤害 +{0}",4);
            Add(BoonId.QuickBow,1,R,"疾风弦","bow","箭塔加快装填\n可与共鸣加速叠加","箭塔攻速 +{0}%",18);
            Add(BoonId.QuickDash,1,C,"闪步","wave","缩短英雄突进的冷却时间","突进冷却 −{0:0.#} 秒",.6f);
            Add(BoonId.QuickBlade,1,C,"逐电剑","sword","加快普攻与横扫的出手速度","攻击速度 +{0}%",15);
            Add(BoonId.Haste,1,E,"雷鸣回响","crystal","缩短全部四个英雄技能的冷却","技能冷却 −{0}%",15);
            Add(BoonId.DashBolt,1,R,"奔雷突袭","wave","突进起步时落雷\n打击 6 米内最近的敌人","落雷伤害 {0}",28);
            Add(BoonId.IceArc,1,E,"冰电跃迁","frost","冰塔命中时\n连锁至 4 米内另一名敌人","连锁雷伤 {0}",9);
            Add(BoonId.Volley,1,C,"穿云矢","bow","每座箭塔的第四箭\n对主目标造成额外伤害","每四箭追加 {0} 伤害",20);
            Add(BoonId.Reach,1,C,"风暴之眼","sun","扩大裂地、冰霜和落日的范围","技能半径 +{0:0.#} 米",.7f);
            Add(BoonId.Tempest,1,L,"万钧雷狱","wave","普攻、横扫或反击命中时\n额外连锁至最多 4 名敌人","每跳 {0} 点雷伤",12);

            Add(BoonId.Plating,2,C,"铁壁包覆","gate","防御塔受到攻击时减伤\n每次至少承受 1 点伤害","每击减伤 {0} 点",2);
            Add(BoonId.Regen,2,C,"战地包扎","heart","脱战后加快英雄自然恢复","每秒额外恢复 {0} 生命",3);
            Add(BoonId.ParryHeal,2,R,"不屈之心","heart","完美格挡时恢复英雄生命","恢复 {0} 生命",18);
            Add(BoonId.Timing,2,C,"洞察先机","shield","延长举盾后的完美格挡判定","判定时间 +{0:0.##} 秒",.06f);
            Add(BoonId.FrostBolt,2,C,"寒铁尖刺","frost","提高所有冰塔的基础伤害","冰塔伤害 +{0}",4);
            Add(BoonId.Winter,2,C,"长冬","frost","延长冰塔和寒霜哨塔的减速","减速时长 +{0:0.#} 秒",.8f);
            Add(BoonId.Bounty,2,E,"前线军饷","coin","每消灭 4 名敌人\n额外领取一笔军饷","获得 {0} 金币",10);
            Add(BoonId.Repair,2,R,"紧急修缮","gate","完美格挡时修复 6 米内的塔","每座恢复 {0} 耐久",25);
            Add(BoonId.LastStand,2,E,"背水一战","shield","英雄生命不高于 40% 时\n降低所受伤害","受到伤害 −{0}%",25);
            Add(BoonId.Siphon,2,L,"不灭军魂","heal","每消灭一名敌人\n为存活的英雄恢复生命","恢复 {0} 生命",6);

            for(int i=0;i<entries.Length;i++)
                if(entries[i].Name==null)throw new InvalidOperationException("缺少强化 "+i);
        }
    }
}
