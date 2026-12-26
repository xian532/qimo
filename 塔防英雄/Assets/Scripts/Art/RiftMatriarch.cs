using UnityEngine;
using Game.Data;
using static UnityEngine.Mathf;
using static Game.Art.EnemySculpt.Paint;

namespace Game.Art
{
    public sealed partial class EnemySculpt
    {
        // 八条腿各用髋、膝、爪三个关节。左右交替支撑，身体升降时脚尖留在地面。
        const int Abdomen = 2, Mandible = 3, SpiderLeg = 5;
        static bool IsSpider(Breed kind) => kind == Breed.Matriarch || kind == Breed.Hatchling;
        static int SpiderParent(int i) => i == Head || i == Abdomen ? Spine :
            i == Mandible || i == Mandible+1 ? Head : -1;
        static string SpiderJoint(int i)
        {
            if (i < SpiderLeg) return i == 0 ? "Thorax" : i == 1 ? "Eyes" : i == 2 ? "Egg sac" :
                i == 3 ? "Left fang" : "Right fang";
            int leg = i - SpiderLeg;
            return "Leg " + (1+leg/3) + (leg%3 == 0 ? " hip" : leg%3 == 1 ? " knee" : " claw");
        }

        static Vector3[] SpiderRig()
        {
            var p = new Vector3[29];
            p[Spine]=V(0,.632f,.014f);
            p[Head]=V(0,.68f,.369f);
            p[Abdomen]=V(0,.743f,-.305f);
            for(int i=0;i<2;i++)
            {
                int s=i*2-1;
                p[Mandible+i]=V(s*.176f,.617f,.585f);
                for(int n=0;n<4;n++)
                {
                    int k=SpiderLeg+(n*2+i)*3;
                    float side=n==1||n==2?1:.742f;
                    p[k]=V(s*.23f,.62f,.305f-n*.176f);
                    p[k+1]=V(s*side*.843f,n==0?1.22f:n==3?1.13f:1.016f,.701f-n*.474f);
                    p[k+2]=V(s*side*1.114f,.116f,1.028f-n*.685f);
                }
            }
            return p;
        }

        sealed partial class Die
        {
            void SilkEgg(Vector3 p,float r)
            {
                Cut(Violet,p,r,r*1.22f,r,.91f,6,.39f);
                Cut(Rift,p+Vector3.up*r*.45f,r*.865f,r*.699f,r*.865f,.76f,6,.32f);
                Cut(WhiteHot,p+Vector3.up*r*.965f,r*.55f,r*.268f,r*.55f,.38f,5,.33f);
            }

            public void Cocoon()
            {
                bone=0;
                Cut(Pit,V(0,.155f,0),.54f,.153f,.54f,.82f,7,.2f);
                Cut(Gold,V(0,.267f,0),.493f,.061f,.493f,.93f,7,.15f);
                SilkEgg(V(0,.927f,0),.467f);
                for(int k=0;k<6;k++)
                {
                    float a=k*PI/3;
                    var dir=V(Sin(a),0,Cos(a));
                    var knee=V(0,.824f,0)+dir*.538f;
                    Spur(Granite,V(0,.127f,0)+dir*.36f,knee,.112f,.068f);
                    Spur(Ivory,knee,V(0,1.383f,0)+dir*.327f,.085f);
                    Spur(Rift,knee,knee+dir*.104f,.082f,.053f);
                    if(k%2==0)SilkEgg(V(0,.43f,0)+dir*.43f,.181f);
                }
                for(int side=-1;side<=1;side+=2)
                {
                    Spur(Gold,V(side*.19f,1.9f,0),V(0,1.671f,0),.068f,.014f,4);
                    Spur(Ivory,V(0,1.671f,side*.19f),V(0,1.575f,0),.047f,.015f,4);
                }
            }

