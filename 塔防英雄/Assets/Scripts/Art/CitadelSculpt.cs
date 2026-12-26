using System.Collections.Generic;
using Game.Data;
using UnityEngine;
using Kind = Game.Data.TowerConfig.TowerKind;

namespace Game.Art
{
    // 一个地基、一个可动的武器。共享网格和色板，预览只覆盖自己的 Renderer。
    public sealed class CitadelSculpt : MonoBehaviour
    {
        const int Ink=0, Iron=1, Slate=2, Ash=3, Steel=4, Bronze=5, Gold=6, LightGold=7,
            Timber=8, Oak=9, Navy=10, Blue=11, Wine=12, Copper=13, Teal=14, Glacier=15,
            Amber=16, Flame=17, Mint=18, Storm=19, Snow=20;
        static readonly int[] Colors={
            0x182135,0x29354A,0x465573,0x697C95,0xA1BBD0,0x985032,0xF5A644,0xFFDE87,
            0x592E27,0xAC5731,0x143B65,0x267DAF,0x722334,0xE25E37,0x136475,0x36BFCB,
            0xFFD767,0xFF5F25,0x51FFE0,0x51CCFF,0xDAFCFF
        };
        static Material surface;
        static readonly Dictionary<(Kind kind,float height,int level,Piece part),Mesh> library =
            new Dictionary<(Kind,float,int,Piece),Mesh>();
        enum Piece { Keep, Walls, Turret, Crest }

        Kind kind;
        float height, recoil;
        MeshFilter walls, weapon, crest;
        Transform swivel;
        Vector3 seat;

        public static void Build(Transform parent, TowerConfig cfg)
        {
            if(!surface) surface=ForgePalette.Create("Watchtower enamels",Colors,.18f,.31f,Amber,.67f);
            var citadel=MakePart(parent,"Citadel",Vector3.zero);
            if(!cfg)
            {
                citadel.sharedMesh=Model(Kind.Frost,0,0,Piece.Keep);
                return;
            }

            var rig=parent.gameObject.AddComponent<CitadelSculpt>();
            rig.kind=cfg.Kind;
            rig.height=Mathf.Max(1.25f,cfg.VisualScale.y);
            rig.walls=citadel;
            rig.seat=Vector3.up*(rig.height+(cfg.Kind==Kind.Frost?1.18f:.91f));
            rig.weapon=MakePart(citadel.transform,cfg.Kind==Kind.Arrow?"Ballista":
                cfg.Kind==Kind.Cannon?"Mortar":"Prism",rig.seat);
            rig.swivel=rig.weapon.transform;
            rig.swivel.localRotation=Quaternion.Euler(cfg.Kind==Kind.Cannon?-32:0,210,0);
            rig.SetRank(1,false);
            rig.enabled=cfg.Kind==Kind.Frost;
        }

        static MeshFilter MakePart(Transform parent,string name,Vector3 position)
        {
            var part=EmberForge.Root(parent,name,position).gameObject;
            var filter=part.AddComponent<MeshFilter>();
            part.AddComponent<MeshRenderer>().sharedMaterial=surface;
            return filter;
        }

        public void SetRank(int level,bool evolved)
        {
            int rank=evolved?4:level;
            walls.sharedMesh=Model(kind,height,rank,Piece.Walls);
            weapon.sharedMesh=Model(kind,height,rank,Piece.Turret);
            if(evolved && !crest)
            {
                crest=MakePart(transform,"Evolution",Vector3.up*height);
                crest.sharedMesh=Model(kind,height,4,Piece.Crest);
            }
            if(crest) crest.gameObject.SetActive(evolved);
        }

        // 仅用发射帧的世界坐标驱动转台，避免持有已死亡或回池的目标。
        public Vector3 Shoot(Vector3 impact)
        {
            recoil=1;
            enabled=true;
            if(kind==Kind.Frost) return swivel.position;
            bool gun=kind==Kind.Cannon;
            swivel.localPosition=seat;
            Vector3 delta=impact-swivel.position;
            Vector3 flat=new Vector3(delta.x,0,delta.z);
            if(flat.sqrMagnitude>.0001f)
            {
                float pitch=Mathf.Atan2(delta.y+(gun?4:0),flat.magnitude)*Mathf.Rad2Deg;
                pitch=gun?Mathf.Clamp(pitch,14,47):Mathf.Clamp(pitch,-15,17);
                var yaw=Quaternion.LookRotation(flat);
                swivel.rotation=yaw*Quaternion.Euler(-pitch,0,0);
                if(gun && crest) crest.transform.rotation=yaw;
            }
            return swivel.TransformPoint(gun?new Vector3(0,0,1.02f):new Vector3(0,.15f,1.12f));
        }

