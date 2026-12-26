using System.Collections.Generic;
using Game.Data;
using UnityEngine;
using UnityEngine.Rendering;
using Game.Core;

namespace Game.Art
{
    // 高度为零的地表、无碰撞的铺石和低矮植被。重开时只释放本次装配产生的网格。
    public sealed class Landscape : MonoBehaviour
    {
        static readonly Material[] Surfaces = new Material[3];
        static readonly int[][] Swatches =
        {
            // 土地 0–7，断面、灰缝 8–9，铺石 10–14，路缘 15–17，嵌花 18–19，
            // 岩石 20–23，草叶 24–27，花瓣与花心 28–30。
            new[] { // 余烬前哨
                0x254E45,0x295449,0x2F594A,0x335E4B,0x38634B,0x3E684E,0x466D50,0x507352,
                0x213B35,0x59483F,0xA58568,0xB3987E,0xC39D74,0xAD896D,0xBD9C80,
                0x876349,0x9E7858,0xB58B60,0xE2B36A,0x8B6240,
                0x424F56,0x536064,0x6E7D7D,0x86938A,0x416D38,0x658D43,0x8FAB52,0xB9C764,
                0xFFC557,0xFFE9B3,0xE98835,
                // 浅溪 31–34，水光 35–36，泥岸 37–39。
                0x286478,0x30758A,0x378D91,0x529E98,0x9DD5CC,0xFFDF9D,0x695B4B,0x80704D,0x606645
            },
            new[] { // 断裂回廊
                0x6B829C,0x879FB6,0xA0B8CC,0xADC5D8,0xBBD0E1,0xC6D9E7,0xD1E2EB,0xDFECF3,
                0x29334D,0x333844,0x77758A,0x716C7C,0x7D7984,0x716F7D,0x89818A,
                0x51586C,0x616880,0xAF996D,0xFFCF73,0x504459,
                0x384961,0x4C627D,0x647B92,0x8F9FAD,0x38545E,0x537B80,0x7B9CA6,0xADCAD3,
                0x79BAEB,0xE4EAF3,0xDDAF65
            },
            new[] { // 熔核祭坛
                0x423339,0x49373E,0x523D42,0x594349,0x614748,0x67494B,0x715251,0x77574F,
                0x2B222D,0x141521,0x292838,0x323043,0x38364B,0x413D4E,0x474051,
                0x82603F,0x9D7347,0xC89550,0xFDC164,0x281F31,
                0x26222D,0x342B3B,0x504355,0x675969,0x512D37,0x7B433D,0xA3563A,0xBD7847,
                0xFD9257,0xFFDA7E,0xFFDA77,
                // 31–33 为裂纹、亮芯和路面嵌金。
                0xC34E23,0xF98129,0xF4B75A
            }
        };

        readonly List<Mesh> owned = new List<Mesh>(5);
        [SerializeField] MeshFilter water;
        Mesh ripples;
        void Start()
        {
            if (!water || ripples) return;
            // Animate a private copy so restarting never mutates the saved mesh.
            ripples = water.mesh;
            owned.Add(ripples);
            ripples.MarkDynamic();
            rest = ripples.vertices;
            moving = new Vector3[rest.Length];
        }
        Vector3[] rest, moving;

        // 一次更新所有水光，使用游戏时间以便随选卡与暂停一起冻结。
        void Update()
        {
            if (!ripples || Time.timeScale == 0) return;
            float time = Time.time * 2.1f;
            for (int i=0; i<rest.Length; i+=4)
            {
                var center = (rest[i]+rest[i+2])*.5f;
                var drift = (rest[i+2]-rest[i])*(.39f*Mathf.Sin(time+i));
                float scale = .59f+.4f*Mathf.Cos(time+i);
                for (int j=i; j<i+4; j++)
                    moving[j] = center+drift+(rest[j]-center)*scale;
            }
            ripples.vertices = moving;
        }

