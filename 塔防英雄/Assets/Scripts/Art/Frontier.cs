using Game.Data;
using Game.Core;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using Random=System.Random;

namespace Game.Art
{
    // One static mesh per kind of tree. Keep a separate renderer per trunk for camera occlusion.
    public static class Frontier
    {
        static readonly int[][] Palette = {
            new[] {0x302335,0x523328,0x865240,0x1B4744,0x255953,0x297363,0x408875,0x619473,0x80AF7C,0x9CC880,
                   0x233541,0x354956,0x4C6470,0x63848A,0x8FA6A1,0xCCD4BE,0x303E42,0x665342,0x967145,0xE2B36A,0xFFE7A9},
            new[] {0x292335,0x40303A,0x665569,0x13253A,0x17354A,0x20515E,0x2E656E,0x66909E,0xAECDDF,0xE3F3FA,
                   0x212C46,0x303D5C,0x465B7D,0x768FB2,0x9EBEDC,0xCEE2F1,0x2F3748,0x52505D,0x917A65,0xCFAB75,0xFFD189},
            new[] {0x241B2A,0x312532,0x4B3840,0x532132,0x823033,0x9F3729,0xBD5030,0xCF612F,0xF08734,0xFFB151,
                   0x241E30,0x372536,0x59313C,0x804344,0xAD5137,0xDA6638,0x432D3D,0x6B3844,0xA25741,0xE0853E,0xFFB131}
        };
        static readonly Material[] finishes=new Material[3];
        static readonly Mesh[,] boughs=new Mesh[3,5];
        static readonly Mesh[] peaks=new Mesh[3];
        static readonly Mesh[] parapets=new Mesh[3];
        static Material Surface(int index)
        {
            if(!finishes[index])finishes[index]=ForgePalette.Create("Highlands "+index,Palette[index],.025f,.14f,20,.65f);
            return finishes[index];
        }

        static Vector3 Polar(float a,float r=1) => new Vector3(Sin(a)*r,0,Cos(a)*r);
        static float Range(Random rng,float a,float b) => Lerp(a,b,(float)rng.NextDouble());
        static MeshRenderer Put(Transform parent,string name,Vector3 position,Mesh mesh,Material mat)
        {
            var t=EmberForge.Root(parent,name,position);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=mat;
            return r;
        }

        sealed class Carver
        {
            readonly List<Vector3> v=new List<Vector3>();
            readonly List<int> tri=new List<int>();
            readonly List<Vector2> uv=new List<Vector2>();
            public void Face(int color,Vector3 a,Vector3 b,Vector3 c)
            {
                int n=v.Count;
                v.Add(a);v.Add(b);v.Add(c);
                tri.Add(n);tri.Add(n+1);tri.Add(n+2);
                var swatch=new Vector2((color+.5f)/Palette[0].Length,.5f);
                uv.Add(swatch);uv.Add(swatch);uv.Add(swatch);
            }
            public void Quad(int color,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                Face(color,a,b,c);Face(color,a,c,d);
            }
            public void Spire(int color,Vector3 foot,float r,float top,float h,int n=7,float yaw=0)
            {
                var cap=foot+Vector3.up*h;
                for(int i=0;i<n;++i)
                {
                    var a=Polar(i*2*PI/n+yaw);
                    var b=Polar((i+1)*2*PI/n+yaw);
                    Face(color,foot+a*r,foot+b*r,cap+a*top);
                    if(top>.001f)
                    {
                        Face(color,foot+b*r,cap+b*top,cap+a*top);
                        Face(color,cap,cap+a*top,cap+b*top);
                    }
                }
            }
            public Mesh Bake(string name)
            {
                var m=new Mesh{name=name};
                if(v.Count>65534)m.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(v);m.SetUVs(0,uv);m.SetTriangles(tri,0);
                m.RecalculateBounds();m.RecalculateNormals();
                m.UploadMeshData(true);
                return m;
            }
        }

