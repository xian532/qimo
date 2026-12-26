using System.IO;
using Game.Art;
using UnityEngine;

namespace Game.Boot
{
    // Opt-in colour buffer checks for the packaged player. No screen grabs or writes on the normal path.
    internal static class ArtVerification
    {
        public static bool Requested(string[] args) => Application.isBatchMode
            && System.Array.IndexOf(args,"-ew-artcheck")>=0 && System.Array.IndexOf(args,"-logFile")>=0
            && SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null;

        public static void Capture(Camera camera,string label)
        {
            var former=camera.targetTexture;
            var active=RenderTexture.active;
            var target=RenderTexture.GetTemporary(1440,810,24,RenderTextureFormat.ARGB32);
            var frame=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=target;
                camera.Render();
                RenderTexture.active=target;
                frame.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                frame.Apply();
                var file=Application.consoleLogPath+"."+label+".png";
                if(File.Exists(file)) file=Application.consoleLogPath+"."+label+"."+System.Guid.NewGuid().ToString("N")+".png";
                using(var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write))
                {
                    var data=frame.EncodeToPNG();
                    stream.Write(data,0,data.Length);
                }
                var skin=Object.FindObjectOfType<DawnGuard>().GetComponentInChildren<SkinnedMeshRenderer>();
                var shader=Resources.Load<Shader>("Afterglow");
                Debug.Log($"[ArtTest] {label} v{Application.version} skin={skin.bones.Length} palette={skin.sharedMaterial.mainTexture.width} sparkShader={shader && shader.isSupported} clips={Resources.LoadAll<AudioClip>("WatchAudio").Length}");
            }
            finally
            {
                camera.targetTexture=former;
                RenderTexture.active=active;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(frame);
            }
        }
    }
}
