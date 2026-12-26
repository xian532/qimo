using Game.Core;
using UnityEngine;
using static UnityEngine.Mathf;
using static Game.Core.BattleAccent;

namespace Game.Presentation
{
    public sealed partial class BattleLight
    {
        struct Mark
        {
            public BattleAccent kind;
            public Vector3 from,to;
            public Transform anchor;
            public float scale,born,life;
        }

        // Reserve separate budgets for tracked status, projectiles, arcs and mass kills.
        // Dense volleys cannot evict the player's shockwave or a tower's rally signal.
        const int BurnStart=0, RallyStart=24, ShotStart=44, ArcStart=64, BurstStart=80, OtherStart=92;
        readonly Mark[] accents=new Mark[110];

        void Accent(BattleAccent kind,Vector3 from,Vector3 to,float scale,Transform anchor)
        {
            int begin=OtherStart,end=accents.Length;
            float life=.48f;
            if(kind==Ignite){begin=BurnStart;end=RallyStart;life=3.05f;}
            else if(kind==DeathBurst || kind==Detonation){begin=BurstStart;end=OtherStart;life=.36f;}
            else if(kind==Rally){begin=RallyStart;end=ShotStart;life=scale;}
            else if(kind<=FrostField){begin=ShotStart;end=ArcStart;life=scale+.24f;}
            else if(kind==Lightning){begin=ArcStart;end=BurstStart;life=scale+.09f;}
            else if(kind==DeathBurst || kind==Detonation){begin=BurstStart;end=OtherStart;life=.53f;}
            else if(kind==Shockwave || kind==Breakthrough)
            {
                begin=kind==Shockwave?108:109;
                end=begin+1;
                if(kind==Shockwave)life=.67f;
            }
            else end=108;

            float now=Time.time;
            int slot=begin;
            for(int i=begin;i<end;i++)
            {
                ref var old=ref accents[i];
                if(anchor && old.anchor==anchor){slot=i;break;}
                if(old.life<=0 || old.born<accents[slot].born)slot=i;
                if(!anchor && old.life<=0)break;
            }
            accents[slot]=new Mark{kind=kind,from=from,to=to,scale=scale,anchor=anchor,born=now,life=life};
        }

        void DrawAccents(float now)
        {
            for(int i=0;i<accents.Length;i++)
            {
                ref var m=ref accents[i];
                if(m.life<=0)continue;
                float age=now-m.born, t=age/m.life;
                if(t>=1 || (i<ShotStart && (!m.anchor || !m.anchor.gameObject.activeInHierarchy)))
                {
                    m=default;
                    continue;
                }
                if(i<RallyStart)Burning(m,now,i);
                else if(i<ShotStart)Drums(m,age);
                else if(i<ArcStart)Missile(m,age,t);
                else if(i<BurstStart)Fork(m,t);
                else if(i<OtherStart && m.kind!=DeathBurst && m.kind!=Detonation)Explosion(m,t);
                else if(m.kind==Lightning)Fork(m,t);
                else Command(m,t);
            }
        }

        void Flame(Vector3 at,float size,float phase,float opacity)
        {
            int k=uv.Count;
            var x=right*(size*.45f);
            var y=up*(size*.62f);
            Quad(at-x-y,at+x-y,at+x+y,at-x+y,Color.white,opacity,false);
            float u=4+.25f*Floor(Repeat(phase,4));
            uv[k]=new Vector2(u,0);uv[k+1]=new Vector2(u+.25f,0);
            uv[k+2]=new Vector2(u+.25f,1);uv[k+3]=new Vector2(u,1);
        }

