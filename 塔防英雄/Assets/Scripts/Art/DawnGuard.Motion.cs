using UnityEngine;
using static UnityEngine.Mathf;

namespace Game.Art
{
    // The game owns movement and damage. Sample only the SilverKnight child, never the hero root.
    public sealed partial class DawnGuard
    {
        const string MotionFolder="DawnGuard/Motions/";
        [SerializeField] GameObject knightModel;
        [SerializeField] AnimationClip run, block, death, slash, thrust, slam;
        [SerializeField] bool combat, fallen, finishFall;
        [SerializeField] float deathTime, swingAt, swingLength;
        [SerializeField] Vector3 fallPosition;
        [SerializeField] Quaternion fallRotation;
        int nextStage;
        float anticipation;
        Transform[] joints;
        Quaternion[] saved;

        public bool HasCombatMotion => combat && bound && knightModel && run && block && death && slash && thrust && slam;
        public void BeginCombat()
        {
            if (!bound || vista) return;
            if (!knightModel) knightModel=transform.Find("SilverKnight(Clone)")?.gameObject;
            if (!knightModel) return;
            run=Resources.Load<AnimationClip>(MotionFolder+"Run");
            block=Resources.Load<AnimationClip>(MotionFolder+"Block");
            death=Resources.Load<AnimationClip>(MotionFolder+"Death");
            slash=Resources.Load<AnimationClip>(MotionFolder+"Slash");
            thrust=Resources.Load<AnimationClip>(MotionFolder+"Thrust");
            slam=Resources.Load<AnimationClip>(MotionFolder+"Slam");
            combat=true;
            // The procedural showcase solver can stretch forearms. Start from the authored bone lengths.
            foreach (var side in sides)
            {
                if(side.elbow.localBind==Vector3.zero)continue;
                side.elbow.bone.localPosition=side.elbow.localBind;
                side.palm.bone.localPosition=side.palm.localBind;
                side.knee.bone.localPosition=side.knee.localBind;
                side.ankle.bone.localPosition=side.ankle.localBind;
            }
            if (!HasCombatMotion) Debug.LogWarning("SilverKnight 动作片段不完整，使用原骨架动作。",this);
            Ready();
        }

        public void Block(bool held)
        {
            guard=held;
            if(held) swingLength=0;
        }

        public void PrepareCombo(int stage,float progress)
        {
            nextStage=stage;
            anticipation=progress;
        }

        // Same cloth pose is used when fitting the death clip to the ground in the editor.
        public static float FallCapeAngle(float frame) =>
            Lerp(5,41,InverseLerp(30,52,frame))*(1-InverseLerp(72,94,frame));

        public bool Fall()
        {
            if(!HasCombatMotion)return false;
            fallPosition=transform.position;
            fallRotation=transform.rotation;
            fallen=true;
            guard=false;
            deathTime=swingLength=impact=hurt=crouch=0;
            if(mark)mark.gameObject.SetActive(false);
            return true;
        }

        public void FinishFall() => finishFall=fallen;

        void ResetMotion()
        {
            if(fallen)
            {
                transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                if(mark)mark.gameObject.SetActive(!vista);
            }
            fallen=finishFall=false;
            PrepareCombo(0,0);
            deathTime=swingLength=0;
        }

        AnimationClip StrikeClip => strike==1?slash:strike==3?slam:thrust;
        // Impact frames measured on the original 30 Hz hand trajectories.
        float ContactFrame => strike==1?18:strike==3?36:15;
        public void Swing(int stage,float recovery,TrailRenderer trail)
        {
            if(!HasCombatMotion || fallen)return;
            strike=stage;
            swingAt=Time.time;
            swingLength=recovery;
            if(!trail)return;
            // Damage is immediate. Rebuild the incoming blade arc from the preceding mocap samples.
            for(int i=6;i>=0;--i)
            {
                StrikeClip.SampleAnimation(knightModel,(ContactFrame-i*.45f)/30f);
                AttachSword();
                trail.AddPosition(sword.TransformPoint(Vector3.up*1.22f));
            }
        }

        void AttachSword()
        {
            Joint hand=sides[1].palm;
            var rotation=hand.bone.rotation*Quaternion.Inverse(hand.bind);
            if(fallen)
            {
                var axis=rotation*Vector3.up;
                float limit=-Max(0,hand.bone.position.y-transform.position.y-.05f)/(1.43f*transform.lossyScale.y);
                if(axis.y<limit)
                {
                    axis.y=limit;
                    rotation=Quaternion.FromToRotation(rotation*Vector3.up,axis)*rotation;
                    hand.bone.rotation=rotation*hand.bind;
                }
            }
            sword.rotation=rotation;
            sword.position=hand.bone.position+sword.TransformVector(Vector3.up*.09f);
        }

        // Lower body and torso mix independently to keep the shield raised while strafing.
        void Blend(AnimationClip clip,float time,float legs,float upper,Quaternion direction)
        {
            if(joints==null)
            {
                var l=sides[0];var r=sides[1];
                joints=new[]{pelvis.bone,l.hip.bone,l.knee.bone,l.ankle.bone,r.hip.bone,r.knee.bone,r.ankle.bone,
                    chest.bone,head.bone,l.arm.bone,l.elbow.bone,l.palm.bone,r.arm.bone,r.elbow.bone,r.palm.bone};
                saved=new Quaternion[joints.Length];
            }
            var origin=pelvis.bone.localPosition;
            for(int i=0;i<joints.Length;i++)saved[i]=joints[i].localRotation;
            var torso=chest.bone.rotation;
            clip.SampleAnimation(knightModel,time);
            var nextTorso=chest.bone.rotation;
            pelvis.bone.rotation=transform.rotation*direction*Quaternion.Inverse(transform.rotation)*pelvis.bone.rotation;
            pelvis.bone.localPosition=Vector3.Lerp(origin,pelvis.bone.localPosition,legs);
            for(int i=0;i<joints.Length;i++)
            {
                if(joints[i]==chest.bone)chest.bone.rotation=Quaternion.Slerp(torso,nextTorso,upper);
                else joints[i].localRotation=Quaternion.Slerp(saved[i],joints[i].localRotation,i<7?legs:upper);
            }
        }