        void LateUpdate()
        {
            if(Time.timeScale<=0) return;
            float kick=recoil*recoil;
            if(kind==Kind.Frost)
            {
                float t=Time.time+transform.position.x;
                swivel.localRotation=Quaternion.Euler(0,t*35,0);
                swivel.localPosition=seat+Vector3.up*(.065f*Mathf.Sin(2.4f*t)+.18f*kick);
                swivel.localScale=Vector3.one*(1+.18f*kick);
            }
            else
            {
                swivel.localPosition=seat-swivel.localRotation*Vector3.forward*((kind==Kind.Cannon?.22f:.11f)*kick);
                if(recoil<=0) enabled=false;
            }
            recoil=Mathf.Max(0,recoil-Time.deltaTime*4.8f);
        }

        static Mesh Model(Kind kind,float h,int rank,Piece piece)
        {
            var key=(kind,h,rank,piece);
            if(library.TryGetValue(key,out var model) && model) return model;
            var shape=new Mason();
            switch(piece)
            {
                case Piece.Keep: shape.Keep(); break;
                case Piece.Crest: shape.Crest(kind); break;
                case Piece.Walls: shape.Walls(kind,h,rank); break;
                case Piece.Turret:
                    if(kind==Kind.Arrow) shape.Ballista(rank);
                    else if(kind==Kind.Cannon) shape.Mortar(rank);
                    else shape.Prism(rank);
                    break;
            }
            model=shape.Finish($"Forge {kind} {rank} {piece}");
            if(piece==Piece.Walls)
            {
                // 第三人称在建塔时缓存一次遮挡范围，预留武器转向与进化翼尖的空间。
                float top=h+(kind==Kind.Arrow?2.36f:kind==Kind.Frost?2.24f:1.88f);
                model.bounds=new Bounds(Vector3.up*(top*.5f),new Vector3(2.42f,top,2.42f));
            }
            library[key]=model;
            return model;
        }

        // 每个面独立法线，色板坐标落在色块中心，棱边在俯视和近景都能辨认。
        sealed class Mason
        {
            readonly List<Vector3> vertices=new List<Vector3>(2048);
            readonly List<Vector2> uv=new List<Vector2>(2048);
            readonly List<int> indices=new List<int>(3072);
            static readonly Vector3 Y=Vector3.up, Z=Vector3.forward, X=Vector3.right;
            static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
            static Vector3 Rim(float angle,float radius,float y=0)
            {
                float t=angle*Mathf.Deg2Rad;
                return V(Mathf.Sin(t)*radius,y,Mathf.Cos(t)*radius);
            }

            public Mesh Finish(string name)
            {
                var mesh=new Mesh{name=name};
                mesh.SetVertices(vertices);
                mesh.SetUVs(0,uv);
                mesh.SetTriangles(indices,0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }

            void Face(Vector3 a,Vector3 b,Vector3 c,int index)
            {
                int i=vertices.Count;
                var shade=new Vector2((index+.5f)/Colors.Length,.5f);
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                uv.Add(shade); uv.Add(shade); uv.Add(shade);
                indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            }

            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int index)
            {
                Face(a,b,c,index);
                vertices.Add(d); uv.Add(uv[uv.Count-1]);
                int i=vertices.Count-1;
                indices.Add(i-3); indices.Add(i-1); indices.Add(i);
            }

