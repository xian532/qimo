using System.Collections.Generic;
using Game.Data;
using UnityEngine;
using static UnityEngine.Mathf;
using static Game.Art.EnemySculpt.Paint;

namespace Game.Art
{
    // One rigidly skinned mesh per silhouette. All pieces share the same palette and
    // are authored in the bind pose, feet at y = 0, facing +Z. One unit of height = size.y/2.
    public sealed partial class EnemySculpt : MonoBehaviour
    {
        const int Spine=0, Head=1, LeftArm=2, RightArm=3, LeftHand=4, RightHand=5,
            LeftLeg=6, RightLeg=7, LeftShin=8, RightShin=9, LeftBoot=10, RightBoot=11,
            Train=12, Jaw=13, LeftPaw=14, RightPaw=15;
        static readonly string[] Names = { "Spine","Head","LeftArm","RightArm","LeftForearm","RightForearm",
            "LeftThigh","RightThigh","LeftShin","RightShin","LeftBoot","RightBoot","Train","Jaw","LeftPaw","RightPaw" };
        static readonly int[] Parents = { -1, Spine, Spine, Spine, LeftArm, RightArm, -1, -1, -1, -1, -1, -1, Spine, Head, -1, -1 };

        enum Breed { Raider, Hound, Golem, Lord, Colossus, Matriarch, Egg, Hatchling, Priest, Pillar }
        static readonly Kit[] Kits=new Kit[(int)Breed.Pillar + 1];
        static Material enamel;
        static Vector3 V(float x,float y,float z) => new Vector3(x,y,z);

        // Dark recesses, hot metal and pale edge planes are readable even from the tactical camera.
        internal enum Paint { Pit, Ink, Steel, Edge, Tarnish, Brass, Gold, Ivory, Wine, Red, Scarlet, Coal,
            Rust, Fox, Honey, Shale, Granite, Quartz, Lilac, Violet, Lava, Torch, WhiteHot, Rift }
        static readonly int[] Pigment = {
            0x120E1C, 0x262537, 0x4F5065, 0x9DAFC4, 0x744338, 0xC47841, 0xF9BA60, 0xF8DBAC,
            0x621934, 0xA72B46, 0xEA4C49, 0x422337, 0x963831, 0xE35F27, 0xFFAB37,
            0x3B334E, 0x63577C, 0x8B80A2, 0xB6A3C4, 0x6E377C,
            0xFF411B, 0xFF941F, 0xFFF19F, 0xFF64B1
        };
        public static void Build(Transform parent, Vector3 size, string id, BossForm form=BossForm.Lord)
        {
            Breed breed=id=="boss" ? form switch
            {
                BossForm.Colossus => Breed.Colossus,
                BossForm.Matriarch => Breed.Matriarch,
                BossForm.Priest => Breed.Priest,
                _ => Breed.Lord
            } : id switch
            {
                BossRoster.Egg => Breed.Egg,
                BossRoster.Hatchling => Breed.Hatchling,
                BossRoster.Pillar => Breed.Pillar,
                "brute" => Breed.Golem,
                "runner" => Breed.Hound,
                _ => Breed.Raider
            };
            int index=(int)breed;
            Kit kit=Kits[index];
            if(kit==null || !kit.mesh) Kits[index]=kit=new Kit(breed);
            var view=parent.gameObject.AddComponent<EnemySculpt>();
            var model=EmberForge.Root(parent,id,Vector3.zero);
            if (breed==Breed.Priest)size=Vector3.Scale(size,V(.766f,1.02f,.766f));
            if (IsSpider(breed)) size=Vector3.Scale(size,V(.76f,1.18f,.76f));
            if(breed==Breed.Colossus)size=Vector3.Scale(size,V(.78f,1,.78f));
            model.localScale=V(size.x,size.y*.5f,size.z);
            view.breed=breed;
            view.owner=parent.parent!=null ? parent.parent : parent;
            view.stepScale=1f/Max(.01f,size.z);
            view.joints=kit.joints;
            var bones=view.bones=new Transform[kit.joints.Length];
            for(int i=0;i<bones.Length;i++)
            {
                int up=Parent(i,breed);
                bones[i]=EmberForge.Root(up<0 ? model : bones[up], IsSpider(breed) ? SpiderJoint(i) : breed==Breed.Priest ? SunJoints[i] : Names[i],
                    kit.joints[i]-(up<0 ? Vector3.zero : kit.joints[up]));
            }
            var skin=model.gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh=kit.mesh;
            skin.bones=bones;
            skin.rootBone=model;
            skin.quality=SkinQuality.Bone1;
            if(!enamel)enamel=ForgePalette.Create("Ash host",Pigment,.14f,.38f,(int)Paint.Lava,1.35f);
            skin.sharedMaterial=enamel;
            skin.localBounds=new Bounds(Vector3.up, V(3.2f,3.8f,4f));
            view.ResetPose();
        }

