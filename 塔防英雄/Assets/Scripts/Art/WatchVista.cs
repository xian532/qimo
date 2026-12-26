using UnityEngine;
using static Game.Art.EmberForge;

namespace Game.Art
{
    public sealed class WatchVista : MonoBehaviour
    {
        Transform knight, blade, backdrop;
        Camera lens;
        float originalFov, lastAspect;
        Color sky;
        CameraClearFlags flags;
        Material skyPaint;
        Light rim;
        readonly Texture2D[] dusk=new Texture2D[3];
        readonly Transform[] embers=new Transform[42];
        static readonly Color[] Hue={
            new Color32(255,151,85,255), new Color32(116,218,255,255), new Color32(255,96,45,255)
        };

        public void Open(Camera cam,int index)
        {
            if(!lens)
            {
                lens=cam;
                originalFov=cam.fieldOfView;
                sky=cam.backgroundColor;
                flags=cam.clearFlags;
                Build();
            }
            gameObject.SetActive(true);
            cam.orthographic=false;
            cam.fieldOfView=36;
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color32(33,30,50,255);
            int season=Mathf.Clamp(index,0,2);
            if(!dusk[season])dusk[season]=Resources.Load<Texture2D>("Evening"+season);
            skyPaint.mainTexture=dusk[season];
            rim.color=Hue[season];
            Frame();
        }
        public void Close()
        {
            lens.fieldOfView=originalFov;
            lens.backgroundColor=sky;
            lens.clearFlags=flags;
            gameObject.SetActive(false);
        }
        void OnDestroy(){if(skyPaint)Destroy(skyPaint);}

        void Frame()
        {
            float aspect=lastAspect=lens.aspect;
            float distance=4.65f*Mathf.Max(1,1.65f/aspect);
            lens.transform.SetPositionAndRotation(transform.position+new Vector3(0,1.34f,-distance),Quaternion.Euler(3,0,0));
            float height=2*12*Mathf.Tan(18*Mathf.Deg2Rad);
            backdrop.SetPositionAndRotation(lens.transform.position+lens.transform.forward*12,lens.transform.rotation);
            backdrop.localScale=new Vector3(Mathf.Max(aspect,2)*height,height,1);
            float center=distance*Mathf.Tan(18*Mathf.Deg2Rad)*aspect*.392f;
            knight.parent.localPosition=Vector3.right*center;
        }

        void Build()
        {
            transform.position=new Vector3(0,0,175);
            var p=Root(transform,"Dais",Vector3.right);
            knight=Root(p,"Vanguard",Vector3.up*.11f);
            Knight(knight,new Vector3(1.02f,2.03f,1.02f),"warden");
            knight.localRotation=Quaternion.Euler(0,204,0);
            blade=knight.Find("warden/Sunblade");
            blade.parent.GetComponent<DawnGuard>().Showcase();
            Part(p,0,-1.3f,0,3.6f,1.31f,.71f,0x303246,10);
            Part(p,0,-.04f,0,1.34f,.1f,.98f,0xB57332,12);
            Part(p,0,.06f,0,1.29f,.04f,1,0x27283B,12);
            Part(p,0,.10f,0,1.20f,.006f,1,0xDC9343,12);
            Part(p,0,.106f,0,1.17f,.004f,1,0x333447,12);
            for(int i=0;i<16;i++)
            {
                float t=i*Mathf.PI/8;
                var pin=Part(p,Mathf.Cos(t)*1.07f,.111f,Mathf.Sin(t)*1.07f,.052f,.004f,1,Gold,4);
                pin.localScale=new Vector3(i%4==0?.096f:.049f,.004f,.021f);
                pin.localRotation=Quaternion.Euler(0,-i*22.5f+45,0);
            }
            backdrop=Root(transform,"Last light",Vector3.zero);
            backdrop.gameObject.AddComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var sheet=backdrop.gameObject.AddComponent<MeshRenderer>();
            skyPaint=new Material(VisualBuilder.CreateUnlitMaterial(Color.white)){name="Watch vista"};
            sheet.sharedMaterial=skyPaint;
            sheet.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            sheet.receiveShadows=false;

            var flame=Root(p,"Daybreak",new Vector3(2,2,-2));
            rim=flame.gameObject.AddComponent<Light>();
            rim.type=LightType.Point;rim.range=7;rim.intensity=5;
            var rand=new System.Random(361);
            for(int i=0;i<18;i++)
            {
                float a=i*.43f;
                float r=1.53f+(float)rand.NextDouble()*.85f;
                Part(p,Mathf.Cos(a)*r,-.075f,Mathf.Sin(a)*r,.138f,rand.Next(3,8)*.027f,.34f,0x4B425D,5);
            }
            var lit=VisualBuilder.CreateUnlitMaterial(new Color32(255,216,132,255));
            for(int i=0;i<embers.Length;i++)
            {
                var t=embers[i]=Part(p,0,0,0,.01f,.03f,0,Gold,4);
                var r=t.GetComponent<MeshRenderer>();
                r.sharedMaterial=lit;
                r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        void Update()
        {
            // 过场对象可能在镜头销毁后多保留一帧，避免访问已解绑的镜头或角色。
            if(!blade || !lens || !knight || embers == null)return;
            if(!Mathf.Approximately(lastAspect,lens.aspect))Frame();
            float t=Time.unscaledTime;
            blade.localRotation=Quaternion.Euler(11+Mathf.Sin(t*1.6f)*4,0,-18);
            knight.localRotation=Quaternion.Euler(0,204+Mathf.Sin(t*.5f)*5,0);
            for(int i=0;i<embers.Length;i++)
            {
                float age=Mathf.Repeat(t*(.066f+.007f*(i%7))+i*.618f,1);
                float size=(.005f+.003f*(i%4))*Mathf.Sin(age*Mathf.PI);
                var e=embers[i];
                e.localPosition=new Vector3(Mathf.Sin(i*193.63f)*3.28f+.3f*Mathf.Sin(4*age+i),age*3.6f-.25f,1.32f+i%4);
                e.localRotation=Quaternion.Euler(0,i*9,22*Mathf.Sin(age*9+i));
                e.localScale=new Vector3(size,size*2.4f,size);
            }
        }
    }
}