            void Spire(Vector3 a,Vector3 b,float ra,float rb,int col,int n=8,bool caps=true,bool inside=false)
            {
                var align=Quaternion.FromToRotation(Y,b-a);
                var u=align*Rim(-180f/n,1);
                for(int i=0;i<n;i++)
                {
                    var v=align*Rim((360*i+180f)/n,1);
                    Vector3 p=a+u*ra,q=a+v*ra,r=b+v*rb,s=b+u*rb;
                    if(rb==0) Face(p,q,b,col);
                    else if(ra==0) Face(a,r,s,col);
                    else if(inside) Quad(q,p,s,r,col);
                    else Quad(p,q,r,s,col);
                    if(caps && ra>0) Face(a,q,p,col);
                    if(caps && rb>0) Face(b,s,r,col);
                    u=v;
                }
            }

            void Tier(float y0,float y1,float r0,float r1,int paint,int sides=8)
                =>Spire(Y*y0,Y*y1,r0,r1,paint,sides);

            // 锥形梁。宽度沿横轴，深度沿梁的外法线。
            void Beam(Vector3 a,Vector3 b,Vector3 across,float wa,float wb,float depth,int paint)
            {
                Vector3 n=Vector3.Cross(across,b-a).normalized*(depth*.5f);
                Vector3 u=across*(wa*.5f),v=across*(wb*.5f);
                Quad(a-u+n,a+u+n,b+v+n,b-v+n,paint);
                Quad(a+u-n,a-u-n,b-v-n,b+v-n,paint);
                Quad(a+u+n,a+u-n,b+v-n,b+v+n,paint);
                Quad(a-u-n,a-u+n,b-v+n,b-v-n,paint);
                Quad(b-v+n,b+v+n,b+v-n,b-v-n,paint);
                Quad(a+u+n,a-u+n,a-u-n,a+u-n,paint);
            }

            void Box(Vector3 center,float width,float height,float depth,int paint,float yaw=0)
                =>Beam(center-Y*(height*.5f),center+Y*(height*.5f),Rim(yaw+90,1),width,width,depth,paint);

            void Jewel(Vector3 center,Vector3 right,Vector3 up,int color)
            {
                Vector3 tip=center+Vector3.Cross(right,up).normalized*(right.magnitude*.52f);
                Face(center-right,center-up,tip,color);
                Face(center-up,center+right,tip,color);
                Face(center+right,center+up,tip,color);
                Face(center+up,center-right,tip,color);
            }

