using Game.Core;
using UnityEngine;

namespace Game.Art
{
    // 余烬前哨北坡。所有实体随关卡根节点一起释放。
    public sealed class FrontierCamp : MonoBehaviour
    {
        static Material palette;
        [SerializeField] Transform flames;
        [SerializeField] Light firelight;

        public static void Build(Transform world)
        {
            if (!palette)
                palette = ForgePalette.Create("Watch camp", new[] {
                    0x59372B,0x26202A,0x912E31,0xAE4831,0x864B2F,0xD1935C,0xDEA34D,0xFFF2BB,
                    0x383040,0x645967,0x877770,0x716352,0xBB733D,0xFF4E10,0xFFA422,0xFFDA70
                }, .04f, .16f, 13, 1.55f);

            var camp = EmberForge.Root(world, "North watch", new Vector3(6.4f,0,11.5f)).gameObject.AddComponent<FrontierCamp>();
            var tent = camp.Place("Tent",0,0,.33f);
            Block(tent,0,.52f,0,2.32f,1.04f,2.61f);
            Block(tent,0,1.55f,0,1.32f,1.05f,2.62f);
            var fence = camp.Place("Palisade",-2.2f,0,1.42f, -32);
            Block(fence,0,.71f,0,2.16f,1.42f,.34f);
            var banner = camp.Place("Pennant",1.55f,0,-.39f,29);
            var post = WorldGeometry.Body(banner).AddComponent<CapsuleCollider>();
            post.center = Vector3.up*1.8f;
            post.height = 3.6f;
            post.radius = .12f;
            var cloth = WorldGeometry.Body(banner, WorldGeometry.ViewLayer).AddComponent<BoxCollider>();
            cloth.isTrigger = true;
            cloth.center = new Vector3(.55f,2.34f,0);
            cloth.size = new Vector3(1,1.76f,.09f);
            var hearth = camp.Place("Hearth",-.95f,0,-2.73f);
            var ring = WorldGeometry.Body(hearth).AddComponent<CapsuleCollider>();
            ring.center = Vector3.up*.08f;
            ring.radius = .68f;
            ring.height = 1.36f;
            camp.flames = camp.Place("Flame",-.95f,.31f,-2.73f);
            camp.flames.GetComponentInChildren<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            camp.firelight = EmberForge.Root(hearth,"Firelight",Vector3.up*.91f).gameObject.AddComponent<Light>();
            camp.firelight.type = LightType.Point;
            camp.firelight.range = 4.2f;
            camp.firelight.color = new Color(1,.39f,.105f);
            camp.firelight.shadows = LightShadows.None;
        }

        Transform Place(string part,float x,float y,float z,float yaw=0)
        {
            var obj = Instantiate(Resources.Load<GameObject>("Frontier"+part),transform,false);
            obj.name = part;
            obj.transform.localPosition = new Vector3(x,y,z);
            obj.transform.localRotation = Quaternion.Euler(0,yaw,0);
            obj.GetComponentInChildren<Renderer>().sharedMaterial = palette;
            return obj.transform;
        }

        static void Block(Transform root,float x,float y,float z,float width,float height,float depth)
        {
            var box = WorldGeometry.Body(root).AddComponent<BoxCollider>();
            box.center = new Vector3(x,y,z);
            box.size = new Vector3(width,height,depth);
        }

        void Update()
        {
            float t = Time.time;
            float pulse = .13f*Mathf.Sin(t*9)+.09f*Mathf.Sin(t*17.3f);
            flames.localScale = new Vector3(1-pulse*.4f,1+pulse,1-pulse*.4f);
            flames.localRotation = Quaternion.Euler(0,t*32,6*Mathf.Sin(t*5));
            firelight.intensity = 3.4f+3*pulse;
        }
    }
}