            public void Spider(Vector3[] p,bool small)
            {
                bone=Spine;
                Cut(Pit,V(0,.626f,.04f),.34f,.265f,.391f,.85f,8,.285f);
                Cut(Steel,V(0,.758f,.018f),.36f,.127f,.361f,.745f,8,.32f);
                Cut(Violet,V(0,.788f,.028f),.37f,.054f,.382f,.9f,8,.22f);
                bone=Abdomen;
                Cut(Ink,V(0,.855f,-.526f),.41f,.398f,.474f,1.11f,8,.37f,0,-15);
                Cut(Violet,V(0,.966f,-.565f),.44f,.184f,.489f,.87f,8,.26f,0,-15);
                Cut(Rift,V(0,1.032f,-.566f),.437f,.034f,.481f,.91f,8,.13f,0,-15);
                if(!small)
                {
                    for(int i=0;i<6;i++)
                    {
                        float a=PI*i/3;
                        SilkEgg(V(.264f*Cos(a),1.206f-.062f*Sin(a),-.598f+.29f*Sin(a)),.127f);
                    }
                    SilkEgg(V(0,1.306f,-.612f),.188f);
                }
                for(int side=-1;side<=1;side+=2)
                {
                    for(int n=0;n<3;n++)
                    {
                        float z=-.311f-n*.239f;
                        var tip=V(side*(.357f+(n==1?.089f:0)),1.298f+n*.058f,z-.14f);
                        var baseAt=V(side*.24f,.836f,z);
                        Spur(Granite,baseAt,tip,.152f,.012f);
                        if(!small)Spur(Brass,Vector3.Lerp(baseAt,tip,.53f),Vector3.Lerp(baseAt,tip,.67f),.089f,.072f);
                    }
                }
                bone=Head;
                Cut(Pit,V(0,.683f,.465f),.304f,.228f,.252f,.88f,7,.31f);
                Cut(Granite,V(0,.836f,.453f),.324f,.135f,.261f,.63f,7,.33f,0,9);
                Jewel(Rift,V(0,.866f,.687f),.067f,.139f,.039f);
                Jewel(WhiteHot,V(0,.878f,.721f),.03f,.081f,.016f);
                for(int i=0;i<2;i++)
                {
                    int s=i*2-1;
                    bone=Head;
                    for(int n=0;n<3;n++)
                    {
                        var eye=V(s*(.084f+.074f*n),.706f+n*.033f,.71f-.047f*n);
                        Jewel(Rift,eye,.064f-.009f*n,.071f-.008f*n,.035f);
                        Jewel(WhiteHot,eye+V(0,.004f,.027f),.026f,.041f,.018f);
                    }
                    Spur(Brass,V(s*.095f,.778f,.692f),V(s*.334f,.93f,.534f),.052f,.016f);
                    if(!small)
                    {
                        Spur(Ivory,V(s*.204f,.879f,.486f),V(s*.361f,1.196f,.394f),.087f,.008f);
                        Spur(Tarnish,V(s*.2f,.865f,.474f),V(s*.27f,1.0f,.437f),.117f,.084f);
                    }
                    bone=Mandible+i;
                    var hinge=V(s*.236f,.441f,.811f);
                    Spur(Violet,p[bone],hinge,.115f,.095f,6);
                    Spur(Ivory,hinge,V(s*.085f,.286f,.93f),.097f,.015f,6);
                    Jewel(Rift,hinge+V(0,0,.092f),.045f,.075f,.014f);
                }
                for(int leg=0;leg<8;leg++)
                {
                    int k=SpiderLeg+leg*3;
                    var a=p[k];var b=p[k+1];var c=p[k+2];
                    bone=k;
                    Spur(Ink,a,b,.111f,.083f,6);
                    Spur(Granite,Vector3.Lerp(a,b,.25f),b,.136f,.09f,5);
                    Spur(Brass,Vector3.Lerp(a,b,.61f),Vector3.Lerp(a,b,.707f),.123f,.118f);
                    bone=k+1;
                    Cut(Pit,b,.118f,.124f,.128f,.74f,6,.27f);
                    Spur(Violet,b,c,.094f,.033f,5);
                    Spur(Shale,b,Vector3.Lerp(b,c,.643f),.122f,.069f,5);
                    Spur(Rift,Vector3.Lerp(b,c,.225f),Vector3.Lerp(b,c,.326f),.114f,.103f,5);
                    Spur(Ivory,Vector3.Lerp(b,c,.753f),c,.07f,.036f,5);
                    if(!small)
                    {
                        var spike=b+(b-a).normalized*.257f+Vector3.up*.054f;
                        Spur(leg<2?Ivory:Quartz,b,spike,.111f);
                    }
                    bone=k+2;
                    Spur(Pit,c,Vector3.Scale(c,V(1.046f,0,1.04f)),.064f,.012f);
                }
            }
        }