        static void AttachRockColliders(Transform world, List<Vector4> rocks)
        {
            if (rocks == null || rocks.Count == 0) return;
            var root = new GameObject("NaturalObstacles");
            root.layer = WorldGeometry.SolidLayer;
            root.transform.SetParent(world, false);
            for (int i = 0; i < rocks.Count; i++)
            {
                var data = rocks[i];
                var obstacle = new GameObject("RockCollider_" + i);
                obstacle.layer = WorldGeometry.SolidLayer;
                obstacle.transform.SetParent(root.transform, false);
                obstacle.transform.localPosition = new Vector3(data.x, data.y * .5f, data.z);
                var box = obstacle.AddComponent<BoxCollider>();
                float radius = data.w;
                box.size = new Vector3(radius * 1.55f, Mathf.Max(.34f, data.y), radius * 1.55f);
            }
        }

        public static void Build(GameObject ground, LevelConfig level)
        {
            int biome = level.LevelId == "L3" ? 2 : level.LevelId == "L2" ? 1 : 0;
            if (!Surfaces[biome])
                Surfaces[biome] = ForgePalette.Create("Landscape " + level.LevelId, Swatches[biome], .035f, .14f, biome == 2 ? 31 : -1, .63f);

            var owner = ground.AddComponent<Landscape>();
            var world = ground.transform.parent;
            var surface = Surfaces[biome];
            var layer = new Layer(level, biome, Swatches[biome].Length);
            layer.Ground();
            owner.Attach(ground, layer.Bake("Faceted turf"), surface);
            layer.Road();
            owner.Attach(EmberForge.Root(world, "Path", Vector3.zero).gameObject, layer.Bake("Paving"), surface);
            var grove = EmberForge.Root(world, "Hearthwood", Vector3.zero);
            layer.Meadow(grove);
            if (level.LevelId == "L1") layer.Verge();
            if (level.LevelId == "L2") layer.Snowdrifts();
            if (level.LevelId == "L3") layer.Basalt();
            owner.Attach(EmberForge.Root(grove, "Understory", Vector3.zero).gameObject, layer.Bake("Understory"), surface);
            if (level.LevelId == "L1")
            {
                layer.Creek();
                owner.Attach(EmberForge.Root(world, "Shallow creek", Vector3.zero).gameObject, layer.Bake("Ford"), surface);
                owner.ripples = layer.Ripples();
                owner.ripples.MarkDynamic();
                owner.rest = owner.ripples.vertices;
                owner.moving = new Vector3[owner.rest.Length];
                owner.Attach(EmberForge.Root(world, "Ripples", Vector3.zero).gameObject, owner.ripples, surface);
                owner.water = world.Find("Ripples").GetComponent<MeshFilter>();
            }
            else owner.enabled = false;
            AttachRockColliders(world, layer.RockObstacles);
        }

        void Attach(GameObject go, Mesh mesh, Material surface)
        {
            owned.Add(mesh);
            if (!go.TryGetComponent<MeshFilter>(out var filter)) filter = go.AddComponent<MeshFilter>();
            if (!go.TryGetComponent<MeshRenderer>(out var renderer)) renderer = go.AddComponent<MeshRenderer>();
            filter.sharedMesh = mesh;
            renderer.sharedMaterial = surface;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        void OnDestroy() => ReleaseMeshes();

        public void ReleaseMeshes()
        {
            foreach (var mesh in owned) if (mesh) VisualBuilder.SafeDestroy(mesh);
            owned.Clear();
        }

        sealed class Layer
        {
            readonly LevelConfig level;
            readonly Vector3[] path;
            readonly int biome;
            readonly float step;
            readonly System.Random random;
            readonly List<Vector3> vertices = new List<Vector3>(42000);
            readonly List<Vector2> uv = new List<Vector2>(42000);
            readonly List<int> indices = new List<int>(55000);
            readonly Vector3[] lower = new Vector3[8], upper = new Vector3[8];
            public readonly List<Vector4> RockObstacles = new List<Vector4>(40);
            static readonly Vector3 Up = Vector3.up;
            const float HalfWidth = 1.2f, Bed = .009f, Surface = .03f;

            public Layer(LevelConfig level, int biome, int count)
            {
                this.level = level;
                path = level.PathPoints;
                this.biome = biome;
                step = 1f / count;
                random = new System.Random(4627 + biome);
            }

            float Next() => (float)random.NextDouble();
            static Vector3 Radial(float a) => new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));