        // Rest-pose coordinates are also used by the leg solver.
        sealed class Kit
        {
            public readonly Mesh mesh;
            public readonly Vector3[] joints;
            public Kit(Breed kind)
            {
                if (kind == Breed.Priest || kind == Breed.Pillar)
                {
                    var priest = new Die();
                    joints=kind==Breed.Pillar ? new[] { Vector3.zero, V(0,1.47f,0) } : SunRig();
                    if (kind==Breed.Pillar) priest.Pillar();
                    else priest.Priest();
                    mesh=priest.Cast(kind.ToString(),joints);
                    return;
                }
                if (IsSpider(kind) || kind == Breed.Egg)
                {
                    var sculpt = new Die();
                    joints = kind == Breed.Egg ? new[] { Vector3.zero } : SpiderRig();
                    if (kind == Breed.Egg) sculpt.Cocoon();
                    else sculpt.Spider(joints, kind == Breed.Hatchling);
                    mesh = sculpt.Cast(kind.ToString(),joints);
                    return;
                }
                bool forge=kind==Breed.Colossus;
                bool wolf=kind==Breed.Hound, stone=kind==Breed.Golem || forge, lord=kind==Breed.Lord;
                joints=new Vector3[wolf?16:13];
                joints[Spine]=V(0,wolf?.85f:.67f,wolf?-.12f:0);
                joints[Head]=wolf?V(0,1.08f,.48f):V(0,stone?1.32f:1.39f,stone?.15f:.05f);
                joints[Train]=wolf?V(0,.92f,-.5f):V(0,1.27f,-.19f);
                if(wolf)joints[Jaw]=V(0,.98f,.7f);
                for(int i=0;i<2;i++)
                {
                    int s=i==0?-1:1;
                    joints[LeftArm+i]=wolf ? V(s*.21f,.9f,.42f) :
                        forge ? V(s*.55f,1.26f,0) : V(s*(stone?.496f:lord?.43f:.365f),stone?1.14f:1.24f,0);
                    joints[LeftHand+i]=wolf? V(s*.21f,.52f,.42f) :
                        forge ? V(s*.66f,.87f,.02f) : V(s*(stone?.62f:lord?.49f:.445f),stone?.83f:.91f,.02f);
                    float x=s*(wolf?.19f:forge?.268f:stone?.248f:.187f), z=wolf?-.46f:0;
                    joints[LeftLeg+i]=V(x,wolf?.84f:.706f,z);
                    joints[LeftShin+i]=V(x,wolf?.49f:.43f,z);
                    joints[LeftBoot+i]=V(x,.16f,z);
                    if(wolf)joints[LeftPaw+i]=V(s*.21f,.16f,.42f);
                }
                var die=new Die();
                switch(kind)
                {
                    case Breed.Hound: die.Hound();break;
                    case Breed.Golem: die.Golem();break;
                    case Breed.Colossus: die.Colossus();break;
                    default: die.Warrior(lord);break;
                }
                mesh=die.Cast(kind.ToString(),joints);
            }
        }

        sealed partial class Die
        {
            readonly List<Vector3> vertices=new List<Vector3>(4096);
            readonly List<Vector2> uv=new List<Vector2>(4096);
            readonly List<BoneWeight> weights=new List<BoneWeight>(4096);
            readonly List<int> indices=new List<int>(4096);
            int bone;

            public Mesh Cast(string name, Vector3[] joints)
            {
                var bind=new Matrix4x4[joints.Length];
                for(int i=0;i<bind.Length;i++) bind[i]=Matrix4x4.Translate(-joints[i]);
                var shape=new Mesh { name="Ash host "+name };
                shape.SetVertices(vertices);
                shape.SetUVs(0,uv);
                shape.SetTriangles(indices,0);
                shape.bindposes=bind;
                shape.boneWeights=weights.ToArray();
                shape.RecalculateNormals();
                shape.RecalculateBounds();
                return shape;
            }
            void Point(Vector3 p, Paint c)
            {
                indices.Add(vertices.Count);
                vertices.Add(p);
                uv.Add(new Vector2(((int)c+.5f)/Pigment.Length,.5f));
                weights.Add(new BoneWeight { boneIndex0=bone, weight0=1 });
            }
            void Facet(Paint c, Vector3 a, Vector3 b, Vector3 d)
            {
                if(Vector3.Cross(b-a,d-a).sqrMagnitude<1e-12f)return;
                Point(a,c);Point(b,c);Point(d,c);
            }

