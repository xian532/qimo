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
            if(id!="warden")
            {
                EnemySculpt.Build(p,size,id);
                return;
            }
            var body=Root(p,id,Vector3.zero);
            body.localScale=new Vector3(size.x,size.y*.5f,size.z);
            var shield=Root(body,"Aegis",new Vector3(-.64f,1.01f,.23f));
            shield.localRotation=Quaternion.Euler(90,-23,0);
            if(!AttachGear(shield))
            {
                Part(shield,0,0,0,.43f,.11f,1,Gold,6);
                Part(shield,0,.111f,0,.36f,.054f,1,0x175C78,6);
                Part(shield,0,.165f,0,.197f,.11f,.48f,Gold,4);
                Part(shield,0,.275f,0,.1f,.06f,0,Ice,4);
            }
            var blade=Root(body,"Sunblade",new Vector3(.64f,.81f,.21f));
            blade.localRotation=Quaternion.Euler(18,0,-12);
            if(!AttachGear(blade))
            {
                Part(blade,0,0,0,.22f,.09f,1,Gold,6);
                Part(blade,0,.09f,0,.15f,1.17f,.14f,Ice,4);
                Part(blade,0,1.26f,0,.045f,.13f,0,Gold,4);
            }
            body.gameObject.AddComponent<DawnGuard>().Bind(shield,blade);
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
                    case "EW_Ink": materials[i] = GearMaterial(0x181426, .23f, .61f); break;
                    case "EW_Lagoon": materials[i] = GearMaterial(0x312C40, .18f, .71f); break;
                    case "EW_Bronze": materials[i] = GearMaterial(0x9E502D, .58f, .65f); break;
                    case "EW_Gold": materials[i] = GearMaterial(0xF7BA55, .58f, .72f); break;
                    case "EW_Silver": materials[i] = GearMaterial(0xE1E6FF, .64f, .77f); break;
                    case "EW_Core": materials[i] = GearMaterial(0xFF3020, .11f, .78f, .75f); break;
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
            CitadelSculpt.Build(p,cfg);
        }

        public static void Valley(Transform p,LevelConfig map)
        {
            Frontier.Build(p,map);
            if (map.LevelId == "L1")
            {
                FrontierCamp.Build(p);
                FrontierRuins.Build(p);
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
