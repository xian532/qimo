using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Game.Editor
{
    // Bake the six generic Mixamo FBXs onto SilverKnight. The source meshes stay out of Resources.
    public static class KnightMotionBaker
    {
        const string Output = "Assets/Resources/DawnGuard/Motions";
        [MenuItem("Tools/余烬守望/从选中文件夹转换剑盾动作")]
        public static void Bake()
        {
            string folder = AssetDatabase.GetAssetPath(Selection.activeObject);
            if (!AssetDatabase.IsValidFolder(folder))
                throw new System.ArgumentException("请在 Project 中选择含 Sword And Shield 系列 FBX 的文件夹。");
            if (!AssetDatabase.IsValidFolder(Output))
                AssetDatabase.CreateFolder("Assets/Resources/DawnGuard", "Motions");
            foreach (var name in new [] {"Run","Block","Death","Attack (1)","Attack (2)","Attack"})
            {
                var path = folder + "/Sword And Shield " + name + ".fbx";
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                    .FirstOrDefault(c => !c.name.StartsWith("__"));
                if (!asset || !clip || clip.humanMotion)
                    throw new System.ArgumentException("需要 Generic 骨架动画 " + path);
                var source = Object.Instantiate(asset);
                var target = Object.Instantiate(Resources.Load<GameObject>("DawnGuard/SilverKnight"));
                try { Convert(source,target,clip,name); }
                finally { Object.DestroyImmediate(source); Object.DestroyImmediate(target); }
            }
            AssetDatabase.SaveAssets();
        }

        static void Convert(GameObject source, GameObject target, AnimationClip motion, string name)
        {
            var src = source.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("mixamorig:"))
                .ToDictionary(t => t.name.Substring(t.name.IndexOf(':')+1));
            var skin = target.GetComponentInChildren<SkinnedMeshRenderer>();
            var rig = skin.bones.ToDictionary(t => t.name);
            var bind = rig.ToDictionary(p => p.Key,p => p.Value.rotation);
            var rest = rig.ToDictionary(p => p.Key,p => p.Value.position);
            var channels = new Dictionary<EditorCurveBinding,AnimationCurve>();
            void Key(Transform joint,string property,float time,float value)
            {
                string path = AnimationUtility.CalculateTransformPath(joint, target.transform);
                var id = EditorCurveBinding.FloatCurve(path,typeof(Transform),property);
                if (!channels.TryGetValue(id,out var curve)) channels[id]=curve=new AnimationCurve();
                curve.AddKey(time,value);
            }
            void Aim(string bone, string next, Vector3 direction)
            {
                rig[bone].rotation = Quaternion.FromToRotation(rest[next]-rest[bone],direction)*bind[bone];
            }
            Vector3 Direction(string a,string b) => (src[b].position-src[a].position).normalized;
            bool running=name=="Run", dying=name=="Death", jumping=name=="Attack";
            int count=RoundToInt(motion.length*30);
            if (count<1 || !src.ContainsKey("Hips")) throw new System.ArgumentException(name);
            for (int frame=0; frame<=count; frame++)
            {
                float time=frame/30f;
                motion.SampleAnimation(source,running && frame==count?0:time);
                var hips=src["Hips"];
                var center=hips.position;
                // Keep the fall relative to the place of death. All combat travel belongs to HeroController.
                center.x=dying?center.x:running?center.x+.018f:0;
                center.z=dying?center.z-.36f:running?0:name=="Block"?center.z*.38f:0;
                var pelvis=rig["Pelvis"];
                pelvis.position=center;
                pelvis.rotation=hips.rotation;
                rig["Breast"].rotation=src["Spine2"].rotation;
                rig["Helm"].rotation=src["Head"].rotation;
                float floor=float.PositiveInfinity;
                foreach(string s in new[]{"Left","Right"})
                {
                    Aim(s+"Hip",s+"Knee",Direction(s+"UpLeg",s+"Leg"));
                    Aim(s+"Knee",s+"Ankle",Direction(s+"Leg",s+"Foot"));
                    var toe=Direction(s+"Foot",s+"ToeBase");
                    var ankle=Quaternion.FromToRotation(new Vector3(0,-.64f,.77f),toe);
                    rig[s+"Ankle"].rotation=ankle*bind[s+"Ankle"];
                    float sole=Min((ankle*new Vector3(0,-.13f,.18f)).y,(ankle*new Vector3(0,-.13f,-.07f)).y);
                    floor=Min(floor,rig[s+"Ankle"].position.y+sole);
                    Aim(s+"Arm",s+"Elbow",Direction(s+"Arm",s+"ForeArm"));
                    Aim(s+"Elbow",s+"Palm",Direction(s+"ForeArm",s+"Hand"));
                    if(s=="Right")
                    {
                        var grip=Direction("RightHandPinky1","RightHandIndex1");
                        // The short strike has a reverse grip. Turn the blade along the thrust for our long sword.
                        float align=name=="Attack (2)"?Clamp01(Min((frame-7)/6f,(23-frame)/6f)):
                            jumping?Clamp01(1-Abs(frame-36)/4f):name=="Attack (1)"?Clamp01(1-Abs(frame-18)/2f):0;
                        var hand=rig[s+"Palm"].position;
                        var aim=new Vector3(0,1.14f,1.65f)-hand;
                        if(name=="Attack (2)") grip=Vector3.Slerp(grip,Vector3.up,Clamp01(1-Abs(frame-11)/4f));
                        grip=Vector3.Slerp(grip,aim.normalized,align);
                        if(name=="Block")grip=Vector3.Slerp(new Vector3(.19f,.94f,.28f),grip,InverseLerp(0,6,frame));
                        if(dying)grip.y=Max(grip.y,-Max(0,hand.y-.08f)/1.4f);
                        rig["RightPalm"].rotation=Quaternion.FromToRotation(Vector3.up,grip)*bind["RightPalm"];
                    }
                    else rig["LeftPalm"].rotation=rig["LeftElbow"].rotation*Quaternion.Inverse(bind["LeftElbow"])*bind["LeftPalm"];
                }
                float lift=running?Max(0,Min(src["LeftFoot"].position.y,src["RightFoot"].position.y)-.145f):0;
                float plant=jumping?1-Clamp01(Min((frame-12)/4f,(37-frame)/3f)):1;
                pelvis.position+=Vector3.up*((lift-floor)*plant);
                if(dying || name=="Block")
                {
                    // Ground the kneeling and prone poses against the actual boots, knees and breastplate.
                    foreach (var joint in rig)
                        if (joint.Key.StartsWith("Cape"))
                            joint.Value.rotation=rig["Breast"].rotation*Quaternion.Euler(dying?Game.Art.DawnGuard.FallCapeAngle(frame):5,0,0)*bind[joint.Key];
                    var mesh=new Mesh();
                    skin.BakeMesh(mesh);
                    float ground=float.PositiveInfinity;
                    foreach(var vertex in mesh.vertices)
                        ground=Min(ground,skin.transform.TransformPoint(vertex).y);
                    Object.DestroyImmediate(mesh);
                    pelvis.position-=Vector3.up*ground;
                }
                Vector3 p=pelvis.localPosition;
                Key(pelvis,"m_LocalPosition.x",time,p.x);
                Key(pelvis,"m_LocalPosition.y",time,p.y);
                Key(pelvis,"m_LocalPosition.z",time,p.z);
                foreach(var item in rig)
                {
                    var key=item.Key;
                    if(key.StartsWith("Cape") || key.EndsWith("Plate") || key.EndsWith("Guard") || key=="Crest")continue;
                    var t=item.Value;
                    var q=t.localRotation;
                    Key(t,"m_LocalRotation.x",time,q.x);
                    Key(t,"m_LocalRotation.y",time,q.y);
                    Key(t,"m_LocalRotation.z",time,q.z);
                    Key(t,"m_LocalRotation.w",time,q.w);
                }
            }
            string label=name=="Attack (1)"?"Slash":name=="Attack (2)"?"Thrust":jumping?"Slam":name;
            var output=new AnimationClip {name=label,frameRate=30};
            AnimationUtility.SetEditorCurves(output,channels.Keys.ToArray(),channels.Values.ToArray());
            output.EnsureQuaternionContinuity();
            var settings=AnimationUtility.GetAnimationClipSettings(output);
            settings.loopTime=running;
            AnimationUtility.SetAnimationClipSettings(output,settings);
            string file=Output+"/"+label+".anim";
            var existing=AssetDatabase.LoadAssetAtPath<AnimationClip>(file);
            if (existing) { EditorUtility.CopySerialized(output,existing); Object.DestroyImmediate(output); }
            else AssetDatabase.CreateAsset(output,file);
            Debug.Log($"[Knight] {label} {count} frames, {channels.Count} curves");
        }
    }
}
