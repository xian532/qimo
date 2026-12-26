using UnityEngine;

namespace Game.Gameplay
{
    public enum DefenseMode { Campaign, Endless, Challenge }

    // 百分数以敌人的原始配置为基准。首波不变，第三、五波减少出兵密度。
    public readonly struct WavePressure
    {
        public readonly int Health,Attack,Speed,IntervalCut;
        public readonly bool Raiders;
        public readonly int RaiderStride,RaiderArmor;
        public readonly float RaiderHealth;
        WavePressure(int health,int attack,int speed,int intervalCut,bool raiders=false,int chapter=1)
        {
            Health=health; Attack=attack; Speed=speed; IntervalCut=intervalCut; Raiders=raiders;
            RaiderStride=chapter==3?2:3;
            RaiderArmor=chapter==1?5:6;
            RaiderHealth=2f+.25f*chapter;
        }
        public static WavePressure At(int index,string levelId="L1")
        {
            int chapter=levelId=="L3"?3:levelId=="L2"?2:1;
            switch(index)
            {
                case 1:return new WavePressure(9,4,4,0);
                case 2:return new WavePressure(12,5,5,0);
                case 3:return new WavePressure(28,10,11,8,true,chapter);
                case 4:return new WavePressure(32,12,13,4);
                default:return index<1?default:new WavePressure(48,17,19,12,true,chapter);
            }
        }
        // 挑战直接使用战役末波及第三章突袭兵的最高档，首领和召唤物也不打折。
        public static WavePressure Peak => At(5,"L3");

        public static WavePressure Endless(int index,int cycleSize,string levelId)
        {
            if(cycleSize<=0 || index<cycleSize)return At(index,levelId);
            int step=index-cycleSize+1;
            int chapter=levelId=="L3"?3:levelId=="L2"?2:1;
            int slot=index%cycleSize;
            // 密度和移速封顶，后期压力主要来自生命成长。限制极端波次的整数运算。
            int health=(int)System.Math.Min(1000000d,48+step*(10d+.65d*step));
            return new WavePressure(health,17+Mathf.Min(step,500)*3,19+Mathf.Min(step,21),
                12+Mathf.Min(step,23),slot!=2 && slot!=4,chapter);
        }

        public WavePressure ForBoss()=>new WavePressure(Health/3,0,0,0);
        public float Spacing(float seconds)=>seconds*(1-IntervalCut*.01f);
        public string Preview=>$"下波小怪    生命 +{Health}%    攻击 +{Attack}%    移速 +{Speed}%"+
            (Raiders?"     ·     红色双箭突袭兵直冲基地，减速可破除额外护甲":"");
    }
}
