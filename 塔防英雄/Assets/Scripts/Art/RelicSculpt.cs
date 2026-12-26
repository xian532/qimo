using System.Collections.Generic;
using UnityEngine;

namespace Game.Art
{
    // 同一色板、四份固定网格。水晶亮起时只切换网格，保留相机已经缓存的渲染器。
    public static class RelicSculpt
    {
        enum Piece { Shard, Drum, Crystal, LitCrystal }
        const int Ink=0, Iron=1, Slate=2, Steel=3, Stone=4, Marble=5, Bronze=6, Gold=7,
            Satin=8, Garnet=9, Ocean=10, Lagoon=11, Aqua=12, Honey=13, Amber=14,
            Spark=15, Mint=16, Ice=17, White=18;
        static readonly int[] Colors = {
            0x172034,0x303D54,0x4B5A72,0x8291A8,0x78727A,0x9B8D82,0x974F2B,0xF3A340,
            0xFFDA82,0x8C3527,0x11506B,0x0A8898,0x27B8BD,0xFF8C1D,0xFFC43A,
            0xFFF3A7,0x48FFD7,0x8CF4FF,0xE1FFFB
        };
        static readonly Mesh[] Models = new Mesh[4];
        static Material finish;

        public static void Shard(Transform parent)
        {
            var shard = new GameObject("ShardVisual");
            shard.transform.SetParent(parent,false);
            Attach(shard,Piece.Shard);
        }

        // 保留原 Cylinder 的 MeshFilter、MeshRenderer 和 CapsuleCollider。
        public static void Drum(GameObject cylinder) => Attach(cylinder,Piece.Drum);
        public static void Crystal(GameObject root) => Attach(root,Piece.Crystal);

        public static void SetResonance(GameObject crystal,bool active)
        {
            if (crystal.TryGetComponent<MeshFilter>(out var filter))
                filter.sharedMesh = Model(active ? Piece.LitCrystal : Piece.Crystal);
        }

        static void Attach(GameObject go,Piece piece)
        {
            if (!finish) finish = ForgePalette.Create("Relic inlay",Colors,.22f,.32f,Honey,.8f);
            if (!go.TryGetComponent<MeshFilter>(out var filter)) filter = go.AddComponent<MeshFilter>();
            if (!go.TryGetComponent<MeshRenderer>(out var renderer)) renderer = go.AddComponent<MeshRenderer>();
            filter.sharedMesh = Model(piece);
            renderer.sharedMaterial = finish;
        }

        static Mesh Model(Piece piece)
        {
            int id = (int)piece;
            if (Models[id]) return Models[id];
            var shape = new Chisel();
            switch (piece)
            {
                case Piece.Shard: shape.Shard(); break;
                case Piece.Drum: shape.Drum(); break;
                default: shape.Crystal(piece == Piece.LitCrystal); break;
            }
            var mesh = shape.Bake("Relic " + piece);
            if (piece == Piece.Crystal || piece == Piece.LitCrystal)
                mesh.bounds = new Bounds(Vector3.up*.86f,new Vector3(1.48f,1.72f,1.48f));
            Models[id] = mesh;
            return mesh;
        }

        sealed class Chisel
        {
            readonly List<Vector3> v = new List<Vector3>(2048);
            readonly List<Vector2> uv = new List<Vector2>(2048);
            readonly List<int> tri = new List<int>(3072);
            static readonly Vector3 Y = Vector3.up;
            static Vector3 Polar(float angle)
            {
                float a = angle*Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
            }

            public Mesh Bake(string name)
            {
                var mesh = new Mesh { name=name };
                mesh.SetVertices(v);
                mesh.SetUVs(0,uv);
                mesh.SetTriangles(tri,0);
                mesh.RecalculateNormals();
                return mesh;
            }

            void Face(int color,Vector3 a,Vector3 b,Vector3 c)
            {
                int i = v.Count;
                var ink = new Vector2((color+.5f)/Colors.Length,.5f);
                v.Add(a); v.Add(b); v.Add(c);
                uv.Add(ink); uv.Add(ink); uv.Add(ink);
                tri.Add(i); tri.Add(i+1); tri.Add(i+2);
            }

            void Quad(int color,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                int i = v.Count;
                Face(color,a,b,c);
                v.Add(d); uv.Add(uv[i]);
                tri.Add(i); tri.Add(i+2); tri.Add(i+3);
            }

            // 逐层车削，径向收拢时形成顶盖。相邻层只共用边，避免重合的封口面。
            void Turn(int paint,float y0,float r0,float y1,float r1,int n=12,int alternate=-1)
            {
                for (int i=0; i<n; ++i)
                {
                    var a = Polar((i-.5f)*360/n);
                    var b = Polar((i+.5f)*360/n);
                    int color = alternate >= 0 && i%2 != 0 ? alternate : paint;
                    if (r0 == 0) Face(color,Y*y0,Y*y1+b*r1,Y*y1+a*r1);
                    else if (r1 == 0) Face(color,Y*y0+a*r0,Y*y0+b*r0,Y*y1);
                    else Quad(color,Y*y0+a*r0,Y*y0+b*r0,Y*y1+b*r1,Y*y1+a*r1);
                }
            }