            // Thin bevels break the flat faces of the larger stones, helms and pauldrons.
            void Cut(Paint c,Vector3 center,float rx,float ry,float rz,float top=1,
                int sides=6,float bevel=0,float roll=0,float pitch=0,float yaw=0)
            {
                Quaternion q=Quaternion.Euler(pitch,yaw,roll);
                Vector3 Ring(int k,float y,float r)
                {
                    float a=2*PI*(k+.5f)/sides;
                    float m=r/Cos(PI/sides);
                    return center+q*V(Sin(a)*m*rx,y*ry,Cos(a)*m*rz);
                }
                float rim=1-bevel, inner=1-bevel*.7f;
                void Strip(Vector3 a,Vector3 b,Vector3 d,Vector3 e)
                {
                    Facet(c,a,b,d);Facet(c,d,b,e);
                }
                for(int i=0;i<sides;i++)
                {
                    var a=Ring(i,-1,inner);var b=Ring(i+1,-1,inner);
                    var d=Ring(i,1,top*inner);var e=Ring(i+1,1,top*inner);
                    if(i>0 && i<sides-1)
                    {
                        Facet(c,Ring(0,-1,inner),b,a);
                        Facet(c,Ring(0,1,top*inner),d,e);
                    }
                    if(bevel==0)Strip(a,b,d,e);
                    else
                    {
                        var f=Ring(i,-rim,1);var g=Ring(i+1,-rim,1);
                        var h=Ring(i,rim,top);var j=Ring(i+1,rim,top);
                        Strip(a,b,f,g); Strip(f,g,h,j); Strip(h,j,d,e);
                    }
                }
            }

            // Tapered ridges for horns, jaw teeth and hinged joints.
            void Spur(Paint c, Vector3 a, Vector3 b,float baseRadius,float tip=0,int sides=5)
            {
                Vector3 axis=b-a;
                var q=Quaternion.FromToRotation(Vector3.up,axis);
                Vector3 Rim(int i)
                {
                    float t=i*2*PI/sides;
                    return q*V(Sin(t),0,Cos(t));
                }
                for(int i=0;i<sides;i++)
                {
                    var v=Rim(i);var w=Rim(i+1);
                    var p=a+v*baseRadius;var r=a+w*baseRadius;
                    var u=b+v*tip; var z=b+w*tip;
                    Facet(c,a,r,p);Facet(c,p,r,u);
                    if(tip>0) { Facet(c,u,r,z);Facet(c,b,u,z); }
                }
            }

            // Raised double-sided metal plates. The edges need only one common point on each side.
            void Plate(Paint c,Vector3 ridge,Vector3 halfDepth,params Vector3[] corners)
            {
                bool reverse=Vector3.Dot(Vector3.Cross(corners[0]-ridge,corners[1]-ridge),halfDepth)<0;
                for(int i=0;i<corners.Length;i++)
                {
                    var a=corners[i];var b=corners[(i+1)%corners.Length];
                    if(reverse){var swap=a;a=b;b=swap;}
                    Facet(c,ridge+halfDepth,a,b);
                    Facet(c,ridge-halfDepth,b,a);
                }
            }
            void Jewel(Paint c,Vector3 p,float w,float h,float depth)
            {
                Plate(c,p,V(0,0,depth),p+Vector3.up*h,p+Vector3.right*w,p-Vector3.up*h,p-Vector3.right*w);
            }

            void Crest(Paint c,Vector3 p,float w,float h,float depth)
            {
                Plate(c,p,V(0,h,0),p+Vector3.right*w,p+Vector3.forward*depth,p-Vector3.right*w,p-Vector3.forward*depth);
            }