            public Mesh Bake(string name)
            {
                var mesh = new Mesh { name = name };
                if (vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateNormals();
                vertices.Clear();
                uv.Clear();
                indices.Clear();
                return mesh;
            }

            void Vertex(Vector3 p, int color)
            {
                vertices.Add(p);
                uv.Add(new Vector2((color + .5f) * step, .5f));
            }

            void Face(int a, int b, int c)
            {
                indices.Add(a);
                indices.Add(b);
                indices.Add(c);
            }

            void Tri(Vector3 a, Vector3 b, Vector3 c, int color)
            {
                int n = vertices.Count;
                Vertex(a, color); Vertex(b, color); Vertex(c, color);
                Face(n, n+1, n+2);
            }

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int color)
            {
                int n = vertices.Count;
                Vertex(a, color); Vertex(b, color); Vertex(c, color); Vertex(d, color);
                Face(n, n+1, n+2); Face(n, n+2, n+3);
            }

            void Cap(int count, int color)
            {
                int n = vertices.Count;
                for (int i = 0; i < count; ++i) Vertex(upper[i], color);
                for (int i = 2; i < count; ++i) Face(n, n+i-1, n+i);
            }

            // 原 Ground 仍为单位方盒，缩放和 BoxCollider 原封不动。局部 +0.5 正好对应世界 y=0。
            public void Ground()
            {
                int count = Mathf.CeilToInt(level.GroundSize / 1.6f);
                var grid = new Vector3[count+1, count+1];
                float Jitter(int i) => (i == 0 || i == count ? i : i + (Next() - .5f) * .42f) / count - .5f;
                for (int z = 0; z <= count; ++z)
                    for (int x = 0; x <= count; ++x)
                        grid[x,z] = new Vector3(Jitter(x), .5f, Jitter(z));
                for (int z = 0; z < count; ++z)
                for (int x = 0; x < count; ++x)
                {
                    var a = grid[x,z]; var b = grid[x,z+1]; var c = grid[x+1,z+1]; var d = grid[x+1,z];
                    float edge = Mathf.Max(Mathf.Abs(a.x), Mathf.Abs(a.z));
                    float value = 3.9f + 1.2f * Mathf.Cos(x*.71f + z*.27f) + .85f * Mathf.Sin(z*.92f - x*.44f)
                        + .7f * Mathf.Sin(x*1.52f + z*1.21f) - Mathf.Max(0, edge-.32f)*12f;
                    int Tint() => Mathf.Clamp(Mathf.RoundToInt(value + (Next()-.5f)*1.7f), 0, 7);
                    if (Next() < .5f) { Tri(a,b,c,Tint()); Tri(a,c,d,Tint()); }
                    else { Tri(a,b,d,Tint()); Tri(b,c,d,Tint()); }
                }
                upper[0] = grid[0,0]; upper[1] = grid[0,count];
                upper[2] = grid[count,count]; upper[3] = grid[count,0];
                for (int i = 0; i < 4; ++i)
                {
                    var a = upper[i]; var b = upper[(i+1)%4];
                    Quad(a-Up,b-Up,b,a,8);
                }
                Quad(upper[3]-Up,upper[2]-Up,upper[1]-Up,upper[0]-Up,8);
            }

            // 直段只铺到弯头外缘，转角单独砌方形石组，避免两条道路在拐角共面相叠。
            public void Road()
            {
                for (int j = 1; j < path.Length; ++j)
                {
                    var delta = path[j] - path[j-1];
                    var f = delta.normalized;
                    var r = Vector3.Cross(Up, f);
                    float start = j == 1 ? 0 : HalfWidth;
                    float length = delta.magnitude - start - (j == path.Length-1 ? 0 : HalfWidth);
                    var a = path[j-1] + f * start;
                    if (length > .01f)
                    {
                        if (biome == 2)
                        {
                            // 每段独立排布朝向，转角仍使用原有指向下一段的金色石板。
                            int runes = Mathf.FloorToInt(length/4);
                            for (int k=0; k<runes; ++k)
                            {
                                var p = a+f*(length*(k+.5f)/runes)+Up*(Surface+.005f);
                                var l = p-r*.23f;
                                var e = p+r*.23f;
                                var tip = p+f*.22f;
                                Quad(l-f*.1f,l,tip,tip-f*.1f,33);
                                Quad(tip-f*.1f,tip,e,e-f*.1f,33);
                                Quad(p-f*.31f,p-f*.19f-r*.075f,p-f*.07f,p-f*.19f+r*.075f,33);
                            }
                        }
                        Bedding(a + f*(length*.5f), r, f, length, true, true, j == 1, j == path.Length-1);
                        for (int row = -1; row <= 1; ++row)
                            Course(a + r*(row*2f/3), r, f, length, 2f/3, false, row == 0);
                        for (int s = -1; s <= 1; s += 2)
                            Course(a + r*(s*1.1f), r, f, length, .2f, true, false);
                    }
                    if (j < path.Length-1) Bend(path[j], f, (path[j+1]-path[j]).normalized);
                }
            }

