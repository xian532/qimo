using UnityEngine;
using Game.Data;

using System.Collections.Generic;

namespace Game.Art
{
    // Flat shaded rings. Radius and height are in local units, origin at the foot.
    public static class EmberForge
    {
        static readonly Dictionary<string, Mesh> shapes = new Dictionary<string, Mesh>();
        public const int Iron=0x283044, Gold=0xE5A052, Ice=0x55FFE1, Fire=0xFF592E, Rock=0x485268;
        public static Transform Root(Transform p,string name,Vector3 v)
        {
            var t=new GameObject(name).transform;
            t.SetParent(p,false);
            t.localPosition=v;
            return t;
        }
        static Mesh Shape(int sides,float taper)
        {
            string key=sides+"/"+taper;
            if(shapes.TryGetValue(key,out Mesh m) && m) return m;
            var v=new List<Vector3>();
            var ids=new List<int>();
            void Face(Vector3 a,Vector3 b,Vector3 c)
            {
                int k=v.Count;
                v.Add(a); v.Add(b); v.Add(c);
                ids.Add(k); ids.Add(k+1); ids.Add(k+2);
            }
            Vector3 Rim(int i)
            {
                float t=(i+.5f)*2*Mathf.PI/sides;
                return new Vector3(Mathf.Sin(t),0,Mathf.Cos(t));
            }
            for(int i=0;i<sides;i++)
            {
                Vector3 a=Rim(i), b=Rim(i+1), c=a*taper+Vector3.up,d=b*taper+Vector3.up;
                Face(a,b,c); Face(Vector3.zero,b,a);
                if(taper>0){Face(b,d,c); Face(Vector3.up,c,d);}
            }
            m=new Mesh{name="Forge "+key};
            m.SetVertices(v); m.SetTriangles(ids,0); m.RecalculateNormals(); m.RecalculateBounds();
            shapes[key]=m;
            return m;
        }
        public static Transform Part(Transform p,float x,float y,float z,float r,float h,float top,int hex,int n=8,float lean=0)
        {
            Transform t=Root(p,"Facet",new Vector3(x,y,z));
            t.localScale=new Vector3(r,h,r);
            t.localRotation=Quaternion.Euler(0,0,lean);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=Shape(n,top);
            Color col=new Color32((byte)(hex>>16),(byte)(hex>>8),(byte)hex,255);
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=VisualBuilder.CreateMaterial(col,.15f,.32f,
                hex==Ice||hex==Fire?col*1.6f:Color.black);
            return t;
        }
        public static void Knight(Transform p,Vector3 size,string id)
        {
            bool hero=id=="warden", boss=id=="boss", fast=id=="runner", heavy=id=="brute"||boss;
            int coat=hero?0x175C78:boss?0x771A30:fast?0xA95226:heavy?0x534060:0x873D51;
            int rune=hero?Ice:Fire, trim=hero||boss?Gold:0x988880;
            var body=Root(p,id,Vector3.zero);
            body.localScale=new Vector3(size.x,size.y/2,size.z);
            Part(body,0,.37f,0,.49f,.48f,.72f,coat);
            Part(body,0,.77f,0,.39f,.52f,1.38f,Iron);
            Part(body,0,.78f,0,.42f,.11f,1,trim);
            Part(body,0,1.22f,0,.56f,.13f,.78f,hero?0xCB3624:coat);
            Part(body,0,1.34f,0,.385f,.4f,1,Iron);
            Part(body,0,1.74f,0,.42f,.22f,.36f,coat);
            Part(body,0,1.69f,0,.43f,.055f,1,trim);
            Part(body,0,1.49f,.36f,.135f,.075f,1,rune,4).localScale=new Vector3(.42f,.075f,.06f);
            Part(body,0,1.01f,.465f,.135f,.22f,0,rune,4);
            for(int s=-1;s<=1;s+=2)
            {
                Part(body,s*.22f,.02f,0,.21f,.49f,.81f,Iron,6).name=s<0?"LeftBoot":"RightBoot";
                if (!hero) Part(body,s*.55f,.69f,0,.19f,.5f,1,coat,6);
                Part(body,s*.56f,1.08f,0,heavy?.44f:.31f,.27f,.65f,trim,6);
                if(!hero) Part(body,s*.29f,1.73f,0,.15f,boss?.8f:.39f,0,trim,5,-s*35);
                if(heavy) Part(body,s*.66f,1.29f,0,.19f,.45f,0,Fire,5,-s*18);
            }
            if(hero)
            {
                Part(body,0,1.45f,.402f,.06f,.33f,1,Gold,4);
                Part(body,0,1.41f,0,.408f,.049f,1,Gold);
                for(int s=-1;s<=1;s+=2){
                    var fin=Part(body,s*.31f,1.61f,.12f,.116f,.45f,0,Gold,4,-s*37);
                    Part(body,s*.24f,.14f,.07f,.24f,.12f,.96f,Gold,6).name=s<0?"LeftBand":"RightBand";
                    Part(body,s*.27f,1.28f,.32f,.078f,.12f,.8f,Gold,5);
                }
                var shield=Root(body,"Aegis",new Vector3(-.64f,1.01f,.23f));
                shield.localRotation=Quaternion.Euler(90,-23,0);
                if (!AttachGear(shield))
                {
                    Part(shield,0,0,0,.43f,.11f,1,Gold,6);
                    Part(shield,0,.111f,0,.36f,.054f,1,coat,6);
                    Part(shield,0,.165f,0,.197f,.11f,.48f,Gold,4);
                    Part(shield,0,.275f,0,.1f,.06f,0,Ice,4);
                }
                Part(body,0,1.9f,0,.17f,.47f,0,Fire,5).localRotation=Quaternion.Euler(-48,0,0);
                var mantle=Part(body,0,.24f,-.49f,.75f,1,.62f,0xBC3024,4);
                mantle.localScale=new Vector3(.77f,1,.13f);
                mantle.name="Mantle";
                Part(body,0,.47f,-.593f,.164f,.23f,0,Gold,4);
                Part(body,0,.69f,-.593f,.164f,.22f,0,Gold,4).localRotation=Quaternion.Euler(180,0,0);
                var blade=Root(body,"Sunblade",new Vector3(.64f,.81f,.21f));
                if (!AttachGear(blade))
                {
                    Part(blade,0,0,0,.22f,.09f,1,Gold,6);
                    Part(blade,0,.09f,0,.15f,1.17f,.14f,Ice,4);
                    Part(blade,0,1.26f,0,.045f,.13f,0,Gold,4);
                }
                MakeArm(body, shield, -1, coat);
                MakeArm(body, blade, 1, coat);
                Part(body,0,.078f,0,.94f,.012f,1,Ice,24);
                Part(body,0,.096f,0,.86f,.01f,1,Iron,24);
            }
        }
        static void MakeArm(Transform body, Transform socket, int side, int coat)
        {
            var upper = Part(body, side*.55f,.78f,0,.166f,.4f,1,coat,6);
            var lower = Part(body, side*.58f,.78f,0,.15f,.34f,1.08f,Iron,6);
            var cuff = Part(body, side*.58f,.8f,0,.178f,.079f,1,Gold,6);
            var hand = Part(body, 0,0,0,.139f,.17f,1,0x263345,6);
            var sleeve = side < 0 ? "Left" : "Right";
            upper.name=sleeve+"Arm";
            lower.name=sleeve+"Forearm";
            cuff.name=sleeve+"Cuff";
            hand.name=sleeve+"Hand";
            PoseArm(socket,side,upper,lower,cuff,hand);
        }

