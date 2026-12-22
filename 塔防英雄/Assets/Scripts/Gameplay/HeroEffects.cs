using Game.Art;
using UnityEngine;

namespace Game.Gameplay
{
    // Visuals never gate the actual reward. A large group kill can recycle the oldest spark.
    internal sealed class HeroEffects
    {
        struct Spark
        {
            public Transform visual;
            public Vector3 start;
            public float age, size;
        }

        readonly Transform owner, world;
        readonly Spark[] sparks=new Spark[16];
        readonly Transform[] frost=new Transform[12], heal=new Transform[6];
        Transform ray;
        float chill, bloom, flash, reach;
        int next;

        public HeroEffects(Transform hero,Transform scene) { owner=hero; world=scene; }

        public void Clear()
        {
            foreach(var s in sparks) if(s.visual)s.visual.gameObject.SetActive(false);
            foreach(var t in frost) if(t)t.gameObject.SetActive(false);
            foreach(var t in heal) if(t)t.gameObject.SetActive(false);
            if(ray)ray.gameObject.SetActive(false);
            chill=bloom=flash=0;
        }

        Transform Gem(int color)
        {
            Transform gem=EmberForge.Root(world,"Spark",Vector3.zero);
            var mat=VisualBuilder.CreateUnlitMaterial(new Color32((byte)(color>>16),(byte)(color>>8),(byte)color,255));
            for(int i=0;i<2;i++)
            {
                var side=EmberForge.Part(gem,0,0,0,.17f,.31f,0,color,5);
                side.localRotation=Quaternion.Euler(i*180,0,0);
                side.GetComponent<MeshRenderer>().sharedMaterial=mat;
            }
            return gem;
        }

        int FindSpark()
        {
            // Reuse inactive gems before growing the pool. When saturated,
            // prefer the oldest flight and break ties in emission order.
            int empty=-1, oldest=next;
            for(int i=0;i<sparks.Length;i++)
            {
                int slot=(next+i)%sparks.Length;
                ref Spark spark=ref sparks[slot];
                if(!spark.visual)
                {
                    if(empty<0)empty=slot;
                }
                else if(!spark.visual.gameObject.activeSelf)return slot;
                else if(spark.age>sparks[oldest].age)oldest=slot;
            }
            return empty>=0?empty:oldest;
        }

        public void Collect(Vector3 at,bool boss)
        {
            int count=boss?5:1;
            for(int i=0;i<count;i++)
            {
                next=FindSpark();
                ref Spark s=ref sparks[next];
                next=(next+1)%sparks.Length;
                if(!s.visual)s.visual=Gem(0xFFCE59);
                s.visual.gameObject.SetActive(true);
                s.size=boss?1.45f:1;
                s.age=0;
                s.start=at+Vector3.up+(boss?Rim(i,count)*1.3f:Vector3.zero);
                s.visual.position=s.start;
                s.visual.localScale=Vector3.one*s.size;
            }
        }

        static Vector3 Rim(int i,int count) => Quaternion.Euler(0,i*360f/count,0)*Vector3.forward;

        public void Cast(ArtId id,Vector3 center,float radius)
        {
            if(id==ArtId.Frost)
            {
                reach=radius;
                chill=.65f;
                for(int i=0;i<frost.Length;i++)
                {
                    if(!frost[i])frost[i]=Gem(0x78DDFF);
                    frost[i].gameObject.SetActive(true);
                    Vector3 dir=Rim(i,frost.Length);
                    frost[i].position=center+dir*radius+Vector3.up*.4f;
                    frost[i].rotation=Quaternion.FromToRotation(Vector3.up,Vector3.up+dir*.6f);
                }
            }
            if(id==ArtId.Renewal)
            {
                bloom=.95f;
                for(int i=0;i<heal.Length;i++)
                {
                    if(!heal[i])heal[i]=Gem(0x61FFAB);
                    heal[i].gameObject.SetActive(true);
                }
            }
            if(id==ArtId.Sunfall)
            {
                flash=.4f;
                if(!ray)
                {
                    ray=EmberForge.Root(world,"Sunfall",Vector3.zero);
                    EmberForge.Part(ray,0,0,0,.38f,7,.28f,EmberForge.Fire,8);
                    for(int i=0;i<8;i++){
                        Vector3 dir=Rim(i,8);
                        var spike=EmberForge.Part(ray,dir.x,.1f,dir.z,.28f,2,0,EmberForge.Gold,5);
                        spike.localRotation=Quaternion.FromToRotation(Vector3.up,Vector3.up+dir);
                    }
                }
                ray.gameObject.SetActive(true);
                ray.position=center;
            }
        }

        public void Tick()
        {
            float dt=Time.deltaTime;
            for(int i=0;i<sparks.Length;i++)
            {
                ref Spark s=ref sparks[i];
                if(!s.visual || !s.visual.gameObject.activeSelf)continue;
                s.age+=dt/.74f;
                if(s.age>=1){s.visual.gameObject.SetActive(false);continue;}
                float u=s.age*s.age;
                s.visual.position=Vector3.Lerp(s.start,owner.position+Vector3.up,u)+Vector3.up*(4.8f*s.age*(1-s.age));
                s.visual.localScale=Vector3.one*(s.size*(1-u*.8f));
                s.visual.Rotate(0,250*dt,0);
            }
            if(flash>0)
            {
                flash=Mathf.Max(0,flash-dt);
                ray.localScale=Vector3.one*Mathf.Sqrt(flash/.4f);
                if(flash==0)ray.gameObject.SetActive(false);
            }
            if(chill>0)
            {
                chill=Mathf.Max(0,chill-dt);
                float weight=Mathf.Sin(chill/.65f*Mathf.PI);
                foreach(var t in frost)
                {
                    t.localScale=new Vector3(1,reach*.66f,1)*weight;
                    if(chill==0)t.gameObject.SetActive(false);
                }
            }
            if(bloom>0)
            {
                bloom=Mathf.Max(0,bloom-dt);
                for(int i=0;i<heal.Length;i++)
                {
                    heal[i].position=owner.position+Quaternion.Euler(0,bloom*190,0)*Rim(i,heal.Length)*.9f+Vector3.up*(1-bloom)*2.4f;
                    heal[i].localScale=Vector3.one*Mathf.Sin(bloom/.95f*Mathf.PI);
                    if(bloom==0)heal[i].gameObject.SetActive(false);
                }
            }
        }
    }
}
