using UnityEngine;
using Game.Data;
using static UnityEngine.Mathf;
using static Game.Art.EnemySculpt.Paint;

namespace Game.Art
{
    public sealed partial class EnemySculpt
    {
        const int Corona = 6, Hem = 7, Scepter = 13;
        static readonly string[] SunJoints =
        {
            "Heart","Mask","Left sleeve","Right sleeve","Left palm","Right palm","Sun wheel",
            "Mantle 1","Mantle 2","Mantle 3","Mantle 4","Mantle 5","Mantle 6","Censer"
        };
        static readonly int[] SunParents = { -1,Spine,Spine,Spine,LeftArm,RightArm,Spine,
            Spine,Spine,Spine,Spine,Spine,Spine,RightHand };
        static Vector3[] SunRig()
        {
            var joints = new Vector3[SunJoints.Length];
            joints[Spine]=V(0,.978f,0);
            joints[Head]=V(0,1.485f,0);
            joints[Corona]=V(0,1.732f,-.245f);
            joints[Scepter]=V(.657f,1.12f,.231f);
            for (int i=0;i<2;i++)
            {
                int s=i*2-1;
                joints[LeftArm+i]=V(s*.312f,1.368f,0);
                joints[LeftHand+i]=V(s*.528f,1.017f,.067f);
            }
            for(int i=0;i<6;i++)
                joints[Hem+i]=V(0,.928f,0)+Quaternion.Euler(0,i*60,0)*Vector3.forward*.189f;
            return joints;
        }

        static Material dusk;
        bool evening;
        public void SetVesture(bool second)
        {
            if(breed!=Breed.Priest)return;
            evening=second;
            if (second && !dusk)
            {
                var palette=(int[])Pigment.Clone();
                palette[(int)Wine]=0x23244D;
                palette[(int)Red]=0x423079;
                palette[(int)Scarlet]=0xA66AD3;
                palette[(int)Brass]=0xAF94AD;
                palette[(int)Gold]=0xFFD793;
                palette[(int)Lava]=0xD546EE;
                palette[(int)Torch]=0xFF80CE;
                dusk=ForgePalette.Create("Dusk mantle",palette,.26f,.32f,(int)Lava,1.32f);
            }
            GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMaterial=second?dusk:enamel;
        }

        sealed partial class Die
        {
            public void Pillar()
            {
                bone=Spine;
                Cut(Shale,V(0,.12f,0),.574f,.118f,.574f,.75f,6,.177f);
                Cut(Brass,V(0,.261f,0),.436f,.094f,.436f,.84f,6,.21f);
                Cut(Ink,V(0,.777f,0),.329f,.511f,.329f,.79f,6,.11f);
                Cut(Lava,V(0,.452f,0),.323f,.047f,.323f,.99f,6);
                Cut(Gold,V(0,1.194f,0),.36f,.054f,.36f,1.12f,6,.14f);
                for(int i=0;i<6;i++)
                {
                    var dir=Quaternion.Euler(0,i*60,0)*Vector3.forward;
                    var at=V(0,.797f,0)+dir*.324f;
                    Spur(Torch,at-Vector3.up*.28f,at+Vector3.up*.22f,.034f,.022f,4);
                    Spur(Brass,at+Vector3.up*.14f,at+Vector3.up*.786f+dir*.082f,.085f,0,4);
                }
                bone=Head;
                var mid=V(0,1.512f,0);
                Spur(Lava,mid,mid+Vector3.up*.495f,.29f,0,5);
                Spur(Torch,mid,mid-Vector3.up*.28f,.29f,0,5);
                for(int i=0;i<4;i++)
                {
                    var q=Quaternion.Euler(0,i*90,0);
                    var p=mid+q*Vector3.forward*.467f;
                    Spur(WhiteHot,p,p+Vector3.up*.19f,.057f,0,4);
                    Spur(Gold,p,p-Vector3.up*.156f,.057f,0,4);
                }
            }

