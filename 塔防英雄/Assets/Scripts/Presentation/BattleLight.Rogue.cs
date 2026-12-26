using Game.Gameplay;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Game.Presentation
{
    public sealed partial class BattleLight
    {
        // 普通触发、传奇、融合与选卡分别保留预算。选卡不占战斗冷却。
        const int CommonSlots=10, LegendaryStart=CommonSlots, FusionStart=LegendaryStart+3, DraftStart=FusionStart+4;
        struct UpgradeMark
        {
            public RogueEffect effect;
            public float born,life;
        }
        readonly UpgradeMark[] upgrades=new UpgradeMark[DraftStart+5];
        readonly float[] nextUpgrade=new float[RunBoons.Count+4];
        static readonly Color[] Schools={new Color(1,.19f,.035f),new Color(.14f,.56f,1),new Color(.055f,.96f,.51f)};
        static readonly Color[] Qualities={new Color(.97f,.93f,.77f),new Color(.55f,.95f,1),new Color(.84f,.45f,1),new Color(1,.71f,.12f)};
        static readonly Color Violet=new Color(.62f,.26f,1);
        int discoveryOrder;

        void ClearUpgrades()
        {
            System.Array.Clear(upgrades,0,upgrades.Length);
            System.Array.Clear(nextUpgrade,0,nextUpgrade.Length);
            System.Array.Clear(accents,0,accents.Length);
            discoveryOrder=0;
        }

        void Upgrade(RogueEffect effect)
        {
            bool fusion=effect.Synergy!=Fusion.None;
            int index=effect.Synergy==Fusion.Triad?0:effect.Synergy==Fusion.ThunderShell?1:effect.Synergy==Fusion.ColdFire?2:3;
            int key=fusion?RunBoons.Count+index:(int)effect.Id;
            float now=Time.time;
            if(effect.Owner)
            {
                if(!fusion)
                {
                    discoveryOrder=0;
                    System.Array.Clear(upgrades,DraftStart,upgrades.Length-DraftStart);
                }
                float delay=fusion?.32f+.51f*discoveryOrder++:0;
                upgrades[DraftStart+(fusion?1+index:0)]=new UpgradeMark{effect=effect,born=now+delay,life=fusion?1.12f:.95f};
                return;
            }
            if(now<nextUpgrade[key])return;
            bool legendary=!fusion && BoonCatalog.Get(key).Quality==Rarity.Legendary;
            float life=fusion?.81f:legendary?.85f:.46f;
            int slot;
            if(fusion)slot=FusionStart+index;
            else if(legendary)slot=LegendaryStart+(effect.Id==BoonId.Meteor?0:effect.Id==BoonId.Tempest?1:2);
            else
            {
                // 同一点大量溅射时最多叠两种小特效。火海、雷狱和融合不受此限制。
                int nearby=0;
                slot=-1;
                for(int i=0;i<CommonSlots;i++)
                {
                    ref var old=ref upgrades[i];
                    if(old.life<=0 || now-old.born>=old.life){slot=i;continue;}
                    if((old.effect.Point-effect.Point).sqrMagnitude<.64f && ++nearby>=2)return;
                }
                if(slot<0)return;
            }
            nextUpgrade[key]=now+(fusion?1.15f:life);
            upgrades[slot]=new UpgradeMark{effect=effect,born=now,life=life};
        }

        void DrawUpgrades(float now)
        {
            for(int i=0;i<upgrades.Length;i++)
            {
                ref var mark=ref upgrades[i];
                if(mark.life<=0 || now<mark.born)continue;
                float t=(now-mark.born)/mark.life;
                var e=mark.effect;
                bool draft=i>=DraftStart;
                if(t>=1 || (draft && (!e.Owner || !e.Owner.gameObject.activeInHierarchy))){mark=default;continue;}
                float fade=1-t*t, travel=1-(1-t)*(1-t)*(1-t);
                Vector3 p=(draft?e.Owner.position:e.Point)+Vector3.up*.16f;
                float r=(overhead?1.23f:1)*(draft?1.38f:1)*(1+.11f*(e.Rank-1));
                if(e.Synergy!=Fusion.None)
                {
                    FusionGlyph(e.Synergy,p,r,t,travel,fade*(draft?1:.84f));
                    continue;
                }
                ref readonly var info=ref BoonCatalog.Get((int)e.Id);
                Color edge=Schools[info.School],core=Qualities[(int)info.Quality];
                if(draft)
                {
                    // 品质外圈与等级星芒先显现，再收向角色。
                    float ring=r*(1.26f-.45f*travel);
                    Band(p,ring,.068f*fade,core,fade,-t,6);
                    for(int j=0;j<e.Rank;j++)
                    {
                        var tip=p+right*((j-(e.Rank-1)*.5f)*.37f)+Vector3.up*(2.12f+.43f*travel);
                        Sparkle(tip,up*.21f,right*.095f,core,fade);
                        Glow(tip,right*.27f,up*.38f,edge,fade);
                    }
                }
                float radius=e.Radius>0?e.Radius:r*1.16f;
                Vector3 center=p+Vector3.up*.78f;
                if(!draft && (e.Id==BoonId.QuickBlade || e.Id==BoonId.Powder || e.Id==BoonId.Arrowhead || e.Id==BoonId.FrostBolt))
                    center=e.Point;
                if(!overhead)center+=(eye-center).normalized*.48f;
                else center+=Vector3.up*.58f;
                float a=fade*(draft?1:.8f);
                switch(e.Id)
                {
                    case BoonId.BladeFire:
                        Slash(center,r,.84f,travel,Fire,Sun,a);
                        for(int j=0;j<3;j++)Flame(center+right*(j-1)*.36f+up*(t*.54f),.75f*fade,j+t*7,a);
                        break;
                    case BoonId.DeathBurst:
                        Rays(p,radius*travel,9,t,Gold,a);
                        for(int j=0;j<9;j++)
                        {
                            var ember=p+Radial(j*2*PI/9)*radius*travel*.78f;
                            ember+=Vector3.up*(.19f+Sin(PI*t)*(.56f+.28f*Sin(j*4)));
                            Flame(ember,.86f*fade,t*8+j,a);
                        }
                        break;
                    case BoonId.IgniteShell:
                        for(int j=0;j<5;j++)Flame(p+Radial(j*2*PI/5+t)*(.68f*r)+Vector3.up*(.38f+t),1.18f*fade,t*9+j,a);
                        break;
                    case BoonId.Powder:
                        Rays(center,.71f*r*travel,5,t,Gold,a);
                        break;
                    case BoonId.WideSweep:
                        Crescent(p,radius,5.2f*t,2.9f,Fire,Sun,a);
                        break;
                    case BoonId.Opener:
                        Slash(center,r,-.76f,travel,Gold,core,a);
                        break;
                    case BoonId.BlastRadius:
                        for(int j=0;j<6;j++)Crescent(p,radius*travel,j*PI/3+t*.29f,.72f,Fire,Gold,a);
                        break;
                    case BoonId.Execute:
                        Slash(center,1.18f*r,.87f,travel,Fire,core,a);
                        Slash(center,1.18f*r,-.87f,travel,Fire,Sun,a);
                        break;
                    case BoonId.DirectHit:
                        Rays(center,.84f*r*(1-travel),4,t,Sun,a);
                        Flare(center,.93f*r,Gold,t);
                        break;
                    case BoonId.Scorch:
                        Polygon(p,r*.96f,3,t,Gold,a);
                        Polygon(p,r*.78f,3,PI-t,Fire,a);
                        break;
                    case BoonId.Hunt:
                        for(int j=-1;j<=1;j++)
                        {
                            var gem=center+up*(1.12f-.38f*travel-.21f*Abs(j))+right*(j*.43f);
                            Sparkle(gem,up*.32f,right*.13f,Gold,a);
                            Glow(gem,up*.54f,right*.27f,Fire,a);
                        }
                        Chevron(center+up*(.72f-.38f*travel),-.62f*r,Sun,a);
                        break;
                    case BoonId.Finisher:
                        Crescent(p+Vector3.up*.67f,1.04f*r,-2+t*4,3.7f,Fire,Gold,a);
                        break;
                    case BoonId.Siege:
                        for(int j=-1;j<=1;j+=2)Slash(center+right*(j*.51f*travel),r*.68f,j*1.31f,travel,Fire,core,a);
                        break;
                    case BoonId.Meteor:
                        Comet(p,radius,t,fade);
                        break;

                    case BoonId.ArcBlade:
                        Slash(center,r,1.02f,travel,Arc,Ice,a);
                        Bolt(center-right*r,center+right*r,t,edge,a);
                        break;
                    case BoonId.ArcArrow:
                        Chevron(center,.6f*r,Aqua,a);
                        Bolt(center-up*r,center+up*r,t,Arc,a);
                        break;
                    case BoonId.ArcCounter:
                        for(int j=-1;j<=1;j++)Bolt(center,center+(right*j+up*(1.8f-Abs(j)*.7f))*r,t,Violet,a);
                        break;
                    case BoonId.Quake:
                        for(int j=0;j<4;j++)Bolt(p,p+Radial(PI*j/2+.32f)*r*travel,t,edge,a);
                        break;
                    case BoonId.Arrowhead:
                        for(int j=-1;j<=1;j+=2)
                        {
                            var barb=center+right*(j*r*(.21f+.62f*travel));
                            var axis=(up+right*j*.59f)*(.38f*r);
                            Glow(barb,axis*1.68f,right*.32f,Arc,a);
                            Sparkle(barb,axis,right*.093f,Ice,a);
                        }
                        break;
                    case BoonId.QuickBow:
                        for(int j=0;j<2;j++)Crescent(p,1.24f*r,j*PI+4*t,1.64f,Arc,Ice,a);
                        break;
                    case BoonId.QuickDash:
                        for(int j=-1;j<=1;j++)Slash(center+up*(j*.24f),r,.14f,travel,edge,Ice,a);
                        break;
                    case BoonId.QuickBlade:
                        Slash(center,r*1.21f,-.27f,travel,Arc,Ice,a);
                        break;
                    case BoonId.Haste:
                        for(int j=0;j<3;j++)Crescent(p+Vector3.up*(.25f+j*.44f),r*(1.1f-t*.42f),t*5+j*2,2,Arc,Violet,a);
                        break;
                    case BoonId.DashBolt:
                        Bolt(p+Vector3.up*3+right*r,p,t,Arc,a);
                        Rays(p,r*travel,6,t,Aqua,a);
                        break;
                    case BoonId.IceArc:
                        Crystals(p,r,5,t,Ice,a);
                        Bolt(center-right*r,center+right*r,t,Aqua,a);
                        break;
                    case BoonId.Volley:
                        for(int j=0;j<3;j++)Chevron(center+up*((travel-.5f)*1.32f-j*.31f),r*.42f,Ice,a);
                        break;
                    case BoonId.Reach:
                        for(int j=0;j<3;j++)Crescent(p,radius,t*2+j*2*PI/3,1.43f,Arc,Aqua,a);
                        break;
                    case BoonId.Tempest:
                        for(int j=0;j<5;j++)
                        {
                            var hit=p+Radial(2*PI*j/5)*r*1.45f;
                            Bolt(hit+Vector3.up*(2.6f+.68f*Sin(j*4))+right*.38f,hit,t+j,j%2==0?Violet:Arc,a);
                        }
                        Polygon(p,r*1.45f,5,0,Ice,a);
                        break;

                    case BoonId.Shockwave:
                        Rays(p,radius*travel,12,t,Jade,a);
                        break;
                    case BoonId.Rally:
                        for(int j=0;j<2;j++)Band(p+Vector3.up*(t+j*.55f),1.28f*r,.066f,Gold,a,t,4);
                        break;
                    case BoonId.Counter:
                        Slash(center,r*1.28f,1.49f,travel,Jade,Sun,a);
                        break;
                    case BoonId.Banner:
                        for(int j=0;j<3;j++)
                        {
                            var pole=p+Radial(j*2*PI/3+t*.44f)*1.38f+Vector3.up*(.29f+.35f*travel);
                            Stroke(pole,pole+up*.84f,right*.028f,Sun,a);
                            var tip=pole+up*(.64f+.1f*Sin(10*t+j))+right*.54f;
                            Quad(pole+up*.84f,tip,tip-right*.16f-up*.14f,pole+up*.42f,Gold,a,false);
                        }
                        break;
                    case BoonId.Plating:
                        Polygon(p,r*1.24f,6,0,Jade,a);
                        for(int j=0;j<6;j++)Sparkle(p+Radial(j*PI/3)*r*1.24f+Vector3.up*.48f,up*.56f,right*.18f,Mint,a);
                        break;
                    case BoonId.Regen:
                        CrossLight(center+right*.62f+up*(t*.82f),.22f*r,Mint,a);
                        break;
                    case BoonId.ParryHeal:
                        for(int j=-1;j<=1;j+=2)CrossLight(center+right*(j*.77f)+up*travel*.69f,.32f*r,Jade,a);
                        break;
                    case BoonId.Timing:
                        for(int j=0;j<2;j++)Chevron(center+right*((j*2-1)*(1-.46f*travel)),r*.37f,Mint,a);
                        break;
                    case BoonId.FrostBolt:
                        for(int j=-1;j<=1;j++)
                        {
                            var dir=(up+right*(j*1.3f)).normalized;
                            var shard=center+dir*(r*(.34f+.61f*travel));
                            var width=(right-up*(j*1.3f)).normalized;
                            Glow(shard,dir*.77f,width*.35f,Aqua,a*.67f);
                            Sparkle(shard,dir*.49f*r,width*.125f,Ice,a);
                            Sparkle(shard+dir*.48f*r,width*.19f,dir*.043f,Ice,a);
                        }
                        break;
                    case BoonId.Winter:
                        Crystals(p,r*.87f,6,t,Aqua,a);
                        break;
                    case BoonId.Bounty:
                        for(int j=-1;j<=1;j++)
                        {
                            var coin=center+right*(j*.52f*travel)+up*(1.24f*Sin(t*PI)-.24f*Abs(j));
                            Glow(coin,right*.42f,up*.45f,Gold,a);
                            Sparkle(coin,up*.23f,right*(.04f+.13f*Abs(Cos(t*7+j))),Sun,a);
                        }
                        break;
                    case BoonId.Repair:
                        for(int j=0;j<3;j++)CrossLight(p+Radial(j*2*PI/3+t)*1.3f+Vector3.up*(.36f+1.18f*t),.25f*r,Mint,a);
                        break;
                    case BoonId.LastStand:
                        for(int j=0;j<6;j++)Chevron(p+Radial(j*PI/3)*r+Vector3.up*(.46f+t),-.46f*r,Jade,a);
                        Polygon(p,r,6,0,Sun,a);
                        break;
                    case BoonId.Siphon:
                        for(int j=0;j<3;j++)
                        {
                            float angle=j*2*PI/3+5*t;
                            var soul=p+Radial(angle)*r*(1.5f-travel)+Vector3.up*(.24f+1.77f*t);
                            Glow(soul,right*.51f,up*.69f,Jade,a);
                            Sparkle(soul,up*.26f,right*.11f,Sun,a);
                            Crescent(p+Vector3.up*(.24f+1.77f*t),r*(1.5f-travel),angle-1.52f,1.52f,Jade,Mint,a);
                        }
                        break;
                }
            }
        }

        void FusionGlyph(Fusion fusion,Vector3 p,float r,float t,float travel,float a)
        {
            r*=1.34f;
            switch(fusion)
            {
                case Fusion.Triad:
                    Polygon(p,r,3,t*2,Sun,a);
                    for(int j=0;j<3;j++)
                    {
                        float angle=j*2*PI/3+t*2;
                        var tip=p+Radial(angle)*r+Vector3.up*.36f;
                        Crescent(p,r,angle-1.74f,1.74f,Schools[j],Schools[j],a);
                        Glow(tip,right*.68f,up*.85f,Schools[j],a);
                        Sparkle(tip,up*.32f,right*.13f,Sun,a);
                    }
                    break;
                case Fusion.ThunderShell:
                    for(int j=0;j<5;j++)
                    {
                        var hit=p+Radial(j*2*PI/5)*r*travel;
                        Flame(hit+Vector3.up*.59f,1.68f*a,t*9+j,a);
                        Bolt(p+Vector3.up*2.28f,hit,t+j,Arc,a);
                    }
                    Band(p,r*travel,.086f,Gold,a);
                    break;
                case Fusion.ColdFire:
                    for(int j=0;j<2;j++)
                    {
                        float angle=j*PI+4*t;
                        Crescent(p,r,angle,2.72f,j==0?Fire:Arc,j==0?Gold:Ice,a);
                        for(int k=0;k<4;k++)
                        {
                            var pos=p+Radial(angle+k*.61f)*r+Vector3.up*(.32f+k*.08f);
                            if(j==0)Flame(pos,1.21f*a,t*10+k,a);
                            else Sparkle(pos,up*(.44f+.09f*k)*a,right*.17f,Ice,a);
                        }
                    }
                    break;
                case Fusion.StormGuard:
                    Crystals(p,r,6,t,Ice,a);
                    for(int j=0;j<3;j++)
                    {
                        var foot=p+Radial(j*2*PI/3)*r;
                        var head=foot+Vector3.up*(1.62f-.84f*travel);
                        Bolt(head+Vector3.up,foot,t+j,Aqua,a);
                        Chevron(head,-.38f,Ice,a);
                    }
                    break;
            }
        }

        void Comet(Vector3 p,float radius,float t,float fade)
        {
            // 伤害当帧点亮落点，拖尾在约 0.12 秒内追上。火浪停在真实边界。
            float u=Clamp01(t*7);
            Vector3 tail=Vector3.up*4.7f-right*2.58f;
            Vector3 impact=p+tail*(1-u);
            Glow(p,right*1.54f,up*.62f,Fire,fade);
            if(t<.38f)
            {
                for(int j=0;j<8;j++)
                {
                    float size=(1-j*.108f)*Clamp01((.38f-t)*5);
                    var pos=impact+tail*(j*.12f);
                    Flame(pos,1.95f*size,11*t+j,size);
                    Glow(pos,right*size,up*size,Fire,size*.72f);
                }
                Flare(impact,1.32f,Sun,t);
            }
            if(u<1)return;
            float wave=(t-1f/7)*7/6;
            float distance=radius*(1-Pow(1-wave,3));
            Band(p,distance,Min(distance,.13f*fade),Gold,fade);
            for(int j=0;j<12;j++)
            {
                var dir=Radial(j*PI/6);
                var q=p+dir*distance+Vector3.up*(.32f+Sin(wave*PI)*(.56f+.32f*Cos(j*8)));
                Flame(q,fade*1.51f,11*t+j,fade);
                Sparkle(q+Vector3.up*.47f,(dir*.41f+Vector3.up*.38f)*fade,right*.067f,Sun,fade);
            }
        }

        void Crescent(Vector3 p,float radius,float angle,float arc,Color edge,Color core,float a)
        {
            Vector3 prev=p+Radial(angle)*radius;
            for(int i=1;i<=14;i++)
            {
                float u=i/14f;
                var d=Radial(angle+arc*u);
                var next=p+d*radius;
                var w=d*(.017f+.079f*Sin(u*PI));
                var last=Radial(angle+arc*(i-1)/14f)*(.017f+.079f*Sin((i-1)*PI/14));
                Quad(prev-last,next-w,next+w,prev+last,edge,a*.74f,false);
                Glow((prev+next)*.5f,(next-prev)*1.23f,(w+last)*2.24f,edge,a*.39f);
                Quad(prev-last*.29f,next-w*.29f,next+w*.29f,prev+last*.29f,core,a,false);
                prev=next;
            }
        }

        void Slash(Vector3 p,float r,float angle,float travel,Color edge,Color core,float a)
        {
            var x=(right*Cos(angle)+up*Sin(angle))*r;
            var y=(up*Cos(angle)-right*Sin(angle))*r;
            var mid=p+x*(travel-.64f)*.81f;
            Glow(mid,x*1.31f,y*.25f,edge,a);
            Sparkle(mid,x,y*(.1f*a),edge,a);
            Sparkle(mid,x*.86f,y*(.033f*a),core,a);
        }

        void Bolt(Vector3 from,Vector3 to,float t,Color color,float a)
        {
            var w=Vector3.Cross(to-from,eye-from).normalized;
            var prev=from;
            for(int j=1;j<=6;j++)
            {
                var next=Vector3.Lerp(from,to,j/6f);
                if(j<6)next+=w*(.184f*Sin(j*3.56f+Floor(t*14)));
                Stroke(prev,next,w*.055f,color,a);
                var k=w*.019f;
                Quad(prev-k,next-k,next+k,prev+k,Ice,a,false);
                prev=next;
            }
        }

        void Polygon(Vector3 p,float r,int n,float angle,Color c,float a)
        {
            for(int j=0;j<n;j++)
            {
                var x=Radial(angle+j*2*PI/n);
                var y=Radial(angle+(j+1)*2*PI/n);
                Stroke(p+x*r,p+y*r,(x+y)*.025f,c,a);
            }
        }

        void Chevron(Vector3 p,float scale,Color c,float a)
        {
            for(int j=-1;j<=1;j+=2)
                Stroke(p+up*scale*.48f,p+(right*j-up*.52f)*scale,up*.055f,c,a);
        }

        void CrossLight(Vector3 p,float r,Color c,float a)
        {
            Glow(p,right*r*2.2f,up*r*2.2f,Jade,a*.71f);
            Stroke(p-right*r,p+right*r,up*r*.21f,c,a);
            Stroke(p-up*r,p+up*r,right*r*.21f,c,a);
        }

        void Crystals(Vector3 p,float r,int n,float t,Color c,float a)
        {
            for(int j=0;j<n;j++)
            {
                var d=Radial(j*2*PI/n);
                var q=p+d*r+Vector3.up*(.24f+.41f*Sin(PI*t));
                var axis=(up*.57f+d*.21f)*a;
                Glow(q,right*.39f,up*.85f,Arc,a*.61f);
                Sparkle(q,axis,right*.16f,c,a);
                Sparkle(q,axis*.86f,right*.047f,Ice,a);
            }
        }

        void Rays(Vector3 p,float radius,int n,float t,Color c,float a)
        {
            for(int j=0;j<n;j++)
            {
                var d=Radial(j*2*PI/n);
                var q=p+d*radius;
                var w=Vector3.Cross(d,eye-q).normalized;
                Sparkle(q,d*(.49f*(1-t)),w*.082f,c,a);
                Glow(q,d*.79f,w*.22f,c,a*.74f);
            }
        }
    }
}
