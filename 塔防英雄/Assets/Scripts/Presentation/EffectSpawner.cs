using Game.Art;
using Game.Core;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>
    /// 表现层：刀光、冲击环、冰霜特效与屏幕反馈。
    /// 全部由代码生成，避免依赖外部特效资源。
    /// </summary>
    // @trace ART-004, AUD-001
    public sealed class EffectSpawner : MonoBehaviour
    {
        // 一次近战只复用一簇火星，防止多段斩击在人物脚下叠出整圈特效。
        readonly LineRenderer[] flecks=new LineRenderer[6];
        Vector3 contact;
        Quaternion facing;
        float impactTime, impactDuration;
        int strike;
        Material gold, aqua;

        private void Awake()
        {
            gameObject.AddComponent<BattleLight>();
            gold=VisualBuilder.CreateUnlitMaterial(new Color32(255,216,115,255));
            aqua=VisualBuilder.CreateUnlitMaterial(new Color32(99,255,233,255));
            for(int i=0;i<flecks.Length;i++)
            {
                var line=EmberForge.Root(transform,"Impact",Vector3.zero).gameObject.AddComponent<LineRenderer>();
                line.enabled=false;
                line.useWorldSpace=true;
                line.positionCount=2;
                line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows=false;
                line.endWidth=0;
                flecks[i]=line;
            }
        }

        private void OnEnable()
        {
            GameEvents.MeleeSwing += OnMeleeSwing;
            GameEvents.SplashEffect += OnSplashEffect;
            GameEvents.IceEffect += OnIceEffect;
            GameEvents.HeroDeathEffect += OnHeroDeathEffect;
        }

        private void OnDisable()
        {
            GameEvents.MeleeSwing -= OnMeleeSwing;
            impactDuration=0;
            foreach(var line in flecks) if(line)line.enabled=false;
            GameEvents.SplashEffect -= OnSplashEffect;
            GameEvents.IceEffect -= OnIceEffect;
            GameEvents.HeroDeathEffect -= OnHeroDeathEffect;
        }

        private void OnMeleeSwing(Vector3 point, Vector3 forward, int stage)
        {
            facing=Quaternion.LookRotation(forward);
            contact=point;
            strike=stage;
            impactTime=Time.time;
            impactDuration=stage==3?.24f:stage==4?.2f:.15f;
            for(int i=0;i<flecks.Length;i++)
                flecks[i].sharedMaterial=stage==4 && i%2==0?aqua:gold;
        }

        void LateUpdate()
        {
            if(impactDuration<=0)return;
            float t=Mathf.Clamp01((Time.time-impactTime)/impactDuration);
            if(t>=1)impactDuration=0;
            float spread=1f-(1f-t)*(1f-t);
            // 沿观察射线将短促火星移至护甲前方，保留屏幕上的接触点。
            var rig=CameraRig.Active;
            Vector3 center=contact;
            if(rig)
            {
                facing=rig.transform.rotation;
                if(rig.Mode==CameraMode.ThirdPerson)
                {
                    Vector3 toCamera=rig.transform.position-contact;
                    float offset=Mathf.Min(strike==4?2.35f:1.25f,toCamera.magnitude*.5f);
                    center+=toCamera.normalized*offset;
                }
            }
            for(int i=0;i<flecks.Length;i++)
            {
                var line=flecks[i];
                line.enabled=t<1;
                if(!line.enabled)continue;
                float angle=i*(Mathf.PI/3f)+(strike==1?.55f:strike==2?-.72f:0f);
                Vector3 axis=facing*new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
                float radius=(strike==4?1.08f:strike==3?.96f:.65f)*(i%3==0?1.16f:.72f);
                Vector3 tip=center+axis*(.30f+radius*.72f*spread)-Vector3.up*(.23f*t*t);
                line.startWidth=(strike>=3?.070f:.051f)*(1-t);
                line.SetPosition(0,tip-axis*(.32f*radius*(1-t)));
                line.SetPosition(1,tip);
            }
        }

        private void OnSplashEffect(Vector3 position, float radius)
        {
            SpawnRing(position + Vector3.up * 0.4f, radius, VisualBuilder.EmberOrange, 0.35f);
        }

        private void OnIceEffect(Vector3 position, float radius)
        {
            SpawnRing(position + Vector3.up * 0.3f, radius * 0.35f, VisualBuilder.CrystalTeal, 0.5f);
        }

        private void OnHeroDeathEffect(Vector3 position)
        {
            SpawnRing(position + Vector3.up * 0.8f, 2.0f, VisualBuilder.MoltenRed, 0.6f);
        }

        struct Pulse
        {
            public LineRenderer line;
            public float radius, lifetime, remaining;
        }

        readonly Pulse[] pulses=new Pulse[24];

        LineRenderer MakeRing()
        {
            var go=new GameObject("Resonance");
            go.transform.SetParent(transform,false);
            var line=go.AddComponent<LineRenderer>();
            line.useWorldSpace=false;
            line.loop=true;
            line.positionCount=48;
            line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            for(int i=0;i<48;i++)
            {
                float a=Mathf.PI*2*i/48;
                line.SetPosition(i,new Vector3(Mathf.Sin(a),0,Mathf.Cos(a)));
            }
            return line;
        }

        private void SpawnRing(Vector3 position, float radius, Color color, float lifetime)
        {
            int slot=0;
            for(int i=0;i<pulses.Length;i++)
            {
                if(pulses[i].remaining<=0){slot=i;break;}
                if(pulses[i].remaining<pulses[slot].remaining)slot=i;
            }
            ref Pulse p=ref pulses[slot];
            if(!p.line)p.line=MakeRing();
            p.line.transform.position=position;
            p.line.transform.localScale=Vector3.one*.01f;
            p.line.sharedMaterial=VisualBuilder.CreateUnlitMaterial(color);
            p.line.widthMultiplier=.15f;
            p.line.enabled=true;
            p.radius=radius;
            p.remaining=p.lifetime=lifetime;
        }

        void Update()
        {
            if(Time.deltaTime<=0)return;
            for(int i=0;i<pulses.Length;i++)
            {
                ref Pulse p=ref pulses[i];
                if(p.remaining<=0)continue;
                p.remaining-=Time.deltaTime;
                if(p.remaining<=0){p.line.enabled=false;continue;}
                float t=p.remaining/p.lifetime;
                p.line.widthMultiplier=.15f*t;
                p.line.transform.localScale=Vector3.one*p.radius*(1-t*t);
            }
        }
    }
}