        void BroodPose(float dt,int skill,float wind,float follow,float lean,bool knocked,bool parried)
        {
            breath=Repeat(breath+dt*(breed==Breed.Egg?7:3.4f),2*PI);
            float f=knocked?1:recoil*recoil;
            recoil=Max(0,recoil-dt/.16f);
            if (breed==Breed.Egg)
            {
                float pulse=Sin(breath)*.047f;
                bones[0].localScale=V(1+pulse,1-pulse-f*.16f,1+pulse);
                bones[0].localRotation=Quaternion.Euler(-f*8,0,Sin(breath)*2);
                return;
            }
            float moved=(owner.position-lastPosition).magnitude*stepScale;
            lastPosition=owner.position;
            walk=MoveTowards(walk,moved>.0001f?1:0,dt*10);
            phase=Repeat(phase+Min(.24f,moved/.905f),1);
            float bite=SmoothStep(0,1,strike);
            strike=Max(0,strike-dt/.24f);
            float crouch=skill==(int)BossMove.Pounce ? wind : 0;
            float spin=skill==(int)BossMove.Web ? wind : 0;
            float lay=skill==(int)BossMove.Hatch ? wind : 0;
            float stun=parried?Clamp01(lean/16f):0;
            var offset=V(Sin(phase*PI*2)*walk*.04f,
                .024f*Sin(breath)-.17f*crouch-.116f*follow-.158f*stun+.093f*spin,
                bite*.186f-f*.054f);
            bones[Spine].localPosition=joints[Spine]+offset;
            bones[Spine].localRotation=Quaternion.Euler(lean-6*bite-6*f,0,Sin(phase*2*PI)*walk*4);
            bones[Head].localRotation=Quaternion.Euler(-14*spin+8*Sin(breath)-lean*.5f+24*bite,0,0);
            bones[Abdomen].localRotation=Quaternion.Euler(Sin(breath)*6+lay*26+crouch*14,0,4*Sin(breath*.5f));
            bones[Abdomen].localScale=Vector3.one*(1+lay*.16f+Sin(breath*3)*lay*.034f);
            for(int side=0;side<2;side++)
                bones[Mandible+side].localRotation=Quaternion.Euler(-18*spin,
                    (side*2-1)*(6+12*Sin(breath)+wind*32-16*bite-17*follow),0);

            for(int leg=0;leg<8;leg++)
            {
                int k=SpiderLeg+leg*3;
                float u=Repeat(phase+((leg/2+leg)%2)*.5f,1)*2;
                float lift=u<1 ? 0 : Sin((u-1)*PI);
                float reach=(u<1 ? .5f-u : SmoothStep(-.5f,.5f,u-1))*.4525f;
                var a=joints[k]+offset;
                var c=joints[k+2]+V(0,.176f*lift,reach)*walk;
                if(leg<2)c+=V((leg*2-1)*.13f,.37f,.03f)*(spin+crouch+stun);
                var ab=joints[k+1]-joints[k];var bc=joints[k+2]-joints[k+1];
                var axis=c-a;
                float span=Max(.001f,axis.magnitude);
                var dir=axis/span;
                float along=(span*span+ab.sqrMagnitude-bc.sqrMagnitude)/(2*span);
                var normal=Vector3.ProjectOnPlane(ab,dir).normalized;
                var b=a+dir*along+normal*Sqrt(Max(0,ab.sqrMagnitude-along*along));
                bones[k].localPosition=a;
                bones[k].localRotation=Quaternion.FromToRotation(ab,b-a);
                bones[k+1].localPosition=b;
                bones[k+1].localRotation=Quaternion.FromToRotation(bc,c-b);
                bones[k+2].localPosition=c;
            }
        }
    }
}
