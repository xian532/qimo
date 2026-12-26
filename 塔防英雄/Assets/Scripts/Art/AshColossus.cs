using UnityEngine;
using static UnityEngine.Mathf;
using static Game.Art.EnemySculpt.Paint;

namespace Game.Art
{
    public sealed partial class EnemySculpt
    {
        // 宽肩、低头、铸炉胸腔。两只拳套和背部排烟管均由骨骼驱动。
        sealed partial class Die
        {
            public void Colossus()
            {
                bone=Spine;
                Cut(Pit,V(0,.967f,0),.298f,.416f,.258f,1.54f,8,.24f);
                Cut(Rust,V(0,.794f,0),.359f,.111f,.312f,1.11f,8);
                Cut(Torch,V(0,.846f,0),.374f,.024f,.313f,1.08f,8);
                Cut(Shale,V(0,.653f,0),.418f,.153f,.33f,.91f,8,.22f);
                Cut(Steel,V(0,1.259f,-.061f),.436f,.244f,.385f,1.18f,8,.31f);
                Cut(Ink,V(0,1.449f,-.113f),.493f,.094f,.364f,1.07f,8,.26f);
                // 同心铸环、四道铆钉和前后可辨认的热芯。
                for(int side=-1;side<=1;side+=2)
                {
                    float z=side>0?.326f:-.454f;
                    Vector3 p=V(0,1.164f,z);
                    Vector3 tip=Vector3.forward*side;
                    Spur(Tarnish,p-tip*.056f,p+tip*.068f,.312f,.287f,10);
                    Spur(Brass,p+tip*.069f,p+tip*.103f,.287f,.247f,10);
                    Spur(Pit,p+tip*.104f,p+tip*.128f,.245f,.238f,10);
                    Spur(Lava,p+tip*.128f,p+tip*.157f,.207f,.177f,8);
                    Jewel(Torch,p+tip*.162f,.139f,.202f,.046f);
                    Jewel(WhiteHot,p+tip*.202f,.064f,.123f,.038f);
                    for(int i=0;i<4;i++)
                    {
                        float a=i*PI*.5f+.25f*PI;
                        var bolt=p+V(.249f*Sin(a),.249f*Cos(a),side*.119f);
                        Spur(Gold,bolt,bolt+tip*.019f,.036f,.03f,5);
                    }
                }
                bone=Head;
                Cut(Ink,V(0,1.565f,.152f),.236f,.165f,.216f,.91f,6,.22f);
                Cut(Pit,V(0,1.566f,.329f),.197f,.075f,.07f,.91f,6);
                Cut(Granite,V(0,1.692f,.143f),.262f,.091f,.268f,.71f,7,.3f);
                Jewel(Lava,V(0,1.585f,.407f),.183f,.059f,.019f);
                Jewel(WhiteHot,V(0,1.586f,.426f),.047f,.066f,.012f);
                for(int i=0;i<2;i++)
                {
                    int s=i*2-1;
                    bone=Train;
                    for(int k=0;k<2;k++)
                    {
                        var a=V(s*(.286f+.149f*k),1.36f,-.224f);
                        var b=V(s*(.371f+.162f*k),2.058f-.191f*k,-.366f);
                        Spur(Ink,a,b,.132f,.094f,7);
                        Spur(Brass,Vector3.Lerp(a,b,.85f),b,.136f,.131f,7);
                        Spur(Lava,b,b+Vector3.up*.037f,.093f,.078f,7);
                        Spur(Torch,b+Vector3.up*.037f,b+V(.024f*s,.155f,-.046f),.052f);
                    }
                    bone=Spine;
                    Cut(Rust,V(s*.553f,1.294f,0),.235f,.203f,.292f,1.02f,6,.19f,-s*13);
                    Cut(Lava,V(s*.568f,1.382f,0),.252f,.042f,.303f,1.02f,6,.13f,-s*13);
                    Cut(Shale,V(s*.59f,1.53f,0),.295f,.166f,.344f,.82f,6,.33f,-s*13);
                    Cut(Brass,V(s*.583f,1.537f,0),.298f,.036f,.351f,.99f,6,.15f,-s*13);
                    Spur(Steel,V(s*.714f,1.51f,-.017f),V(s*.965f,1.79f,-.118f),.123f,.021f);
                    bone=LeftArm+i;
                    Spur(Ink,V(s*.55f,1.26f,0),V(s*.662f,.852f,0),.169f,.149f,7);
                    Cut(Torch,V(s*.66f,.937f,.016f),.174f,.073f,.192f,1,6);
                    bone=LeftHand+i;
                    float x=s*.695f;
                    Cut(Shale,V(x,.73f,.114f),.263f,.236f,.304f,.87f,6,.24f,0,-9);
                    Cut(Brass,V(x,.767f,.106f),.271f,.046f,.309f,.99f,6,.13f,0,-9);
                    Cut(Lava,V(x,.589f,.15f),.259f,.032f,.302f,1,6,.1f,0,-9);
                    Cut(Ink,V(x,.457f,.203f),.252f,.151f,.277f,1.05f,6,.21f);
                    for(int n=-1;n<=1;n++)
                    {
                        var knuckle=V(x+n*.147f,.463f+.024f*(1-Abs(n)),.425f);
                        Cut(Granite,knuckle,.067f,.134f,.111f,1,4,.24f);
                        Jewel(Brass,knuckle+V(0,.043f,.112f),.047f,.056f,.016f);
                    }
                    Cut(Steel,V(x-s*.212f,.59f,.329f),.11f,.138f,.104f,.85f,5,.21f,s*23);
                    bone=LeftLeg+i;
                    x=s*.268f;
                    Cut(Tarnish,V(x,.563f,-.01f),.178f,.176f,.195f,.9f,6,.16f);
                    bone=LeftShin+i;
                    Cut(Lava,V(x,.437f,.006f),.137f,.067f,.146f);
                    Cut(Steel,V(x,.295f,0),.16f,.124f,.19f,1.15f,6,.18f);
                    Jewel(Brass,V(x,.369f,.197f),.127f,.153f,.049f);
                    bone=LeftBoot+i;
                    Cut(Shale,V(x,.135f,.047f),.201f,.134f,.248f,.89f,6,.26f);
                    Cut(Tarnish,V(x,.083f,.09f),.214f,.048f,.269f,.92f,6,.2f);
                }
            }
        }

        void ForgePose(int skill,float wind,float slam,float stagger,float walkCycle)
        {
            // 三种动作对应侧身收拳、双肘护胸、双拳举过头顶。
            bool fist=skill==(int)Game.Data.BossMove.Hammer;
            bool charge=skill==(int)Game.Data.BossMove.Charge;
            for(int i=0;i<2;i++)
            {
                int s=i*2-1;
                float angle=walkCycle*s*17;
                float open=6, bend=-12;
                if(fist)
                {
                    angle+=i==1?52*wind-82*slam:-24*wind;
                    bend-=i==1?62*wind:26*wind;
                    open+=i==1?wind*32:12*wind;
                }
                else if(charge)
                {
                    angle-=wind*42+slam*58;
                    bend-=wind*47+slam*35;
                }
                else
                {
                    angle-=wind*145+slam*36;
                    open+=wind*34;
                    bend-=wind*24;
                }
                open+=34*stagger;angle+=17*stagger;
                bones[LeftArm+i].localRotation=Quaternion.Euler(angle,-s*slam*17,s*open);
                bones[LeftHand+i].localRotation=Quaternion.Euler(bend,0,0);
            }
        }
    }
}