            void Bedding(Vector3 center, Vector3 right, Vector3 forward, float length,
                bool left, bool rightEdge, bool start, bool end)
            {
                var c = center + Up*Bed;
                var r = right * HalfWidth;
                var f = forward * (length*.5f);
                Quad(c-r-f,c-r+f,c+r+f,c+r-f,9);
                void Edge(Vector3 a, Vector3 b) => Quad(a-Up*Bed,b-Up*Bed,b,a,9);
                if (left) Edge(c-r-f,c-r+f);
                if (rightEdge) Edge(c+r+f,c+r-f);
                if (start) Edge(c+r-f,c-r-f);
                if (end) Edge(c-r+f,c+r+f);
            }

            void Course(Vector3 start, Vector3 r, Vector3 f, float length, float width, bool curb, bool stagger)
            {
                int count = Mathf.Max(1, Mathf.RoundToInt(length / (curb ? .91f : 1.17f)));
                float spacing = length / count;
                float last = 0;
                for (int i = 0; i < count + (stagger ? 1 : 0); ++i)
                {
                    float end = i == count - (stagger ? 0 : 1)
                        ? length : spacing * (i + (stagger ? .5f : 1) + (Next()-.5f)*.16f);
                    int tint = curb ? (i%5 == 0 ? 17 : 15 + random.Next(2)) : 10 + random.Next(5);
                    Slab(start + f*((last+end)*.5f),r,f,width,end-last,tint,curb);
                    last = end;
                }
            }

            void Bend(Vector3 p, Vector3 incoming, Vector3 f)
            {
                var r = Vector3.Cross(Up, f);
                float turn = Vector3.Dot(incoming, r) > 0 ? 1 : -1;
                Bedding(p,r,f,2*HalfWidth,turn<0,turn>0,true,false);
                Course(p-f*1.1f-r*HalfWidth,-f,r,2*HalfWidth,.2f,true,false);
                Course(p+r*(1.1f*turn)-f,r,f,2.2f,.2f,true,false);
                for (int x = -1; x <= 1; ++x)
                for (int z = -1; z <= 1; ++z)
                {
                    float width = x == 0 ? .88f : x == turn ? .56f : .76f;
                    float length = z == 0 ? .88f : z < 0 ? .56f : .76f;
                    var c = p + r*(x*(.44f+width*.5f)) + f*(z*(.44f+length*.5f));
                    bool keystone = x == 0 && z == 0;
                    Slab(c,r,f,width,length,keystone ? 19 : 10+random.Next(5),false,keystone);
                }
            }

            static void Rim(Vector3[] v, Vector3 c, Vector3 x, Vector3 z, Vector3 dx, Vector3 dz)
            {
                v[0] = c-x-z+dz; v[1] = c-x+z-dz; v[2] = c-x+z+dx; v[3] = c+x+z-dx;
                v[4] = c+x+z-dz; v[5] = c+x-z+dz; v[6] = c+x-z-dx; v[7] = c-x-z+dx;
            }