        public static void PoseArm(Transform socket,int side,Transform upper,Transform lower,Transform cuff,Transform hand)
        {
            if (!socket || !upper || !lower || !cuff || !hand) return;
            Vector3 shoulder = new Vector3(side*.55f,1.17f,0);
            Vector3 grip = socket.localPosition - socket.localRotation * Vector3.up * (.09f*socket.localScale.y);
            Vector3 reach = grip-shoulder;
            // 肘尖向外后方弯曲，伸到最远时保持护腕与握柄接触。
            Vector3 bend = Vector3.ProjectOnPlane(new Vector3(side*.7f,-1,-1),reach).normalized;
            float offset = Mathf.Sqrt(Mathf.Max(0,.39f*.39f-reach.sqrMagnitude*.25f));
            Vector3 elbow = shoulder+reach*.5f+bend*offset;
            Align(upper,elbow,shoulder);
            Align(lower,elbow,grip);
            cuff.localRotation=lower.localRotation;
            cuff.localPosition=Vector3.Lerp(elbow,grip,.55f);
            hand.localRotation=socket.localRotation;
            hand.localPosition=grip-hand.localRotation*Vector3.up*.085f;
        }

        static void Align(Transform part,Vector3 start,Vector3 end)
        {
            Vector3 axis=end-start;
            part.localPosition=start;
            part.localRotation=Quaternion.FromToRotation(Vector3.up,axis);
            var scale=part.localScale;
            scale.y=axis.magnitude+.03f;
            part.localScale=scale;
        }