            // 菱形镶钉。x 和 y 是半对角线，tip 沿外法线伸出。
            void Stud(int paint,Vector3 c,Vector3 x,Vector3 y,Vector3 tip)
            {
                Face(paint,c-x,c-y,c+tip);
                Face(paint,c-y,c+x,c+tip);
                Face(paint,c+x,c+y,c+tip);
                Face(paint,c+y,c-x,c+tip);
            }

            // 四棱金属支爪，梁尾与梁尖可以各自收窄。
            void Claw(int color,Vector3 a,Vector3 b,Vector3 tangent,float baseWidth,float tipWidth,float depth)
            {
                var u = tangent*baseWidth;
                var w = tangent*tipWidth;
                var n = Vector3.Cross(tangent,b-a).normalized*depth;
                Quad(color,a-u+n,a+u+n,b+w+n,b-w+n);
                Quad(color,a+u-n,a-u-n,b-w-n,b+w-n);
                Quad(color,a+u+n,a+u-n,b+w-n,b+w+n);
                Quad(color,a-u-n,a-u+n,b-w+n,b-w-n);
                Quad(color,a+u+n,a-u+n,a-u-n,a+u-n);
                Quad(color,b-w+n,b+w+n,b+w-n,b-w-n);
            }

            public void Shard()
            {
                // 中央琥珀的亮面与背光面交替，四枚小晶片围成开放的金冠。
                Turn(Honey,-.31f,0,.02f,.228f,6,Bronze);
                Turn(Amber,.02f,.228f,.21f,.172f,6,Honey);
                Turn(Spark,.21f,.172f,.49f,0,6,Amber);
                Turn(Bronze,-.235f,.065f,-.17f,.128f,6);
                Turn(Gold,-.17f,.128f,-.123f,.137f,6);
                Turn(Satin,-.123f,.137f,-.12f,.118f,6);
                for (int i=0; i<4; ++i)
                {
                    var d = Polar(90*i+45);
                    var t = Polar(90*i+135);
                    var joint = d*.304f+Y*.024f;
                    Claw(Gold,d*.104f-Y*.174f,joint,t,.052f,.037f,.031f);
                    Claw(Satin,joint-Y*.014f,d*.352f+Y*.155f,t,.043f,.009f,.022f);
                    var mote = d*.339f+Y*.265f;
                    Stud(Amber,mote,t*.041f,Y*.078f,d*.042f);
                    Stud(Spark,mote,-t*.041f,Y*.078f,-d*.042f);
                }
            }

            public void Drum()
            {
                // 单位圆柱局部范围 y=[-1,1]，r=0.5。石芯、金属箍和顶面八芒罗盘同属一个网格。
                Turn(Ink,-1,0,-1,.43f);
                Turn(Iron,-1,.43f,-.934f,.497f);
                Turn(Gold,-.934f,.497f,-.887f,.497f);
                Turn(Ink,-.887f,.497f,-.762f,.498f);
                Turn(Slate,-.762f,.498f,-.71f,.46f);
                Turn(Stone,-.71f,.46f,-.252f,.46f,12,Marble);
                Turn(Bronze,-.252f,.46f,-.212f,.496f);
                Turn(Gold,-.212f,.496f,-.166f,.496f);
                Turn(Iron,-.166f,.496f,.166f,.496f);
                Turn(Gold,.166f,.496f,.212f,.496f);
                Turn(Bronze,.212f,.496f,.252f,.46f);
                Turn(Stone,.252f,.46f,.71f,.46f,12,Marble);
                Turn(Slate,.71f,.46f,.762f,.498f);
                Turn(Ink,.762f,.498f,.887f,.497f);
                Turn(Gold,.887f,.497f,.934f,.497f);
                Turn(Slate,.934f,.497f,.973f,.455f);
                Turn(Steel,.973f,.455f,.973f,.412f);
                Turn(Gold,.973f,.412f,.95f,.385f);
                Turn(Ink,.95f,.385f,.95f,.155f);
                Turn(Gold,.95f,.155f,.984f,.134f);
                Turn(Garnet,.984f,.134f,1,0,12,Bronze);
                for (int i=0; i<12; ++i)
                {
                    var d = Polar(30*i);
                    var t = Polar(30*i+90);
                    for (int side=-1; side<=1; side+=2)
                    {
                        Stud(Steel,d*.482f+Y*(.825f*side),t*.042f,Y*.045f,d*.016f);
                        if (i%2 == 0)
                        {
                            var c = d*.444f+Y*(side*.48f);
                            Stud(Iron,c,t*.096f,Y*.221f,d*.04f);
                            Stud(Gold,c+d*.02f,t*.044f,Y*.105f,d*.03f);
                        }
                    }
                    if (i%3 == 0)
                    {
                        Stud(Gold,d*.48f,t*.11f,Y*.14f,d*.015f);
                        Stud(Garnet,d*.486f,t*.048f,Y*.078f,d*.013f);
                    }
                    else
                    {
                        float sign = i%3 == 1 ? 1 : -1;
                        var c = d*.481f;
                        var edge = t*(sign*.074f);
                        // 一对向外的推力纹，正反两侧都有清晰轮廓。
                        for (int s=-1; s<=1; s+=2)
                        {
                            var corner = c-edge+Y*(s*.108f);
                            Claw(Satin,corner,c+edge,t*.59f+Y*(s*sign*.807f),.025f,.025f,.007f);
                        }
                    }
                }
                for (int i=0; i<8; ++i)
                {
                    var d = Polar(i*45);
                    var t = Polar(i*45+90);
                    var p = Y*.958f;
                    float span = i%2 == 0 ? .366f : .27f;
                    Face(i%2 == 0 ? Satin : Gold,p+d*.152f-t*.06f,p+d*span,p+d*.152f+t*.06f);
                }
            }