            void Slab(Vector3 c, Vector3 r, Vector3 f, float width, float length, int color, bool curb,
                bool keystone = false)
            {
                float x = width*.5f-.008f, z = length*.5f-.008f;
                float cut = curb ? .024f : .035f+Next()*.045f;
                float bevel = curb ? .019f : .016f;
                var top = c + Up*(curb ? .05f : Surface);
                Rim(lower,c+Up*Bed,r*x,f*z,r*cut,f*cut);
                x -= bevel; z -= bevel; cut *= .8f;
                Rim(upper,top,r*x,f*z,r*cut,f*cut);
                for (int i = 0; i < 8; ++i)
                {
                    int j = (i+1)%8;
                    Quad(lower[i],lower[j],upper[j],upper[i],color);
                }
                if (!keystone) { Cap(8,color); return; }

                // 金色嵌条直接分割石板顶面，指向敌人的下一段行进方向。
                Quad(upper[0],upper[1],upper[2],upper[7],color);
                Quad(upper[3],upper[4],upper[5],upper[6],color);
                var a = top + f*.24f;
                var b = a - f*.18f;
                var l = top - r*(x-cut) - f*.02f;
                var e = top + r*(x-cut) - f*.02f;
                Quad(l,upper[2],top+f*z,a,color);
                Quad(a,top+f*z,upper[3],e,color);
                Quad(l-f*.18f,l,a,b,18);
                Quad(b,a,e,e-f*.18f,18);
                Quad(upper[7],l-f*.18f,b,top-f*z,color);
                Quad(top-f*z,b,e-f*.18f,upper[6],color);
            }

            bool NearLane(Vector3 p, float radius, bool square)
            {
                for (int i = 1; i < path.Length; ++i)
                {
                    var v = path[i] - path[i-1];
                    if (v.sqrMagnitude < .0001f) continue;
                    var d = p - path[i-1];
                    var offset = d - v*Mathf.Clamp01(Vector3.Dot(d,v)/v.sqrMagnitude);
                    if (square ? Mathf.Max(Mathf.Abs(offset.x),Mathf.Abs(offset.z)) <= radius
                               : offset.sqrMagnitude <= radius*radius) return true;
                }
                return false;
            }

            bool Vacant(Vector3 p, float margin)
            {
                if (Mathf.Max(Mathf.Abs(p.x),Mathf.Abs(p.z)) + margin >= level.GroundSize*.5f ||
                    NearLane(p, HalfWidth+.035f+margin, true)) return false;
                bool Near(Vector3 q, float radius) => (p-q).sqrMagnitude < (radius+margin)*(radius+margin);
                if (Near(level.BasePosition,1.9f) || Near(level.HeroSpawnPosition,1.06f)) return false;
                foreach (var slot in level.BuildSlots) if (Near(slot,1.1f)) return false;
                return path.Length < 4 || !(Near(path[1]+new Vector3(2.6f,0,2.6f),.65f)
                    || Near(path[2]+Vector3.right*3,.74f) || Near(path[3]+Vector3.forward*3,.78f));
            }

            public void Basalt()
            {
                // 低矮六角岩床叠在主地表上，暴露的细裂隙避开道路和拾取区。
                for (int i=0; i<320; i++)
                {
                    var c = new Vector3(Next()*36-18,0,Next()*36-18);
                    if (Frontier.InCaldera(c,1) || !Vacant(c,1)) continue;
                    float radius = .27f+Next()*.24f;
                    for (int k=0; k<4; k++)
                    {
                        var p = k==0 ? c : c+Radial(k*Mathf.PI/3)*radius*1.73f;
                        float h = .035f+Next()*.085f;
                        for (int j=0; j<6; j++)
                        {
                            var ray = Radial((j+.5f)*Mathf.PI/3)*radius;
                            lower[j] = p+ray;
                            upper[j] = p+ray*.91f+Up*h;
                        }
                        for (int j=0; j<6; j++)
                        {
                            int n = (j+1)%6;
                            Quad(lower[j],lower[n],upper[n],upper[j],20+j%2);
                        }
                        Cap(6,21+random.Next(3));
                    }
                    var start = c+Up*.012f;
                    var dir = Radial(Next()*Mathf.PI*2);
                    var side = Vector3.Cross(Up,dir);
                    for (int k=0; k<8; k++)
                    {
                        var end = start+dir*.32f+side*(Next()-.5f)*.44f;
                        if (!Vacant(end,.14f) || Frontier.InCaldera(end,.14f)) break;
                        var w = side*(.065f-k*.007f);
                        Quad(start-w,end-w,end+w,start+w,31);
                        Tri(start+Up*.004f-w*.41f,end+Up*.004f,start+Up*.004f+w*.41f,32);
                        start = end;
                    }
                }
            }

