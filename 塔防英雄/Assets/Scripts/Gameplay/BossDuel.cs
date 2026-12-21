using Game.Art;
using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    // 招式开始时固定落点和朝向。地面预警与伤害检测共用同一组尺寸。
    public sealed class BossDuel
    {
        public enum Move { Sweep, Quake, Meteor }
        public Move Skill { get; private set; }
        public bool Enraged { get; private set; }
        public bool Winding => remaining > 0;
        public bool Exposed => recovery > 0 && parried;
        public float Progress => Winding ? 1 - remaining / duration : 0;
        public bool GoldWindow => Winding && remaining <= HeroController.ParryWindow;
        public string Title => Skill == Move.Sweep ? "横扫" : Skill == Move.Quake ? "震地" : "天火";
        // 所有特效只在首次生成首领时创建。和警示区共用半径与朝向。
        const float BurstTime=.36f;
        float burst;
        readonly Transform impact, slash, shards, comet;
        readonly MeshRenderer rim;
        public bool Performing => Winding || recovery>0;
        float FollowThrough => Mathf.SmoothStep(0,1,burst/BurstTime);
        public float Lean => Winding ? (Skill==Move.Meteor?-9:-18)*Progress :
            Exposed ? 22*Mathf.Clamp01(recovery*4) : (Skill==Move.Quake?25:12)*FollowThrough;
        public float Twist => Skill==Move.Sweep ? (Winding?-36*Progress:36*FollowThrough) : 0;
        public Vector3 Motion => Winding && Skill==Move.Quake ? Vector3.up*(.48f*Progress*Progress) :
            Vector3.forward*(Skill==Move.Sweep?.38f*FollowThrough:0);

        Transform Flash(Transform parent,Mesh mesh,Material mat,float y)
        {
            var t=EmberForge.Root(parent,"Ember arc",Vector3.up*y);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=mat;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows=false;
            return t;
        }

        void BuildBurst()
        {
            Flash(slash,arc,red,0);
            Flash(slash,arc,gold,.055f).localScale=Vector3.one*.953f;
            Flash(shards,ring,red,0);
            for(int i=0;i<14;i++)
            {
                var axis=EmberForge.Root(shards,"Splinter",Vector3.zero);
                axis.localRotation=Quaternion.Euler(0,i*360f/14,0);
                float size=i%2==0 ? 1 : .55f;
                var spike=EmberForge.Part(axis,0,-.04f,.76f,.075f*size,size,.05f,EmberForge.Rock,5);
                spike.localRotation=Quaternion.Euler(9,0,0);
                EmberForge.Part(axis,0,0,.78f,.036f*size,.68f*size,0,EmberForge.Fire,4)
                    .GetComponent<MeshRenderer>().sharedMaterial=i%2==0?gold:red;
            }
            EmberForge.Part(comet,0,0,0,.54f,.62f,0,EmberForge.Iron,7).localRotation=Quaternion.Euler(180,0,0);
            EmberForge.Part(comet,0,0,0,.57f,.42f,.58f,EmberForge.Fire,7).GetComponent<MeshRenderer>().sharedMaterial=red;
            EmberForge.Part(comet,0,.4f,0,.34f,1.56f,0,EmberForge.Fire,6).GetComponent<MeshRenderer>().sharedMaterial=gold;
            for(int i=0;i<5;i++)
            {
                float a=i*72*Mathf.Deg2Rad;
                EmberForge.Part(comet,.39f*Mathf.Sin(a),.12f,.39f*Mathf.Cos(a),.14f,
                    .75f+.29f*(i%3),0,EmberForge.Fire,4).GetComponent<MeshRenderer>().sharedMaterial=red;
            }
        }

        void FallingStar()
        {
            if(Skill!=Move.Meteor || remaining>.44f)return;
            if(!comet.gameObject.activeSelf)comet.gameObject.SetActive(true);
            float fall=remaining/.44f;
            comet.SetPositionAndRotation(center+Vector3.up*(.65f+6*fall*fall)-forward*(1.9f*fall),
                Quaternion.LookRotation(forward)*Quaternion.Euler(-18,360*fall,0));
        }

        void DrawBurst(float dt)
        {
            if(burst<=0)return;
            burst=Mathf.Max(0,burst-dt);
            if(burst<=0){impact.gameObject.SetActive(false);return;}
            float u=1-burst/BurstTime;
            float spread=radius*(1-.5f*(1-u)*(1-u));
            if(Skill==Move.Sweep)
            {
                slash.localPosition=Vector3.up*(.62f+.26f*(1-u));
                slash.localRotation=Quaternion.Euler(3,Mathf.Lerp(-28,28,u),-6);
                slash.localScale=new Vector3(spread,1,spread);
            }
            else
            {
                float rise=Mathf.Sin(Mathf.PI*Mathf.Pow(u,.7f));
                shards.localScale=new Vector3(spread,rise*(Skill==Move.Meteor?1.25f:.93f),spread);
            }
        }

        // 双首领允许追击与普攻，错开蓄力，给玩家时间松盾再防。
        bool AllyPreparing()
        {
            if(Trial)return false;
            var list=EnemyRegistry.Active;
            for(int i=0;i<list.Count;i++)
            {
                var other=list[i];
                if(other && other!=actor && !other.IsDead && other.Boss!=null && other.Boss.Winding)
                    return true;
            }
            return false;
        }
        public bool Trial { get; set; }

        readonly EnemyActor actor;
        readonly Transform root, field, timer, border, crown;
        readonly Material red, gold;
        readonly Mesh fan, circle, arc, ring;
        const float HalfAngle = 63;
        float duration, remaining, recovery, cooldown, radius;
        int sequence;
        bool parried;
        Vector3 center, forward;

        public BossDuel(EnemyActor owner)
        {
            actor = owner;
            root = EmberForge.Root(owner.transform, "Boss telegraph", Vector3.zero);
            red = VisualBuilder.CreateUnlitMaterial(new Color32(255,72,31,255));
            gold = VisualBuilder.CreateUnlitMaterial(new Color32(255,219,89,255));
            fan = Sector(HalfAngle, 0);
            circle = Sector(180, 0);
            arc = Sector(HalfAngle, .962f);
            ring = Sector(180, .962f);
            field = Layer("Danger", .00f, new Color32(231,45,14,84));
            border = Layer("Edge", .014f, new Color32(255,82,26,255));
            timer = Layer("Countdown", .028f, new Color32(255,215,110,255));
            crown = EmberForge.Root(owner.transform,"Fury",Vector3.zero);
            for(int i=0;i<8;i++)
            {
                float a=i*45*Mathf.Deg2Rad;
                var spike=EmberForge.Part(crown,1.16f*Mathf.Sin(a),.14f,1.16f*Mathf.Cos(a),
                    .12f,i%2==0?.72f:.42f,0,EmberForge.Fire,5);
                spike.GetComponent<MeshRenderer>().sharedMaterial=red;
            }
            rim=border.GetComponent<MeshRenderer>();
            impact=EmberForge.Root(owner.transform,"Impact",Vector3.zero);
            slash=EmberForge.Root(impact,"Crescent",Vector3.zero);
            shards=EmberForge.Root(impact,"Rupture",Vector3.zero);
            comet=EmberForge.Root(owner.transform,"Falling ember",Vector3.zero);
            BuildBurst();
            Reset();
        }

        Transform Layer(string name,float y,Color color)
        {
            var t=EmberForge.Root(root,name,Vector3.up*y);
            t.gameObject.AddComponent<MeshFilter>();
            var r=t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=VisualBuilder.CreateUnlitMaterial(color);
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows=false;
            r.sortingOrder=y==0?1:2;
            return t;
        }

        static Mesh Sector(float halfAngle,float inner)
        {
            const int count=64;
            var vertices=new Vector3[(count+1)*2];
            var indices=new int[count*6];
            for(int i=0;i<=count;i++)
            {
                float a=Mathf.Lerp(-halfAngle,halfAngle,i/(float)count)*Mathf.Deg2Rad;
                Vector3 d=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                int k=i*2;
                vertices[k]=d*inner; vertices[k+1]=d;
                if(i==count)break;
                int j=i*6;
                indices[j]=k;indices[j+1]=k+1;indices[j+2]=k+3;
                indices[j+3]=k;indices[j+4]=k+3;indices[j+5]=k+2;
            }
            var mesh=new Mesh{name="Strike zone",vertices=vertices,triangles=indices};
            mesh.RecalculateBounds();
            return mesh;
        }

        public void Dispose()
        {
            Object.Destroy(fan);Object.Destroy(circle);Object.Destroy(arc);Object.Destroy(ring);
        }

        public void Reset()
        {
            root.gameObject.SetActive(false);
            crown.gameObject.SetActive(false);
            impact.gameObject.SetActive(false);
            comet.gameObject.SetActive(false);
            burst=0;
            Enraged=Trial=parried=false;
            remaining=recovery=0;
            cooldown=.55f;
            sequence=0;
        }

        void Begin(HeroController hero, Move move)
        {
            Skill=move;
            Vector3 diff=hero.transform.position-actor.transform.position;
            diff.y=0;
            forward=diff.sqrMagnitude>.001f ? diff.normalized : actor.transform.forward;
            actor.transform.rotation=Quaternion.LookRotation(forward);
            center=move==Move.Meteor ? hero.transform.position : actor.transform.position;
            center.y=0;
            radius=move==Move.Sweep ? 3.65f : move==Move.Quake ? 3.45f : 2.05f;
            duration=move==Move.Meteor ? 1.15f : move==Move.Quake ? 1.05f : .86f;
            if(Enraged)duration*=.88f;
            remaining=duration;
            parried=false;
            root.SetPositionAndRotation(center+Vector3.up*.134f,Quaternion.LookRotation(forward));
            bool sweep=move==Move.Sweep;
            field.GetComponent<MeshFilter>().sharedMesh=sweep?fan:circle;
            timer.GetComponent<MeshFilter>().sharedMesh=border.GetComponent<MeshFilter>().sharedMesh=sweep?arc:ring;
            root.localScale=new Vector3(radius,1,radius);
            root.gameObject.SetActive(true);
            rim.sharedMaterial=red;
            timer.localScale=Vector3.one*.03f;
            GameEvents.RaiseHeroAbilityUsed("windup");
        }

        public bool Threatens(Vector3 position)
        {
            var delta=position-center;
            delta.y=0;
            if(delta.sqrMagnitude>radius*radius)return false;
            return Skill!=Move.Sweep || delta.sqrMagnitude<.001f ||
                Vector3.Dot(delta.normalized,forward)>=Mathf.Cos(HalfAngle*Mathf.Deg2Rad);
        }

        void Resolve(HeroController hero)
        {
            root.gameObject.SetActive(false);
            remaining=0;
            recovery=Enraged?.42f:.6f;
            cooldown=recovery+(Enraged?.53f:.82f);
            comet.gameObject.SetActive(false);
            impact.SetPositionAndRotation(center+Vector3.up*.15f,Quaternion.LookRotation(forward));
            slash.gameObject.SetActive(Skill==Move.Sweep);
            shards.gameObject.SetActive(Skill!=Move.Sweep);
            burst=BurstTime;
            DrawBurst(0);
            impact.gameObject.SetActive(true);
            GameEvents.RaiseHeroAbilityUsed("slam");
            if(!hero || hero.IsDead || !Threatens(hero.transform.position))return;
            float power=Skill==Move.Quake ? 1.45f : Skill==Move.Meteor ? 1.2f : 1;
            int damage=DamageResolver.Resolve(actor.Config.AttackDamage,power,
                0,1-hero.GetAuraAttackReduction(actor.transform.position),0);
            parried=hero.ReceiveStrike(damage,actor.transform.position);
            if(parried)
            {
                recovery=1.45f;
                cooldown=1.95f;
            }
        }

        // 返回 true 时由招式控制此帧，其他时间仍走普通追击、攻塔、推进逻辑。
        public bool Tick(HeroController hero,float dt)
        {
            DrawBurst(dt);
            if(!Enraged && actor.HealthRatio<=.5f)
            {
                Enraged=true;
                crown.gameObject.SetActive(true);
                sequence=0;
                GameEvents.RaiseHeroAbilityUsed("fury");
                GameEvents.RaiseSplashEffect(actor.transform.position,3);
            }
            if(Enraged)crown.Rotate(0,dt*85,0);
            if(Winding)
            {
                bool wasGold=GoldWindow;
                remaining=Mathf.Max(0,remaining-dt);
                if(remaining<=0)Resolve(hero);
                else
                {
                    FallingStar();
                    timer.localScale=Vector3.one*Mathf.Max(.03f,Progress);
                    if(!wasGold && GoldWindow)rim.sharedMaterial=gold;
                }
                return true;
            }
            cooldown=Mathf.Max(0,cooldown-dt);
            if(recovery>0){recovery=Mathf.Max(0,recovery-dt);return true;}
            if(!hero || hero.IsDead)return false;
            float d=(hero.transform.position-actor.transform.position).sqrMagnitude;
            if(cooldown>0)return false;
            Move next=Enraged && sequence%3==0 ? Move.Meteor :
                (sequence%2==0 ? Move.Sweep : Move.Quake);
            if(d>(next==Move.Meteor ? 81f : 2.7f*2.7f))return false;
            if(AllyPreparing())return false;
            Begin(hero,next);
            sequence++;
            return true;
        }
    }
}