        // 两件模型共享色板，但 FBX 的子网格顺序不同。保留原来的动画挂点。
        static bool AttachGear(Transform socket)
        {
            var model = Resources.Load<GameObject>("DawnGuard/" + socket.name);
            if (!model || !model.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh ||
                !model.TryGetComponent<MeshRenderer>(out var renderer)) return false;
            var materials = renderer.sharedMaterials;
            if (materials.Length != filter.sharedMesh.subMeshCount) return false;
            for (int i = 0; i < materials.Length; i++)
            {
                if (!materials[i]) return false;
                switch (materials[i].name)
                {
                    case "EW_Ink": materials[i] = GearMaterial(0x182441, .23f, .61f); break;
                    case "EW_Lagoon": materials[i] = GearMaterial(0x166381, .18f, .71f); break;
                    case "EW_Bronze": materials[i] = GearMaterial(0xA34C2C, .58f, .65f); break;
                    case "EW_Gold": materials[i] = GearMaterial(0xFFC25C, .58f, .72f); break;
                    case "EW_Silver": materials[i] = GearMaterial(0xB5E5EC, .64f, .77f); break;
                    case "EW_Core": materials[i] = GearMaterial(0x49FFE0, .11f, .78f, .75f); break;
                    default: return false;
                }
            }
            socket.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            socket.gameObject.AddComponent<MeshRenderer>().sharedMaterials = materials;
            return true;
        }

        static Material GearMaterial(int rgb, float metallic, float smoothness, float emission = 0f)
        {
            Color color = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            return VisualBuilder.CreateMaterial(color, metallic, smoothness, color * emission);
        }