            public void Snowdrifts()
            {
                // 贴着路缘起伏，留出塔位和转角，仍使用草甸网格。
                for (int i=1; i<path.Length; i++)
                {
                    var delta = path[i]-path[i-1];
                    var f = delta.normalized;
                    for (int side=-1; side<=1; side+=2)
                    {
                        var r = Vector3.Cross(Up,f)*side;
                        for (float t=1.8f; t<delta.magnitude-1.8f; t+=1.2f+Next()*.82f)
                        {
                            var c = path[i-1]+f*t+r*HalfWidth;
                            float h = .075f+Next()*.09f;
                            var tip = c+r*(.08f+Next()*.1f)+Up*h;
                            var spread = .65f+Next()*.35f;
                            for (int j=0; j<8; j++)
                            {
                                var d = Radial(j*Mathf.PI*.25f);
                                lower[j] = c+f*(d.z*spread)+r*(.15f+d.x*(.24f+Next()*.07f))-Up*.012f;
                                upper[j] = Vector3.Lerp(lower[j],tip,.5f)+Up*(h*.27f);
                            }
                            for (int j=0; j<8; j++)
                            {
                                int k = (j+side+8)%8;
                                Quad(lower[j],lower[k],upper[k],upper[j],3+random.Next(3));
                                Tri(upper[j],upper[k],tip,6+random.Next(2));
                            }
                        }
                    }
                }
            }

            public void Meadow(Transform grove)
            {
                // 原场景在路肩和草甸共用种子。保留它的取样顺序，使遮挡物逐棵留在原位。
                var layout = new System.Random(177);
                float Sample() => (float)layout.NextDouble();
                for (int j = 1; j < path.Length; ++j)
                {
                    int count = Mathf.CeilToInt((path[j]-path[j-1]).magnitude/.9f);
                    for (int i = 0; i < count; ++i) { Sample(); Sample(); }
                }
                for (int i = 0; i < 330; ++i)
                {
                    var p = new Vector3((Sample()-.5f)*37,0,(Sample()-.5f)*36);
                    if (NearLane(p,2.4f,false)) continue;
                    bool skip = false;
                    foreach (var s in level.BuildSlots) if ((s-p).sqrMagnitude < 3) skip = true;
                    if (skip || Vector3.Distance(level.HeroSpawnPosition,p) < 2 ||
                        Vector3.Distance(level.BasePosition,p) < 3) continue;
                    float radius = .24f + Sample()*.73f;
                    var dir = Radial(Sample()*Mathf.PI*2);
                    if (i%4 == 0 && !NearLane(p,4,false))
                    {
                        if (biome != 1 || !Frontier.InWinterCourt(p, radius*1.2f))
                            Frontier.Tree(grove, p, radius*3.67f, biome, Mathf.Max(Mathf.Abs(p.x),Mathf.Abs(p.z)) < level.GroundSize*.5f);
                    }
                    else if (i%3 == 0)
                    {
                        if (Vacant(p,radius)) Scree(p,dir,radius);
                    }
                    else
                    {
                        float size = .55f + (Sample()+Sample()+Sample())*.155f;
                        if (Vacant(p,.5f)) Tuft(p,dir,size);
                    }
                }

                // 次生植被独立取样。每簇只占半米，在折角、塔盘和交互物周围留出空地。
                float half = level.GroundSize*.5f;
                for (float x = -half; x < half; x += 1.48f)
                for (float z = -half; z < half; z += 1.48f)
                {
                    if (Next() < .32f) continue;
                    var c = new Vector3(x+Next()*1.48f,0,z+Next()*1.48f);
                    if (!Vacant(c,.42f)) continue;
                    var dir = Radial(Next()*Mathf.PI*2);
                    if (Next() < .19f) Scree(c,dir,.19f+Next()*.2f);
                    else Tuft(c,dir,.46f+Next()*.38f);
                }
            }

            static readonly Vector2[] bends = {
                new Vector2(6,-24), new Vector2(6,-20), new Vector2(6.55f,-15.5f),
                new Vector2(5.65f,-11.5f), new Vector2(6.65f,-7.1f), new Vector2(8.7f,-4.8f),
                new Vector2(12.8f,-4.35f), new Vector2(16,-3.45f), new Vector2(20,-4), new Vector2(24,-4)
            };