        public static void Tree(Transform parent,Vector3 position,float height,int index,bool solid=true)
        {
            if(index==2 && InCaldera(position,height*.30f))return;
            float hash=Repeat(position.x*71.91f+position.z*63.774f,1);
            int kind=Min(4,(int)(hash*5));
            if(!boughs[index,kind])boughs[index,kind]=Pine(index,kind);
            var t=Put(parent,"Facet",position,boughs[index,kind],Surface(index)).transform;
            t.localScale=Vector3.one*height;
            t.localRotation=Quaternion.Euler(0,hash*1317,0);
            if(!solid)return;
            t.gameObject.layer=WorldGeometry.SolidLayer;
            var trunk=t.gameObject.AddComponent<CapsuleCollider>();
            trunk.direction=1;
            trunk.center=new Vector3(0,.36f,0);
            trunk.radius=.084f;
            trunk.height=.78f;
        }

        static Mesh Pine(int biome,int kind)
        {
            var rng=new Random(136+kind*227+biome);
            var m=new Carver();
            m.Spire(1,Vector3.down*.025f,.059f,.025f,.72f,6);
            m.Spire(2,Vector3.zero,.083f,.043f,.138f,6);
            if(biome==2)
            {
                // 焦木保留原树干和碰撞半径。折断的枝端朝上，露出余烬。
                void Limb(Vector3 start,Vector3 end,float thick,int tint)
                {
                    for(int k=0;k<5;k++)
                    {
                        var a=Polar(k*2*PI/5,thick);
                        var b=Polar((k+1)*2*PI/5,thick);
                        m.Quad(tint,start+a,start+b,end+b*.55f,end+a*.55f);
                        m.Face(20,end,end+a*.55f,end+b*.55f);
                    }
                }
                for(int j=0;j<4;j++)
                {
                    var d=Polar(j*2.4f+.16f*kind);
                    var start=Vector3.up*(.22f+.1f*j);
                    var elbow=start+d*Range(rng,.1f,.18f)+Vector3.up*.09f;
                    Limb(start,elbow,.032f,1);
                    Limb(elbow,elbow+d*.042f+Vector3.up*Range(rng,.085f,.23f),.018f,2);
                }
                Limb(Vector3.up*.68f,Vector3.up*.91f+Polar(kind,.045f),.027f,1);
                return m.Bake("Charred limbs "+kind);
            }
            var axis=Polar(kind*2.7f,.032f);
            int layers=kind==3?5:4;
            int warm=kind==2 || kind==4?1:0;
            for(int j=0;j<layers;j++)
            {
                float t=j/(layers-1f);
                float y=.214f+t*.508f;
                float r=Lerp(kind==1?.239f:.304f,.125f,t);
                int n=2*(7-j/2);
                float yaw=Range(rng,0,2*PI);
                var hub=axis*t+Vector3.up*y;
                var crown=j==layers-1?Vector3.up+axis:hub+Vector3.up*(r*1.52f)+axis*.21f;
                var ring=new Vector3[n];
                for(int i=0;i<n;++i)
                {
                    bool cut=i%2==1;
                    float len=Range(rng,.90f,1.08f)*r*(cut?.70f:1);
                    ring[i]=hub+Polar(yaw+i*PI*2/n,len)+Vector3.up*(Range(rng,-.071f,.058f)+(cut?.12f:-.09f))*r;
                }
                for(int i=0;i<n;++i)
                {
                    var a=ring[i];
                    var b=ring[(i+1)%n];
                    var u=Vector3.Lerp(a,crown,.19f);
                    var v=Vector3.Lerp(b,crown,.19f);
                    int leaf=4+warm+j/2+(i%2)+rng.Next(2);
                    if(biome==1)
                    {
                        // 同一枝条两侧共享雪线顶点，保留深色针叶下缘。
                        float SnowLine(int k) => .20f+.26f*(1-t)+.12f*Sin(k*2.7f+kind+j);
                        u=Vector3.Lerp(a,crown,SnowLine(i));
                        v=Vector3.Lerp(b,crown,SnowLine((i+1)%n));
                        m.Face(3,hub-Vector3.up*.015f,b,a);
                        m.Quad(Min(6,leaf),a,b,v,u);
                        int snow=j>=layers-2 ? 8+rng.Next(2) : 7+(i+j+kind)%2;
                        m.Face(snow,u,v,crown);
                        continue;
                    }
                    m.Face(3,hub-Vector3.up*.015f,b,a);
                    m.Quad(leaf-1,a,b,v,u);
                    m.Face(Min(9,leaf+(j==layers-1?1:0)),u,v,crown);
                }
            }
            return m.Bake("Hearthwood "+biome+" · "+kind);
        }

