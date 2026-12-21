using UnityEngine;
using Game.Data;
using static Game.Art.EmberForge;

namespace Game.Art
{
    public sealed class WatchVista : MonoBehaviour
    {
        Transform knight, blade, sun;
        Camera lens;
        float originalFov;
        Color sky;
        CameraClearFlags flags;

        public void Open(Camera cam,int index)
        {
            if(!lens){
                lens=cam;originalFov=cam.fieldOfView;sky=cam.backgroundColor;flags=cam.clearFlags;
                Build();
            }
            gameObject.SetActive(true);
            cam.orthographic=false;
            cam.fieldOfView=36;
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=index==0?new Color32(249,148,90,255):index==1?new Color32(112,179,200,255):new Color32(189,82,93,255);
            cam.transform.SetPositionAndRotation(transform.position+new Vector3(0,1.34f,-4.65f),Quaternion.Euler(3,0,0));
        }
        public void Close()
        {
            lens.fieldOfView=originalFov;
            lens.backgroundColor=sky;lens.clearFlags=flags;
            gameObject.SetActive(false);
        }
        void Build(){
            transform.position=new Vector3(0,0,175);
            var p=transform;
            knight=Root(p,"Vanguard",new Vector3(1,0,0));
            Knight(knight,new Vector3(1.02f,2.03f,1.02f),"warden");
            knight.localRotation=Quaternion.Euler(0,204,0);
            blade=knight.Find("warden/Sunblade");
            Part(p,1,-1.3f,0,3.6f,1.31f,.71f,0x374052,10);
            Part(p,1,-.04f,0,1.34f,.1f,.98f,Gold,12);
            Part(p,1,.06f,0,1.27f,.05f,1,Iron,12);
            knight.localPosition+=Vector3.up*.11f;
            sun=Part(p,7,3.3f,16,3.2f,.08f,1,0xFFE99F,48);
            sun.localRotation=Quaternion.Euler(90,0,0);
            sun.GetComponent<Renderer>().sharedMaterial=VisualBuilder.CreateMaterial(Color.white,0,0,new Color(1,.73f,.27f));
            sun.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var rand=new System.Random(31);
            for(int i=-10;i<12;i++){
                float h=rand.Next(6,14);
                Part(p,i*2f,-8,13+rand.Next(2),4,h,0,0x76526A,6);
                Part(p,i*1.3f,-8,9,3,rand.Next(5,10),.22f,0x443953,7);
            }
            for(int i=-5;i<=6;i++){
                var spire=Root(p,"Spire",new Vector3(i*1.5f,-4,6+rand.Next(3)));
                float h=4.6f+rand.Next(3)*.39f;
                Part(spire,0,0,0,1,h,.73f,0x263145,6);
                Part(spire,0,h,0,.93f,1.45f,0,0x22444E,6);
                for(int j=0;j<3;j++)Part(spire,(j-1)*.32f,h-.78f,-.65f,.062f,.32f,1,Fire,5);
            }
            for(int i=0;i<30;i++){
                float x=(float)rand.NextDouble()*13-6;
                float h=.54f+(float)rand.NextDouble()*1.06f;
                for(int k=0;k<3;k++)Part(p,x,-1.8f+k*h*.7f,3+(i%3)*.48f,h*(1-.2f*k),h*2,0,0x162D3E,6);
            }
            var flame=Root(p,"Sunset",new Vector3(3,2,-2));
            var light=flame.gameObject.AddComponent<Light>();
            light.type=LightType.Point;light.color=new Color(1,.48f,.2f);light.range=7;light.intensity=5;
            for(int i=0;i<36;i++){
                float t=i*.43f;
                float r=1.5f+(float)rand.NextDouble()*.95f;
                Part(p,1+Mathf.Cos(t)*r,0,Mathf.Sin(t)*r,.17f,rand.Next(1,8)*.037f,.34f,0x626077,5);
            }
        }
        void Update(){
            if(!blade)return;
            float t=Time.unscaledTime;
            blade.localRotation=Quaternion.Euler(11+Mathf.Sin(t*1.6f)*4,0,-18);
            knight.localRotation=Quaternion.Euler(0,204+Mathf.Sin(t*.5f)*5,0);
        }
    }
}
