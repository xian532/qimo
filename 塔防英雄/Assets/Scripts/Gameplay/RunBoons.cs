using System;

namespace Game.Gameplay
{
    // 只属于当前关卡。独立随机源不会改变掉落和战斗的随机序列。
    public sealed class RunBoons
    {
        public const int Count=12, Cap=3;
        const int PerSchool=4;
        readonly int[] ranks=new int[Count];
        readonly int[] offers=new int[3];
        readonly Random random=new Random(Guid.NewGuid().GetHashCode());
        public int Picks {get; private set;}
        public bool Pending {get; private set;}
        public int Rank(int id) => ranks[id];
        public int Offer(int slot) => Pending ? offers[slot] : -1;
        public int SchoolRank(int school)
        {
            int total=0;
            for(int i=0;i<PerSchool;i++)total+=ranks[school*PerSchool+i];
            return total;
        }

        public void Reset()
        {
            Array.Clear(ranks,0,ranks.Length);
            Picks=0;
            Pending=false;
        }

        // 每派独立等概率抽一个未满级的强化。当前每关最多五次选择。
        public bool Draw()
        {
            if(Pending)return false;
            for(int i=0;i<offers.Length;i++)
            {
                int choices=0;
                for(int j=0;j<PerSchool;j++)
                {
                    int id=i*PerSchool+j;
                    if(ranks[id]<Cap && random.Next(++choices)==0)offers[i]=id;
                }
                if(choices==0)return false;
            }
            Pending=true;
            return true;
        }

        public int Pick(int slot)
        {
            if(!Pending || slot<0 || slot>=offers.Length)return -1;
            Pending=false;
            int id=offers[slot];
            ranks[id]++;
            Picks++;
            return id;
        }
    }
}
