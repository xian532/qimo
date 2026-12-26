using Game.Art;
using Game.Core;
using UnityEngine;
using System.Collections.Generic;

namespace Game.Gameplay
{
    [DefaultExecutionOrder(100)] // Read the blade after DawnGuard has posed the hand.
    public sealed class SpikeLine : MonoBehaviour
    {
        sealed class Plate
        {
            public Transform root, teeth, ready;
            public float next, flash;
        }
        readonly List<Plate> plates = new List<Plate>();
        readonly List<EnemyActor> targets = new List<EnemyActor>();
        float deploy, warning;
        HeroController hero;
        Transform shield, sword;
        DawnGuard armor;
        float shieldImpact;
        TrailRenderer edge;
        Material goldEdge, iceEdge;
        float swingStart, swingDuration;
        Vector3 contact,gripAtHit;
        bool seedTrail;
        int strike;
        public void Begin(HeroController owner)
        {
            hero=owner;
            sword=hero.transform.Find("warden/Sunblade");
            var model=hero.transform.Find("warden");
            if(!model)return;
            shield=model.Find("Aegis");
            armor=model.GetComponent<DawnGuard>();
            if(armor) armor.Ready();
            if (sword && !edge)
            {
                // 拖尾随本关回收，取剑身上的真实位置，兼容模型与程序造型。
                edge=EmberForge.Root(transform,"Sword edge",Vector3.zero).gameObject.AddComponent<TrailRenderer>();
                edge.emitting=false;
                edge.time=.105f;
                edge.minVertexDistance=.035f;
                edge.endWidth=0;
                edge.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                edge.receiveShadows=false;
                goldEdge=VisualBuilder.CreateUnlitMaterial(new Color32(255,216,115,255));
                iceEdge=VisualBuilder.CreateUnlitMaterial(new Color32(99,255,233,255));
                edge.sharedMaterial=goldEdge;
            }
        }
        void OnEnable()
        {
            GameEvents.HeroAbilityUsed+=Resonate;
            GameEvents.MeleeSwing+=Slash;
        }
        void OnDisable()
        {
            GameEvents.HeroAbilityUsed-=Resonate;
            GameEvents.MeleeSwing-=Slash;
            if(edge){edge.emitting=false;edge.Clear();}
            swingDuration=shieldImpact=0;
            if(armor && hero && !hero.IsDead) armor.Ready();
        }
        void Slash(Vector3 pos, Vector3 dir, int stage)
        {
            if(!hero || hero.IsDead || !sword)return;
            strike=stage;
            contact=pos;
            seedTrail=true;
            if(edge)
            {
                edge.emitting=false;
                edge.Clear();
                edge.sharedMaterial=strike==4?iceEdge:goldEdge;
                edge.startWidth=strike==4?.14f:strike==3?.15f:.096f;
            }
            swingStart=Time.time;
            if(armor && armor.HasCombatMotion)
            {
                swingDuration=hero.RecoveryDuration;
                armor.Swing(stage,swingDuration,edge);
                return;
            }
            swingDuration=strike==3?.49f:strike==4?.26f:.37f;
            // 以实时命中点倒推握柄。近身收肘，远处反击由剑气衔接，不改索敌与伤害。
            Vector3 local=sword.parent.InverseTransformPoint(pos);
            Vector3 axis=Quaternion.Euler(HitPitch(stage),HitYaw(stage),0)*Vector3.up;
            float depth=Mathf.Clamp(local.z*(stage==4?.59f:.48f),.16f,stage==4?.85f:.73f);
            float along=Mathf.Clamp((local.z-depth)/axis.z,.08f,1.19f);
            gripAtHit=new Vector3(-axis.x*along,local.y-axis.y*along,depth);
        }
        static float HitPitch(int stage) => stage==4?82:stage==3?87:stage==2?102:74;
        static float HitYaw(int stage) => stage==4?-16:stage==3?-31:stage==2?-24:-21;

