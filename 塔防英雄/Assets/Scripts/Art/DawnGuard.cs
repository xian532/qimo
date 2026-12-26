using Game.Core;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Game.Art
{
    // Mounted below the controller. All targets and bind offsets are in the warden's model space.
    [DefaultExecutionOrder(80)]
    public sealed partial class DawnGuard : MonoBehaviour
    {
        static readonly int[] Swatches = {
            0x111726,0x1D293F,0x314669,0x58718D,0xACC8D2,0x073E59,0x126580,0x218BA1,
            0x4AB3BE,0x693222,0xA85129,0xDD8337,0xF5AF48,0xFFE096,0x3B1528,0x711D31,
            0xAD2934,0xD33A2F,0xF26039,0x38222C,0x72392D,0xB97049,0xFBF0D8,0x25C6C4,
            0x70FFF0,0xFFF4BC
        };
        static Material enamel, silver;
        static Mesh compass;
        [SerializeField] Transform shield, sword, mark;
        [SerializeField] bool vista, guard, bound;
        [SerializeField] float phase, moving, crouch, impact, hurt, weight, cut;
        [SerializeField] int strike;
        [SerializeField] Vector3 last, stride=Vector3.forward;

        // 热重载时连同原始绑定姿态保存，不能把挥剑中的姿态当成新的静止姿态。
        [System.Serializable]
        sealed class Joint
        {
            public Transform bone;
            public Vector3 pivot, localBind;
            public Quaternion bind;
            public Joint(Transform root,Transform t)
            {
                bone=t;
                localBind=t.localPosition;
                pivot=root.InverseTransformPoint(t.position);
                bind=Quaternion.Inverse(root.rotation)*t.rotation;
            }
        }
        [System.Serializable]
        sealed class Side
        {
            public Joint arm, elbow, palm, guard, hip, knee, ankle, skirt;
        }
        [SerializeField] Side[] sides = new Side[2];
        [SerializeField] Joint[] cape = new Joint[12];
        [SerializeField] Joint pelvis, chest, head, crest;

        public void Bind(Transform aegis,Transform sunblade)
        {
            var prefab=Resources.Load<GameObject>("DawnGuard/SilverKnight");
            var model=Instantiate(prefab ? prefab : Resources.Load<GameObject>("DawnGuard/DawnGuard"),transform,false);
            var controller=model ? model.GetComponent<Animator>() : null;
            if(controller)controller.enabled=false;
            if(prefab)knightModel=model;
            var skin=model ? model.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            if(!BindRig(aegis,sunblade,skin))
            {
                Debug.LogError("[DawnGuard] initial rig binding failed.");
                return;
            }
            Ready();
        }

        bool BindRig(Transform aegis,Transform sunblade,SkinnedMeshRenderer skin)
        {
            if(!aegis || !sunblade || !skin)return false;
            shield=aegis;
            sword=sunblade;
            if(skin.name=="SilverKnight")
            {
                if(!silver)
                {
                    var color=Resources.Load<Texture2D>("DawnGuard/SilverColor");
                    if(!color)return false;
                    silver=new Material(VisualBuilder.CreateMaterial(Color.white,.08f,.27f))
                        {name="Silver Knight",mainTexture=color};
                    if(silver.HasProperty("_EmissionMap"))
                    {
                        silver.EnableKeyword("_EMISSION");
                        silver.SetTexture("_EmissionMap",color);
                        silver.SetColor("_EmissionColor",Color.white*.24f);
                    }
                }
                skin.sharedMaterial=silver;
            }
            else
            {
                if(!enamel)enamel=ForgePalette.Create("Dawn enamel",Swatches,.20f,.39f,23,1.22f);
                skin.sharedMaterial=enamel;
            }
            skin.quality=SkinQuality.Bone4;
            skin.localBounds=new Bounds(Vector3.up*.27f,new Vector3(3.2f,3.8f,3.8f));
            var map=new Dictionary<string,Joint>();
            foreach(var t in skin.bones)
                if(t)map[t.name]=new Joint(transform,t);
            Joint Get(string name) => map.TryGetValue(name,out var joint)?joint:null;
            pelvis=Get("Pelvis");
            chest=Get("Breast");
            head=Get("Helm");
            crest=Get("Crest");
            if(pelvis==null || chest==null || head==null || crest==null)return false;
            for(int i=0;i<2;++i)
            {
                string s=i==0?"Left":"Right";
                sides[i]=new Side{arm=Get(s+"Arm"),elbow=Get(s+"Elbow"),palm=Get(s+"Palm"),
                    guard=Get(s+"Guard"),hip=Get(s+"Hip"),knee=Get(s+"Knee"),ankle=Get(s+"Ankle"),skirt=Get(s+"Plate")};
                if(sides[i].arm==null || sides[i].elbow==null || sides[i].palm==null ||
                   sides[i].guard==null || sides[i].hip==null || sides[i].knee==null ||
                   sides[i].ankle==null || sides[i].skirt==null)return false;
            }
            for(int i=0;i<12;++i)
            {
                cape[i]=Get("Cape"+i/4+i%4);
                if(cape[i]==null)return false;
            }
            bound=true;
            return true;
        }

        bool RebindExisting()
        {
            var aegis=transform.Find("Aegis");
            var sunblade=transform.Find("Sunblade");
            var skin=GetComponentInChildren<SkinnedMeshRenderer>(true);
            return BindRig(aegis,sunblade,skin);
        }

        public void Showcase()
        {
            vista=true;
            if(mark)mark.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            GameEvents.CombatCue+=Cue;
            if(!bound || pelvis==null || chest==null || sides==null || sides.Length<2 ||
               sides[0]==null || sides[1]==null || cape==null || cape.Length<12 || cape[0]==null)
                RebindExisting();
            if(bound)Ready();
        }
        void OnDisable(){GameEvents.CombatCue-=Cue;}
        void Cue(string id,Vector3 position)
        {
            if(vista || fallen)return;
            if(id=="hurt")hurt=1;
            if(id=="parry" || id=="guard")impact=id=="parry"?1:.55f;
        }

        public void Ready()
        {
            if(!bound)return;
            ResetMotion();
            strike=0;
            guard=false;
            phase=moving=crouch=weight=cut=hurt=impact=0;
            last=transform.position;
            stride=Vector3.forward;
            sword.SetLocalPositionAndRotation(new Vector3(.64f,.81f,.21f),Quaternion.Euler(18,0,-12));
            shield.SetLocalPositionAndRotation(new Vector3(-.64f,1.01f,.23f),Quaternion.Euler(90,-23,0));
            shield.localScale=Vector3.one;
            if(!mark)mark=transform.Find("Bearing");
            if(!mark)mark=MakeCompass();
            if(HasCombatMotion)CombatPose(0,0);
            else Pose(0);
        }

        public void Stance(int stage,float force,float swing,bool blocking,float recoil)
        {
            strike=stage;
            weight=force;
            cut=swing;
            guard=blocking;
            impact=recoil;
        }

        void LateUpdate()
        {
            float dt=vista || finishFall?Time.unscaledDeltaTime:Time.deltaTime;
            if(!bound || dt<=0)return;
            var delta=transform.position-last;
            last=transform.position;
            delta.y=0;
            float travel=vista?0:delta.magnitude;
            if(travel>Max(1.7f,25*dt))travel=0;
            if(travel>.0001f)
            {
                var heading=transform.InverseTransformDirection(delta.normalized);
                stride=Vector3.Slerp(stride,heading,1-Exp(-23*dt));
                stride.y=0;
                if(stride.sqrMagnitude<.02f)stride=heading;
                stride.Normalize();
                // One stance lasts 0.56 m. The raised foot returns along a smooth arc.
                if(!HasCombatMotion)phase=Repeat(phase+Min(.19f,travel/1.76f),1);
            }
            moving=MoveTowards(moving,Clamp01(travel/(dt*2.7f)),dt*9);
            crouch=MoveTowards(crouch,guard?1:0,dt*10);
            hurt=Max(0,hurt-dt*4.6f);
            if(HasCombatMotion)CombatPose(dt,travel);
            else Pose(vista?Time.unscaledTime:Time.time);
        }

        void Turn(Joint j,Quaternion delta) => j.bone.rotation=transform.rotation*delta*j.bind;

        // Two-segment solve. The end target stays exact even at the tip of a long counter thrust.
        void Bend(Joint a,Joint b,Joint c,Vector3 target,Vector3 pole,Quaternion endTurn)
        {
            Vector3 start=transform.InverseTransformPoint(a.bone.position);
            Vector3 line=target-start;
            float length=Max(.001f,line.magnitude);
            Vector3 dir=line/length;
            Vector3 normal=Vector3.ProjectOnPlane(pole,dir).normalized;
            Vector3 ab=b.pivot-a.pivot,bc=c.pivot-b.pivot;
            float reach=(ab.sqrMagnitude-bc.sqrMagnitude+length*length)/(2*length);
            float rise=Sqrt(Max(0,ab.sqrMagnitude-reach*reach));
            Vector3 middle=start+dir*reach+normal*rise;
            Turn(a,Quaternion.FromToRotation(ab,middle-start));
            b.bone.SetPositionAndRotation(transform.TransformPoint(middle),
                transform.rotation*Quaternion.FromToRotation(bc,target-middle)*b.bind);
            c.bone.SetPositionAndRotation(transform.TransformPoint(target),transform.rotation*endTurn*c.bind);
        }

        void Pose(float time)
        {
            if (!bound || pelvis == null || chest == null || head == null || crest == null)
                return;
            float breath=Sin(time*2.7f);
            float beat=Cos((phase-.16f)*PI*2);
            float bob=Cos((phase-.16f)*PI*4);
            float recoil=hurt*Sin((1-hurt)*PI);
            bool counter=strike==4;
            float twist=weight*(counter?-16:strike==3?Lerp(-9,-42,cut):strike==2?Lerp(-7,21,cut):Lerp(-11,-28,cut));
            float lean=moving*6+crouch*8+(counter?12:5)*weight-15*recoil-impact*6;
            float turn=twist+crouch*21+moving*beat*8;
            var center=pelvis.pivot+new Vector3(.031f*moving*beat,
                -.015f+breath*.009f-(.059f+.03f*bob)*moving-.072f*crouch-.045f*weight,
                .062f*weight-.033f*crouch);
            var waist=Quaternion.Euler(0,twist*.33f-moving*beat*10,1.9f*beat*moving);
            var upper=Quaternion.Euler(lean+breath*.83f,turn,-3*crouch+3*beat*moving+recoil*8);
            pelvis.bone.SetPositionAndRotation(transform.TransformPoint(center),transform.rotation*waist*pelvis.bind);
            Turn(chest,upper);
            Turn(head,Quaternion.Euler(2+lean*.33f,turn*.34f+(vista?7+Sin(time*.84f)*4:0),3*recoil));
            Turn(crest,Quaternion.Euler(6*moving+4*Sin(time*3.1f)+weight*9,turn*.48f,3*breath));

            for(int i=0;i<2;++i)
            {
                var j=sides[i];
                int sign=i*2-1;
                float step=Repeat(phase+i*.5f,1);
                float t=Clamp01((step-.32f)/.68f);
                float lift=Sin(t*PI);
                float fore=(step<.32f?.28f-step*1.75f:SmoothStep(-.28f,.28f,t))*moving;
                Vector3 foot=j.ankle.pivot+new Vector3(sign*(.022f+.065f*crouch+.062f*weight),
                    lift*lift*.22f*moving,sign*(.09f*weight-.097f*crouch));
                foot+=new Vector3(stride.x*.58f,0,stride.z)*fore;
                float toe=lift*moving*(16-27*t)*stride.z;
                foot.y+=Max(0,toe)*.0046f;
                Bend(j.hip,j.knee,j.ankle,foot,new Vector3(sign*.16f,0,1),
                    Quaternion.Euler(toe,sign*(6+crouch*12),0));
                Turn(j.skirt,waist*Quaternion.Euler(-13*Max(0,fore)-10*lift*moving,0,sign*(6*crouch+7*moving)));

                var grip=i==0?shield:sword;
                Vector3 hand=grip.localPosition-grip.localRotation*Vector3.up*(.09f*grip.localScale.y);
                Turn(j.guard,upper*Quaternion.Euler(-7*weight,0,sign*(2+5*weight+4*crouch)));
                Bend(j.arm,j.elbow,j.palm,hand,new Vector3(sign*.72f,-1,-.82f),
                    i==0?grip.localRotation*Quaternion.Euler(-90,0,0):grip.localRotation);
            }
            // Each of the three embroidered folds is a chain. A delayed wave runs down the cloth.
            for(int i=0;i<cape.Length;i++)
            {
                float row=i%4, side=i/4-1;
                float sway=Sin(time*3.8f-row*.86f+side*.4f);
                float wind=(vista?10:4)+moving*29+weight*19+row*(2+moving*3);
                float flick=sway*(2+row*1.9f)+beat*moving*5;
                Turn(cape[i],Quaternion.Euler(wind+flick,turn*(.77f-.16f*row),side*1.65f+sway*3));
            }
        }

        Transform MakeCompass()
        {
            if(!compass)
            {
                var v=new List<Vector3>();
                var triangles=new List<int>();
                void Tri(Vector3 a,Vector3 b,Vector3 c)
                {
                    int n=v.Count;
                    v.Add(a);v.Add(b);v.Add(c);
                    triangles.Add(n);triangles.Add(n+1);triangles.Add(n+2);
                }
                Vector3 Ray(int k) => Quaternion.Euler(0,k*5f,0)*Vector3.forward;
                for(int i=0;i<72;++i)
                {
                    int j=i%18;
                    if(j<2 || j>15)continue;
                    float r=j<4 || j>13?.942f:.915f;
                    Vector3 a=Ray(i),b=Ray(i+1);
                    Tri(a*.88f,a*r,b*r);
                    Tri(a*.88f,b*r,b*.88f);
                }
                Tri(Ray(-1)*.86f,Ray(0)*1.12f,Ray(1)*.86f);
                compass=new Mesh{name="Vanguard bearing"};
                compass.SetVertices(v);compass.SetTriangles(triangles,0);compass.RecalculateNormals();
            }
            var t=EmberForge.Root(transform,"Bearing",Vector3.up*.103f);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=compass;
            var r2=t.gameObject.AddComponent<MeshRenderer>();
            r2.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            r2.sharedMaterial=VisualBuilder.CreateUnlitMaterial(new Color32(98,242,219,255));
            return t;
        }
    }
}
