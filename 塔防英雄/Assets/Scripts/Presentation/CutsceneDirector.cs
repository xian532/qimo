using System.Collections;
using Game.Core;
using UnityEngine;
using UnityEngine.Playables;

namespace Game.Presentation
{
    /// <summary>
    /// 开局过场：使用 Timeline 播放，含镜头运动（Animation Track 驱动相机）、
    /// 角色动画轨道与音效轨道。Space 可跳过。
    /// </summary>
    // @trace MECH-018, AUD-002
    public sealed class CutsceneDirector : MonoBehaviour
    {
        [SerializeField] private PlayableDirector _director;
        [SerializeField] private float _duration = 6f;

        private bool _playing;

        public bool IsPlaying => _playing;

        public void Initialize(PlayableDirector director, float duration)
        {
            _director = director;
            _duration = duration;

            if (_director != null)
            {
                _director.time = 0;
                _director.extrapolationMode = DirectorWrapMode.None;
            }
        }

        public void Play()
        {
            if (_director == null) return;

            _playing = true;
            GameEvents.RaiseBattleStateChanged(BattleState.Cutscene);

            _director.time = 0;
            _director.Play();

            StartCoroutine(WaitAndFinish());
        }

        private IEnumerator WaitAndFinish()
        {
            // 用协程兜底结束，避免依赖 director 的 evaluated event（无界面时更稳）
            float elapsed = 0f;
            while (elapsed < _duration && _playing)
            {
                if (Input.GetKeyDown(KeyCode.Space))
                {
                    Skip();
                    yield break;
                }
                elapsed += Time.deltaTime;
                yield return null;
            }

            Finish();
        }

        public void Skip()
        {
            if (!_playing) return;
            Finish();
        }

        private void Finish()
        {
            // 注意顺序：先广播 Idle（此时 IsPlaying 仍为 true，引导层据此进入战斗），
            // 再清理播放状态。若先置 false，引导层会误判「过场未在播放」而永不开战。
            GameEvents.RaiseBattleStateChanged(BattleState.Idle);

            _playing = false;
            if (_director != null) _director.Stop();
        }
    }
}