        void CombatPose(float dt,float travel)
        {
            float elapsed=Time.time-swingAt;
            float progress=swingLength>0?Clamp01(elapsed/swingLength):1;
            weight=1-SmoothStep(0,1,InverseLerp(.56f,1,progress));
            float t=Time.time;
            float brace=SmoothStep(0,1,crouch);
            if(fallen)
            {
                // The soul can move during the respawn countdown. Leave the body where it fell.
                transform.SetPositionAndRotation(fallPosition,fallRotation);
                deathTime=Min(death.length,deathTime+dt*1.45f);
                death.SampleAnimation(knightModel,deathTime);
                moving=0;
            }
            else
            {
                block.SampleAnimation(knightModel,brace*block.length);
                var p=pelvis.bone.position;
                pelvis.bone.position=p+transform.up*(Sin(t*2.7f)*.008f*(1-moving));
                if(moving>0)
                {
                    // One take travels 2.90 model metres. Match the planted foot to actual displacement.
                    float length=2.90f*transform.lossyScale.z;
                    phase=Repeat(phase+Min(travel/Max(.01f,length),dt*2.6f),1);
                    float yaw=Atan2(stride.x,stride.z)*Rad2Deg;
                    bool reverse=Abs(yaw)>105;
                    if(reverse)yaw-=Sign(yaw)*180;
                    Blend(run,(reverse?1-phase:phase)*run.length,moving,moving*(1-brace),Quaternion.Euler(0,yaw,0));
                }
                if(weight>0)
                {
                    var clip=StrikeClip;
                    float start=ContactFrame/30f;
                    float end=strike==3?62/30f:clip.length;
                    Blend(clip,Lerp(start,end,progress),weight*(1-moving*.87f),weight,Quaternion.identity);
                }
                if(nextStage==2 || nextStage==3)
                {
                    bool heavy=nextStage==3;
                    float frame=heavy?Lerp(31,36,anticipation):Lerp(9,15,anticipation);
                    float lift=SmoothStep(0,1,anticipation*1.5f);
                    Blend(heavy?slam:thrust,frame/30f,0,lift,Quaternion.identity);
                }
                float flinch=hurt*Sin((1-hurt)*PI);
                chest.bone.rotation*=Quaternion.Euler(-12*flinch-6*impact,0,6*flinch);
            }

            AttachSword();
            AttachShield(brace);
            impact=Max(0,impact-dt*4.8f);
            AnimateArmor(t);
        }

        void AttachShield(float brace)
        {
            var left=sides[0];
            var elbow=left.elbow.bone.position;
            var palm=left.palm.bone.position;
            var center=Vector3.Lerp(elbow,palm,.76f-.4f*brace);
            float down=fallen?InverseLerp(1.2f,2.9f,deathTime):0;
            var normal=Vector3.Slerp(new Vector3(-.62f,0,.79f),Vector3.forward,brace);
            if(moving>0 || weight>0)
                normal=Vector3.Slerp(normal,new Vector3(-.96f,0,.28f),Max(moving*(1-brace),weight));
            normal=Vector3.Slerp(normal,Vector3.up,down);
            var recoil=impact*Sin((1-impact)*PI);
            shield.localRotation=Quaternion.FromToRotation(Vector3.up,normal)*Quaternion.Euler(-11*recoil,0,0);
            shield.localScale=Vector3.one*(1+.48f*brace);
            var local=transform.InverseTransformPoint(center)+normal*(.085f+.055f*brace-.075f*recoil);
            local.x-=.014f+.078f*brace;
            local.y=Max(local.y,.09f+.36f*(1-down));
            local.y=Lerp(local.y,.09f,InverseLerp(2.8f,3.2f,deathTime));
            shield.localPosition=local;
        }

        void AnimateArmor(float t)
        {
            // The rig has separate cloth chains, plates and pauldrons absent from the Mixamo skeleton.
            var body=Quaternion.Inverse(transform.rotation)*chest.bone.rotation*Quaternion.Inverse(chest.bind);
            var waist=Quaternion.Inverse(transform.rotation)*pelvis.bone.rotation*Quaternion.Inverse(pelvis.bind);
            for(int i=0;i<2;i++)
            {
                var s=sides[i];
                Turn(s.guard,body);
                Turn(s.skirt,Quaternion.Slerp(waist,Quaternion.Inverse(transform.rotation)*s.hip.bone.rotation*Quaternion.Inverse(s.hip.bind),.49f));
            }
            float wind=fallen?0:1;
            for(int i=0;i<cape.Length;i++)
            {
                float row=i%4;
                float wave=Sin(5*t-.8f*row+i/4)*wind;
                float lift=fallen?FallCapeAngle(deathTime*30):
                    3+moving*(9+row*2)+weight*6+wave*(2+row);
                Turn(cape[i],Quaternion.Slerp(body,Quaternion.identity,.53f*wind)*Quaternion.Euler(lift,0,wave*3));
            }
            Turn(crest,Quaternion.Inverse(transform.rotation)*head.bone.rotation*Quaternion.Inverse(head.bind)*
                Quaternion.Euler(wind*(6*moving+4*Sin(t*3.1f)),0,0));
        }
    }
}
