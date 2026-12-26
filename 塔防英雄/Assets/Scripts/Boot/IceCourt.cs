using Game.Art;
using Game.Core;
using Game.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Boot
{
    // All scenery, weather and encounter state belong to the current world.
    public sealed class IceCourt : MonoBehaviour
    {
        static Material masonry, frost, flakes, haze;
        WaveManager waves;
        [SerializeField] Transform silk;
        Light moon;
        [SerializeField] Light rift, hearth;
        [SerializeField] ParticleSystem snow;
        EnemyActor queen;
        bool searching;
        float storm, moonlight;

        public void Bind(WaveManager manager, Light sun)
        {
            waves = manager;
            moon = sun;
            moonlight = moon.intensity;
        }

        public void Build(WaveManager manager, Light sun)
        {
            Bind(manager, sun);
            if (!masonry)
                masonry = ForgePalette.Create("Winter court", new[] {
                    0xB1C8D4,0x596B85,0x23334F,0x364861,0x8B5D40,0x26549A,0xDAAE66,0x8097AD,
                    0xF4FCFF,0xADCDE6,0x30567C,0x562F2B,0xB97D54,0x1B2435,0x67DAFF,0xFF963F
                }, .05f, .21f, 14, .8f);
            if (!frost)
                frost = ForgePalette.Create("Fractured ice", new[] {
                    0x21436C,0x2C5687,0x47769B,0x529CBC,0x80C1DE,0x96DAEC,0x9AB4CD,0xE1EFF8,
                    0x435677,0x7385A2,0xDCAC5E,0x251936,0x513269,0x9043AB,0x8DEBFF,0xD04DFF
                }, .12f, .46f, 14, .82f);

            var shrine = Place("IceShrine",0,15.7f,masonry);
            Box(shrine,0,0,6.6f,3.75f,2.36f);
            Box(shrine,0,0,2.9f,5.5f,2.56f);
            Box(shrine,0,0,.9f,2.4f,1,5.5f);
            var house = Place("IceHamlet",-9.5f,-6.12f,masonry);
            Box(house,-.55f,-.1f,2.6f,2.2f,2.32f);
            Box(house,1.36f,-.48f,1.14f,1.48f,1.5f);
            Box(house,1.38f,.77f,.62f,.84f,.62f);
            Box(house,-.07f,1.34f,1.12f,.39f,.51f);
            Box(house,-.55f,-.1f,3.06f,1.74f,2.92f,1.88f);
            Box(house,-1.35f,-.61f,.5f,1.2f,.5f,2.8f);
            hearth = Lamp(house,new Vector3(-.8f,1.3f,1.45f),new Color(1,.38f,.09f),3.6f);

            var cart = Place("IceCart",-10.5f,3.65f,masonry);
            Box(cart,0,-.14f,1.68f,1.13f,2.45f);
            Box(cart,1.54f,0,.28f,.87f,2.19f);
            var grove = Place("IceGrove",10,-3.6f,masonry);
            var lake = Place("IceLake",0,0,frost);
            var nest = Place("IceRift",10,-3.6f,frost);
            silk = Place("IceSilk",10,-3.6f,frost);
            silk.GetComponentInChildren<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Box(nest,0,0,2.15f,1.83f,1.52f);
            rift = Lamp(nest,new Vector3(0,1.8f,.85f),new Color(.75f,.2f,1),5);
            for (int i=-1; i<=1; i+=2)
            {
                Box(shrine,i*3.05f,0,.91f,5.3f,2.64f);
                Box(shrine,i*3.05f,0,.65f,2.18f,2.45f,5.3f);
                Box(shrine,i*2.2f,-1.3f,.74f,2.32f,.72f);
                Box(grove,i*1.89f,-1.2f,.53f,2.45f,.56f);
                Box(grove,i*1.89f,-1.2f,1.44f,1.77f,1.37f,1.8f);
                Box(nest,i*1.32f,0,1,2.55f,1);
                Box(nest,i*.95f,0,.78f,1.45f,.7f,1.82f);
                foreach (int j in new[] {-1,1})
                {
                    Box(lake,i*1.14f,j*5.9f,.37f,.77f,1.87f);
                    Box(lake,i*1.43f,j*3.93f,.66f,1.35f,.68f);
                }
            }
            if (!flakes) flakes = SoftDisc(new Color(.87f,.96f,1,.8f),false);
            if (!haze) haze = SoftDisc(new Color(.57f,.72f,1,.095f),true);
            snow = Weather(false);
            Weather(true);
        }

        Transform Place(string id,float x,float z,Material finish)
        {
            var part = Instantiate(Resources.Load<GameObject>(id),transform,false);
            part.name = id;
            part.transform.localPosition = new Vector3(x,0,z);
            part.GetComponentInChildren<Renderer>().sharedMaterial = finish;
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

        ParticleSystem Weather(bool mist)
        {
            var node = EmberForge.Root(transform,mist ? "Frost mist" : "Snowfall",Vector3.up*(mist ? .27f : 8));
            var ps = node.gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.useAutoRandomSeed = false;
            ps.randomSeed = mist ? 81u : 217u;
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.maxParticles = mist ? 32 : 1500;
            main.startSpeed = 0;
            main.startLifetime = mist ? 9 : 7;
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(mist ? 4 : .035f,mist ? 8 : .085f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(mist ? .55f : .038f,mist ? 1.05f : .09f);
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(42,mist ? .24f : .7f,40);
            var flow = ps.velocityOverLifetime;
            flow.enabled = true;
            flow.x = new ParticleSystem.MinMaxCurve(.12f,.52f);
            flow.y = new ParticleSystem.MinMaxCurve(mist ? 0 : -2.1f,mist ? 0 : -1.24f);
            flow.z = new ParticleSystem.MinMaxCurve(-.2f,.2f);
            var emission = ps.emission;
            emission.rateOverTime = mist ? 3 : 108;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mist ? haze : flakes;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.maxParticleSize = mist ? .36f : .009f;
            ps.Play();
            return ps;
        }

        void OnEnable() => GameEvents.WaveStarted += WaveStarted;
        void OnDisable() => GameEvents.WaveStarted -= WaveStarted;

        void WaveStarted(int level,int index)
        {
            searching = waves && index>=0 && index<waves.WaveCount && waves.Level.Waves[index].IsBoss;
        }

        void Update()
        {
            if (!waves || !snow || Time.timeScale<=0) return;
            if (searching)
            {
                var active = EnemyRegistry.Active;
                for (int i=0; i<active.Count; ++i)
                    if (active[i] && active[i].Boss != null)
                    {
                        queen = active[i];
                        searching = false;
                        break;
                    }
            }
            if (queen && (queen.IsDead || !queen.isActiveAndEnabled || queen.Boss == null)) queen = null;
            float target = queen || searching ? 1 : 0;
            if (storm != target)
            {
                // Leave time for moonlight to return before the 1.2 s victory freeze.
                storm = Mathf.MoveTowards(storm,target,Time.deltaTime*(target>0 ? .73f : 1f));
                var emission = snow.emission;
                emission.rateOverTime = 108+storm*93;
                moon.intensity = moonlight*(1-.17f*storm);
            }
            float t = Time.time;
            silk.localRotation = Quaternion.Euler(Mathf.Sin(t*1.7f)*1.4f,0,0);
            rift.intensity = (.95f+storm*5.6f)*(1+.18f*Mathf.Sin(t*3));
            hearth.intensity = 2.6f+.38f*Mathf.Sin(t*9.1f);
        }
    }
}