            public void Crystal(bool lit)
            {
                int rune = lit ? Mint : Lagoon;
                int gleam = lit ? White : Mint;
                // 祭台底面高出道路。青金八棱晶核下端与掌托之间保留空气。
                Turn(Ink,.035f,0,.035f,.47f,8);
                Turn(Iron,.035f,.47f,.09f,.545f,8);
                Turn(Gold,.09f,.545f,.145f,.545f,8);
                Turn(Slate,.145f,.545f,.235f,.456f,8);
                Turn(Ink,.235f,.456f,.235f,.337f,8);
                Turn(Bronze,.235f,.337f,.313f,.286f,8);
                Turn(Gold,.313f,.286f,.356f,.323f,8);
                Turn(Ocean,.356f,.323f,.364f,.255f,8);
                Turn(rune,.364f,.255f,.38f,.13f,8);
                Turn(gleam,.38f,.13f,.386f,0,8);
                Turn(lit ? Aqua : Ocean,.475f,0,.922f,.326f,8,lit ? Mint : Lagoon);
                Turn(lit ? Mint : Aqua,.922f,.326f,1.24f,.273f,8,lit ? Ice : Ocean);
                Turn(gleam,1.24f,.273f,1.685f,0,8,lit ? Ice : Aqua);
                Turn(Bronze,.861f,.265f,.912f,.358f,8);
                Turn(Gold,.912f,.358f,.956f,.358f,8);
                Turn(Satin,.956f,.358f,.986f,.305f,8);

                for (int i=0; i<8; ++i)
                {
                    var d = Polar(i*45);
                    var t = Polar(i*45+90);
                    Stud(gleam,d*.329f+Y*.933f,t*.062f,Y*.088f,d*.045f);
                    if (i%2 == 0)
                    {
                        // 由基座向上张开的四枚金爪。
                        var root = d*.358f+Y*.17f;
                        var elbow = d*.439f+Y*.421f;
                        Claw(Iron,root,elbow,t,.102f,.086f,.076f);
                        Claw(Gold,elbow-Y*.046f,d*.387f+Y*.743f,t,.095f,.012f,.046f);
                        Stud(gleam,d*.484f+Y*.34f,t*.046f,Y*.067f,d*.043f);
                    }
                    else
                    {
                        // 晶核两端收敛的金丝，与倾斜的八个晶面齐平。
                        Claw(Gold,d*.035f+Y*.528f,d*.303f+Y*.917f,t,.009f,.039f,.012f);
                        Claw(Satin,d*.299f+Y*.967f,d*.251f+Y*1.239f,t,.041f,.012f,.011f);
                        Claw(Gold,d*.251f+Y*1.233f,d*.044f+Y*1.615f,t,.014f,.006f,.008f);
                    }
                }

                if (!lit) return;
                // 可交互时四段光环和星点向外展开，不封住晶体或英雄。
                for (int i=0; i<4; ++i)
                {
                    var d = Polar(i*90);
                    var t = Polar(i*90+90);
                    var mote = d*.575f+Y*1.096f;
                    Stud(White,mote,t*.051f,Y*.119f,d*.061f);
                    Stud(Ice,mote,-t*.051f,Y*.119f,-d*.061f);
                    var p = Y*.169f;
                    for (int k=0; k<7; ++k)
                    {
                        var a = Polar(i*90+10+k*10);
                        var b = Polar(i*90+20+k*10);
                        Quad(Mint,p+a*.66f,p+a*.718f,p+b*.718f,p+b*.66f);
                        Quad(Ice,p+a*.718f-Y*.035f,p+b*.718f-Y*.035f,p+b*.718f,p+a*.718f);
                    }
                    Stud(White,p+d*.677f,t*.062f,-d*.06f,Y*.061f);
                }
            }
        }
    }
}
