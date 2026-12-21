using Game.Art;
using Game.Core;
using UnityEngine;
using System.Collections.Generic;

namespace Game.Gameplay
{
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
        Transform shield,sword,bootL,bootR,bandL,bandR,mantle;
        float walk;
        Vector3 previous;
        float swing, swingDuration;
        int strike;
        public void Begin(HeroController owner)
        {
            hero=owner;
            sword=hero.transform.Find("warden/Sunblade");
            var model=hero.transform.Find("warden");
            if(!model)return;
            shield=model.Find("Aegis");
            bootL=model.Find("LeftBoot");bootR=model.Find("RightBoot");
            bandL=model.Find("LeftBand");bandR=model.Find("RightBand");
            mantle=model.Find("Mantle");
            previous=hero.transform.position;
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
        }
        void Slash(Vector3 pos, Vector3 dir)
        {
            strike=hero.StrikeStage;
            swing=swingDuration=strike==3?.38f:strike==4?.24f:.28f;
        }
        void Resonate(string id)
        {
            if(!hero || id!="nova" || Time.timeScale<=0)return;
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
            foreach(var enemy in targets)
            {
                if(!enemy || enemy.IsDead) continue;
                enemy.ApplySlow(.55f,1.6f);
                enemy.TakeDamage(nova?38+8*hero.NovaLevel:23,pos);
            }
        }
        void Update()
        {
            if(!hero || Time.timeScale<=0)return;
            if(bootL && bootR){
                float distance=(hero.transform.position-previous).magnitude;
                previous=hero.transform.position;
                walk+=distance*5.4f;
                float step=distance>.001f?Mathf.Sin(walk):0;
                bootL.localPosition=new Vector3(-.22f,.02f+Mathf.Max(0,step)*.14f,step*.19f);
                bootR.localPosition=new Vector3(.22f,.02f+Mathf.Max(0,-step)*.14f,-step*.19f);
                if(bandL)bandL.localPosition=bootL.localPosition+new Vector3(-.02f,.12f,.07f);
                if(bandR)bandR.localPosition=bootR.localPosition+new Vector3(.02f,.12f,.07f);
                if(mantle){
                    float sway=distance>.001f?.24f+.08f*Mathf.Sin(walk):.025f*(1+Mathf.Sin(Time.time*3));
                    mantle.localPosition=new Vector3(0,.24f,-.49f-sway);
                    mantle.localRotation=Quaternion.Euler(sway*52,0,0);
                }
            }
            if(shield){
                float t=Mathf.Clamp01(Time.deltaTime*24);
                Vector3 goal=hero.Guarding ? new Vector3(-.12f,1.15f,.65f) : new Vector3(-.64f,1.01f,.23f);
                shield.localPosition=Vector3.Lerp(shield.localPosition,goal,t);
                shield.localRotation=Quaternion.Slerp(shield.localRotation,Quaternion.Euler(90,hero.Guarding?0:-23,0),t);
                shield.localScale=Vector3.Lerp(shield.localScale,Vector3.one*(hero.Guarding?1.65f:1),t);
            }
            if(sword){
                swing=Mathf.Max(0,swing-Time.deltaTime);
                float phase=swingDuration>0?1-swing/swingDuration:1;
                float arc=swing>0?Mathf.Sin(phase*Mathf.PI):0;
                float yaw=strike==2?48:strike==3?Mathf.Lerp(115,-115,phase):strike==4?0:-55;
                float pitch=strike==3?92:strike==4?68:78;
                sword.localRotation=hero.Guarding?Quaternion.Euler(15,0,-48):Quaternion.Euler(18+arc*pitch,arc*yaw,-12+(strike==4?28:0)*arc);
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