        public static void Bastion(Transform p,TowerConfig cfg)
        {
            bool core=cfg==null, ice=core||cfg.Kind==TowerConfig.TowerKind.Frost;
            bool gun=!core&&cfg.Kind==TowerConfig.TowerKind.Cannon;
            float h=core?1.3f:Mathf.Max(1.25f,cfg.VisualScale.y);
            int tint=ice?Ice:gun?Fire:Gold;
            var b=Root(p,"Citadel",Vector3.zero);
            if(core)b.localScale=new Vector3(1.55f,1.22f,1.55f);
            Part(b,0,0,0,.93f,.28f,.9f,Rock);
            Part(b,0,.28f,0,.78f,h-.28f,.7f,Iron);
            Part(b,0,h*.55f,0,.72f,.1f,1,tint);
            Part(b,0,h,0,.65f,.22f,1.35f,Gold);
            Part(b,0,h+.22f,0,.9f,.18f,1,Rock);
            for(int i=0;i<6;i++)
            {
                var a=Root(b,"Buttress",Vector3.zero);
                a.localRotation=Quaternion.Euler(0,i*60,0);
                Part(a,0,.16f,.64f,.19f,h,.61f,Rock,4);
                Part(a,0,h+.4f,.68f,.21f,ice?.64f:.32f,ice?0:1,Gold,4);
            }
            if(ice){
                Part(b,0,h+.55f,0,.05f,.66f,9,Ice,5);
                Part(b,0,h+1.21f,0,.45f,.84f,0,Ice,5);
            }else if(gun){
                Part(b,0,h+.4f,0,.49f,.48f,.72f,Iron);
                var tube=Root(b,"Mortar",Vector3.up*(h+.72f));
                tube.localRotation=Quaternion.Euler(42,0,0);
                Part(tube,0,0,0,.4f,1,.88f,Iron);
                Part(tube,0,.82f,0,.45f,.22f,1,Gold);
                Part(tube,0,1.04f,0,.32f,.02f,1,Fire);
            }else{
                Part(b,0,h+.4f,0,.44f,.75f,1,0x87452A);
                Part(b,0,h+1.15f,0,.89f,.94f,0,0x236482,6);
                Part(b,0,h+1.89f,0,.21f,.56f,0,Gold);
            }
        }
        public static void Valley(Transform p,LevelConfig map)
        {
            var rand=new System.Random(715);
            float half=map.GroundSize*.5f;
            for(int i=0;i<88;i++)
            {
                float a=i*Mathf.PI/44;
                float d=(half+3+(float)rand.NextDouble()*6)/Mathf.Max(Mathf.Abs(Mathf.Sin(a)),Mathf.Abs(Mathf.Cos(a)));
                float x=d*Mathf.Sin(a),z=d*Mathf.Cos(a);
                float h=3+rand.Next(11);
                if(z < -half) h=Mathf.Min(h,4.2f);
                Part(p,x,-2,z,5,h,.38f,i%2==0?0x34425B:0x414966,6);
                Part(p,x,h-2,z,1.9f,h*.3f,0,0x8897AF,6);
            }
            for(int i=0;i<155;i++)
            {
                float x=((float)rand.NextDouble()*2-1)*half,z=((float)rand.NextDouble()*2-1)*half;
                if(Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))<half*.83f)continue;
                Vector3 v=new Vector3(x,0,z);
                bool near=false;
                foreach(var s in map.BuildSlots) if((s-v).sqrMagnitude<9)near=true;
                for(int j=1;j<map.PathPoints.Length;j++){
                    Vector3 u=map.PathPoints[j-1],w=map.PathPoints[j]-u;
                    if((v-u-w*Mathf.Clamp01(Vector3.Dot(v-u,w)/Mathf.Max(.01f,w.sqrMagnitude))).sqrMagnitude<16)near=true;
                }
                if(near)continue;
                float r=.55f+(float)rand.NextDouble()*.78f;
                Part(p,x,0,z,.17f,r,1,0x623D31,5);
                for(int k=0;k<3;k++)Part(p,x,r*(.6f+k*.74f),z,r*(1.1f-.21f*k),r*1.9f,0,k==2?0x40877B:0x205550,6);
            }
            Vector3 start=map.PathPoints[0];
            var gate=Root(p,"Ember Gate",start);
            gate.forward=(map.PathPoints[1]-start).normalized;
            for(int s=-1;s<=1;s+=2){
                Part(gate,s*1.65f,0,0,.62f,3.7f,.72f,Iron,6);
                Part(gate,s*1.65f,3.7f,0,.57f,1.32f,0,Fire,6);
                Part(gate,s*1.65f,2.94f,0,.56f,.25f,1,Gold);
            }
            for(int i=0;i<13;i++){
                float a=i*Mathf.PI/12;
                Part(gate,1.6f*Mathf.Cos(a),2+1.6f*Mathf.Sin(a),0,.29f,.45f,1,Fire,6);
            }
            VisualBuilder.BuildGateDetail(gate);
        }
    }
}