        static Mesh Mountains(int biome,float half)
        {
            var rng=new Random(863+biome*69);
            var m=new Carver();
            // The low apron closes the horizon below the map. All of its high points are outside camera reach.
            for(int edge=0;edge<4;edge++)
            {
                Vector3 radial=Polar(edge*PI*.5f);
                Vector3 along=Vector3.Cross(Vector3.up,radial);
                Vector3 At(float x,float y,float z) => along*x+Vector3.up*y+radial*z;
                m.Quad(10,At(-half,-.05f,half),At(-57,-2,57),At(57,-2,57),At(half,-.05f,half));
                for(int tier=0;tier<2;tier++)
                {
                    float d=half+(tier==0?21:10);
                    for(int i=0;i<17;i++)
                    {
                        float x=(i-8)*d/8+Range(rng,-1,1);
                        float h=tier==0?Range(rng,5,12):Range(rng,1.3f,4.1f);
                        if(biome==1)h*=tier==0 ? 1.46f : 1.26f;
                        if(biome==2 && edge==0 && Abs(x)<16)h*=.12f;
                        if(edge==2)h=Min(h,tier==0?7:2.6f);
                        float width=Range(rng,5.5f,9f)*(tier==0?1:.76f);
                        var basePos=At(x,-2.2f,d+Range(rng,-1.2f,1.2f));
                        var pin=At(x+Range(rng,-2.3f,2.3f),h,d);
                        var ring=new Vector3[8];
                        var shoulder=new Vector3[8];
                        var flange=new Vector3[8];
                        for(int k=0;k<8;k++)
                        {
                            ring[k]=basePos+Polar((k+edge*.25f)*PI/4,width*Range(rng,.83f,1.29f));
                            shoulder[k]=Vector3.Lerp(ring[k],pin,Range(rng,.32f,.53f))+Polar(k*PI/4,Range(rng,.25f,1.25f));
                            flange[k]=Vector3.Lerp(shoulder[k],pin,Range(rng,.3f,.78f));
                        }
                        for(int k=0;k<8;k++)
                        {
                            int l=(k+1)%8;
                            int rock=(tier==0?11:10)+rng.Next(2);
                            m.Quad(rock,ring[k],ring[l],shoulder[l],shoulder[k]);
                            m.Quad(rock+1,shoulder[k],shoulder[l],flange[l],flange[k]);
                            int cap=tier==0 && (biome==1 || h>8)?14+rng.Next(2):rock+1;
                            if(biome==1 && tier==1 && h>2.6f)cap=14;
                            m.Face(cap,flange[k],flange[l],pin);
                        }
                    }
                }
            }
            return m.Bake("The outer ridges "+biome);
        }