            // Shared biped construction, then very different headgear, silhouettes and armaments.
            public void Warrior(bool lord)
            {
                Paint edge=lord?Gold:Brass;
                float breadth=lord?.38f:.31f;
                Cut(Ink,V(0,.94f,0),breadth*.63f,.38f,.19f,1.42f,8);
                Cut(lord?Steel:Red,V(0,1.136f,0),breadth*.77f,.18f,.232f,1.21f,8,.28f);
                Cut(Wine,V(0,.64f,0),breadth,.148f,.255f,.76f,8);
                Cut(Tarnish,V(0,.782f,0),breadth*.82f,.056f,.246f,1,8);
                Jewel(edge,V(0,.785f,.252f),.112f,.086f,.038f);
                Cut(lord?Red:Scarlet,V(0,1.313f,0),breadth,.105f,.292f,.82f,8,.17f);
                Jewel(Tarnish,V(0,1.091f,.246f),lord?.217f:.126f,lord?.275f:.177f,.054f);
                Jewel(edge,V(0,1.091f,.272f),lord?.174f:.098f,lord?.22f:.139f,.048f);
                Jewel(Ink,V(0,1.091f,.299f),lord?.143f:.067f,lord?.187f:.096f,.041f);
                Jewel(lord?Lava:Torch,V(0,1.091f,.323f),lord?.114f:.047f,lord?.153f:.073f,.048f);
                for(int i=0;i<2;i++)
                {
                    int s=i==0?-1:1;
                    float x=s*.187f;
                    bone=Spine;
                    Plate(lord?Wine:Red,V(s*.134f,.617f,.232f),V(0,0,.048f),
                        V(s*.023f,.744f,.244f),V(s*.248f,.734f,.174f),
                        V(s*.296f,.53f,.215f),V(s*.107f,.416f,.275f));
                    if(lord)
                    {
                        Cut(Brass,V(s*.248f,1.144f,.186f),.117f,.049f,.052f,1,4,0,s*34);
                        Cut(Scarlet,V(s*.28f,1.224f,.205f),.106f,.021f,.043f,1,4,0,s*34);
                    }
                    bone=LeftLeg+i;
                    Cut(Coal,V(x,.565f,0),.135f,.185f,.134f,.91f);
                    bone=LeftShin+i;
                    Cut(Steel,V(x,.277f,0),.113f,.159f,.118f,1.1f);
                    Cut(edge,V(x,.356f,0),.134f,.031f,.131f);
                    Jewel(lord?Brass:Ink,V(x,.378f,.13f),.116f,.102f,.06f);
                    bone=LeftBoot+i;
                    Cut(Ink,V(x,.145f,.049f),.141f,.112f,.181f,.86f,6,.24f);
                    Cut(Tarnish,V(x,.074f,.052f),.145f,.038f,.189f,.92f);
                    bone=LeftArm+i;
                    float arm=s*(lord?.43f:.365f);
                    Spur(Ink,V(arm,1.237f,0),V(s*.481f,.887f,.024f),.141f,.106f);
                    bone=Spine;
                    Cut(edge,V(arm,1.176f,0),lord?.237f:.181f,.052f,lord?.283f:.196f,.94f,6,0,-s*16);
                    Cut(lord?Ink:Red,V(arm,1.286f,0),lord?.242f:.185f,.109f,lord?.301f:.203f,.63f,6,.2f,-s*16);
                    if(lord)
                    {
                        Spur(Brass,V(s*.46f,1.34f,0),V(s*.659f,1.724f,-.163f),.138f);
                        Spur(Lava,V(s*.518f,1.293f,.112f),V(s*.683f,1.519f,.074f),.078f);
                        Jewel(Torch,V(s*.447f,1.253f,.268f),.075f,.116f,.042f);
                    }
                    else
                    {
                        Spur(Ivory,V(s*.398f,1.338f,0),V(s*.558f,1.551f,-.094f),.076f);
                    }
                    bone=LeftHand+i;
                    arm=s*(lord?.49f:.445f);
                    Spur(Steel,V(arm,.944f,.008f),V(arm,.715f,.215f),.124f,.138f,6);
                    Spur(edge,V(arm,.795f,.144f),V(arm,.758f,.181f),.149f,.153f,6);
                    Cut(Ink,V(arm,.721f,.251f),.114f,.126f,.123f,1,6,.21f);
                }

                bone=Train;
                float hem=lord?.219f:.422f;
                for(int s=-1;s<=1;s+=2)
                {
                    Plate(lord?Wine:Red,V(s*.16f,.887f,-.338f),V(0,0,.065f),
                        V(s*.273f,1.348f,-.172f),V(s*.43f,hem,-.431f),
                        V(0,hem+.09f,-.48f),V(0,1.371f,-.206f));
                    Plate(lord?Red:Scarlet,V(s*.225f,.964f,-.395f),V(0,0,.034f),
                        V(s*.26f,1.262f,-.253f),V(s*.381f,hem+.11f,-.44f),
                        V(s*.241f,hem+.228f,-.48f),V(s*.107f,1.266f,-.305f));
                }
                Jewel(edge,V(0,.921f,-.419f),.156f,.227f,.035f);
                Jewel(Pit,V(0,.921f,-.439f),.117f,.162f,.035f);
                Jewel(Lava,V(0,.921f,-.458f),.071f,.098f,.034f);

                bone=Head;
                float face=lord?.252f:.296f;
                Cut(lord?Ink:Wine,V(0,1.604f,.034f),face,.241f,face,.93f,8,.258f);
                Cut(lord?Steel:Red,V(0,1.796f,.025f),face*1.03f,.119f,face*1.02f,.565f,8,.135f);
                Cut(Pit,V(0,1.56f,.203f),face*.879f,.135f,.136f,1.09f,6,.104f);
                Cut(edge,V(0,1.719f,.07f),face*1.079f,.039f,face*1.039f,1,8);
                for(int s=-1;s<=1;s+=2)
                {
                    // Deep sockets, pitched brows and two hooked horns make the face readable from above.
                    Cut(lord?Torch:WhiteHot,V(s*.108f,1.581f,.344f),.077f,.03f,.026f,1,4,0,s*18);
                    Cut(lord?Brass:Tarnish,V(s*.122f,1.663f,.314f),.135f,.03f,.048f,1,4,0,s*17);
                    Spur(lord?Brass:Ivory,V(s*.18f,1.557f,.274f),V(s*.115f,1.328f,.379f),.079f);
                    if(lord)
                    {
                        Spur(Tarnish,V(s*.188f,1.692f,.026f),V(s*.398f,1.862f,-.066f),.13f,.094f,6);
                        Spur(Gold,V(s*.398f,1.839f,-.062f),V(s*.387f,2.073f,-.123f),.104f,.057f,6);
                        Spur(Lava,V(s*.388f,2.048f,-.119f),V(s*.318f,2.224f,-.062f),.061f);
                        Spur(Brass,V(s*.115f,1.815f,.079f),V(s*.159f,2.114f,.083f),.082f);
                    }
                    else
                    {
                        Spur(Tarnish,V(s*.238f,1.717f,.048f),V(s*.409f,1.753f,-.064f),.123f,.083f);
                        Spur(Ivory,V(s*.39f,1.729f,-.061f),V(s*.488f,1.964f,-.173f),.091f);
                    }
                }
                Jewel(lord?Brass:Ivory,V(0,1.576f,.363f),.073f,.193f,.085f);
                Jewel(lord?Gold:Tarnish,V(0,1.778f,.292f),.095f,.139f,.041f);
                Jewel(Lava,V(0,1.778f,.316f),.058f,.093f,.044f);
                if(lord)
                {
                    Crest(Torch,V(0,1.901f,.004f),.151f,.081f,.19f);
                    Spur(Brass,V(0,1.838f,.075f),V(0,2.242f,.023f),.112f);
                    Jewel(Torch,V(0,1.956f,.165f),.052f,.128f,.029f);
                    bone=LeftHand;
                    for(int i=-1;i<=1;i++)
                        Spur(Gold,V(-.49f+i*.078f,.675f,.321f),V(-.49f+i*.081f,.555f,.521f),.064f);
                }
                else
                {
                    Crest(Scarlet,V(0,1.909f,.008f),.143f,.065f,.236f);
                    Crest(Brass,V(0,1.951f,.028f),.081f,.034f,.133f);
                    bone=LeftHand;
                    Cut(Brass,V(-.467f,.781f,.366f),.236f,.048f,.257f,.894f,8,0,0,87,-15);
                    Cut(Ink,V(-.48f,.785f,.411f),.19f,.032f,.214f,.91f,8,0,0,87,-15);
                    Jewel(Scarlet,V(-.49f,.788f,.454f),.119f,.183f,.052f);
                    Jewel(Gold,V(-.495f,.788f,.484f),.074f,.105f,.051f);
                }

                bone=RightHand;
                float grip=lord?.49f:.445f;
                Spur(Tarnish,V(grip,.468f,.181f),V(grip,.854f,.29f),.051f,.049f,6);
                Cut(edge,V(grip,.48f,.181f),.076f,.064f,.078f,.74f);
                Cut(edge,V(grip,.865f,.299f),lord?.225f:.152f,.046f,.06f,.81f);
                float tip=lord?1.79f:1.415f;
                Plate(lord?Brass:Edge, V(grip+.117f,1.076f,.375f),V(0,0,.051f),
                    V(grip-.051f,.897f,.308f),V(grip-.011f,tip-.112f,.528f),
                    V(grip+.211f,tip,.575f),V(grip+.255f,tip-.222f,.492f),V(grip+.102f,.901f,.308f));
                Plate(lord?Lava:Steel,V(grip+.068f,1.089f,.419f),V(0,0,.041f),
                    V(grip-.017f,.94f,.351f),V(grip+.019f,tip-.122f,.563f),
                    V(grip+.18f,tip-.069f,.58f),V(grip+.082f,.998f,.369f));
                Jewel(lord?Torch:Rust,V(grip,.879f,.372f),.072f,.095f,.043f);
            }