            public void Walls(Kind kind,float h,int rank)
            {
                bool frost=kind==Kind.Frost, gun=kind==Kind.Cannon;
                int cloth=gun?Wine:frost?Teal:Navy;
                int enamel=gun?Copper:frost?Glacier:Blue;
                int gem=gun?Flame:frost?Mint:Amber;
                int edge=rank>1?Gold:Ash;
                Tier(.02f,.30f,.98f,.95f,Iron);
                Tier(.29f,.42f,.96f,.86f,Slate);
                Tier(.415f,.49f,.87f,.85f,rank>1?Gold:Bronze);
                Tier(.47f,h-.11f,.79f,.64f,gun?Iron:Slate);
                Tier(h-.16f,h-.07f,.77f,.80f,Ink);
                Tier(h-.07f,h+.09f,.8f,.98f,Iron);
                Tier(h+.085f,h+.17f,.99f,.98f,edge);
                Tier(h+.16f,h+.235f,.96f,.95f,Slate);
                Tier(h+.23f,h+.25f,.76f,.75f,Ink);

                for(int i=0;i<8;i++)
                {
                    float a=45*i;
                    Vector3 f=Rim(a,1),x=Rim(a+90,1),corner=Rim(a+22.5f,1);
                    Vector3 tangent=Rim(a+112.5f,1);
                    Beam(corner*.82f+Y*.29f,corner*.68f+Y*(h-.06f),
                        tangent,.24f,.13f,.19f,kind==Kind.Arrow?Timber:Iron);
                    if(gun)
                    {
                        Beam(corner*.90f+Y*.18f,corner*.73f+Y*1.35f,
                            tangent,.30f,.19f,.216f,Slate);
                        Box(corner*.87f+Y*.92f,.24f,.085f,.196f,Bronze,a+22.5f);
                    }
                    else if(frost)
                    {
                        var shard=corner*.89f+Y*.85f;
                        Spire(corner*.775f+Y*.40f,shard,.115f,.135f,Teal,5);
                        Spire(shard,corner*.97f+Y*1.29f,.135f,0,Glacier,5);
                    }
                    if(rank>=2)
                    {
                        Beam(corner*.85f+Y*.36f,corner*.79f+Y*.83f,
                            Rim(a+112.5f,1),.31f,.20f,.23f,Slate);
                        Box(corner*.80f+Y*.84f,.22f,.093f,.24f,Gold,a+22.5f);
                    }
                    if(i%2==0)
                    {
                        // 各面的团旗和镶边，底端露出金色垂角。
                        Beam(f*.78f+Y*(h-.83f),f*.708f+Y*(h-.13f),x,.35f,.48f,.09f,cloth);
                        Beam(f*.802f+Y*(h-.97f),f*.785f+Y*(h-.82f),x,.035f,.35f,.09f,Gold);
                        Vector3 badge=f*.804f+Y*(h-.5f);
                        if(gun)
                        {
                            Spire(badge-f*.055f,badge+f*.08f,.219f,.212f,Gold);
                            Spire(badge+f*.077f,badge+f*.109f,.168f,.144f,Ink);
                            Spire(badge+f*.108f,badge+f*.138f,.12f,.09f,gem);
                        }
                        else if(frost)
                        {
                            Jewel(badge,x*.17f,Y*.282f,Gold);
                            Jewel(badge+f*.067f,x*.094f,Y*.197f,gem);
                        }
                        else
                        {
                            Beam(badge-Y*.19f,badge+Y*.05f,x,.082f,.082f,.111f,Gold);
                            Beam(badge+Y*.02f,badge+Y*.26f,x,.32f,.022f,.104f,gem);
                        }
                    }
                    else
                    {
                        Beam(f*.72f+Y*.62f,f*.62f+Y*(h-.24f),x,.23f,.16f,.12f,Ink);
                        Beam(f*.77f+Y*.74f,f*.675f+Y*(h-.34f),x,gun?.134f:.072f,gun?.10f:.056f,.055f,gem);
                        if(gun)
                            for(int l=0;l<3;l++)
                                Box(f*(.772f-l*.024f)+Y*(.84f+.135f*l),.215f,.052f,.08f,Iron,a);
                    }

                    float top=h+(i%2==0?.34f:frost?.56f:.43f);
                    Beam(f*.8f+Y*(h+.2f),f*.81f+Y*top,x,.37f,.31f,.24f,Iron);
                    Box(f*.815f+Y*top,.35f,.068f,.28f,rank>2?LightGold:edge,a);
                    if(rank>=3)
                    {
                        Beam(f*.79f+Y*(h-.23f),f*.93f+Y*(h+.17f),
                            x,.14f,.38f,.135f,enamel);
                        Box(f*.99f+Y*(h+.12f),.27f,.10f,.075f,Gold,a);
                    }
                }
                Tier(h+.24f,h+.33f,.54f,.51f,Bronze);
                Tier(h+.325f,h+.46f,.49f,.40f,Iron);
                Tier(h+.44f,h+.52f,.45f,.46f,frost?Mint:Gold);
                if(frost)
                {
                    Tier(h+.51f,h+.59f,.42f,.35f,Teal);
                    for(int i=0;i<4;i++)
                    {
                        float a=i*90+45;
                        var tip=Rim(a,.62f,h+.87f);
                        Spire(Rim(a,.33f,h+.36f),tip,.145f,.094f,Bronze,5);
                        Spire(tip,tip+Y*(rank>1?.37f:.22f),.11f,0,LightGold,5);
                    }
                }
                else
                {
                    Tier(h+.51f,h+.86f,.33f,.30f,gun?Ink:Timber);
                    Tier(h+.69f,h+.81f,.36f,.36f,gun?Steel:Oak);
                }
            }