            // 只移开装饰草花。保留原有随机取样顺序和树石碰撞布局。
            static Vector3 OutsideFord(Vector3 position)
            {
                var point = new Vector2(position.x,position.z);
                for (int i=1; i<bends.Length-2; i++)
                {
                    var delta = bends[i+1]-bends[i];
                    var offset = point-bends[i];
                    var nearest = bends[i]+delta*Mathf.Clamp01(Vector2.Dot(offset,delta)/delta.sqrMagnitude);
                    var gap = point-nearest;
                    if (gap.sqrMagnitude < 1.6f*1.6f)
                        point = nearest+(gap.sqrMagnitude<.001f ? Vector2.right : gap.normalized)*1.67f;
                }
                return new Vector3(point.x,position.y,point.y);
            }

            readonly List<Vector3> highlights = new List<Vector3>();

            public Mesh Ripples()
            {
                for (int i=0; i<highlights.Count; i+=4)
                    Quad(highlights[i],highlights[i+1],highlights[i+2],highlights[i+3],i%20 == 0 ? 36 : 35);
                return Bake("Water glints");
            }

            // 浅滩由原有地面支撑，水面略高于地表，避免共面闪烁。
            public void Creek()
            {
                var previous = new Vector3[9];
                var row = new Vector3[9];
                for (int segment = 1; segment < bends.Length-2; segment++)
                {
                    var a = bends[segment];
                    var b = bends[segment+1];
                    var m = (b-bends[segment-1])*.5f;
                    var n = (bends[segment+2]-a)*.5f;
                    var u = 3*(b-a)-2*m-n;
                    var v = 2*(a-b)+m+n;
                    for (int k = segment == 1 ? 0 : 1; k <= 6; ++k)
                    {
                        float t = k/6f;
                        var p = a+t*(m+t*(u+t*v));
                        var d = m+t*(2*u+3*t*v);
                        var f = new Vector3(d.x,0,d.y).normalized;
                        var r = Vector3.Cross(Up,f);
                        var c = new Vector3(p.x,.022f,p.y);
                        float width = 1.03f+.17f*Mathf.Sin((segment+t)*2.6f);
                        row[4] = c+r*(Next()-.5f)*.35f;
                        for (int side = -1; side <= 1; side += 2)
                        {
                            var across = r*side;
                            var edge = c+across*(width+Next()*.19f);
                            row[4+side] = c+across*(width*.53f);
                            row[4+2*side] = edge;
                            row[4+3*side] = edge+across*(.12f+Next()*.12f)+Up*(.025f+Next()*.055f);
                            row[4+4*side] = edge+across*(.32f+Next()*.26f)-Up*.035f;
                            if (Next()<.43f) Scree(edge+across*.14f-Up*.022f,f,.26f+Next()*.27f);
                            if (Next()<.32f)
                            {
                                for (int i=0; i<9; i++)
                                {
                                    var dir = Radial(i*2.4f);
                                    var foot = edge+dir*.13f-Up*.02f;
                                    Blade(foot,foot+dir*.12f+Up*(.23f+Next()*.44f),dir,.034f,25+i%2);
                                }
                                var stalk = edge+Up*.59f;
                                Blade(edge,stalk,f,.019f,26);
                                Blade(stalk-Up*.11f,stalk+Up*.09f,f,.041f,16);
                            }
                        }
                        if (k>0)
                        {
                            for (int j=0; j<8; j++)
                            {
                                int band = Mathf.Min(j,7-j);
                                int color = band==0 ? 38 : band==1 ? 37 : band==2 ? 33 : 31;
                                Tri(previous[j],row[j],row[j+1],color+random.Next(2));
                                Tri(previous[j],row[j+1],previous[j+1],color+random.Next(2));
                            }
                            var glint = c+r*((Next()-.5f)*width*1.48f)+Up*.008f;
                            var span = f*(.09f+Next()*.26f);
                            var lip = r*(.014f+Next()*.022f);
                            highlights.Add(glint-span);
                            highlights.Add(glint-lip);
                            highlights.Add(glint+span);
                            highlights.Add(glint+lip);
                        }
                        var temp = previous;
                        previous = row;
                        row = temp;
                    }
                }
            }