            public void Priest()
            {
                bone=Spine;
                Cut(Ink,V(0,.654f,0),.315f,.35f,.29f,.63f,8,.08f);
                Cut(Lava,V(0,.368f,0),.315f,.041f,.294f,.97f,8);
                Cut(Wine,V(0,1.111f,0),.177f,.339f,.174f,1.36f,7,.18f);
                Cut(Brass,V(0,.999f,0),.228f,.066f,.216f,.95f,8,.12f);
                Cut(Gold,V(0,1.04f,0),.229f,.026f,.217f,1,8);
                Cut(Red,V(0,1.235f,0),.194f,.148f,.188f,1.29f,6,.117f);
                Cut(Brass,V(0,1.402f,-.012f),.276f,.097f,.198f,1.31f,8,.142f);
                Cut(Ink,V(0,1.476f,-.012f),.31f,.047f,.236f,1.05f,8,.116f);
                Jewel(Gold,V(0,1.245f,.24f),.163f,.239f,.067f);
                Jewel(Pit,V(0,1.245f,.272f),.121f,.191f,.062f);
                Jewel(Lava,V(0,1.244f,.315f),.082f,.154f,.046f);
                Jewel(WhiteHot,V(0,1.253f,.355f),.03f,.079f,.016f);
                // 袍摆为六幅分片，外层镶边、内衬和各自的悬浮关节。
                for(int i=0;i<6;i++)
                {
                    bone=Hem+i;
                    var q=Quaternion.Euler(0,i*60,0);
                    Vector3 H(float x,float y,float depth) => q*V(x,y,depth);
                    float low=i%3==0?.145f:.245f;
                    var left=H(-.205f,low+.112f,.441f);
                    var tip=H(0,low,.506f);
                    var right=H(.205f,low+.112f,.441f);
                    Plate(i%2==0?Red:Wine,H(0,.635f,.394f),H(0,0,.054f),
                        H(-.098f,.985f,.195f),left,tip,right,H(.098f,.985f,.195f));
                    Spur(Brass,H(-.093f,.985f,.211f),left,.025f,.019f,4);
                    Spur(Gold,left,tip,.021f,.026f,4);
                    Spur(Gold,tip,right,.026f,.021f,4);
                    Plate(Torch,H(0,low+.207f,.517f),H(0,0,.012f),
                        H(0,low+.353f,.46f),H(.049f,low+.215f,.492f),
                        H(0,low+.092f,.507f),H(-.049f,low+.215f,.492f));
                }
                bone=Head;
                Cut(Wine,V(0,1.688f,-.046f),.211f,.231f,.207f,.725f,7,.347f);
                Cut(Pit,V(0,1.664f,.047f),.167f,.179f,.157f,.852f,6,.185f);
                Jewel(Brass,V(0,1.688f,.198f),.154f,.219f,.063f);
                Jewel(Ink,V(0,1.675f,.237f),.119f,.176f,.049f);
                Jewel(WhiteHot,V(0,1.697f,.274f),.097f,.027f,.019f);
                Jewel(Torch,V(0,1.663f,.286f),.019f,.109f,.014f);
                Cut(Gold,V(0,1.831f,.022f),.188f,.046f,.206f,1.044f,7,.117f);
                for(int i=-1;i<=1;i++)
                    Spur(Gold,V(i*.135f,1.802f,.142f),V(i*.216f,2.098f-.082f*Abs(i),.104f),.068f,0,5);

                bone=Corona;
                var sun=V(0,1.732f,-.245f);
                for(int i=0;i<16;i++)
                {
                    var q=Quaternion.Euler(0,0,22.5f*i);
                    var axis=q*Vector3.up;
                    var a=sun+axis*.476f;
                    var b=sun+Quaternion.Euler(0,0,22.5f)*axis*.476f;
                    Spur(Brass,a,b,.047f,.047f,5);
                    Spur(Torch,a+Vector3.forward*.041f,b+Vector3.forward*.041f,.015f,.015f,4);
                    float spike=i%4==0?.249f:i%2==0?.178f:.114f;
                    Spur(i%2==0?Gold:Lava,a,a+axis*spike,.068f,.008f,5);
                    if(i%2==0)Jewel(WhiteHot,a+Vector3.forward*.046f,.036f,.046f,.018f);
                }
                for(int i=0;i<2;i++)
                {
                    int s=i*2-1;
                    bone=Spine;
                    Cut(Ink,V(s*.318f,1.352f,0),.185f,.121f,.232f,.825f,6,.18f,s*18);
                    Cut(Brass,V(s*.337f,1.388f,0),.195f,.044f,.23f,1,6,.13f,s*18);
                    Spur(Gold,V(s*.319f,1.346f,0),V(s*.545f,1.645f,-.139f),.14f,.014f);
                    bone=LeftArm+i;
                    var elbow=V(s*.528f,1.017f,.067f);
                    var shoulder=V(s*.312f,1.368f,0);
                    Spur(Wine,shoulder,elbow,.145f,.171f,7);
                    Spur(Scarlet,Vector3.Lerp(shoulder,elbow,.51f),elbow,.147f,.187f,7);
                    Spur(Brass,Vector3.Lerp(shoulder,elbow,.83f),elbow,.17f,.192f,7);
                    bone=LeftHand+i;
                    var palm=V(s*.657f,1.12f,.231f);
                    Spur(Ink,elbow,palm,.097f,.068f,6);
                    Cut(Gold,palm,.084f,.099f,.083f,.784f,5,.197f);
                    if(i==0)
                    {
                        Jewel(Torch,palm+V(0,.177f,0),.093f,.139f,.079f);
                        Jewel(WhiteHot,palm+V(0,.19f,.063f),.043f,.086f,.047f);
                    }
                }
                bone=Scepter;
                Spur(Tarnish,V(.657f,.371f,.231f),V(.657f,1.684f,.231f),.031f,.044f,6);
                Spur(Gold,V(.657f,.502f,.231f),V(.657f,.226f,.231f),.064f,0,5);
                for(int i=-1;i<=1;i+=2)
                {
                    var tip=V(.657f+i*.145f,1.776f,.231f);
                    Spur(Gold,V(.657f,1.584f,.231f),tip,.054f,.029f);
                    Spur(Brass,tip,tip+V(-i*.067f,.158f,0),.036f);
                }
                Jewel(Torch,V(.657f,1.822f,.231f),.085f,.148f,.068f);
            }
        }

