using UnityEngine;

namespace Game.Boot
{
    // 28 秒序章的轻量音效时间线。背景音乐仍由 GameBootstrap 的 AudioManager 管理。
    internal static class OpeningScore
    {
        public static void Play(GameObject root)
        {
            if (!root) return;
            var host = new GameObject("OpeningScore");
            host.transform.SetParent(root.transform, false);
            host.AddComponent<AudioSource>();
            var director = host.AddComponent<OpeningScoreDriver>();
            director.Begin();
        }

        sealed class OpeningScoreDriver : MonoBehaviour
        {
            AudioSource source;
            static readonly (float time, string sound, float gain)[] Cues =
            {
                (1.6f, "ignite", 0.23f),
                (5.37f, "brood", 0.44f),
                (6.48f, "enemy_spawn", 0.26f),
                (8.43f, "windup", 0.39f),
                (9.64f, "slam", 0.85f),
                (9.76f, "caldera", 0.36f),
                (13.87f, "block", 0.35f),
                (15.64f, "windup", 0.38f),
                (16.62f, "blade2", 0.68f),
                (16.98f, "skill_nova", 0.5f),
                (17.34f, "ignite", 0.4f),
                (18.15f, "ignite", 0.33f),
                (18.97f, "ignite", 0.34f),
                (20.18f, "arc", 0.5f),
                (20.45f, "arc_b", 0.41f),
                (20.72f, "arc", 0.33f),
                (21.69f, "blast", 0.79f),
                (21.87f, "slam", 0.42f),
                (23.33f, "sun", 0.41f),
            };
            readonly AudioClip[] clips = new AudioClip[Cues.Length];
            float start;
            int next;

            public void Begin()
            {
                source = GetComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.volume = .42f;
                for(int i=0;i<Cues.Length;i++)
                    clips[i] = Resources.Load<AudioClip>("WatchAudio/ew_sfx_" + Cues[i].sound);
                start = Time.unscaledTime;
            }

            void Update()
            {
                float elapsed = Time.unscaledTime - start;
                while(next<Cues.Length && elapsed>=Cues[next].time)
                {
                    if(clips[next]) source.PlayOneShot(clips[next],Cues[next].gain);
                    next++;
                }
            }
        }
    }
}