            public void Ballista(int rank)
            {
                bool evolved=rank==4;
                int limb=evolved?Storm:rank>1?Gold:Oak;
                int head=evolved?Snow:Amber;
                Box(V(0,0,.03f),.33f,.25f,1.52f,Timber);
                Box(V(0,.1f,.03f),.38f,.084f,1.60f,Blue);
                Box(V(0,.13f,-.58f),.45f,.12f,.25f,Gold);
                Box(V(0,.08f,.48f),.45f,.18f,.22f,Gold);
                Spire(V(0,.18f,-.68f),V(0,.18f,.88f),.06f,.06f,Steel,6);
                Spire(V(0,.18f,.71f),V(0,.18f,1.2f),.18f,0,head,4);
                for(int s=-1;s<=1;s+=2)
                {
                    Vector3 a=V(.11f*s,.015f,.33f),b=V(.70f*s,.03f,.14f);
                    Vector3 c=V(1.09f*s,.11f,-.26f),tip=V(1.21f*s,.12f,-.16f);
                    Beam(a,b,Y,.25f,.205f,.23f,Navy);
                    Beam(b,c,Y,.21f,.14f,.16f,Blue);
                    Beam(a+Y*.11f,b+Y*.1f,Y,.075f,.058f,.245f,limb);
                    Beam(b+Y*.1f,c+Y*.063f,Y,.055f,.03f,.16f,limb);
                    Beam(c,tip,Y,.175f,.07f,.11f,LightGold);
                    Spire(c,V(0,.14f,-.70f),.026f,.026f,head,4);
                    Spire(b-Y*.15f,b+Y*.165f,.125f,.125f,Bronze,6);
                    Spire(b+Y*.16f,b+Y*.25f,.125f,.076f,LightGold,6);
                    if(rank>=2)
                    {
                        Beam(V(.18f*s,-.10f,-.43f),b-Y*.08f,Y,.18f,.12f,.14f,Gold);
                        Beam(b+Z*.01f,V(1.02f*s,.24f,.67f),Y,.19f,.04f,.155f,Steel);
                    }
                    if(rank>=3)
                    {
                        Box(V(.36f*s,.05f,-.08f),.18f,.21f,1.13f,Ink);
                        Spire(V(.36f*s,.17f,-.56f),V(.36f*s,.17f,.57f),.046f,.046f,Gold,5);
                        Spire(V(.36f*s,.17f,.51f),V(.36f*s,.17f,.89f),.135f,0,head,4);
                    }
                    if(evolved)
                    {
                        var shoulder=V(.65f*s,.12f,.11f);
                        var hook=V(1.22f*s,.73f,-.21f);
                        var notch=V(.91f*s,.64f,-.14f);
                        var peak=V(1.29f*s,1.26f,-.50f);
                        Beam(shoulder,hook,Z,.32f,.11f,.21f,Blue);
                        Beam(shoulder,hook,Z,.36f,.17f,.125f,Storm);
                        Beam(hook,notch,Z,.18f,.26f,.13f,Storm);
                        Spire(notch,peak,.195f,0,Storm,4);
                        Spire(Vector3.Lerp(notch,peak,.62f),peak+Y*.09f,.086f,0,Snow,4);
                    }
                }
            }

            public void Mortar(int rank)
            {
                bool evolved=rank==4;
                int hot=evolved?Flame:Gold;
                void Barrel(float z,float end,float radius,float tip,int paint,bool caps=true)
                    =>Spire(Z*z,Z*end,radius,tip,paint,10,caps,end<z);
                Barrel(-.57f,-.36f,.23f,.46f,Slate);
                Barrel(-.37f,.28f,.47f,.374f,Ink);
                Barrel(-.32f,-.19f,.493f,.493f,Bronze);
                Barrel(.17f,.27f,.418f,.416f,Gold);
                Barrel(.26f,.82f,.38f,.32f,Iron);
                Barrel(.7f,.79f,.365f,.37f,hot);
                // 炮口内壁反向接回炮膛，正面可见真实膛孔和内部的余烬。
                Barrel(.78f,.86f,.36f,.43f,Bronze,false);
                Barrel(.86f,1.01f,.43f,.43f,rank>1?Gold:Steel,false);
                Barrel(1.01f,1.018f,.43f,.30f,LightGold,false);
                Barrel(1.018f,.822f,.30f,.24f,Ink,false);
                Barrel(.816f,.825f,.25f,.25f,Flame);
                Barrel(.823f,.83f,.19f,.19f,evolved?Amber:Wine);
                for(int s=-1;s<=1;s+=2)
                {
                    Spire(X*(s*.25f),X*(s*.53f),.30f,.30f,Iron);
                    Spire(X*(s*.49f),X*(s*.56f),.24f,.235f,Gold);
                    Spire(X*(s*.55f),X*(s*.59f),.16f,.10f,hot,6);
                    if(rank>=2)
                    {
                        Beam(V(s*.22f,.38f,-.35f),V(s*.18f,.30f,.76f),X,.16f,.095f,.14f,Copper);
                        Box(V(s*.46f,.08f,-.30f),.14f,.45f,.17f,Gold);
                        Spire(V(s*.47f,.09f,-.48f),V(s*.52f,.16f,-.23f),.145f,.108f,Bronze,5);
                    }
                    if(rank>=3)
                    {
                        Spire(V(s*.48f,-.07f,.22f),V(s*.48f,-.07f,.75f),.16f,.105f,Bronze,6);
                        Spire(V(s*.48f,-.07f,.73f),V(s*.48f,-.07f,.86f),.12f,.10f,LightGold,6);
                    }
                }
                if(evolved)
                {
                    Barrel(.29f,.38f,.412f,.407f,Flame);
                    Barrel(.48f,.55f,.39f,.39f,Flame);
                    Barrel(-.55f,-.48f,.30f,.35f,Amber);
                }
            }

