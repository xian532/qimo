using System;

namespace Game.Gameplay
{
    [Flags]
    public enum Fusion { None=0, Triad=1, ThunderShell=2, ColdFire=4, StormGuard=8 }

    // 只属于当前关卡。独立随机源不会改变掉落和战斗的随机序列。
    public sealed class RunBoons
    {
        public const int Count=(int)BoonId.Count, Cap=3;
        readonly int[] ranks=new int[Count];
        readonly int[] schools=new int[3];
        readonly int[] offers=new int[3];
        readonly int[] available=new int[4];
        readonly Random random;
        static readonly int[] early={55,28,13,4}, late={40,32,20,8};

        public RunBoons():this(Guid.NewGuid().GetHashCode()) {}
        public RunBoons(int seed){random=new Random(seed);}
        public int Picks {get; private set;}
        public bool Pending {get; private set;}
        public Fusion Active {get; private set;}
        public Fusion Discovered {get; private set;}
        public bool Has(Fusion fusion)=>(Active & fusion)!=0;
        public int Rank(int id)=>ranks[id];
        public int Rank(BoonId id)=>ranks[(int)id];
        public float Value(BoonId id)=>BoonCatalog.Get((int)id).Value(Rank(id));
        public int Offer(int slot)=>Pending && (uint)slot<offers.Length ? offers[slot] : -1;
        public int SchoolRank(int school)=>schools[school];

        public void Reset()
        {
            Array.Clear(ranks,0,ranks.Length);
            Array.Clear(schools,0,schools.Length);
            Active=Discovered=Fusion.None;
            Picks=0;
            Pending=false;
        }

        // 先按品质权重抽取，再在该品质中等概率选择。已满级的条目、抽空的品质不占权重。
        public bool Draw()
        {
            if(Pending)return false;
            for(int i=0;i<offers.Length;i++)offers[i]=-1;
            for(int school=0;school<offers.Length;school++)offers[school]=DrawOne(school);
            // 某派升满后由其余流派补位，最后不足三项时只展示实际候选。
            for(int i=0;i<offers.Length;i++)
                if(offers[i]<0)offers[i]=DrawOne(-1);
            Pending=Array.Exists(offers,id=>id>=0);
            return Pending;
        }

        int DrawOne(int school)
        {
            var weights=Picks<3?early:late;
            Array.Clear(available,0,available.Length);
            int total=0;
            for(int id=0;id<Count;id++)
            {
                ref readonly var item=ref BoonCatalog.Get(id);
                if((school>=0 ? item.School!=school : Array.IndexOf(offers,id)>=0) || ranks[id]>=Cap)continue;
                int tier=(int)item.Quality;
                if(available[tier]++==0)total+=weights[tier];
            }
            if(total==0)return -1;
            int roll=random.Next(total),quality=0;
            for(;quality<available.Length;quality++)
                if(available[quality]>0 && (roll-=weights[quality])<0)break;
            int index=random.Next(available[quality]);
            for(int id=0;id<Count;id++)
            {
                ref readonly var item=ref BoonCatalog.Get(id);
                if((school>=0 ? item.School!=school : Array.IndexOf(offers,id)>=0) || ranks[id]>=Cap || (int)item.Quality!=quality)continue;
                if(index--==0)return id;
            }
            return -1;
        }

        // 混搭三派或双派各选两次。预览不改变状态，融合不消耗额外选卡次数。
        public Fusion PreviewFusion(int school)
        {
            int fire=schools[0]+(school==0?1:0);
            int storm=schools[1]+(school==1?1:0);
            int guard=schools[2]+(school==2?1:0);
            Fusion result=Fusion.None;
            if(fire>=1 && storm>=1 && guard>=1)result|=Fusion.Triad;
            if(fire>=2 && storm>=2)result|=Fusion.ThunderShell;
            if(fire>=2 && guard>=2)result|=Fusion.ColdFire;
            if(storm>=2 && guard>=2)result|=Fusion.StormGuard;
            return result & ~Active;
        }

        public int Pick(int slot)
        {
            int id=Offer(slot);
            if(id<0)return -1;
            Pending=false;
            int school=BoonCatalog.Get(id).School;
            Discovered=PreviewFusion(school);
            Active|=Discovered;
            schools[school]++;
            ranks[id]++;
            Picks++;
            return id;
        }
    }
}