            // Low, forward-pointing silhouette, long ears and high flame tail.
            public void Hound()
            {
                Cut(Rust,V(0,.873f,-.044f),.269f,.269f,.373f,1.08f,8,.28f,0,85);
                Cut(Fox,V(0,.904f,-.371f),.265f,.262f,.283f,.82f,6,.22f);
                Cut(Fox,V(0,1.042f,.263f),.359f,.354f,.354f,.81f,8,.24f);
                Cut(Ink,V(0,1.063f,.466f),.386f,.078f,.329f,.97f,8,0,0,63);
                Jewel(Torch,V(0,.838f,.621f),.092f,.113f,.076f);
                for(int n=0;n<3;n++)
                {
                    float z=.314f-.225f*n;
                    Spur(n==0?Honey:Fox,V(0,1.241f-.081f*n,z),V(0,1.587f-.109f*n,z-.4f),.17f-.017f*n);
                }

                bone=Train;
                Spur(Rust,V(0,.874f,-.494f),V(0,1.051f,-.903f),.114f,.174f,6);
                Spur(Fox,V(0,1.019f,-.852f),V(0,1.354f,-1.052f),.185f,.116f,6);
                Spur(Honey,V(0,1.319f,-1.036f),V(0,1.553f,-1.039f),.128f);

                for(int i=0;i<2;i++)
                {
                    int s=i==0?-1:1;
                    bone=LeftLeg+i;
                    Cut(Fox,V(s*.198f,.661f,-.419f),.156f,.237f,.22f,1.24f,6,.31f,0,4);
                    bone=LeftShin+i;
                    Spur(Coal,V(s*.191f,.552f,-.452f),V(s*.191f,.133f,-.466f),.098f,.071f);
                    Cut(Honey,V(s*.191f,.245f,-.46f),.095f,.035f,.098f);
                    bone=LeftArm+i;
                    Cut(Rust,V(s*.225f,.749f,.411f),.119f,.232f,.151f,1.22f,6,.22f);
                    bone=LeftHand+i;
                    Spur(Ink,V(s*.21f,.568f,.421f),V(s*.21f,.139f,.412f),.11f,.07f);
                    Cut(Honey,V(s*.21f,.238f,.416f),.094f,.038f,.099f);
                    for(int j=0;j<2;j++)
                    {
                        float x=s*(j==0?.19f:.21f),z=j==0?-.46f:.42f;
                        bone=(j==0?LeftBoot:LeftPaw)+i;
                        Cut(Ink,V(x,.121f,z+.038f),.112f,.083f,.146f,.83f,6,.22f);
                        for(int toe=-1;toe<=1;toe+=2)
                            Spur(Ivory,V(x+toe*.051f,.109f,z+.131f),V(x+toe*.055f,.061f,z+.233f),.038f);
                    }
                    bone=Head;
                    Spur(Rust,V(s*.234f,1.305f,.512f),V(s*.389f,1.882f,.074f),.16f);
                    Spur(Honey,V(s*.238f,1.327f,.602f),V(s*.381f,1.755f,.226f),.101f);
                    Spur(Honey,V(s*.231f,1.164f,.609f),V(s*.489f,1.46f,.193f),.139f);
                    Spur(Fox,V(s*.244f,1.081f,.629f),V(s*.502f,1.201f,.206f),.13f);
                    Cut(Ink,V(s*.157f,1.249f,.879f),.137f,.061f,.073f,1,4,0,s*21,0,s*26);
                    Cut(WhiteHot,V(s*.144f,1.248f,.939f),.081f,.024f,.025f,1,4,0,s*21,0,s*26);
                    Spur(Ivory,V(s*.138f,1.043f,1.039f),V(s*.152f,.81f,1.097f),.056f);
                }
                bone=Head;
                Cut(Fox,V(0,1.248f,.646f),.319f,.256f,.282f,.837f,8,.239f);
                Cut(Ink,V(0,1.075f,.924f),.193f,.101f,.274f,.82f,6,.16f,0,13);
                Cut(Honey,V(0,1.128f,.944f),.14f,.087f,.279f,.91f,6,.19f,0,23);
                Cut(Coal,V(0,1.021f,1.187f),.118f,.09f,.091f,1.11f,6,.23f);
                Jewel(Torch,V(0,1.364f,.901f),.066f,.128f,.057f);
                bone=Jaw;
                Cut(Rust,V(0,.931f,.918f),.147f,.069f,.249f,1.19f,6,.198f,0,12);
                Cut(Scarlet,V(0,.981f,.953f),.129f,.023f,.18f,1,6,0,0,12);
            }