        static Mesh Ruins(int biome,float half)
        {
            var rng=new Random(421+biome*38);
            var m=new Carver();
            for(int i=0;i<11;++i)
            {
                float a=(i+.28f)*2*PI/11;
                var radial=Polar(a);
                float d=(half+6.6f)/Max(Abs(radial.x),Abs(radial.z));
                var p=radial*d;
                var tangent=Vector3.Cross(Vector3.up,radial);
                float h=Range(rng,3.8f,6.6f);
                if(radial.z<-.4f)h*=.66f;
                bool snow=biome==1;
                // The watch runs along broken buttresses on the pass, and obsidian needles at the altar.
                for(int j=0;j<3;j++)
                {
                    float level=h*(j==1?1:Range(rng,.36f,.81f));
                    var foot=p+tangent*(j-1)*1.95f;
                    Vector3 Base(float y) => foot+Vector3.up*y;
                    if(biome==2)
                    {
                        if(foot.z>18 && Abs(foot.x)<11)continue;
                        m.Spire(10,Base(-.5f),1.3f,.82f,level+.5f,6);
                        m.Spire(14,Base(level),.82f,.62f,.35f,6);
                        m.Spire(11,Base(level+.34f),.65f,.07f,level*.29f,6);
                        continue;
                    }
                    int n=snow?4:8;
                    float yaw=snow?a+PI*.25f:a+PI*.125f;
                    m.Spire(10,Base(-.8f),1.23f,.84f,level+.8f,n,yaw);
                    m.Spire(12,Base(level-.6f),.92f,1.06f,.23f,n,yaw);
                    m.Spire(17,Base(level-.36f),1.02f,1.02f,.36f,n,yaw);
                    if(snow)
                    {
                        m.Spire(14,Base(level),1.05f,.97f,.15f,n,yaw);
                        for(int k=0;k<4;k++)
                        {
                            var corner=Base(level+.14f)+Polar(k*PI/2+yaw,.72f);
                            m.Spire(11,corner,.26f,.26f,.45f,n,yaw);
                            m.Spire(15,corner+Vector3.up*.45f,.28f,.15f,.1f,n,yaw);
                        }
                        if(j==1)
                        {
                            m.Spire(12,Base(level+.14f),.67f,.51f,1.34f,n,yaw);
                            m.Spire(14,Base(level+1.48f),.86f,0,2.55f,n,yaw);
                        }
                    }
                    else m.Spire(3,Base(level),1.31f,.042f,1.69f,n,yaw);
                    for(int k=-1;k<=1;k++)
                        m.Spire(20,Base(level-1.42f)-radial*(.837f-.061f*Abs(k))+tangent*k*.31f,.064f,.061f,.52f,5);
                }
            }
            return m.Bake("The watch beyond "+biome);
        }

        // 第二关湖面、断桥、村庄、神殿、巢穴的水平净空，供树林和草甸共用。
        internal static bool InWinterCourt(Vector3 p,float margin)
        {
            float x=Abs(p.x), z=Abs(p.z);
            float a=x/(2.55f+margin), b=z/(6f+margin);
            return a*a+b*b<=1 ||
                   (x<=1.9f+margin && Abs(z-5.6f)<=1.1f+margin) ||
                   (Abs(p.x+9.5f)<=2.35f+margin && Abs(p.z+6.12f)<=2+margin) ||
                   (Abs(p.x+10.5f)<=1.74f+margin && Abs(p.z-3.65f)<=1.45f+margin) ||
                   (x<=4.8f+margin && Abs(p.z-15.7f)<=2+margin) ||
                   (Abs(p.x-10)<=2.4f+margin && Abs(p.z+3.6f)<=2.1f+margin);
        }

        // 北侧神殿和火山、东南两条熔岩带、核心封印需保留视线与通行空间。
        internal static bool InCaldera(Vector3 p,float margin) =>
            (Abs(p.x-1)<=8+margin && Abs(p.z-16)<=3.4f+margin) ||
            (p.z>=18-margin && Abs(p.x)<=10+margin) ||
            p.x>=15.5f-margin || p.z<=-17.5f+margin ||
            (p-new Vector3(-4,0,-2)).sqrMagnitude<=(2.3f+margin)*(2.3f+margin);