        void Burning(Mark m,float now,int id)
        {
            float size=Clamp(m.scale,.82f,1.62f)*(overhead?1.33f:1);
            Vector3 at=m.anchor.position;
            float time=now+id*.123f;
            for(int j=0;j<3;j++)
            {
                float a=time*3+j*2*PI/3;
                var p=at+Radial(a)*(.48f*size)+Vector3.up*(size*(.49f+.09f*Sin(a*2)));
                Flame(p,size*(.89f+.16f*Sin(a)),time*11+j,.92f);
                Glow(p,right*size*.48f,up*size*.6f,Fire,.42f);
                float h=Repeat(time*1.9f+j*.33f,1);
                Sparkle(p+Vector3.up*(size*h),up*.12f,right*.038f,Gold,1-h);
            }
        }

        void Missile(Mark m,float age,float t)
        {
            bool shell=m.kind==Shell || m.kind==MoltenShell;
            bool ice=m.kind==IceBolt || m.kind==FrostField;
            bool storm=m.kind==StormArrow;
            Color edge=shell?Fire:ice?Aqua:storm?Arc:Gold;
            Color tip=ice || storm?Ice:Sun;
            float time=Clamp01(age/m.scale);
            float size=(shell?.14f:ice?.125f:.081f)*(overhead?1.48f:1);
            float fade=1-t;
            if(time<1)
            {
                Vector3 prev=m.from;
                for(int j=1;j<=8;j++)
                {
                    float u=time*j/8;
                    var pos=Vector3.Lerp(m.from,m.to,u);
                    if(shell)pos+=Vector3.up*(4*u*(1-u));
                    var w=Vector3.Cross(pos-prev,eye-pos).normalized;
                    float width=size*j/8;
                    Stroke(prev,pos,w*width,edge,.86f);
                    if(j>4)Quad(prev-w*width*.32f,pos-w*width*.32f,pos+w*width*.32f,prev+w*width*.32f,tip,.9f,false);
                    if(ice && j%3==0)Sparkle(pos,up*.18f,right*.095f,Ice,.85f);
                    if(shell && j%2==0)Flame(pos,width*3.2f,j+time*8,.63f);
                    prev=pos;
                }
                Glow(prev,right*size*4,up*size*4,tip,.75f);
                Flare(m.from,size*6,edge,time*.7f);
            }
            // Combat resolves on launch. The secondary flash follows the visual bolt.
            float hit=Clamp01((age-m.scale)/.24f);
            if(time>=1)
            {
                Flare(m.to,shell?1.34f:.94f,tip,hit);
                Glow(m.to,right*.86f,up*.86f,edge,1-hit);
            }
            if(ice)
            {
                bool field=m.kind==FrostField;
                var p=new Vector3(m.to.x,.17f,m.to.z);
                float r=field?3:.76f;
                Band(p,r,.11f*fade,Arc,fade,t,6);
                for(int i=0;i<8;i++)
                {
                    var d=Radial(i*PI/4);
                    var at=p+d*r;
                    Sparkle(at+Vector3.up*.32f,(Vector3.up*.66f+d*.27f)*fade,right*.14f,Ice,fade);
                    Glow(at,right*.44f,up*.8f,Aqua,.67f*fade);
                }
            }
            if(m.kind==MoltenShell)
                Crown(new Vector3(m.to.x,.22f,m.to.z),Vector3.right,Vector3.forward,1.83f,t,Fire);
        }

        void Fork(Mark m,float t)
        {
            Vector3 delta=m.to-m.from;
            var across=Vector3.Cross(delta,eye-m.from).normalized;
            float fade=1-t;
            var start=m.from;
            float size=Min(1,delta.magnitude*.62f)*(overhead?1.64f:1.17f);
            for(int i=1;i<=8;i++)
            {
                float f=i/8f;
                var at=m.from+delta*f+across*(Sin(f*PI)*(.22f*size)*Cos(i*3.1f+t*3));
                var w=across*(size*.093f*fade);
                Stroke(start,at,w,Arc,fade);
                Quad(start-w*.4f,at-w*.4f,at+w*.4f,start+w*.4f,Ice,fade,false);
                if(i==2 || i==5)
                {
                    var fork=at+across*((i==2?1:-1)*.52f*size)+delta*.08f;
                    Stroke(at,fork,delta.normalized*(.032f*fade),Aqua,fade);
                    Stroke(fork,fork+delta*.13f,w*.33f,Ice,fade);
                }
                start=at;
            }
            Flare(m.to,.89f*size,Ice,t);
        }