            // 复用地表网格，在路肩添上被踩实的泥土、碎砾及间断草簇。
            public void Verge()
            {
                for (int i=1; i<path.Length; ++i)
                {
                    var delta = path[i]-path[i-1];
                    var f = delta.normalized;
                    for (int side=-1; side<=1; side+=2)
                    {
                        var r = Vector3.Cross(Up,f)*side;
                        for (float t=1.55f; t<delta.magnitude-1.45f; t+=.63f)
                        {
                            var edge = path[i-1]+f*t+r*HalfWidth;
                            var tip = edge+r*(.12f+Next()*.23f);
                            var y = Up*.008f;
                            Tri(edge+y-f*(side*.32f), edge+y+f*(side*.32f), tip+y, 38+random.Next(2));
                            if (Next()<.55f) Scree(edge+r*.1f,f,.12f+Next()*.15f);
                            else Tuft(edge+r*.105f,f,.48f+Next()*.41f);
                        }
                    }
                }
            }


            void Scree(Vector3 c, Vector3 dir, float size)
            {
                Rock(c-dir*(size*.17f),size*.52f);
                Rock(c+dir*(size*.40f),size*.31f);
                Rock(c+Vector3.Cross(Up,dir)*(size*.51f),size*.16f);
            }

            void Rock(Vector3 c, float radius)
            {
                bool skip = biome == 1 && Frontier.InWinterCourt(c,radius) || biome == 2 && Frontier.InCaldera(c,radius);
                float phase = Next()*Mathf.PI*2;
                float height = radius*(.42f+Next()*.18f);
                for (int i = 0; i < 5; ++i)
                {
                    var d = Radial(phase+i*Mathf.PI*.4f)*(radius*(.86f+Next()*.14f));
                    lower[i] = c+d;
                    upper[i] = c+d*.56f+Up*(height+d.x*.12f);
                }
                for (int i = 0; i < 5; ++i)
                {
                    int j = (i+1)%5;
                    int color = 20 + random.Next(3);
                    if (!skip) Quad(lower[i],lower[j],upper[j],upper[i],color);
                }
                int cap = random.Next(2);
                if (skip) return;
                Cap(5,(biome == 1 ? 6 : 22)+cap);
                if (radius >= .30f)
                    RockObstacles.Add(new Vector4(c.x, Mathf.Max(.34f, height), c.z, radius));
            }

            void Tuft(Vector3 c, Vector3 dir, float size)
            {
                // 仍取完本簇随机数，后面的石块和碰撞位置不变。
                bool skip = biome == 1 && Frontier.InWinterCourt(c,size*.36f) || biome == 2 && Frontier.InCaldera(c,size*.36f);
                float phase = Next()*Mathf.PI*2;
                if (level.LevelId == "L1") c = OutsideFord(c);
                bool flowers = Next() < .18f;
                int tint = Next() < .55f ? 24 : 25;
                for (int i = 0; i < 6; ++i)
                {
                    var d = Radial(phase+i*2.4f);
                    var root = c + d*(size*(.04f+Next()*.09f));
                    var tip = root + d*(size*(.06f+Next()*.14f)) + Up*(size*(.13f+Next()*.18f));
                    if (!skip) Blade(root,tip,d,size*.047f,tint+(i%2));
                }
                if (!flowers || skip || biome == 2) return;
                Bud(c,dir,size,28);
                Bud(c+dir*(size*.16f),-dir,size*.77f,29);
            }

            void Blade(Vector3 root, Vector3 tip, Vector3 dir, float width, int color)
            {
                var side = Vector3.Cross(Up,dir)*width;
                var a = root-side;
                var b = root+dir*(width*.7f);
                var c = root+side;
                Tri(a,b,tip,color);
                Tri(b,c,tip,color);
                Tri(c,a,tip,color+1);
            }

            void Bud(Vector3 c, Vector3 dir, float size, int tint)
            {
                var heart = c - dir*(size*.04f) + Up*(.326f*size);
                Blade(c,heart,dir,size*.026f,25);
                for (int i = 0; i < 5; ++i)
                {
                    var d = Radial(i*Mathf.PI*.4f);
                    var side = Vector3.Cross(Up,d)*(.025f*size);
                    var mid = heart + d*(size*.043f) + Up*(size*.023f);
                    Quad(heart,mid-side,heart+d*(size*.079f)+Up*(size*.04f),mid+side,tint);
                    upper[i] = heart + d*(size*.031f) + Up*(size*.017f);
                }
                Cap(5,30);
            }
        }
    }
}
