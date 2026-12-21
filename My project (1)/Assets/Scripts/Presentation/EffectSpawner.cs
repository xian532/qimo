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
            GameEvents.SplashEffect -= OnSplashEffect;
            GameEvents.IceEffect -= OnIceEffect;
            GameEvents.HeroDeathEffect -= OnHeroDeathEffect;
        }

        private void OnMeleeSwing(Vector3 origin, Vector3 forward)
        {
            SpawnRing(origin + Vector3.up * 0.6f, 1.2f, VisualBuilder.EffectLayer, 0.25f);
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