            public void Prism(int rank)
            {
                // 两层不对称晶尖和高光面；转轴上的铜箍使冰核与烈焰炮塔一眼可分。
                Tier(-.58f,-.025f,0,.42f,Teal,6);
                Tier(-.025f,.72f,.42f,0,Mint,6);
                Tier(-.075f,.015f,.445f,.445f,Gold,6);
                for(int i=0;i<6;i++)
                {
                    float a=60*i+30;
                    Spire(Rim(a,.408f),Y*.74f,.042f,0,i%2==0?Snow:Glacier,4);
                    if(rank<2 || (rank==2 && i%2==0)) continue;
                    var basePoint=Rim(a,.49f,-.17f);
                    var center=Rim(a,.62f,.09f);
                    var point=Rim(a,.80f,i%2==0?.65f:.49f);
                    Spire(basePoint,center,0,.15f,Blue,5);
                    Spire(center,point,.15f,0,rank==4?Snow:Glacier,5);
                }
            }

            public void Crest(Kind kind)
            {
                int gem=kind==Kind.Cannon?Flame:kind==Kind.Frost?Amber:Storm;
                Tier(.07f,.16f,1.05f,1.055f,gem);
                for(int i=0;i<8;i++)
                {
                    float a=45*i;
                    Vector3 f=Rim(a,1);
                    Jewel(f*1.04f+Y*.11f,Rim(a+90,.104f),Y*.17f,gem);
                }
                if(kind==Kind.Cannon)
                {
                    for(int s=-1;s<=1;s+=2)
                    {
                        Vector3 foot=V(s*.74f,.17f,0),rim=V(s*.98f,.97f,0);
                        Spire(foot,rim,.195f,.23f,Iron,6);
                        Spire(rim-Y*.105f,rim+Y*.06f,.266f,.268f,Gold,6);
                        Spire(rim+Y*.05f,rim+V(s*.16f,.74f,.04f),.222f,0,Flame,5);
                        Spire(rim+V(0,.04f,-.09f),rim+V(-s*.10f,.5f,-.15f),.143f,0,Amber,5);
                    }
                }
                if(kind==Kind.Frost)
                {
                    for(int i=0;i<6;i++)
                    {
                        float a=i*60;
                        var basePoint=Rim(a,.69f,.18f);
                        var center=Rim(a,1.03f,.77f);
                        var tip=Rim(a,1.19f,1.56f);
                        Spire(basePoint,center,.11f,.195f,Gold,5);
                        Spire(center,tip,.20f,0,LightGold,5);
                        Jewel(center+Rim(a,.174f),Rim(a+90,.11f),Y*.25f,Mint);
                    }
                }
            }