        void Explosion(Mark m,float t)
        {
            bool chain=m.kind==DeathBurst;
            float fade=1-t;
            var p=m.from+Vector3.up*.17f;
            if(chain)Band(p,m.scale*(1-fade*fade),.18f*fade,Fire,fade,t,4);
            int count=chain?9:5;
            for(int i=0;i<count;i++)
            {
                var d=Radial(i*2*PI/count);
                var center=p+d*(chain?m.scale*(.18f+.75f*(1-fade*fade)):.51f*fade);
                center+=Vector3.up*(chain?Sin(PI*t)*(.6f+.33f*Sin(i*7)):.35f+t*1.83f);
                Flame(center,(chain?1.45f:1.94f)*fade,t*8+i,fade);
                Sparkle(center,(chain?d:Vector3.up)*fade*.51f,right*.087f,Gold,fade);
            }
            Glow(p+Vector3.up*.57f,right*1.22f,up*(chain?1.2f:2.6f),Fire,fade);
        }

        void Drums(Mark m,float age)
        {
            var p=m.from+Vector3.up*.18f;
            float fade=Clamp01((m.life-age)*4);
            Band(p,1.09f,.10f,Gold,fade*.82f,age,4);
            for(int i=0;i<4;i++)
            {
                var d=Radial(i*PI*.5f+age);
                var at=p+d*1.04f+Vector3.up*Repeat(age*1.45f,1);
                Sparkle(at,Vector3.up*.32f,right*.095f,Sun,fade);
            }
            if(age<.53f)Crown(m.anchor.position,right,up,.95f,age/.53f,Gold);
        }

        void Command(Mark m,float t)
        {
            float fade=1-t;
            var p=m.from+Vector3.up*.21f;
            switch(m.kind)
            {
                case Shockwave:
                    float r=m.scale*(1-fade*fade*fade);
                    Band(p,r,.21f*fade,Gold,fade);
                    Band(p,m.scale,.095f,Sun,fade,t,4);
                    Crown(p,Vector3.right,Vector3.forward,r,t,Sun);
                    for(int i=0;i<12;i++)
                    {
                        var a=Radial(i*PI/6+t*.2f);
                        var b=Radial(i*PI/6+t*.2f+.37f);
                        var h=Vector3.up*(.79f*fade);
                        Quad(p+a*r,p+b*r,p+b*r+h,p+a*r+h,Gold,.29f*fade,false);
                    }
                    break;
                case Breakthrough:
                    var side=Vector3.Cross(Vector3.up,m.to);
                    for(int i=0;i<3;i++)
                    {
                        var tip=p+m.to*(1.1f+i*.67f+t*1.5f);
                        for(int j=-1;j<=1;j+=2)
                            Stroke(tip,tip-m.to*.68f+side*j*.84f,side*.11f,Sun,fade);
                    }
                    break;
                case Powder:
                    var forward=(m.to-m.from).normalized;
                    var normal=Vector3.Cross(forward,Vector3.up).normalized;
                    for(int i=-1;i<=1;i+=2)
                    {
                        var ember=m.from+(forward+normal*i*.62f)*(.39f+t);
                        Flame(ember,.63f+m.scale*.12f,t*9+i,.66f*fade);
                        Sparkle(ember,forward*.38f*fade,normal*.095f,Gold,fade);
                    }
                    break;
                case Banner:
                    Band(p,1.28f,.085f,Sun,fade,t,6);
                    Crown(p,Vector3.right,Vector3.forward,1.24f,t,Gold);
                    break;
            }
        }
    }
}
