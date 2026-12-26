using Game.Art;
using Game.Core;
using Game.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Boot
{
    public sealed class Caldera : MonoBehaviour
    {
        static Material stone, spark, smoke;
        BaseCore citadel;
        WaveManager waves;
        Light sun;
        [SerializeField] Light core;
        [SerializeField] Light[] bowls = new Light[2];
        [SerializeField] Transform[] sigils = new Transform[2];
        [SerializeField] Transform heart, orbit, eclipse;
        [SerializeField] ParticleSystem ash, eruption;
        float daylight, shadow;

        public void Bind(WorldContext world, Light source)
        {
            waves = world.Waves;
            citadel = world.Base;
            sun = source;
            daylight = sun.intensity;
        }

        public void Build(WorldContext world, Light source)
        {
            Bind(world, source);
            if (!stone)
                stone = ForgePalette.Create("Cinder gold", new[] {
                    0xAE9774,0x64515A,0x211925,0x3A3042,0x785037,0x92202A,0xE2A64E,0x97703E,
                    0xF8DA8A,0x4E4153,0x6E2632,0x301F21,0xAA6143,0x110F1C,0xFFB032,0xFF5416
                }, .12f,.25f,14,.85f);
            if (!spark) spark = SoftDisc(new Color(1,.54f,.19f,.9f),false);
            if (!smoke) smoke = SoftDisc(new Color(.12f,.08f,.15f,.52f),true);

            var shrine = Place("CinderTemple",0,16.7f);
            Box(shrine,0,.55f,14.4f,3.45f,2.68f);
            Box(shrine,0,.57f,4.55f,5.68f,3.06f);
            Box(shrine,0,-1.53f,4.42f,.69f,1.21f);
            Box(shrine,0,.35f,2.35f,2.04f,2.28f,5.68f);
            var span = Place("CinderBridge",17.2f,1);
            Box(span,0,0,2.64f,.56f,5.8f);
            Box(span,0,-.9f,2.66f,1.07f,3.96f);
            Box(span,0,2.51f,2.65f,.7f,.9f);
            for (int i=0;i<2;++i)
            {
                int s = i*2-1;
                Box(span,s*1.04f,-2.33f,.64f,3.54f,.64f);
                Box(span,s*1.04f,.59f,.62f,2.08f,.62f);
                Box(shrine,s*2.86f,-1.53f,.9f,1.4f,.9f);
                Box(shrine,s*4.49f,-1.2f,1.76f,4.7f,1.79f);
                Box(shrine,s*6.56f,.44f,1.48f,5.75f,3.04f);
                Box(shrine,s*6.56f,.44f,.75f,1.25f,1.8f,5.75f);
                bowls[i] = Lamp(shrine,new Vector3(s*2.86f,1.73f,-1.6f),new Color(1,.32f,.055f),4);
                Plume("Brazier",bowls[i].transform.position,.45f,.09f,1,.9f,16);
                sigils[i] = Place("CinderOrbit",s*4.49f,14.97f);
                sigils[i].position += Vector3.up*4.2f;
                sigils[i].localScale = Vector3.zero;
            }
            Place("CinderRift",0,0);
            Place("CinderPeak",28,38);
            Plume("Steam",new Vector3(28,16,38),4,10,3,8,3,true);
            eruption = Plume("Spatter",new Vector3(28,16,38),5,.44f,5,2,9);
            ash = Plume("Ashfall",Vector3.zero,39,.059f,1.05f,7,57);
            eclipse = Place("CinderSun",12,49);
            eclipse.position += Vector3.up*21;
            var altar = Place("CinderDais",0,0);
            altar.SetParent(citadel.transform,false);
            orbit = Place("CinderOrbit",0,0);
            orbit.SetParent(altar,false);
            orbit.localPosition = Vector3.up*3.14f;
            Box(altar,0,0,2.79f,.65f,1.26f,4.07f);
            heart = Place("CinderHeart",0,0);
            heart.SetParent(orbit,false);
            core = Lamp(altar,orbit.localPosition,Color.yellow,5);
            core.name = "CoreFlame";
        }

        Transform Place(string id,float x,float z)
        {
            var part = Instantiate(Resources.Load<GameObject>(id),transform,false);
            part.name = id;
            part.transform.localPosition = new Vector3(x,0,z);
            part.GetComponentInChildren<Renderer>().sharedMaterial = stone;
            return part.transform;
        }

        // Elevated pieces shorten the camera boom without widening the footpath.
        static void Box(Transform root,float x,float z,float w,float h,float d,float bottom=0)
        {
            var body = WorldGeometry.Body(root,bottom>0 ? WorldGeometry.ViewLayer : WorldGeometry.SolidLayer);
            var box = body.AddComponent<BoxCollider>();
            box.center = new Vector3(x,bottom+h*.5f,z);
            box.size = new Vector3(w,h,d);
            box.isTrigger = bottom>0;
        }

        static Light Lamp(Transform root,Vector3 p,Color tint,float radius)
        {
            var light = EmberForge.Root(root,"Glow",p).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = tint;
            light.range = radius;
            light.shadows = LightShadows.None;
            return light;
        }

        static Material SoftDisc(Color color,bool mist)
        {
            var texture = new Texture2D(32,32,TextureFormat.RGBA32,false) { wrapMode = TextureWrapMode.Clamp };
            for (int x=0; x<32; x++)
            for (int y=0; y<32; y++)
            {
                float radius = new Vector2(x-15.5f,y-15.5f).magnitude/15f;
                float alpha = Mathf.Clamp01((1-radius)*(mist ? 1 : 2.6f));
                texture.SetPixel(x,y,new Color(1,1,1,alpha*alpha));
            }
            texture.Apply(false,true);
            var mat = new Material(VisualBuilder.CreateUnlitMaterial(Color.white)) { color=color, mainTexture=texture };
            VisualBuilder.SetTransparent(mat);
            return mat;
        }


        ParticleSystem Plume(string id,Vector3 position,float width,float size,float speed,float life,float rate,bool dark=false)
        {
            var node = EmberForge.Root(transform,id,position);
            var ps = node.gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.useAutoRandomSeed = false;
            ps.randomSeed = (uint)(size*1000+7);
            var main = ps.main;
            main.prewarm = true;
            main.maxParticles = 750;
            main.startLifetime = life;
            main.startSpeed = 0;
            main.startSize = new ParticleSystem.MinMaxCurve(size*.52f,size*1.4f);
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(width,.3f,width);
            var flow = ps.velocityOverLifetime;
            flow.enabled = true;
            flow.x = new ParticleSystem.MinMaxCurve(.1f,dark ? 2.7f : .57f);
            flow.y = new ParticleSystem.MinMaxCurve(speed*.63f,speed*1.3f);
            flow.z = new ParticleSystem.MinMaxCurve(-.23f,.28f);
            var fade = ps.sizeOverLifetime;
            fade.enabled = true;
            fade.size = new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,.3f),new Keyframe(.32f,1),new Keyframe(1,0)));
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = dark ? smoke : spark;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.maxParticleSize = dark ? .4f : .024f;
            ps.Play();
            return ps;
        }

        void Update()
        {
            if (!waves || !heart || Time.timeScale<=0) return;
            float t = Time.time;
            float damage = 1f-(float)citadel.CurrentHealth/citadel.MaxHealth;
            core.color = Color.Lerp(new Color(1,.63f,.11f),new Color(1,.035f,.01f),damage);
            core.intensity = 3+Mathf.Sin(t*(3+damage*8))*(.4f+damage*1.7f);
            orbit.localRotation = Quaternion.Euler(0,11*Mathf.Sin(t),t*16);
            heart.localRotation = Quaternion.Inverse(orbit.localRotation)*Quaternion.Euler(0,t*55,0);
            heart.position = orbit.position+Vector3.up*(.12f*Mathf.Sin(t*2)-damage*.26f);
            int mask = 0;
            if (waves.CurrentWaveIndex == waves.WaveCount-1)
            {
                // The second priest arrives late. Recompute both bits after pooling or death.
                var active = EnemyRegistry.Active;
                for (int i=0;i<active.Count;i++)
                {
                    var actor = active[i];
                    if (actor && actor.isActiveAndEnabled && !actor.IsDead && actor.Boss != null)
                        mask |= actor.Boss.Dusk ? 2 : 1;
                }
            }
            float target = mask==0 ? 0 : mask==3 ? 1 : .55f;
            if (shadow!=target)
            {
                shadow = Mathf.MoveTowards(shadow,target,Time.deltaTime*1.4f);
                sun.intensity = daylight*(1-.22f*shadow);
                var embers = ash.emission;
                embers.rateOverTime = 57+shadow*41;
                var lava = eruption.emission;
                lava.rateOverTime = 9+shadow*56;
            }
            eclipse.localRotation = Quaternion.Euler(0,9,t*1.3f);
            eclipse.localScale = Vector3.one*(1+shadow*.4f);
            for (int i=0;i<2;++i)
            {
                var seal = sigils[i];
                float scale = Mathf.MoveTowards(seal.localScale.x,(mask & (1<<i))!=0 ? .81f : 0,Time.deltaTime*1.8f);
                seal.localScale = Vector3.one*scale;
                seal.localRotation = Quaternion.Euler(0,0,t*(i==0 ? 33 : -33));
                bowls[i].color = i==0 ? new Color(1,.38f,.065f) : Color.Lerp(new Color(1,.32f,.055f),new Color(.68f,.16f,1),scale);
                bowls[i].intensity = 3+.46f*Mathf.Sin(t*9+i)+scale*6;
            }
        }
    }
}