            // Broad, stepped basalt blocks, exposed seams, one luminous eye and oversized fists.
            public void Golem()
            {
                Cut(Shale,V(0,.864f,0),.312f,.344f,.281f,1.14f,6,.24f);
                Cut(Violet,V(0,1.019f,0),.376f,.067f,.316f,1.04f);
                Cut(Granite,V(0,1.21f,-.046f),.391f,.225f,.34f,1.208f,8,.28f);
                Cut(Shale,V(0,.707f,0),.391f,.161f,.29f,.881f,6,.23f);
                Jewel(Shale,V(0,1.122f,.341f),.309f,.284f,.105f);
                Jewel(Quartz,V(0,1.128f,.382f),.238f,.245f,.09f);
                Jewel(Violet,V(0,1.134f,.441f),.174f,.182f,.081f);
                Jewel(Rift,V(0,1.134f,.473f),.128f,.136f,.086f);
                Jewel(WhiteHot,V(0,1.134f,.525f),.061f,.071f,.049f);
                bone=Train;
                Jewel(Ink,V(0,1.139f,-.427f),.291f,.316f,.068f);
                Jewel(Rift,V(0,1.139f,-.46f),.143f,.212f,.048f);
                bone=Head;
                Cut(Shale,V(0,1.538f,.135f),.243f,.208f,.211f,.911f,6,.233f);
                Cut(Pit,V(0,1.566f,.243f),.234f,.077f,.133f,.91f,6);
                Cut(Quartz,V(0,1.742f,.102f),.272f,.105f,.297f,.795f,6,.29f,0,10);
                Crest(Shale,V(0,1.842f,.061f),.187f,.042f,.22f);
                Crest(Rift,V(0,1.868f,.053f),.124f,.033f,.145f);
                Jewel(Rift,V(0,1.566f,.377f),.195f,.062f,.054f);
                Jewel(WhiteHot,V(0,1.567f,.412f),.047f,.076f,.035f);
                for(int i=0;i<2;i++)
                {
                    int s=i==0?-1:1;
                    bone=Spine;
                    Spur(Granite,V(s*.181f,1.214f,-.263f),V(s*.309f,1.754f,-.462f),.158f,.084f);
                    bone=LeftArm+i;
                    Cut(Shale,V(s*.56f,1.034f,-.017f),.184f,.214f,.188f,1.05f,6,.203f);
                    bone=Spine;
                    Cut(Violet,V(s*.537f,1.19f,0),.221f,.094f,.281f,1.069f);
                    Cut(Quartz,V(s*.513f,1.36f,-.018f),.261f,.191f,.309f,.804f,5,.268f,-s*18);
                    Spur(Granite,V(s*.56f,1.491f,0),V(s*.679f,1.758f,-.093f),.141f,.049f,5);
                    Crest(Rift,V(s*.493f,1.532f,.088f),.092f,.047f,.118f);
                    Spur(Lilac,V(s*.641f,1.32f,.048f),V(s*.843f,1.579f,.023f),.139f);
                    bone=LeftHand+i;
                    float x=s*.631f;
                    Cut(Rift,V(x,.837f,.112f),.167f,.151f,.165f,.788f,6);
                    Cut(Granite,V(x,.602f,.172f),.228f,.24f,.27f,.921f,6,.266f,0,-12);
                    Cut(Shale,V(x,.429f,.203f),.222f,.119f,.257f,.97f,6,.247f);
                    for(int n=-1;n<=1;n++)
                        Cut(Quartz,V(x+n*.121f,.544f,.407f),.053f,.114f,.086f,.995f,4,.214f);
                    Cut(Shale,V(s*.477f,.648f,.29f),.089f,.131f,.153f,1,5,.2f,s*26);
                    bone=LeftLeg+i;
                    x=s*.248f;
                    Cut(Granite,V(x,.606f,0),.163f,.147f,.171f,.967f,6,.22f);
                    bone=LeftShin+i;
                    Cut(Violet,V(x,.449f,0),.141f,.106f,.138f,1.01f);
                    Cut(Quartz,V(x,.323f,0),.162f,.122f,.168f,1.12f,6,.23f);
                    bone=LeftBoot+i;
                    Cut(Shale,V(x,.16f,.037f),.196f,.125f,.25f,.833f,6,.196f);
                    Cut(Granite,V(x,.177f,.155f),.175f,.094f,.149f,.86f,6,.248f);
                }
            }
        }