        public static void Build(Transform parent,LevelConfig map)
        {
            int biome=map.LevelId=="L3"?2:map.LevelId=="L2"?1:0;
            float half=map.GroundSize*.5f;
            if(!peaks[biome])peaks[biome]=Mountains(biome,half);
            if(!parapets[biome])parapets[biome]=Ruins(biome,half);
            var ridge=Put(parent,"Outer ridge",Vector3.zero,peaks[biome],Surface(biome));
            var wall=Put(parent,"Watch line",Vector3.zero,parapets[biome],Surface(biome));
            ridge.shadowCastingMode=wall.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            ridge.receiveShadows=wall.receiveShadows=false;
            Sky(parent,biome);
            var rng=new Random(715);
            for(int i=0;i<155;i++)
            {
                float x=Range(rng,-half,half),z=Range(rng,-half,half);
                if(Max(Abs(x),Abs(z))<half*.83f)continue;
                Vector3 v=new Vector3(x,0,z);
                bool near=false;
                foreach(var s in map.BuildSlots)if((s-v).sqrMagnitude<9)near=true;
                for(int j=1;j<map.PathPoints.Length;j++)
                {
                    Vector3 u=map.PathPoints[j-1],w=map.PathPoints[j]-u;
                    if((v-u-w*Clamp01(Vector3.Dot(v-u,w)/Max(.01f,w.sqrMagnitude))).sqrMagnitude<16)near=true;
                }
                if(near)continue;
                float height=Range(rng,2.0f,4.94f);
                if(biome!=1 || !InWinterCourt(v,height*.33f))Tree(parent,v,height,biome);
            }
            // 界外树木只作远景，镜头经过时能淡出，无需参与移动查询。
            for(int i=0;i<84;i++)
            {
                var a=Polar(i*PI/42);
                float d=(half+Range(rng,.9f,3.95f))/Max(Abs(a.x),Abs(a.z));
                Tree(parent,a*d-Vector3.up*.39f,Range(rng,2.4f,5.7f),biome,false);
            }
        }

        static Mesh skyMesh;
        static readonly Material[] skies=new Material[3];
        static Color Hue(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        static Color Mist(int biome) => Hue(biome==0?0xB29491:biome==1?0x647D9C:0x88434C);

        public static void ApplyFog(string levelId)
        {
            int biome=levelId=="L3"?2:levelId=="L2"?1:0;
            RenderSettings.fogColor=Mist(biome);
            RenderSettings.fogStartDistance=biome==0?32:35;
            RenderSettings.fogEndDistance=biome==0?98:biome==1?85:106;
        }

        static void Sky(Transform parent,int biome)
        {
            if(!skyMesh)
            {
                const int n=48;
                var verts=new List<Vector3>();
                var uv=new List<Vector2>();
                var ids=new List<int>();
                for(int i=0;i<n;++i)
                {
                    Vector3 spoke=Polar(i*2*PI/n,72);
                    verts.Add(spoke-Vector3.up*20);
                    verts.Add(spoke+Vector3.up*72);
                    uv.Add(Vector2.zero);
                    uv.Add(Vector2.up);
                    int a=i*2,b=(i+1)%n*2;
                    ids.Add(a);ids.Add(a+1);ids.Add(b);
                    ids.Add(b);ids.Add(a+1);ids.Add(b+1);
                    ids.Add(a+1);ids.Add(n*2);ids.Add(b+1);
                }
                verts.Add(Vector3.up*72);uv.Add(Vector2.up);
                skyMesh=new Mesh{name="Clerestory"};
                skyMesh.SetVertices(verts);skyMesh.SetUVs(0,uv);skyMesh.SetTriangles(ids,0);
                skyMesh.UploadMeshData(true);
            }
            Color mist=Mist(biome);
            if(!skies[biome])
            {
                Color fire=Hue(biome==0?0xFFAA61:biome==1?0x83ADC2:0xF36A37);
                Color dusk=Hue(biome==0?0x996787:biome==1?0x30365D:0x7B2336);
                Color night=Hue(biome==0?0x263457:biome==1?0x111934:0x26182E);
                var strip=new Texture2D(1,128,TextureFormat.RGBA32,false)
                    {name="Dusk "+biome,wrapMode=TextureWrapMode.Clamp};
                for(int i=0;i<128;i++)
                {
                    float y=i*92f/127-20;
                    var c=y<5?Color.Lerp(mist,fire,InverseLerp(-6,5,y)):
                        y<30?Color.Lerp(fire,dusk,InverseLerp(5,30,y)):Color.Lerp(dusk,night,InverseLerp(30,62,y));
                    strip.SetPixel(0,i,c);
                }
                strip.Apply(false,true);
                skies[biome]=new Material(VisualBuilder.CreateUnlitMaterial(Color.white)){name="Twilight "+biome,mainTexture=strip};
            }
            var dome=Put(parent,"Evening sky",Vector3.zero,skyMesh,skies[biome]);
            dome.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            dome.receiveShadows=false;
        }
    }
}