            // 终点圣堂沿四角设塔。冠轮与白昼晶核从两面均可看见。
            public void Keep()
            {
                Tier(.015f,.22f,1.68f,1.63f,Iron,12);
                Tier(.22f,.33f,1.65f,1.53f,Gold,12);
                Tier(.33f,1.71f,1.52f,1.33f,Slate);
                Tier(1.7f,1.9f,1.43f,1.52f,Iron);
                Tier(1.9f,1.99f,1.53f,1.52f,Gold);
                Tier(1.99f,2.13f,1.43f,1.37f,Iron);
                Tier(2.12f,2.39f,1.13f,.74f,Navy);
                Tier(2.38f,2.45f,.79f,.75f,LightGold);
                Tier(2.45f,2.59f,.69f,.58f,Iron);
                Tier(2.59f,2.65f,.56f,.44f,Mint);

                for(int i=0;i<4;i++)
                {
                    float a=90*i;
                    Vector3 f=Rim(a,1),x=Rim(a+90,1),corner=Rim(a+45,1.41f);
                    Beam(f*1.43f+Y*.31f,f*1.27f+Y*1.43f,x,.84f,.77f,.14f,Ink);
                    Beam(f*1.27f+Y*1.42f,f*1.23f+Y*1.75f,x,.78f,.05f,.14f,Ink);
                    for(int s=-1;s<=1;s+=2)
                    {
                        var basePoint=f*1.51f+x*(s*.445f)+Y*.29f;
                        var apex=f*1.37f+x*(s*.434f)+Y*1.44f;
                        Beam(basePoint,apex,x,.158f,.139f,.19f,Iron);
                        Spire(apex,f*1.29f+Y*1.80f,.092f,.094f,Gold,5);
                        Spire(f*1.49f+x*(s*.19f)+Y*.33f,f*1.34f+x*(s*.19f)+Y*1.36f,
                            .035f,.035f,Bronze,4);
                    }
                    Jewel(f*1.49f+Y*1.18f,x*.19f,Y*.35f,Gold);
                    Jewel(f*1.57f+Y*1.18f,x*.088f,Y*.19f,Mint);
                    Box(f*1.3f+Y*2.15f,.64f,.29f,.30f,Slate,a);
                    Box(f*1.3f+Y*2.32f,.68f,.075f,.33f,Gold,a);

                    void Spirelet(float start,float end,float lower,float upper,int col)
                        =>Spire(corner+Y*start,corner+Y*end,lower,upper,col,6);
                    Spirelet(.05f,.38f,.51f,.46f,Iron);
                    Spirelet(.38f,1.99f,.455f,.337f,Iron);
                    Spirelet(.49f,.59f,.48f,.47f,Bronze);
                    Spirelet(1.65f,1.74f,.41f,.42f,Gold);
                    Spirelet(1.97f,2.13f,.39f,.50f,Slate);
                    Spirelet(2.13f,2.44f,.45f,.43f,Ink);
                    Spirelet(2.44f,2.53f,.544f,.56f,Gold);
                    Spirelet(2.53f,3.15f,.56f,.13f,Blue);
                    Spirelet(3.13f,3.44f,.135f,0,LightGold);
                    for(int k=0;k<6;k++)
                    {
                        float t=60*k;
                        Box(corner+Rim(t,.391f,2.29f),.106f,.213f,.043f,Amber,t);
                        if(k%2==0)
                            Jewel(corner+Rim(t,.376f,1.22f),Rim(t+90,.10f),Y*.322f,Glacier);
                    }
                }

                Vector3 c=Y*3.48f;
                Vector3 Halo(int index)
                {
                    float t=index*Mathf.PI/8;
                    return X*Mathf.Sin(t)+Y*Mathf.Cos(t);
                }
                for(int i=0;i<16;i++)
                {
                    var p=Halo(i);
                    Spire(c+p*.96f,c+Halo(i+1)*.96f,.09f,.09f,Gold,6);
                    if(i%2==0 && i!=8)
                    {
                        Spire(c+p*.95f,c+p*(i%4==0?1.39f:1.24f),.143f,0,LightGold,4);
                        Spire(c+p*.95f,c+p*.70f,.113f,0,Gold,4);
                    }
                }
                Tier(2.64f,3.49f,0,.49f,Glacier,6);
                Tier(3.49f,4.27f,.49f,0,Mint,6);
                Tier(3.43f,3.56f,.518f,.518f,Gold,6);
                for(int s=-1;s<=1;s+=2)
                    Jewel(c+Z*(.46f*s),X*(.176f*s),Y*.375f,Snow);
            }
        }
    }
}