        void SunPose(float dt,int skill,float wind,float follow,float lean,bool broken)
        {
            breath=Repeat(breath+dt*2.26f,2*PI);
            float recoilPower=recoil*recoil;
            recoil=Max(0,recoil-dt/.18f);
            if (breed==Breed.Pillar)
            {
                bones[Head].localPosition=joints[Head]+Vector3.up*(Sin(breath*2)*.069f-.121f*recoilPower);
                bones[Head].localRotation=Quaternion.Euler(0,Time.time*99,0);
                return;
            }
            float delta=(owner.position-lastPosition).sqrMagnitude;
            lastPosition=owner.position;
            walk=MoveTowards(walk,delta>.000001f?1:0,dt*6);
            float sweep=skill==(int)BossMove.FireWheel?wind:0;
            float rain=skill==(int)BossMove.Cinderfall?wind:0;
            float chant=skill==(int)BossMove.Ritual?wind:0;
            float hurt=broken?Clamp01(lean/18):0;
            float attack=SmoothStep(0,1,strike);
            strike=Max(0,strike-dt/.29f);
            float rise=.066f*Sin(breath)+.137f*rain+.082f*chant-.118f*hurt;
            bones[Spine].localPosition=joints[Spine]+V(.029f*Sin(breath*.5f),rise,.095f*attack);
            bones[Spine].localRotation=Quaternion.Euler(lean+9*walk+16*attack-6*recoilPower,5*Sin(breath),0);
            bones[Head].localRotation=Quaternion.Euler(-8*rain+8*chant-lean*.35f,0,3*Cos(breath));
            float sign=evening?-1:1;
            phase=Repeat(phase+dt*(17+104*sweep+73*chant+60*rain),360);
            bones[Corona].localRotation=Quaternion.Euler(0,0,phase*sign);
            bones[Corona].localScale=(evening ? new Vector3(.89f,1.22f,1) : Vector3.one)*(1+wind*.147f);
            for(int i=0;i<6;i++)
            {
                var q=Quaternion.Euler(0,i*60,0);
                float flare=6*Sin(breath*1.5f+i*PI/3)+14*wind+6*walk;
                bones[Hem+i].localRotation=Quaternion.Euler(walk*12-lean*.63f,0,0)*
                    q*Quaternion.Euler(-flare,0,0)*Quaternion.Inverse(q);
            }
            for(int i=0;i<2;i++)
            {
                int s=i*2-1;
                float spread=6+42*sweep+rain*49+chant*8+Sin(breath)*3;
                float raise=rain*72+chant*45+follow*18+(i==1?attack*73:0);
                bones[LeftArm+i].localRotation=Quaternion.Euler(-raise,-s*(chant*26+13*attack),s*spread);
                bones[LeftHand+i].localRotation=Quaternion.Euler(-chant*16,0,-s*spread*.47f);
            }
            bones[Scepter].localRotation=Quaternion.Euler(rain*59+chant*23-attack*18,0,-26*sweep);
        }
    }
}
