using Game.Core;
using UnityEngine;
using static UnityEngine.Mathf;
using static Game.Core.EnemyFlash;

namespace Game.Presentation
{
    public sealed partial class BattleLight
    {
        struct Impact
        {
            public EnemyFlash kind;
            public Vector3 point,axis;
            public Transform anchor;
            public float born,life,size;
        }

        // Reserve separate slots so a crowd cannot displace the boss effects.
        const int CrowdSlots=16;
        readonly Impact[] impacts=new Impact[CrowdSlots+16];
        static readonly Color Venom=new Color(.74f,.13f,1);
        static readonly Color SilkLight=new Color(1,.62f,.98f);
        static readonly Color Scarlet=new Color(1,.049f,.023f);

        void EnemyHit(EnemyFlash kind,Vector3 point,Vector3 direction,float size,Transform anchor)
        {
            bool mob=kind==Claw || kind==Rush || kind==Crush;
            int first=mob?0:CrowdSlots, end=mob?CrowdSlots:impacts.Length;
            int slot=first;
            for(int i=first;i<end;i++)
            {
                ref var old=ref impacts[i];
                if(anchor && old.kind==kind && old.anchor==anchor){slot=i;break;}
                if(old.born+old.life<impacts[slot].born+impacts[slot].life)slot=i;
            }
            float life=kind==Wheel?size:kind==Ram?.21f:mob?.265f:kind==Pillar?.66f:.48f;
            impacts[slot]=new Impact{kind=kind,point=point,axis=direction,size=size,anchor=anchor,
                born=Time.time,life=life};
        }

        void DrawImpacts(float now)
        {
            for(int i=0;i<impacts.Length;i++)
            {
                ref var hit=ref impacts[i];
                if(hit.life<=0)continue;
                float t=(now-hit.born)/hit.life;
                bool attached=hit.kind==Wheel || hit.kind==Silk || hit.kind==Ram;
                if(t>=1 || (attached && (!hit.anchor || !hit.anchor.gameObject.activeInHierarchy)))
                {
                    hit=default;
                    continue;
                }
                if(hit.kind==Wheel || hit.kind==Ram) DrawLane(hit,now,t);
                else if(hit.kind==Claw || hit.kind==Rush || hit.kind==Leap) DrawTalons(hit,t);
                else DrawFragments(hit,t);
            }
        }

        void DrawLane(Impact hit,float now,float t)
        {
            Vector3 p=hit.point+Vector3.up*.17f;
            if(hit.kind==Wheel)
            {
                // axis contains inner radius, half width and outer radius from the damage test.
                var dir=hit.anchor.forward;
                for(int side=-1;side<=1;side+=2)
                for(int i=0;i<8;i++)
                {
                    float z=Lerp(hit.axis.x+hit.axis.y,hit.axis.z-hit.axis.y,i/7f);
                    var a=p+dir*(side*z);
                    float size=.9f+.18f*Sin(i*4+now*16);
                    Flame(a+Vector3.up*.42f,size,now*13+i,.89f);
                    Glow(a,right*.53f,up*.32f,Scarlet,.36f);
                }
                return;
            }
            // For the charge, axis is the actual position reached this frame.
            var travel=hit.axis-hit.point;
            travel.y=0;
            float length=travel.magnitude;
            if(length<.05f)return;
            var edge=Vector3.Cross(Vector3.up,travel/length);
            for(int side=-1;side<=1;side+=2)
            {
                var start=p+edge*(hit.size*.79f*side);
                Stroke(start,start+travel,edge*.054f,Fire,.74f*(1-t));
                int count=Min(14,CeilToInt(length*1.8f));
                for(int i=0;i<count;i++)
                    Flame(start+travel*((i+.5f)/count)+Vector3.up*.22f,.62f,now*15+i,(1-t)*.79f);
            }
        }

        void DrawTalons(Impact hit,float t)
        {
            bool leap=hit.kind==Leap;
            int count=leap?3:hit.kind==Rush?2:1;
            float r=hit.size*(overhead?1.18f:1);
            var p=hit.point+Vector3.up*(leap?.52f:.86f);
            var ray=eye-p;
            float bias=Min(.24f,(leap?1.35f:.85f)/Max(.01f,ray.magnitude));
            p+=ray*bias;
            r*=1-bias;
            var x=(right*(hit.axis.x<0?-1:1)+up*.78f).normalized;
            var y=Vector3.Cross((eye-p).normalized,x);
            Color edge=leap?Venom:Scarlet;
            for(int i=0;i<count;i++)
            {
                var a=p+y*((i-(count-1)*.5f)*r*.21f);
                var b=a+x*(r*(.31f+.46f*t));
                var start=a-x*(r*(.54f-.72f*t));
                Stroke(start,b,y*(r*.056f*(1-t)),edge,1-t);
                Stroke(Vector3.Lerp(start,b,.24f),b,y*(r*.015f*(1-t)),leap?SilkLight:Sun,1-t);
                Sparkle(b,x*(r*.23f),y*(r*.093f),leap?SilkLight:Sun,1-t);
            }
            if(leap)Band(hit.point+Vector3.up*.16f,hit.size*(1-(1-t)*(1-t)),.07f,Venom,.86f*(1-t));
        }

        void DrawFragments(Impact hit,float t)
        {
            var k=hit.kind;
            var p=hit.point+Vector3.up*.17f;
            bool web=k==Silk, violet=web || k==Hatch, broken=k==Break;
            bool tall=k==Pillar || k==Meteor;
            Color edge=broken?Aqua:violet?Venom:k==Crush?Scarlet:Fire;
            Color tip=broken?Ice:violet?SilkLight:Gold;
            float fade=1-t, reach=hit.size*(1-.77f*fade*fade);
            if(tall)
            {
                float height=k==Pillar?4.6f:2.1f;
                Glow(p+Vector3.up*(height*.4f),right*(fade*.72f),Vector3.up*height+up*.45f,Fire,fade*.88f);
                Flame(p+Vector3.up*(height*.28f),height*.72f,t*8,fade);
            }
            if(web || broken || k==Crush)Band(p,reach,.058f,edge,fade*.8f);
            int n=k==Furnace || k==Pillar?18:k==Crush?6:10;
            float heading=Atan2(hit.axis.x,hit.axis.z);
            for(int i=0;i<n;i++)
            {
                float angle=k==Hammer?heading+Lerp(-63,63,i/(n-1f))*Deg2Rad:i*(2*PI/n)+.23f;
                var dir=Radial(angle);
                var side=Vector3.Cross(Vector3.up,dir);
                float seed=Repeat(.618f*i+.14f,1);
                var end=p+dir*(reach*(web?1:.73f+.27f*seed));
                if(web || k==Hammer || k==Furnace || k==Crash)
                    Stroke(Vector3.Lerp(p,end,.14f+t*.74f),end,side*(.054f*fade),edge,fade*.78f);
                if(!web)
                    end+=Vector3.up*((broken?1.15f:.16f)+4*t*fade*(.31f+seed)*(tall?1.6f:.8f));
                if(k==Furnace || k==Pillar || k==Meteor || k==Crash)
                    Flame(end,.65f+.55f*seed,t*7+i,fade);
                else
                    Sparkle(end,right*(.13f*fade),up*((broken?.64f:.31f)*fade),tip,fade);
                Glow(end,right*.31f,up*.39f,edge,.69f*fade);
            }
        }
    }
}
