using Game.Core;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Game.Presentation
{
    public sealed partial class BattleLight
    {
        struct Pulse
        {
            public HeroPulse kind;
            public Transform source;
            public Vector3 at, end;
            public float radius, start, life;
            public bool arrived;
        }

        // Skills have independent cooldowns. Keep their geometry out of the tower spark pool.
        readonly Pulse[] pulses=new Pulse[5];
        static readonly Color Jade=new Color(.09f,1,.41f);
        static readonly Color Mint=new Color(.65f,1,.72f);
        static Vector3 Radial(float a) => new Vector3(Sin(a),0,Cos(a));

        void BeginPulse(HeroPulse kind,Transform source,Vector3 at,float radius)
        {
            float life=kind==HeroPulse.Dash?.41f:kind==HeroPulse.Renewal?.96f:
                kind==HeroPulse.Frost?.8f:kind==HeroPulse.Quake?.62f:.72f;
            pulses[(int)kind]=new Pulse{kind=kind,source=source,at=at,end=at,
                radius=radius,start=Time.time,life=life};
        }

        void DrawPulses(float now)
        {
            for(int i=0;i<pulses.Length;i++)
            {
                ref var pulse=ref pulses[i];
                if(pulse.life<=0)continue;
                float t=(now-pulse.start)/pulse.life;
                if(t>=1 || !pulse.source || !pulse.source.gameObject.activeInHierarchy)
                {
                    pulse.life=0;
                    continue;
                }
                Vector3 p=pulse.at+Vector3.up*.16f;
                switch(pulse.kind)
                {
                    case HeroPulse.Quake: Fracture(p,pulse.radius,t);break;
                    case HeroPulse.Frost: Snowflake(p,pulse.radius,t);break;
                    case HeroPulse.Sunfall: Eclipse(p,pulse.radius,t);break;
                    case HeroPulse.Renewal: Restore(pulse.source.position+Vector3.up*.16f,t);break;
                    case HeroPulse.Dash:
                        if(!pulse.arrived)
                        {
                            pulse.end=pulse.source.position;
                            pulse.arrived=now-pulse.start>=.19f;
                        }
                        Wake(pulse.at,pulse.end,t);break;
                }
            }
        }

        // The four-frame additive strip occupies a separate UV range on Afterglow.
        void Flare(Vector3 p,float r,Color color,float t)
        {
            if(t>=.76f)return;
            int k=uv.Count;
            var x=right*r;
            var y=up*r;
            Quad(p-x-y,p+x-y,p+x+y,p-x+y,color,1-t,false);
            float u=2+.25f*Min(2,Floor(t*4));
            uv[k]=new Vector2(u,0);uv[k+1]=new Vector2(u+.25f,0);
            uv[k+2]=new Vector2(u+.25f,1);uv[k+3]=new Vector2(u,1);
        }

        void Stroke(Vector3 a,Vector3 b,Vector3 w,Color color,float strength)
        {
            Quad(a-w,b-w,b+w,a+w,color,strength,false);
            Glow((a+b)*.5f,(b-a)*1.05f,w*5,color,strength*.5f);
        }

        void Band(Vector3 p,float radius,float width,Color color,float alpha,float phase=0,int gap=0)
        {
            const int steps=48;
            for(int i=0;i<steps;i++)
            {
                if(gap>0 && i%gap==0)continue;
                var a=Radial(phase+i*(2*PI/steps));
                var b=Radial(phase+(i+1)*(2*PI/steps));
                Quad(p+a*radius,p+b*radius,p+b*(radius-width),p+a*(radius-width),color,alpha,false);
            }
        }

        void Crown(Vector3 p,Vector3 x,Vector3 y,float r,float t,Color c)
        {
            for(int j=0;j<12;j++)
            {
                float a=j*PI/6;
                var d=x*Cos(a)+y*Sin(a);
                var side=y*Cos(a)-x*Sin(a);
                float size=(j%3==0?.32f:.14f)*r*(1-t);
                Sparkle(p+d*r,d*size,side*size*.37f,c,1-t);
                Glow(p+d*r,d*size*2,side*size,c,.68f*(1-t));
            }
        }

        void BladeRibbon(Spark s,float t)
        {
            var f=s.forward;
            var side=Vector3.Cross(Vector3.up,f);
            var p=s.point;
            // Lift the two cut silhouettes above the shoulders at close range.
            if(!overhead && s.kind!=Kind.Sweep)p+=Vector3.up*.35f;
            float fade=1-t, gain=overhead?1.4f:1;
            if(s.kind==Kind.Thrust)
            {
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var root=p-f*.9f+side*(sign*.45f)+Vector3.up*.07f;
                    var tip=root+side*sign*(1.14f+t*.89f)+Vector3.up*(1.21f+t*.48f)+f*.5f;
                    var mid=Vector3.Lerp(root,tip,.57f)-Vector3.up*.42f;
                    var w=(Vector3.up-side*sign)*(.11f*gain*fade);
                    Quad(root,mid-w,tip,mid+w,Gold,fade,false);
                    Stroke(mid,tip,w*.45f,Sun,fade);
                    Flare(tip,.87f,Ice,t);
                    Glow(mid,right*.72f,up*.71f,Aqua,.68f*fade);
                }
                for(int j=-1;j<=1;j++)
                {
                    var a=p+side*(j*.45f)+Vector3.up*(j*.25f);
                    var b=a+f*(1.65f+t);
                    Stroke(a-f*1.9f,b,side*(.055f*gain*fade),j==0?Sun:Aqua,fade);
                    Sparkle(b,f*.63f,side*.19f,Ice,fade);
                }
                return;
            }
            bool sweep=s.kind==Kind.Sweep;
            float slope=sweep?0:s.kind==Kind.Rise?.57f:-.57f;
            float span=sweep?4.7f:2.98f;
            float radius=sweep?2.08f:1.95f;
            var center=p-f*radius;
            var axis=side*Cos(slope)+Vector3.up*Sin(slope);
            for(int i=0;i<32;i++)
            {
                float u=i/32f;
                float a=(u-.5f+(t-.25f)*.22f)*span;
                float b=a+span/32;
                var d=f*Cos(a)+axis*Sin(a);
                var e=f*Cos(b)+axis*Sin(b);
                float w=gain*fade*(sweep?.39f:.36f)*Sin(u*PI);
                float r=radius+t*.46f;
                Quad(center+d*r,center+e*r,center+e*(r-w),center+d*(r-w),Gold,.68f*fade,false);
                Quad(center+d*r,center+e*r,center+e*(r+w*.29f),center+d*(r+w*.29f),Sun,fade,false);
                Glow(center+d*(r-w*.55f),(e-d)*2.25f,d*w*2.6f,Gold,.47f*fade);
            }
        }

        void Fracture(Vector3 p,float r,float t)
        {
            float fade=1-t;
            float reach=r*(1-Pow(fade,7));
            Band(p,reach,.14f*fade,Gold,fade);
            Band(p,r,.064f,Fire,.88f*fade,t,4);
            for(int i=0;i<13;i++)
            {
                float a=i*2*PI/13;
                var d=Radial(a);var side=Radial(a+PI*.5f);
                var start=p+d*.49f;
                float len=reach*(.76f+.22f*Sin(i*4.1f));
                for(int j=1;j<=4;j++)
                {
                    var end=p+d*(.49f+(len-.49f)*j/4)+side*(.25f*Sin(i*17+j*2));
                    Stroke(start,end,side*((.09f-j*.012f)*fade),j==1?Sun:Gold,fade);
                    start=end;
                }
                var tip=start+Vector3.up*(Sin(t*PI)*(.52f+.34f*Sin(i*7)));
                Sparkle(tip,(d*.23f+Vector3.up*.48f)*fade,side*.14f*fade,Gold,fade);
                Glow(tip,right*.48f,up*.65f,Fire,.82f*fade);
            }
        }

        void Snowflake(Vector3 p,float r,float t)
        {
            float fade=1-t;
            var reach=r*Min(1,.28f+t*3.8f);
            Band(p,r,.09f,Ice,fade);
            Band(p,reach*.92f,.19f*fade,Arc,fade,t,4);
            for(int j=0;j<6;j++)
            {
                var d=Radial(j*PI/3);var side=Vector3.Cross(Vector3.up,d);
                Stroke(p+d*.6f,p+d*reach,side*.04f,Ice,fade);
                for(int s=-1;s<=1;s+=2)
                {
                    var at=p+d*reach*.48f;
                    Stroke(at,at+(d+side*s)*reach*.23f,side*.045f,Aqua,fade);
                    var apex=p+(d*.82f+side*s*.25f)*reach+Vector3.up*1.6f*t;
                    Flare(apex,.62f,Ice,t);
                }
                var point=p+d*reach;
                Glow(point,right*.86f,up*1.74f,Arc,fade);
                Sparkle(point+Vector3.up*.66f,Vector3.up*fade+d*.27f,side*.17f,Ice,fade);
            }
        }

        void Eclipse(Vector3 p,float r,float t)
        {
            float fade=1-t;
            Band(p,r,.13f,Gold,fade);
            Band(p,r*.76f,.08f,Sun,fade,t*2,4);
            Crown(p,Vector3.right,Vector3.forward,r,t,Gold);
            for(int i=0;i<10;i++)
            {
                var d=Radial(i*PI/5+t*.5f);
                var a=p+d*(r*.73f);
                var b=a+Vector3.up*((i%2==0?4.3f:2.6f)*fade);
                Stroke(a,b,right*(.048f*fade),Gold,fade);
                Flare(b,.59f,Sun,t);
            }
            var center=p+Vector3.up*1.28f;
            Glow(center,right*1.85f,up*4.6f,Gold,.6f*fade);
            Flare(center,2.1f,Sun,t);
        }

        void Restore(Vector3 p,float t)
        {
            float fade=1-t;
            Band(p,1.36f,.09f,Mint,fade,t,6);
            Band(p,1.16f,.14f,Jade,fade);
            for(int i=0;i<3;i++)
            {
                var prev=p;
                for(int j=0;j<=20;j++)
                {
                    float u=j*.05f;
                    var at=p+Radial(i*2*PI/3+u*3.5f+t*5)*(1.15f-u*.35f)
                        +Vector3.up*(u*2.15f+t*.71f);
                    if(j>0)Stroke(prev,at,Vector3.up*(.054f*Sin(u*PI)),Jade,.68f*fade);
                    prev=at;
                }
                var cross=p+Radial(i*2*PI/3+.6f)*1.49f+Vector3.up*(.36f+t*2.32f);
                Stroke(cross-right*.22f,cross+right*.22f,up*.061f,Mint,fade);
                Stroke(cross-up*.22f,cross+up*.22f,right*.061f,Mint,fade);
            }
        }

        void Wake(Vector3 start,Vector3 end,float t)
        {
            float fade=1-t;
            var f=(end-start).normalized;
            var side=Vector3.Cross(Vector3.up,f);
            for(int i=-3;i<=3;i++)
            {
                var offset=side*(i*.22f)+Vector3.up*(.21f+Abs(i)*.22f);
                var a=Vector3.Lerp(start,end,t*t)+offset*1.24f;
                var b=end+offset*.58f;
                Stroke(a,b,(side+Vector3.up*.6f)*(.068f*fade),i%2==0?Ice:Aqua,fade);
                Flare(b,.49f,Ice,t);
            }
            Band(start+Vector3.up*.17f,.7f+t,.11f*fade,Aqua,fade,t,4);
        }
    }
}