        void Resonate(string id)
        {
            if(!hero || Time.timeScale<=0)return;
            if(id=="parry" || id=="block")shieldImpact=id=="parry"?1f:.48f;
            if(id!="nova")return;
            foreach(var p in plates)
                if(Vector3.Distance(hero.transform.position,p.root.position)<=7f) Strike(p,true);
        }
        void Place()
        {
            Vector3 at=hero.transform.position;
            at.y=.052f;
            foreach(var other in plates)
                if(Vector3.Distance(at,other.root.position)<2.1f){warning=Time.time+1;return;}
            if(plates.Count==3){
                Destroy(plates[0].root.gameObject);
                plates.RemoveAt(0);
            }
            var p=new Plate();
            p.root=EmberForge.Root(transform,"Sun trap",at);
            EmberForge.Part(p.root,0,0,0,1.28f,.06f,1,EmberForge.Gold);
            EmberForge.Part(p.root,0,.06f,0,1.18f,.04f,1,EmberForge.Iron);
            p.ready=EmberForge.Part(p.root,0,.1f,0,1.05f,.01f,1,EmberForge.Fire);
            p.teeth=EmberForge.Root(p.root,"Spikes",Vector3.up*.11f);
            for(int i=-1;i<=1;i++)
                for(int j=-1;j<=1;j++)
                    EmberForge.Part(p.teeth,i*.55f,0,j*.55f,.21f,1.3f,0,EmberForge.Gold,4);
            plates.Add(p);
            deploy=Time.time+3;
            warning=0;
        }
        void Strike(Plate p,bool nova)
        {
            var pos=p.root.position;
            float radius=nova?3:1.65f;
            EnemyRegistry.FindWithin(pos,radius,targets);
            p.flash=Time.time+.42f;
            p.next=Time.time+3.4f;
            GameEvents.RaiseSplashEffect(pos,radius);
            GameEvents.RaiseCombatCue("blast",pos);
            foreach(var enemy in targets)
            {
                if(!enemy || enemy.IsDead) continue;
                enemy.ApplySlow(.55f,1.6f);
                enemy.TakeDamage(nova?38+8*hero.NovaLevel:23,pos);
            }
        }
        // 在移动、转向和本帧伤害结算之后摆放武器。停锋只影响模型。
        void LateUpdate()
        {
            if(!sword || !hero || Time.timeScale<=0)return;
            if(hero.Guarding || hero.IsDead)
            {
                if(swingDuration>0 && edge){edge.emitting=false;edge.Clear();}
                swingDuration=0;
                seedTrail=false;
            }
            bool thrust=strike==4, heavy=strike==3, rising=strike==2;
            float elapsed=Time.time-swingStart;
            if(armor && armor.HasCombatMotion)
            {
                if(!edge)return;
                edge.transform.position=sword.TransformPoint(Vector3.up*1.22f);
                if(seedTrail && thrust && Vector3.Dot(contact-edge.transform.position,hero.transform.forward)>0)
                    edge.AddPosition(contact);
                seedTrail=false;
                edge.emitting=!thrust && elapsed<swingDuration*(heavy?.31f:.23f);
                return;
            }
            float hold=heavy?.062f:thrust?.048f:.026f;
            float end=heavy?.215f:thrust?.105f:.158f;
            float cut=Mathf.SmoothStep(0,1,Mathf.InverseLerp(hold,end,elapsed));
            float weight=swingDuration<=0?0:1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(end,swingDuration,elapsed));
            float twist=thrust?-9:heavy?-34:rising?18:-16;
            // 起手沿刀锋与接触点对齐，转身带动收招，脚掌留在地面。
            var turn=Quaternion.Euler(weight*cut*(thrust?9:heavy?6:3),weight*twist*cut,0);
            float yaw=Mathf.Lerp(HitYaw(strike),thrust?-14:heavy?-105:rising?64:-71,cut);
            float pitch=Mathf.Lerp(HitPitch(strike),thrust?81:heavy?87:rising?44:113,cut);
            var exit=new Vector3(thrust?.35f:rising?.79f:.12f,thrust || heavy?1.13f:rising?1.38f:.90f,thrust?.72f:.53f);
            Vector3 grip=Vector3.Lerp(gripAtHit,exit,cut);
            sword.localPosition=turn*Vector3.Lerp(new Vector3(.64f,.81f,.21f),grip,weight);
            sword.localRotation=turn*(hero.Guarding?Quaternion.Euler(15,0,-48):
                Quaternion.Slerp(Quaternion.Euler(18,0,-12),Quaternion.Euler(pitch,yaw,0),weight));
            if(armor) armor.Stance(strike,weight,cut,hero.Guarding,shieldImpact);
            if(!edge)return;
            Vector3 tip=sword.TransformPoint(Vector3.up*1.22f);
            edge.transform.position=tip;
            if(seedTrail)
            {
                // 即时判定没有前摇，补出进入接触点之前的短弧。
                seedTrail=false;
                for(int i=6;i>=0;i--)
                {
                    float u=i/6f;
                    Vector3 axis=Quaternion.Euler(pitch+(heavy?0:rising?21:-27)*u,
                        yaw+(heavy?118:rising?-78:95)*u,0)*Vector3.up;
                    edge.AddPosition(thrust?Vector3.Lerp(tip,sword.position,u):
                        sword.parent.TransformPoint(turn*(grip+axis*1.22f)));
                }
                if(thrust && Vector3.Dot(contact-tip,hero.transform.forward)>0)
                    edge.AddPosition(contact);
            }
            edge.emitting=!thrust && weight>0 && elapsed<end;
        }

        void Update()
        {
            if(!hero || Time.timeScale<=0)return;
            if(shield && (!armor || !armor.HasCombatMotion)){
                float t=1f-Mathf.Exp(-30f*Time.deltaTime);
                shieldImpact=Mathf.Max(0f,shieldImpact-Time.deltaTime*4.8f);
                float recoil=shieldImpact*Mathf.Sin((1f-shieldImpact)*Mathf.PI*2f);
                Vector3 goal=hero.Guarding ? new Vector3(-.12f,1.15f,.65f) : new Vector3(-.64f,1.01f,.23f);
                goal.z-=.17f*recoil;
                shield.localPosition=Vector3.Lerp(shield.localPosition,goal,t);
                shield.localRotation=Quaternion.Slerp(shield.localRotation,Quaternion.Euler(90-16*recoil,hero.Guarding?0:-23,0),t);
                shield.localScale=Vector3.Lerp(shield.localScale,Vector3.one*(hero.Guarding?1.65f:1),t);
            }
            if(!hero.IsDead && Input.GetKeyDown(KeyCode.R) && Time.time>=deploy)Place();
            foreach(var p in plates){
                if(Time.time>=p.next && EnemyRegistry.FindNearest(p.root.position,1.34f))Strike(p,false);
                p.ready.gameObject.SetActive(Time.time>=p.next || Time.time<p.flash);
                p.teeth.localScale=new Vector3(1,.1f+Mathf.Clamp01((p.flash-Time.time)*4),1);
            }
        }
        public string Status => Time.time<warning?"间距过近":Time.time<deploy?$"地刺 {Mathf.CeilToInt(deploy-Time.time)}s":$"地刺 {plates.Count}/3";
    }
}