        Breed breed;
        Transform owner;
        Transform[] bones;
        Vector3[] joints;
        Vector3 lastPosition;
        float phase, breath, walk, stepScale, recoil, recoilSide, strike;
        bool alternate;

        public void ResetPose()
        {
            if(owner!=transform)transform.localPosition=Vector3.zero;
            lastPosition=owner.position;
            phase=walk=recoil=strike=0;
            alternate=false;
            breath=(GetInstanceID() & 31)*.19f;
            for(int i=0;i<bones.Length;i++)
            {
                bones[i].localRotation=Quaternion.identity;
                bones[i].localScale=Vector3.one;
                int up=Parent(i,breed);
                bones[i].localPosition=joints[i]-(up<0 ? Vector3.zero : joints[up]);
            }
        }

        static int Parent(int index,Breed kind) =>
            kind==Breed.Priest ? SunParents[index] :
            IsSpider(kind) ? SpiderParent(index) :
            kind==Breed.Hound && index>=LeftArm && index<=RightHand ? -1 : Parents[index];

        public void Strike()
        {
            strike=1;
            alternate=!alternate;
        }

        public void Recoil(Vector3 source)
        {
            recoil=1;
            recoilSide=Vector3.Dot(source-owner.position,owner.right)>0?1:-1;
        }

