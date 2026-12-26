using System.Collections.Generic;
using Game.Art;
using Game.Core;
using Game.Gameplay;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Game.Presentation
{
    // Bounded, purely visual. A single dynamic mesh retains the world-space hit points.
    [DefaultExecutionOrder(110)]
    public sealed partial class BattleLight : MonoBehaviour
    {
        enum Kind { Cut, Rise, Sweep, Thrust, Parry, Block, Shock, Frost, Ember, Flash, Burst, Arc, Hurt }
        struct Spark
        {
            public Kind kind;
            public Vector3 point, forward;
            public float scale, born, life;
        }
        // Separate slots keep repeated tower chains from evicting parries and hits.
        readonly Spark[] slots=new Spark[32];
        int high, low;
        readonly List<Vector3> v=new List<Vector3>(8192);
        readonly List<Vector2> uv=new List<Vector2>(8192);
        readonly List<Color> tint=new List<Color>(8192);
        readonly List<int> ids=new List<int>(12288);
        static Material material;
        Mesh mesh;
        MeshRenderer display;
        Vector3 right, up, eye;
        bool overhead;
        static readonly Color Gold=new Color(1,.43f,.079f);
        static readonly Color Sun=new Color(1,.87f,.49f);
        static readonly Color Fire=new Color(1,.145f,.018f);
        static readonly Color Aqua=new Color(.055f,.84f,.86f);
        static readonly Color Ice=new Color(.55f,.95f,1);
        static readonly Color Arc=new Color(.21f,.45f,1);

        void Awake()
        {
            var shader=Resources.Load<Shader>("Afterglow");
            if(!shader || !shader.isSupported){enabled=false;return;}
            if(!material)
            {
                material=new Material(shader){name="Forge light"};
                material.SetTexture("_Flare", Resources.Load<Texture2D>("HeroFlare"));
                material.SetTexture("_Kindle", Resources.Load<Texture2D>("Kindle"));
            }
            mesh=new Mesh{name="Battle sparks"};
            mesh.MarkDynamic();
            var root=EmberForge.Root(transform,"Afterglow",Vector3.zero);
            root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            display=root.gameObject.AddComponent<MeshRenderer>();
            display.enabled=false;
            display.receiveShadows=false;
            display.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            display.sharedMaterial=material;
        }

        void OnEnable()
        {
            GameEvents.MeleeSwing+=Blade;
            GameEvents.Accent+=Accent;
            GameEvents.EnemyImpact+=EnemyHit;
            GameEvents.HeroPulseStarted+=BeginPulse;
            GameEvents.CombatCue+=Cue;
            GameEvents.SplashEffect+=Splash;
            GameEvents.IceEffect+=Chill;
            RogueEffect.Played+=Upgrade;
            RogueEffect.Cleared+=ClearUpgrades;
        }
        void OnDisable()
        {
            GameEvents.MeleeSwing-=Blade;
            GameEvents.Accent-=Accent;
            GameEvents.EnemyImpact-=EnemyHit;
            System.Array.Clear(impacts,0,impacts.Length);
            System.Array.Clear(accents,0,accents.Length);
            GameEvents.HeroPulseStarted-=BeginPulse;
            System.Array.Clear(pulses,0,pulses.Length);
            GameEvents.CombatCue-=Cue;
            GameEvents.SplashEffect-=Splash;
            GameEvents.IceEffect-=Chill;
            RogueEffect.Played-=Upgrade;
            RogueEffect.Cleared-=ClearUpgrades;
            ClearUpgrades();
            if(display)display.enabled=false;
            System.Array.Clear(slots,0,slots.Length);
        }
        void OnDestroy(){if(mesh)Destroy(mesh);}

        void Emit(Kind kind,Vector3 position,float scale,float life,bool hero=false,Vector3 forward=default)
        {
            int k=hero?high++%6:6+low++%(slots.Length-6);
            slots[k]=new Spark{kind=kind,point=position,forward=forward,scale=scale,born=Time.time,life=life};
        }
        void Blade(Vector3 position,Vector3 forward,int stage)
        {
            Emit((Kind)Clamp(stage-1,0,3),position,stage==4?1.18f:stage==3?1.06f:.78f,stage>=3?.36f:.27f,true,forward);
        }
        void Cue(string id,Vector3 point)
        {
            switch(id)
            {
                case "parry": Emit(Kind.Parry,point,1.36f,.47f,true);break;
                case "guard": Emit(Kind.Block,point,.72f,.24f,true);break;
                case "blast": Emit(Kind.Burst,point+Vector3.up*.27f,1.35f,.48f);break;
                case "cannon": Emit(Kind.Flash,point,.74f,.17f);break;
                case "ignite": Emit(Kind.Ember,point+Vector3.up*.52f,.61f,.41f);break;
                case "arc": break;
                case "hurt": Emit(Kind.Hurt,point+Vector3.up,.62f,.23f,true);break;
            }
        }
        void Splash(Vector3 point,float radius) => Emit(Kind.Shock,point+Vector3.up*.134f,radius,.34f);
        void Chill(Vector3 point,float radius) => Emit(Kind.Frost,point+Vector3.up*.18f,radius*.35f,.42f);

        void LateUpdate()
        {
            if(Time.deltaTime<=0)return;
            var rig=CameraRig.Active;
            if(!rig)return;
            right=rig.transform.right;up=rig.transform.up;eye=rig.transform.position;
            overhead=rig.Mode==CameraMode.Tactical;
            v.Clear();uv.Clear();tint.Clear();ids.Clear();
            float now=Time.time;
            for(int i=0;i<slots.Length;++i)
            {
                ref var s=ref slots[i];
                if(s.life<=0)continue;
                float age=(now-s.born)/s.life;
                if(age>=1){s.life=0;continue;}
                if(s.kind<=Kind.Block)Contact(s,age);
                else if(s.kind==Kind.Shock || s.kind==Kind.Frost)Ground(s,age);
                else if(s.kind==Kind.Arc)
                {
                    Vector3 direction=s.forward;
                    if(direction.sqrMagnitude>.001f)
                    {
                        Vector3 normal=Vector3.Cross(direction,eye-s.point).normalized;
                        float fade=1-age;
                        var last=s.point;
                        for(int j=1;j<=7;j++)
                        {
                            float u=j/7f;
                            var next=s.point+direction*u+normal*(.17f*Mathf.Sin(j*3.67f+Time.time*33)*(1-u));
                            Stroke(last,next,normal*(.041f*fade),j%2==0?Ice:Arc,fade);
                            last=next;
                        }
                        Glow(s.point+direction*.84f,right*.19f,up*.22f,Ice,fade);
                    }
                    else Plume(s,age);
                }
                else Plume(s,age);
            }
            DrawImpacts(now);
            DrawAccents(now);
            DrawPulses(now);
            DrawUpgrades(now);
            if(display.enabled!=(v.Count>0))display.enabled=v.Count>0;
            if(v.Count==0)return;
            mesh.Clear();
            mesh.SetVertices(v);mesh.SetColors(tint);mesh.SetUVs(0,uv);mesh.SetTriangles(ids,0,false);
            mesh.RecalculateBounds();
        }

        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color,float alpha,bool soft)
        {
            int k=v.Count;
            v.Add(a);v.Add(b);v.Add(c);v.Add(d);
            color.a=alpha;
            for(int i=0;i<4;i++)tint.Add(color);
            if(soft)
            {
                uv.Add(new Vector2(-1,-1));uv.Add(new Vector2(1,-1));uv.Add(Vector2.one);uv.Add(new Vector2(-1,1));
            }
            else for(int i=0;i<4;i++)uv.Add(Vector2.zero);
            ids.Add(k);ids.Add(k+1);ids.Add(k+2);
            ids.Add(k);ids.Add(k+2);ids.Add(k+3);
        }

        void Glow(Vector3 p,Vector3 x,Vector3 y,Color color,float strength)
            => Quad(p-x-y,p+x-y,p+x+y,p-x+y,color,strength,true);
        void Sparkle(Vector3 p,Vector3 axis,Vector3 across,Color color,float strength)
            => Quad(p-axis,p+across,p+axis,p-across,color,strength,false);

        void Contact(Spark s,float t)
        {
            bool clash=s.kind==Kind.Parry || s.kind==Kind.Block;
            bool pierce=s.kind==Kind.Thrust,wide=s.kind==Kind.Sweep;
            bool perfect=s.kind==Kind.Parry;
            var core=perfect ? Sun : clash || pierce ? Ice : Sun;
            var edge=perfect ? Gold : clash || pierce ? Aqua : Gold;
            if(!clash)BladeRibbon(s,t);
            float radius=s.scale*(overhead?1.24f:1);
            Vector3 p=s.point;
            if(!overhead)
            {
                // Bias along the camera ray so a large monster's chest does not hide the contact.
                Vector3 ray=eye-p;
                float f=Min(.30f,(pierce || clash?1.69f:.91f)/Max(ray.magnitude,.01f));
                p+=ray*f;
                radius*=1-f;
            }
            else p+=Vector3.up*1.05f;
            float fade=(1-t)*(1-t);
            float cut=1-fade;
            float a=pierce?1.33f:s.kind==Kind.Cut?-.77f:s.kind==Kind.Rise?.77f:0;
            Vector3 axis=right*Cos(a)+up*Sin(a),normal=up*Cos(a)-right*Sin(a);
            float glow=radius*(.54f+cut*.4f);
            Glow(p,right*glow,up*glow,edge,fade*(perfect?.32f:.63f));
            Glow(p,axis*radius*(wide?1.58f:1.04f),normal*(radius*.12f),core,fade);
            Sparkle(p,axis*(radius*.66f*(1-t)),normal*(radius*.089f*fade),core,fade);
            Sparkle(p,normal*(radius*.34f*(1-t)),axis*(radius*.048f*fade),core,fade);
            int n=clash?14:wide?13:9;
            for(int i=0;i<n;++i)
            {
                float angle=i*2*PI/n+a+.18f*Sin(i*6.92f);
                float factor=.43f+.59f*Repeat(i*.618f+.2f,1);
                Vector3 direction=right*Cos(angle)+up*Sin(angle);
                Vector3 tangent=up*Cos(angle)-right*Sin(angle);
                Vector3 center=p+direction*(radius*(.19f+factor*cut)) - Vector3.up*(t*t*.41f);
                var color=i%3==0?core:edge;
                float len=radius*factor*(.21f-.13f*cut)*(1-t);
                Sparkle(center,direction*len,tangent*(radius*.037f*(1-t)),color,1-t);
                if((i&1)==0)Glow(center,direction*len*2.7f,tangent*len,color,.46f*fade);
            }
            Flare(p,radius*(perfect?1.13f:1.12f),core,t);
            if(perfect)Crown(p,right,up,radius*(.5f+cut*.6f),t,Gold);
            if(!clash)return;
            // A short, broken rim around the shield. The boss warning remains visible below it.
            for(int i=0;i<36;i++)
            {
                if(i%6==0)continue;
                float r=radius*(.29f+cut*.54f);
                float w=radius*.051f*(1-t);
                float theta=i*PI/18+t*.38f;
                Vector3 x=right*Cos(theta)+up*Sin(theta);
                Vector3 y=right*Cos(theta+PI/18)+up*Sin(theta+PI/18);
                Quad(p+x*r,p+y*r,p+y*(r+w),p+x*(r+w),i%6==1?Sun:edge,1-t,false);
            }
        }

        void Ground(Spark s,float t)
        {
            bool ice=s.kind==Kind.Frost;
            int n=Clamp((int)(s.scale*5),7,22);
            float fade=1-t;
            float radius=s.scale*(.16f+.84f*(1-fade*fade));
            Color edge=ice?Aqua:Fire;
            var center=s.point;
            for(int i=0;i<n;++i)
            {
                float a=i*2*PI/n+.13f;
                float h=.6f+.6f*Repeat(i*.78f,1);
                Vector3 radial=new Vector3(Cos(a),0,Sin(a));
                Vector3 tangent=new Vector3(-radial.z,0,radial.x);
                Vector3 p=center+radial*radius;
                float w=.053f*fade*h;
                var len=radial*Min(.78f,s.scale*.22f)*fade;
                Sparkle(p-len,len,tangent*w,edge,.76f*fade);
                if(i%2==0)
                {
                    p+=Vector3.up*(t*.68f*h);
                    var dir=Vector3.up*(.26f*fade*h);
                    Glow(p,right*.31f,up*.46f,edge,.36f*fade);
                    Sparkle(p,dir+radial*.12f*fade,right*(w*.81f),ice?Ice:Gold,fade);
                }
            }
        }

        void Plume(Spark s,float t)
        {
            bool electric=s.kind==Kind.Arc;
            var color=electric?Arc:s.kind==Kind.Hurt?new Color(1,.03f,.009f):Fire;
            float fade=1-t;
            float f=1-fade*fade;
            float r=s.scale;
            int count=s.kind==Kind.Burst?15:7;
            var p=s.point;
            if(electric)p+=overhead?Vector3.up*.64f:(eye-p).normalized*.28f;
            float radius=(.64f+f*.42f)*r;
            Glow(p,right*radius,up*radius,color,fade*.76f);
            Glow(p,right*(r*.4f*fade),up*(r*.53f*fade),electric?Ice:Gold,fade);
            for(int i=0;i<count;i++)
            {
                float a=i*2.39996f;
                float h=.38f+.7f*Repeat(.59f*i+.05f,1);
                Vector3 direction=new Vector3(Cos(a),0,Sin(a));
                Vector3 at=p+direction*(r*h*(.13f+.76f*f))+Vector3.up*(r*(f*h*1.52f-.92f*t*t));
                Color tip=electric?Ice:i%3==0?Gold:color;
                float len=(.09f+.15f*h)*r*fade;
                var spine=direction*len+Vector3.up*((1-1.6f*t)*len);
                Sparkle(at,spine,right*(len*.27f),tip,fade);
                if(i%3==0)Glow(at,right*len*2,up*len*2,tip,.49f*fade);
            }
        }
    }
}