        // All timers are cosmetic. Combat owns the contact instant, warning phase and recovery.
        public Transform Chest => bones[Spine];
        public void Pose(float health,bool knocked,float ready,int skill,float wind,float lean,float twist,bool parried,float followPower=0)
        {
            float dt=Time.deltaTime;
            if(dt<=0)return;
            if (breed == Breed.Priest || breed == Breed.Pillar)
            {
                SunPose(dt,skill,wind,followPower,lean,parried);
                return;
            }
            if (IsSpider(breed) || breed == Breed.Egg)
            {
                BroodPose(dt, skill, wind, followPower, lean, knocked, parried);
                return;
            }
            bool wolf=breed==Breed.Hound, stone=breed==Breed.Golem || breed==Breed.Colossus, lord=breed==Breed.Lord;
            var at=owner.position;
            float moved=knocked?0:(at-lastPosition).magnitude*stepScale;
            lastPosition=at;
            float stride=wolf?1.12f:stone?.5f:lord?.43f:.62f;
            phase=Repeat(phase+Min(moved,.45f)/(stride*2),1);
            walk=MoveTowards(walk,moved>.0001f ? 1:0,dt*11);
            breath=Repeat(breath+dt*(wolf?5:stone?2.45f:3.46f),PI*2);
            float motion=Sin(phase*2*PI)*walk;
            float rise=Sin(breath)*.014f+Abs(motion)*(wolf?.081f:.036f);
            float low=Clamp01((.55f-health)*2);
            float flinch=knocked ? 1:recoil*recoil*(lord?.18f:stone?.48f:1);
            float hit=SmoothStep(0,1,strike);
            float tilt=parried ? Clamp01(lean/22):0;
            float attack=skill<0?hit:0;
            var spine=bones[Spine];
            spine.localPosition=joints[Spine]+V(.032f*motion,rise-tilt*.115f,
                attack*(wolf?.218f:.119f)-flinch*.061f);
            spine.localRotation=Quaternion.Euler(lean+low*6+attack*(wolf?11:14)-flinch*14+walk*(wolf?1:6),
                twist+motion*5+(wolf?0:(stone && !alternate?1:-1)*attack*21),
                recoilSide*flinch*7-motion*(wolf?1:3));
            bones[Head].localRotation=Quaternion.Euler(-lean*.48f+tilt*17+Sin(breath+.7f)*3+low*5-flinch*8,
                -twist*.45f+motion*4, flinch*recoilSide*6);
            var train=bones[Train];
            train.localRotation=wolf?Quaternion.Euler(Sin(breath)*7,Sin(phase*PI*2)*walk*18+Sin(breath)*9,0):
                stone?Quaternion.identity:Quaternion.Euler(12*walk+6*attack+Sin(breath)*3,-motion*5,4*motion);
            if(wolf) bones[Jaw].localRotation=Quaternion.Euler(5+3*Sin(breath)+attack*14+ready*23,0,0);

            for(int i=0;i<2;i++)
            {
                int s=i==0?-1:1;
                Foot(i,false,phase+.5f*i,stride,rise-tilt*.115f,wolf);
                if(wolf)
                {
                    Foot(i,true,phase+.5f*(1-i),stride,rise,true);
                    continue;
                }
                if(breed==Breed.Colossus && skill>=0)continue;
                float lift=motion*s*(stone?20:13), sweep=0, open=s*(5+flinch*19);
                float bend=stone?-7:i==1?11-lift*.68f:-7;
                if(skill<0)
                {
                    bool weapon=stone ? (alternate ? i==1:i==0) : i==1;
                    if(weapon)
                    {
                        lift+=ready*24-attack*(stone?66:57);
                        sweep-=s*attack*25;
                        bend+=attack*(stone?12:74)-ready*15;
                    }
                    else { lift-=14+8*ready; open+=s*attack*11; }
                }
                else
                {
                    float follow=Clamp01(lean/(skill==1?25:12))*(1-tilt);
                    // Sweep draws the sword back. Quake raises both arms. Meteor leads with the free hand.
                    if(skill==0)
                    {
                        lift+=i==1?wind*35-follow*66:-wind*18+follow*14;
                        open+=s*(i==1?wind*39:wind*14);
                        sweep+=i==1?wind*24-follow*33:0;
                        bend+=i==1?follow*86:-wind*24;
                    }
                    else if(skill==1)
                    {
                        lift-=wind*111+follow*44;
                        open+=s*wind*33;
                        bend+=i==0?-18*wind:88*wind+84*follow;
                    }
                    else
                    {
                        lift-=i==0?wind*135+follow*64:wind*22;
                        open+=s*wind*32;
                        bend+=i==0?-wind*12:wind*33;
                    }
                    float rebound=parried?Clamp01(-lean/12):0;
                    open+=s*(tilt*18+rebound*37);
                    lift+=tilt*18-rebound*26;
                }
                bones[LeftArm+i].localRotation=Quaternion.Euler(lift,sweep,open);
                bones[LeftHand+i].localRotation=Quaternion.Euler(bend,stone?0:s*8,stone?0:-s*5);
            }
            if(breed==Breed.Colossus && skill>=0)ForgePose(skill,wind,followPower,tilt,motion);
            strike=Max(0,strike-dt/(stone?.38f:wolf?.19f:.29f));
            recoil=Max(0,recoil-dt/.19f);
        }

        // Distance drives the stance phase. During ground contact the boot travels back exactly
        // one step in model space. Solve the knee in the sagittal plane, independently of torso sway.
        void Foot(int side,bool front,float cycle,float stride,float rise,bool wolf)
        {
            int hip=(front?LeftArm:LeftLeg)+side, knee=(front?LeftHand:LeftShin)+side,
                boot=(front?LeftPaw:LeftBoot)+side;
            float u=Repeat(cycle,1)*2;
            float travel=u<1?.5f-u:SmoothStep(-.5f,.5f,u-1);
            float lift=u<1 ? 0 : Sin((u-1)*PI);
            Vector3 a=joints[hip]+Vector3.up*rise;
            Vector3 b=joints[boot]+V(0,lift*(wolf?.228f:.137f),stride*travel)*walk;
            Vector3 axis=b-a;
            float length=(joints[hip].y-joints[boot].y)*.55f;
            float bend=Sqrt(Max(0,length*length-axis.sqrMagnitude*.25f));
            Vector3 middle=(a+b)*.5f+Vector3.Cross(axis,Vector3.right).normalized*(front?-bend:bend);
            Segment(hip,knee,a,middle);
            Segment(knee,boot,middle,b);
            bones[boot].localPosition=b;
            bones[boot].localRotation=Quaternion.Euler((1.5f-u)*34*lift*walk,0,0);
        }

        void Segment(int bone,int child,Vector3 a,Vector3 b)
        {
            var axis=b-a;
            bones[bone].localPosition=a;
            bones[bone].localRotation=Quaternion.FromToRotation(Vector3.down,axis);
            bones[bone].localScale=V(1,axis.magnitude/(joints[bone].y-joints[child].y),1);
        }
    }
}
