using System.Collections;
using System.Collections.Generic;
using Game.Art;
using Game.Core;
using Game.Data;
using Game.Gameplay;
using Game.Presentation;
using Game.UI;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.UI;

namespace Game.Boot
{
    /// <summary>
    /// 引导层：按固定顺序装配所有系统，并驱动「开始界面 → 过场 → 战斗 → 结算」流程。
    /// 全工程只在此处做系统查找与注入，其余模块通过序列化引用或事件通信。
    /// </summary>
    // @trace MECH-018, PLAT-001, PLAT-002, PLAT-003, ART-003, NUM-004
    public sealed class GameBootstrap : MonoBehaviour
    {
        [Header("数据资产")]
        [SerializeField] private LevelConfig[] _levels;
        [SerializeField] private HeroConfig _heroConfig;
        [SerializeField] private EnemyConfig[] _enemyConfigs;
        [SerializeField] private TowerConfig[] _towerConfigs;
        [SerializeField] private Material _materialTemplate;
        [SerializeField] private RuntimeAnimatorController _heroAnimator;
        [SerializeField] private AudioClip[] _sfxClips;
        [SerializeField] private AudioClip _musicClip;

        [Header("场景对象")]
        [SerializeField] private CameraRig _cameraRig;
        [SerializeField] private HeroController _hero;
        [SerializeField] private PlayableDirector _introDirector;

        private const float IntroDuration = 6f;

        private WorldContext _world;
        WatchVista vista;
        void ShowVista(){
            if(!vista)vista=new GameObject("Watch at dusk").AddComponent<WatchVista>();
            _cameraRig.SetExternalControl(true);
            vista.Open(Camera.main,_levelIndex);
        }
        void HideVista(){
            if(!vista || !vista.gameObject.activeSelf)return;
            vista.Close();
            _cameraRig.SetExternalControl(false);
        }
        private Font _font;
        private Canvas _canvas;
        private HudController _hud;
        private SkillBook _book;
        private BoonPanel _boonPanel;
        private float _draftSpeed=1;
        private int _draftFrame=-1;
        private float _resumeSpeed=1;
        private float _pauseSpeed=1;
        private bool _focusPaused;
        private bool _automated;
        private int _ignoreLockThrough = -1;
        private Canvas _hudLayer;
        private GraphicRaycaster _hudClicks;
        private IMECompositionMode _previousIME;
        private StartScreen _startScreen;
        private EndScreen _endScreen;
        private AudioManager _audio;
        private CutsceneDirector _cutscene;
        private GameObject _pausePanel;
        private Button _pauseResumeButton;
        private Button _pauseRestartButton;
        private ActorAnimatorDriver _heroAnimatorDriver;
        private int _levelIndex;
        private bool _battleStarted;
        private bool _battleFinished;
        private int _killedEnemies;
        private int _leakedEnemies;
        private float _battleStartTime;
        private bool _quitOnFinish;
        private bool _won;
        private OpeningDirector _opening;
        private HeroProgress _campaign;
        private int _earnedAtStart;
        private int _built;
        private int _upgraded;

        public int LevelIndex => _levelIndex;

        private void Awake()
        {
            _previousIME=Input.imeCompositionMode;
            Input.imeCompositionMode=IMECompositionMode.Off;
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;

            // 材质模板来自工程内资产，用它的着色器保证 PBR 着色器被打进安装包
            if (_materialTemplate != null) VisualBuilder.SetShaderSource(_materialTemplate.shader);

            GameEconomy.Reset();
        }

        private void Start()
        {
            _font = UiBuilder.ResolveFont();
            UiBuilder.EnsureEventSystem();
            SetupAudio();
            SetupCutscene();
            BuildUi();
            EnsureHero();

            var args = System.Environment.GetCommandLineArgs();
            _automated = System.Array.Exists(args, arg =>
                arg.Equals("-ew-autoplay", System.StringComparison.OrdinalIgnoreCase) ||
                arg.Equals("-ew-movetest", System.StringComparison.OrdinalIgnoreCase) ||
                arg.Equals("-ew-viewtest", System.StringComparison.OrdinalIgnoreCase));
            if (_automated)
                _campaign = HeroProgress.Simulation();
            LoadLevel(0);
            _book.WarmUp(_hero);

            _startScreen.Show();
            ShowVista();
            if (_musicClip != null && _audio != null) _audio.PlayMusic(_musicClip, 1.2f);
            if (!_automated && !System.Array.Exists(args, a => a.StartsWith("-ew-", System.StringComparison.OrdinalIgnoreCase)))
                BeginOpening();

            if(_automated && ArtVerification.Requested(args) && System.Array.IndexOf(args,"-ew-viewtest")>=0)
                ArtVerification.Capture(Camera.main,"dusk");
            if(System.Array.Exists(args,a=>a.StartsWith("-ew-")))HideVista();
            ApplyCommandLineOverrides();
        }

        /// <summary>
        /// 命令行自检模式（用于自动化回归与演示录制，不影响正常玩家流程）：
        ///   -ew-autoplay        启动 2 秒后自动进入战斗（跳过开始界面与过场）
        ///   -ew-timescale N     时间倍速（N ≥ 1），用于快速跑完整关
        ///   -ew-level N         从第 N 关开始（1 起，如 -ew-level 2 表示第二关）
        ///   -ew-quit            战斗结束后自动退出（用于自动化回归批处理）
        ///   -ew-movetest        移动自检：注入模拟方向输入 1.5 秒，校验英雄位移并退出（0=通过）
        ///   -ew-viewtest        视角自检：校验 2.5D 固定机位、第三人称跟随与切回复位（0=通过）
        /// </summary>
        private void ApplyCommandLineOverrides()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            bool autoplay = false;
            bool quitOnFinish = false;
            bool moveTest = false;
            bool viewTest = false;
            float timeScale = 1f;
            int levelNumber = 0;

            // 自检模式下打开高频诊断日志，便于自动化回归取证
            for (int i = 0; i < args.Length; i++)
            {
                string probe = args[i].ToLowerInvariant();
                if (probe == "-ew-autoplay" || probe == "-ew-timescale" || probe == "-ew-level"
                    || probe == "-ew-movetest" || probe == "-ew-viewtest")
                {
                    Diagnostics.Verbose = true;
                    break;
                }
            }

            for (int i = 0; i < args.Length; i++)
            {
                string key = args[i].ToLowerInvariant();
                if (key == "-ew-autoplay") autoplay = true;
                else if (key == "-ew-movetest") moveTest = true;
                else if (key == "-ew-viewtest") viewTest = true;
                else if (key == "-ew-quit") quitOnFinish = true;
                else if (key == "-ew-timescale" && i + 1 < args.Length) float.TryParse(args[i + 1], out timeScale);
                else if (key == "-ew-level" && i + 1 < args.Length) int.TryParse(args[i + 1], out levelNumber);            }

            if (timeScale > 0f && !Mathf.Approximately(timeScale, 1f))
            {
                Time.timeScale = timeScale;
                Debug.Log($"[GameBootstrap] 命令行：时间倍速 {timeScale}x");
            }

            if (levelNumber > 0 && _levels != null && levelNumber <= _levels.Length)
            {
                LoadLevel(levelNumber - 1);
                Debug.Log($"[GameBootstrap] 命令行：从第 {levelNumber} 关开始");
            }

            if (autoplay)
            {
                Debug.Log("[GameBootstrap] 命令行：自动开战模式");
                _quitOnFinish = quitOnFinish;
                StartCoroutine(AutoStartBattle());
            }
            else if (moveTest)
            {
                Debug.Log("[GameBootstrap] 命令行：移动自检模式");
                StartCoroutine(RunMoveTest());
            }
            else if (viewTest)
            {
                Debug.Log("[GameBootstrap] 命令行：视角自检模式");
                StartCoroutine(RunViewTest());
            }
        }

        /// <summary>视角自检：2.5D 固定机位不随英雄移动；第三人称鼠标转镜头（偏航 90°、俯视上限 58°）并注视/跟随英雄；镜头不随英雄朝向自动转；切回 2.5D 复位。</summary>
        private IEnumerator RunViewTest()
        {
            yield return new WaitForSecondsRealtime(1f);
            if (_hero == null || _cameraRig == null)
            {
                Debug.Log("[ViewTest] 失败：缺少英雄或相机机架");
                Application.Quit(1);
                yield break;
            }

            // ① 验证关卡全景机位
            HideVista();
            _startScreen.Hide();
            _hero.enabled = true;
            _hero.transform.rotation = Quaternion.identity;
            Vector3 tacticalPos = _cameraRig.transform.position;
            float tacticalPitch = _cameraRig.transform.eulerAngles.x;
            bool tacticalOk = Mathf.Abs(tacticalPos.x) < 0.05f
                && Mathf.Abs(tacticalPos.y - 27f) < .1f
                && _cameraRig.GetComponent<Camera>().orthographic
                && Mathf.Abs(Mathf.DeltaAngle(tacticalPitch, 49f)) < 1f;

            // ② 2.5D 下位移英雄 4 米：固定机位必须纹丝不动（不跟人物）
            Vector3 heroPos = _hero.transform.position;
            Vector3 heroRot = _hero.transform.eulerAngles;
            _hero.transform.position = heroPos + new Vector3(4f, 0f, 0f);
            yield return new WaitForSecondsRealtime(0.5f);
            float tacticalDrift = Vector3.Distance(_cameraRig.transform.position, tacticalPos)
                + Quaternion.Angle(_cameraRig.transform.rotation, Quaternion.Euler(tacticalPitch, 0f, 0f));
            bool fixedOk = tacticalDrift < 0.01f;
            _hero.transform.position = heroPos;
            yield return new WaitForSecondsRealtime(0.2f);

            // ③ 第三人称：切入时镜头在英雄斜后上方约 5.1 米、注视英雄、且位于英雄身后
            _cameraRig.SetMode(CameraMode.ThirdPerson);
            yield return new WaitForSecondsRealtime(1f);

            if(ArtVerification.Requested(System.Environment.GetCommandLineArgs()))
                ArtVerification.Capture(Camera.main,"follow");
            Vector3 camPos = _cameraRig.transform.position;
            Quaternion camRot = _cameraRig.transform.rotation;
            Vector3 pivot = heroPos + Vector3.up * 1.5f;
            float tpDistance = Vector3.Distance(camPos, pivot);
            Vector3 toHero = (heroPos + Vector3.up * 1.35f - camPos).normalized;
            float lookDot = Vector3.Dot(camRot * Vector3.forward, toHero);
            Vector3 heroForward = _hero.transform.forward;
            heroForward.y = 0f;
            heroForward.Normalize();
            Vector3 flatOffset = camPos - heroPos;
            flatOffset.y = 0f;
            float behindDot = Vector3.Dot(flatOffset.normalized, -heroForward);
            Vector3 offset0 = camPos - heroPos;
            bool thirdOk = Mathf.Abs(tpDistance - 5.1f) < 0.5f && lookDot > 0.975f && behindDot > 0.98f
                && camPos.y > 0.5f && camPos.y < heroPos.y + 8f;

            // ④ 跟随：英雄横移 4 米（朝向不变），镜头同向平移、相对偏移与朝向不变
            _hero.transform.position = heroPos + new Vector3(4f, 0f, 0f);
            yield return new WaitForSecondsRealtime(1f);
            Vector3 followCam = _cameraRig.transform.position;
            Vector3 followOffset = followCam - _hero.transform.position;
            float moved = Vector3.Distance(
                new Vector3(followCam.x, 0f, followCam.z), new Vector3(camPos.x, 0f, camPos.z));
            float offsetDrift = Vector3.Distance(followOffset, offset0);
            float followTurn = Quaternion.Angle(_cameraRig.transform.rotation, camRot);
            bool followOk = moved > 3f && offsetDrift < 0.05f && followTurn < 0.5f;

            // ⑤ 鼠标转镜头：偏航 +90°（走真实输入消费路径 SimulatedLook），镜头应绕英雄水平旋转 90°
            _hero.transform.position = heroPos;
            yield return new WaitForSecondsRealtime(0.5f);
            CameraRig.SimulatedLook = new Vector2(90f, 0f);
            yield return new WaitForSecondsRealtime(0.6f);
            Vector3 yawCam = _cameraRig.transform.position;
            Vector3 yawOffset = yawCam - heroPos;
            Vector3 expectYawOffset = Quaternion.Euler(0f, 90f, 0f) * offset0;
            Vector3 flatYawOffset = yawOffset; flatYawOffset.y = 0f;
            Vector3 flatExpectYaw = expectYawOffset; flatExpectYaw.y = 0f;
            float yawErr = Vector3.Distance(flatYawOffset, flatExpectYaw);
            float yawLookDot = Vector3.Dot(_cameraRig.transform.forward, (heroPos + Vector3.up * 1.35f - yawCam).normalized);
            float yawDist = Vector3.Distance(yawCam, heroPos + Vector3.up * 1.5f);
            bool yawOk = yawErr < 0.15f && yawLookDot > 0.975f && Mathf.Abs(yawDist - 5.1f) < 0.5f
                && Mathf.Abs(Mathf.DeltaAngle(_cameraRig.ThirdPersonYaw, 90f)) < 0.5f;

            // ⑥ 俯仰上下限：继续向下推 200° 应夹到 58° 俯视上限；再推回 44° 应回到默认 14°、偏航回 0°
            CameraRig.SimulatedLook = new Vector2(0f, -200f);
            yield return new WaitForSecondsRealtime(0.6f);
            float clampedPitch = _cameraRig.ThirdPersonPitch;
            float camElev = Mathf.Asin(Mathf.Clamp((_cameraRig.transform.position.y - (heroPos.y + 1.5f)) / 5.1f, -1f, 1f)) * Mathf.Rad2Deg;
            bool pitchMaxOk = Mathf.Abs(clampedPitch - 58f) < 0.5f && Mathf.Abs(camElev - 58f) < 1.5f;
            CameraRig.SimulatedLook = new Vector2(-90f, 44f);
            yield return new WaitForSecondsRealtime(0.6f);
            float restoredPitch = _cameraRig.ThirdPersonPitch;
            float restoredYaw = _cameraRig.ThirdPersonYaw;
            bool resetLookOk = Mathf.Abs(restoredPitch - 14f) < 0.5f && Mathf.Abs(Mathf.DeltaAngle(restoredYaw, 0f)) < 0.5f;

            // ⑦ 镜头不随英雄朝向转：英雄原地转 90° 后镜头偏移不变；再按 D 直行（相对相机右 = 世界 +X）
            _hero.transform.rotation = Quaternion.Euler(0f, heroRot.y + 90f, 0f);
            yield return new WaitForSecondsRealtime(0.5f);
            Vector3 turnCamOffset = _cameraRig.transform.position - _hero.transform.position;
            Vector3 flatTurnOffset = turnCamOffset; flatTurnOffset.y = 0f;
            Vector3 flatOffset0 = offset0; flatOffset0.y = 0f;
            float heroTurnDrift = Vector3.Distance(flatTurnOffset, flatOffset0);
            Vector3 beforeWalk = _hero.transform.position;
            HeroController.SimulatedInput = new Vector2(1f, 0f);
            yield return new WaitForSecondsRealtime(1.5f);
            HeroController.SimulatedInput = Vector2.zero;
            yield return new WaitForSecondsRealtime(1f);
            Vector3 afterWalk = _hero.transform.position;
            Vector3 delta = afterWalk - beforeWalk; delta.y = 0f;
            float walkDist = delta.magnitude;
            Vector3 walkOffset = _cameraRig.transform.position - afterWalk;
            float walkOffsetDrift = Vector3.Distance(walkOffset, offset0);
            float walkDistCam = Vector3.Distance(_cameraRig.transform.position, afterWalk + Vector3.up * 1.5f);
            bool walkOk = heroTurnDrift < 0.05f && walkDist > 5f && delta.normalized.x > 0.99f
                && walkOffsetDrift < 0.05f && Mathf.Abs(walkDistCam - 5.1f) < 0.5f;

            // ⑧ 切回 2.5D：应复位到固定俯视机位
            _hero.transform.position = heroPos;
            _hero.transform.rotation = Quaternion.Euler(heroRot);
            _cameraRig.SetMode(CameraMode.Tactical);
            yield return new WaitForSecondsRealtime(0.3f);
            Vector3 backPos = _cameraRig.transform.position;
            float backPitch = _cameraRig.transform.eulerAngles.x;
            bool backOk = Vector3.Distance(backPos,tacticalPos) < .05f
                && Mathf.Abs(Mathf.DeltaAngle(backPitch,tacticalPitch)) < .1f
                && _cameraRig.GetComponent<Camera>().orthographic;

            bool ok = tacticalOk && fixedOk && thirdOk && followOk && yawOk && pitchMaxOk && resetLookOk && walkOk && backOk;
            Debug.Log($"[ViewTest] 2.5D 机位 ({tacticalPos.x:F1},{tacticalPos.y:F1},{tacticalPos.z:F1}) 俯角 {tacticalPitch:F1}° 判据={tacticalOk} | "
                + $"2.5D 下英雄移动 4 米镜头漂移 {tacticalDrift:F3} 判据={fixedOk} | "
                + $"第三人称 距英雄 {tpDistance:F2} 米 注视点积 {lookDot:F3} 背向点积 {behindDot:F3} 判据={thirdOk} | "
                + $"跟随位移 {moved:F2} 米 偏移漂移 {offsetDrift:F3} 转向 {followTurn:F2}° 判据={followOk} | "
                + $"鼠标偏航 +90° 绕转误差 {yawErr:F3} 米 注视点积 {yawLookDot:F3} 距离 {yawDist:F2} 米 判据={yawOk} | "
                + $"俯仰夹到 {clampedPitch:F1}° 实测仰角 {camElev:F1}° 判据={pitchMaxOk} | "
                + $"回正后俯角 {restoredPitch:F1}° 偏航 {restoredYaw:F1}° 判据={resetLookOk} | "
                + $"英雄转 90° 镜头偏移漂移 {heroTurnDrift:F3} 米 按 D 直行 {walkDist:F2} 米 镜头偏移漂移 {walkOffsetDrift:F3} 镜头距离 {walkDistCam:F2} 米 判据={walkOk} | "
                + $"切回 2.5D 机位 ({backPos.x:F1},{backPos.y:F1},{backPos.z:F1}) 俯角 {backPitch:F1}° 判据={backOk} | "
                + $"结果 {(ok ? "通过" : "失败")}");
            Application.Quit(ok ? 0 : 1);
        }

        /// <summary>移动自检：注入方向输入 1.5 秒，校验英雄是否真的被 UpdateMovement 位移。</summary>
        private IEnumerator RunMoveTest()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            if (_hero == null)
            {
                Debug.Log("[MoveTest] 失败：英雄实例为空");
                Application.Quit(1);
                yield break;
            }

            HideVista();
            _startScreen.Hide();
            _hero.enabled = true;
            Vector3 before = _hero.transform.position;
            HeroController.SimulatedInput = new Vector2(1f, 0f);
            yield return new WaitForSecondsRealtime(1.5f);
            HeroController.SimulatedInput = Vector2.zero;
            Vector3 after = _hero.transform.position;
            float dist = Vector3.Distance(before, after);
            Debug.Log($"[MoveTest] 起点 ({before.x:F2},{before.z:F2}) → 终点 ({after.x:F2},{after.z:F2})，位移 {dist:F2} 米，状态 {_hero.State}，结果 {(dist > 0.5f ? "通过" : "失败")}");
            Application.Quit(dist > 0.5f ? 0 : 1);
        }

        private IEnumerator AutoStartBattle()
        {
#if DEVELOPMENT_BUILD
            // 采样时保留战斗里程碑，避免高频日志和定期状态快照干扰帧耗时。
            bool tracing = _campaign.IsTemporary && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-ew-trace") >= 0;
            if (tracing) Diagnostics.Verbose = false;
#endif
            yield return new WaitForSeconds(2f);
            if (_startScreen != null) _startScreen.Hide();
            if (_hud != null) _hud.gameObject.SetActive(true);
#if DEVELOPMENT_BUILD
            var trace = tracing ? BattleFrameProbe.Begin(120000) : null;
            System.Action toggle = ToggleBook;
            float nextBook = Time.time + 6f;
            int closeFrame = 0;
#endif
            BeginBattle();

            if (Diagnostics.Verbose) StartCoroutine(SelfTestDiagnostics());

            // 自动布防 + 自动走位 + 模拟按住鼠标左键普攻：模拟一个称职玩家，用于自动化回归与演示录制
            HeroController.SimulatedAttackHeld = true;
            // 结算冻结游戏时间，逐帧检查退出条件，自动操作仍按游戏时间执行。
            float nextAction = Time.time;
            bool inspect=ArtVerification.Requested(System.Environment.GetCommandLineArgs());
            while (_battleStarted && !_battleFinished)
            {
                if(inspect && _world.Waves.AliveEnemyCount>=4 && TowerRegistry.All.Count>0)
                {
                    ArtVerification.Capture(Camera.main,"battle");
                    inspect=false;
                }
                if (_hero.Boons.Pending && Time.frameCount>_draftFrame)
                    ChooseBoon(_hero.Boons.Picks%3);
#if DEVELOPMENT_BUILD
                if (trace && trace.Recording)
                {
                    if (_book.Visible && Time.frameCount >= closeFrame)
                        trace.MeasureToggle(toggle);
                    else if (!_book.Visible && Time.time >= nextBook && !IsPaused())
                    {
                        trace.MeasureToggle(toggle);
                        closeFrame = Time.frameCount + 5;
                        nextBook = Time.time + 12f;
                    }
                }
#endif
                if(Time.timeScale>0f)AutoMoveHero();
                if (Time.timeScale > 0f && Time.time >= nextAction)
                {
                    AutoBuildOneTower();
                    nextAction = Time.time + 0.25f;
                }
                yield return null;
            }
            HeroController.SimulatedAttackHeld = false;
            HeroController.SimulatedInput = Vector2.zero;
            Debug.Log($"[CampaignTest] level={_levelIndex+1} victory={_won} wave={_world.Waves.CurrentWaveIndex+1} picks={_hero.Boons.Picks} killed={_killedEnemies} leaked={_leakedEnemies} built={_built} temporary={_hero.Progress.IsTemporary}");

#if DEVELOPMENT_BUILD
            if (trace)
            {
                for (int i = 0; i < 6 && trace.Recording; i++) yield return null;
                trace.Stop();
                trace.WriteCsv(Application.consoleLogPath + "." + System.Guid.NewGuid().ToString("N") + ".csv");
            }
#endif
            if (_quitOnFinish)
            {
                Debug.Log("[GameBootstrap] 战斗结束，自检模式自动退出。");
                yield return new WaitForSecondsRealtime(1.5f);
                Application.Quit();
            }
        }

        /// <summary>自检模式的运行时快照日志：用于定位波次停滞、敌人滞留等运行时问题。</summary>
        private IEnumerator SelfTestDiagnostics()
        {
            int tick = 0;
            while (true)
            {
                yield return new WaitForSeconds(0.5f);
                tick++;
                if (tick % 4 != 0) continue;

                var waves = _world != null ? _world.Waves : null;
                var build = _world != null ? _world.Build : null;
                var sb = new System.Text.StringBuilder();
                sb.Append("[SelfTest] ");
                sb.Append($"wave={(waves != null ? waves.CurrentWaveIndex + 1 : -1)}/{(waves != null ? waves.WaveCount : 0)}");
                sb.Append($" alive={(waves != null ? waves.AliveEnemyCount : -1)}");
                sb.Append($" enemies={EnemyRegistry.Active.Count} towers={TowerRegistry.All.Count}");
                sb.Append($" gold={(build != null ? build.Gold : -1)}");
                sb.Append($" hero={(_hero != null ? _hero.CurrentHealth : -1)}");
                sb.Append($" timescale={Time.timeScale:F1}");
                for (int i = 0; i < EnemyRegistry.Active.Count && i < 6; i++)
                {
                    var e = EnemyRegistry.Active[i];
                    if (e == null) continue;
                    sb.Append($" | E{i}:{e.State} hp={e.CurrentHealth} pos=({e.transform.position.x:F1},{e.transform.position.z:F1})");
                }
                Debug.Log(sb.ToString());
            }
        }

        /// <summary>自动补塔：在第一个空插槽上放置当前买得起的塔。</summary>
        private bool _warnedNoAffordableTower;
        private void AutoBuildOneTower()
        {
            if (_world == null || _world.Build == null || _towerConfigs == null) return;
            var build = _world.Build;
            var slots = build.Slots;
            if (slots == null || slots.Count == 0) return;

            BuildSlot target = null;
            for (int i = 0; i < slots.Count; i++)
            {
                if (!slots[i].HasTower) { target = slots[i]; break; }
            }
            if (target == null) return;

            // 策略：优先买得起的最便宜塔，快速铺满火力点（塔防前期塔数量优先于单塔强度）
            TowerConfig pick = null;
            foreach (var cfg in _towerConfigs)
            {
                if (cfg == null || build.Gold < cfg.BuildCost) continue;
                if (pick == null || cfg.BuildCost < pick.BuildCost) pick = cfg;
            }
            if (pick == null)
            {
                // 金币不足以购买任何塔：属于经济数值不匹配，需要暴露出来而不是静默等待
                if (!_warnedNoAffordableTower)
                {
                    _warnedNoAffordableTower = true;
                    Debug.LogWarning($"[GameBootstrap] 当前金币 {build.Gold} 不足以购买任何塔，等待结算收入。");
                }
                return;
            }

            build.SelectSlot(target, pick);
            build.TryBuild();
        }

        /// <summary>自动走位：英雄向最近的敌人靠近，让普攻与技能能参与战斗。</summary>
        private void AutoMoveHero()
        {
            HeroController.SimulatedInput = Vector2.zero;
            if (_hero == null || _hero.IsDead) return;

            var enemy = EnemyRegistry.FindNearest(_hero.transform.position, 30f);
            if (enemy == null) return;

            // 与玩家共用移动、击退和边界处理。只给方向，时间倍率由游戏时钟统一处理。
            Vector3 delta=enemy.transform.position-_hero.transform.position;
            delta.y=0;
            if(delta.sqrMagnitude<=1.5f*1.5f)return;
            var forward=_viewCamera ? _viewCamera.transform.forward : Vector3.forward;
            forward.y=0;
            forward.Normalize();
            var right=Vector3.Cross(Vector3.up,forward);
            delta.Normalize();
            HeroController.SimulatedInput=new Vector2(Vector3.Dot(delta,right),Vector3.Dot(delta,forward));
        }

        private void OnDestroy()
        {
            Time.timeScale=1;
            Input.imeCompositionMode=_previousIME;
            HeroController.SimulatedAttackHeld = false;
            GameEvents.ClearAll();
        }

        // ------------------------------------------------------------------
        // 装配
        // ------------------------------------------------------------------

        private Light SetupLighting(string levelId)
        {
            bool dusk = levelId == "L1";
            bool winter = levelId == "L2";
            // 三色梯度环境光（策划案 9.3 的 Gradient 环境光明度阶梯）
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = winter ? new Color(.54f,.63f,.82f) : dusk ? new Color(.50f, .49f, .62f) : new Color(.56f,.47f,.61f);
            RenderSettings.ambientEquatorColor = winter ? new Color(.35f,.43f,.61f) : dusk ? new Color(.42f, .35f, .38f) : new Color(.43f,.31f,.34f);
            RenderSettings.ambientGroundColor = new Color(0.14f, 0.13f, 0.19f);
            RenderSettings.ambientIntensity = 1.15f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.16f, 0.13f, 0.22f);
            RenderSettings.fogStartDistance = 55f;
            RenderSettings.fogEndDistance = 130f;

            return EnsureSunLight(dusk,winter);
        }

        /// <summary>
        /// 保证场景里有唯一一盏方向光且朝向正确（forward 必须朝下，否则地面不受光）。
        /// 运行时兜底：即使场景资产是旧版本，也不会出现「地面全黑」。
        /// </summary>
        private Light EnsureSunLight(bool dusk,bool winter)
        {
            Light sun = null;
            foreach (var light in FindObjectsOfType<Light>())
            {
                if (light.type == LightType.Directional) { sun = light; break; }
            }

            if (sun == null)
            {
                var go = new GameObject("Directional Light");
                sun = go.AddComponent<Light>();
                sun.type = LightType.Directional;
            }

            sun.color = winter ? new Color(.79f,.89f,1) : dusk ? new Color(1f, .86f, .73f) : new Color(1f,.79f,.64f);
            sun.intensity = winter ? 1.26f : dusk ? 1.63f : 1.67f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(winter ? 42f : dusk ? 37f : 41f, 45f, 0f);
            return sun;
        }

        private void SetupAudio()
        {
            var go = new GameObject("AudioManager");
            go.transform.SetParent(transform, false);
            _audio = go.AddComponent<AudioManager>();

            if (_sfxClips != null)
            {
                foreach (var clip in _sfxClips)
                {
                    if (clip == null) continue;
                    _audio.RegisterClip(clip.name, clip);
                }
            }
        }

        private void SetupCutscene()
        {
            var go = new GameObject("CutsceneDirector");
            go.transform.SetParent(transform, false);
            _cutscene = go.AddComponent<CutsceneDirector>();
            _cutscene.Initialize(_introDirector, IntroDuration);
        }

        private void BuildUi()
        {
            var ui=FindObjectOfType<SceneCanvas>(true);
            // 保留没有场景 UI 的旧关卡入口。
            if(!ui)ui=SceneCanvas.Create(_levels,_font);
            ui.gameObject.SetActive(true);
            ui.Connect(ToggleBook,()=>PlaySfx("sfx_ui_click"),ChooseBoon);
            _canvas=ui.GetComponent<Canvas>();
            _hud=ui.hud;
            _relicPrompt=ui.relic;
            _hudLayer=_hud.GetComponent<Canvas>();
            _hudClicks=_hud.GetComponent<GraphicRaycaster>();
            _actionHud=ui.action;
            _focusLabel=ui.focus;
            _lockMark=ui.marker;
            _buildTools=ui.tools;
            _viewCamera=Camera.main;
            _book=ui.book;
            _boonPanel=ui.draft;
            WireHudButtons();
            _startScreen=ui.menu;
            _startScreen.OnLevelRequested += OnLevelSelected;
            _startScreen.OnStartRequested += OnStartRequested;
            _startScreen.OnTrialRequested += StartTrial;
            _startScreen.OnDefenseRequested += StartDefense;
            WireSaveSlots();

            _endScreen=ui.result;
            _endScreen.OnRestartRequested += RestartLevel;
            _endScreen.OnNextRequested += NextLevel;
            _endScreen.OnMenuRequested += ReturnToMenu;

            _pausePanel=ui.pause;
            _pauseResumeButton=ui.resume;
            _pauseRestartButton=ui.restart;
            _pauseResumeButton.onClick.AddListener(TogglePause);
            _pauseRestartButton.onClick.AddListener(RestartLevel);
            ui.back.onClick.AddListener(ReturnToMenu);
        }

        // ------------------------------------------------------------------
        // 多存档位（设置界面触发，全部为玩家显式操作，不存在自动切换）
        // ------------------------------------------------------------------

        private void WireSaveSlots()
        {
            var panel = _startScreen != null ? _startScreen.SlotPanel : null;
            if (panel == null) return;
            panel.CreateRequested += OnSlotCreate;
            panel.SwitchRequested += OnSlotSwitch;
            panel.OverwriteRequested += OnSlotOverwrite;
            panel.DeleteRequested += OnSlotDelete;
        }

        private void ReportSlots(string message, bool ok)
        {
            var panel = _startScreen != null ? _startScreen.SlotPanel : null;
            if (panel == null) return;
            panel.Report(message, ok);
            panel.Refresh();
        }

        /// <summary>新建存档位：只占位，不切换当前存档。</summary>
        private void OnSlotCreate(string name)
        {
            SaveSlots.Ensure();
            bool ok = SaveSlots.TryCreate(name, out string message);
            ReportSlots(message, ok);
        }

        /// <summary>切换存档：先落盘当前进度，再切到玩家选中的存档并重载英雄进度。</summary>
        private void OnSlotSwitch(int number)
        {
            SaveSlots.Ensure();
            if (_battleStarted && !_battleFinished)
            {
                ReportSlots("战斗进行中，结束后才能切换存档", false);
                return;
            }

            SaveCampaign();
            if (!SaveSlots.TrySwitch(number, out string message))
            {
                ReportSlots(message, false);
                return;
            }

            _campaign = new HeroProgress(SaveSlots.ActiveKey);
            if (_hero != null)
            {
                _hero.Initialize(_heroConfig, _campaign);
                _campaign = _hero.Progress;
            }
            if (_startScreen != null) _startScreen.SelectLevel(_levelIndex, false);
            RefreshRecords();
            if (_hud != null) _hud.RefreshAll();
            ReportSlots(message + "，已载入该存档进度", true);
        }

        /// <summary>覆盖：把当前进度写入玩家选中的存档位，不改变当前存档。</summary>
        private void OnSlotOverwrite(int number)
        {
            SaveSlots.Ensure();
            if (_campaign == null || _campaign.IsTemporary)
            {
                ReportSlots("当前进度不在存档中，无法覆盖", false);
                return;
            }
            bool ok = _campaign.OverwriteSlot(number, out string message);
            ReportSlots(message, ok);
        }

        /// <summary>删除：当前存档不可删，避免出现「被自动切到别的存档」。</summary>
        private void OnSlotDelete(int number)
        {
            SaveSlots.Ensure();
            bool ok = SaveSlots.TryDelete(number, out string message);
            ReportSlots(message, ok);
        }

        private void WireHudButtons()
        {
            // HUD 对外暴露只读按钮访问器，引导层在此挂接交互回调（无反射、无运行时查找）
            if (_hud == null) return;

            if (_hud.BuildArrowButton != null) _hud.BuildArrowButton.onClick.AddListener(() => ChooseTower("arrow"));
            if (_hud.BuildCannonButton != null) _hud.BuildCannonButton.onClick.AddListener(() => ChooseTower("cannon"));
            if (_hud.BuildFrostButton != null) _hud.BuildFrostButton.onClick.AddListener(() => ChooseTower("frost"));
            if (_hud.UpgradeButton != null) _hud.UpgradeButton.onClick.AddListener(UpgradeSelectedTower);
            _hud.BookButton.onClick.AddListener(ToggleBook);
        }

        private void EnsureHero()
        {
            if (_hero == null)
            {
                var go = new GameObject("Hero");
                _hero = go.AddComponent<HeroController>();
                VisualBuilder.BuildHeroVisual(go.transform, _heroConfig);
                var capsule = go.AddComponent<CapsuleCollider>();
                capsule.radius = 0.5f;
                capsule.height = 1.8f;
                capsule.center = new Vector3(0f, 0.9f, 0f);
            }

            if (!_hero.transform.Find("warden"))
            {
                foreach (string piece in new[] { "Hero_Body", "Hero_Sword", "Hero_Shoulder" })
                {
                    var old = _hero.transform.Find(piece);
                    if (old) old.gameObject.SetActive(false);
                }
                VisualBuilder.BuildHeroVisual(_hero.transform, _heroConfig);
            }

            var animator = _hero.GetComponent<Animator>();
            if (animator != null && _heroAnimator != null) animator.runtimeAnimatorController = _heroAnimator;
            _heroAnimatorDriver = _hero.GetComponent<ActorAnimatorDriver>();
            if (_heroAnimatorDriver != null) _heroAnimatorDriver.Initialize(animator);
        }

        // ------------------------------------------------------------------
        // 关卡流程
        // ------------------------------------------------------------------

        private void OnLevelSelected(int index)
        {
            if (_battleStarted) return;
            LoadLevel(index);
            ShowVista();
        }

        /// <summary>装配（或重装）指定关卡的世界。</summary>
        private void LoadLevel(int index)
        {
            if (_levels == null || _levels.Length == 0)
            {
                Debug.LogError("[GameBootstrap] no level configs assigned.");
                return;
            }

            if (_book.Visible) CloseBook();
            _boonPanel.Hide();
            _hudLayer.enabled=true;
            _hero.ResetRunCombat();
            _draftFrame=-1;
            _focusPaused = false;
            _levelIndex = Mathf.Clamp(index, 0, _levels.Length - 1);
            var level = _levels[_levelIndex];
            if (level == null) return;
            var sunlight = SetupLighting(level.LevelId);
            _audio?.ResetForLevel();

            if (_world != null && _world.Root != null)
            {
                _world.Root.gameObject.SetActive(false);
                Destroy(_world.Root.gameObject);
                _world = null;
            }

            EnemyRegistry.Clear();
            TowerRegistry.Clear();
            GameEconomy.Reset();
            GameEconomy.BaseMaxHealth = level.BaseMaxHealth;
            GameEconomy.WaveCount = level.WaveCount;

            _trial=false;
            _mode=DefenseMode.Campaign;
            _duelist=null;
            if (_hero.Progress != null && !_hero.Progress.InTrial) _campaign = _hero.Progress;
            _hero.Initialize(_heroConfig, _campaign);
            _campaign = _hero.Progress;
            _startScreen.SelectLevel(_levelIndex, false);
            RefreshRecords();
            _hero.enabled = false;
            _hero.transform.position = level.HeroSpawnPosition;
            var approach = level.PathPoints[0] - level.HeroSpawnPosition;
            approach.y = 0;
            _hero.transform.rotation = approach.sqrMagnitude > .01f ? Quaternion.LookRotation(approach) : Quaternion.identity;

            _world = WorldBuilder.Build(level, _heroConfig, _enemyConfigs, _towerConfigs, _hero);

            if (level.LevelId == "L2")
            {
                if (_world.Root.TryGetComponent<IceCourt>(out var ice)) ice.Bind(_world.Waves, sunlight);
                else _world.Root.gameObject.AddComponent<IceCourt>().Build(_world.Waves, sunlight);
            }
            else if (level.LevelId == "L3")
            {
                if (_world.Root.TryGetComponent<Caldera>(out var fire)) fire.Bind(_world, sunlight);
                else _world.Root.gameObject.AddComponent<Caldera>().Build(_world, sunlight);
            }

            GameEconomy.Hero = _hero;
            GameEconomy.Build = _world.Build;
            GameEconomy.Waves = _world.Waves;

            if (_cameraRig != null)
            {
                _cameraRig.SetExternalControl(false);
                _cameraRig.SetMode(CameraMode.Tactical);
                _cameraRig.CacheScenery(_world.Root);
                _cameraRig.FrameValley(index);
                _cameraRig.SetAnchor(new Vector3(0,0,index==0?1.6f:0));
                _cameraRig.SetFollowTarget(_hero.transform);
            }

            if (_hud != null) _hud.RefreshAll();

            _battleStarted = false;
            _battleFinished = false;
            SyncView();
        }

        private void RefreshRecords()
        {
            for (int i = 0; i < _levels.Length; ++i)
                if (_levels[i]) _startScreen.SetRecord(i, _campaign.BestStars(_levels[i].LevelId));
            string id=_levels[_levelIndex].LevelId;
            _startScreen.SetDefenseRecords(_campaign.BestEndless(id),_campaign.ChallengeWon(id));
        }

        DefenseMode _mode;
        int _previousBest;
        void StartDefense(DefenseMode mode)
        {
            if(_battleStarted)return;
            _mode=mode;
            _previousBest=_campaign.BestEndless(_levels[_levelIndex].LevelId);
            OnStartRequested();
        }

        bool _trial;
        EnemyActor _duelist;
        private void StartTrial()
        {
            if (_battleStarted) return;
            HideVista();
            // 试炼复用第一关的空地，菜单保留玩家选择的战役关卡。
            int selected = _startScreen.SelectedLevel;
            if(_levelIndex!=0) LoadLevel(0);
            _startScreen.SelectLevel(selected, false);
            _trial=true;
            _startScreen.Hide();
            _campaign = _hero.Progress;
            _hero.StartTrial();
            _hud.ShowChallenge(_hero);
            _world.Root.Find("BuildSlots")?.gameObject.SetActive(false);
            foreach(var drum in _world.Drums) if(drum) drum.gameObject.SetActive(false);
            foreach(var shard in _world.Shards) if(shard) shard.gameObject.SetActive(false);
            foreach(var crystal in _world.Crystals) if(crystal) crystal.gameObject.SetActive(false);
            _hero.transform.SetPositionAndRotation(new Vector3(-6,0,-1.4f), Quaternion.identity);
            _hud.gameObject.SetActive(true);
            BeginBattle();
        }

        private void OnStartRequested()
        {
            HideVista();
            Debug.Log("[GameBootstrap] 玩家点击「开始战斗」，隐藏开始界面并进入开局过场。");
            _startScreen.Hide();
            if (_hud != null) _hud.gameObject.SetActive(true);

            // 开局过场：Timeline 播放，Space 跳过；结束后进入战斗
            if (_cutscene != null && _introDirector != null && _introDirector.playableAsset != null)
            {
                // 过场期间镜头交给 Timeline 镜头轨道驱动，结束后由 OnBattleStateChanged(Idle) 归还机架并复位
                if (_cameraRig != null) _cameraRig.SetExternalControl(true);
                _cutscene.Play();
            }
            else
            {
                BeginBattle();
            }
        }

        private void BeginOpening()
        {
            if (_startScreen != null) _startScreen.Hide();
            var go = new GameObject("OpeningDirector");
            go.transform.SetParent(transform, false);
            _opening = go.AddComponent<OpeningDirector>();
            OpeningScore.Play(go);
            _opening.Play(Camera.main, EndOpening);
        }

        private void EndOpening()
        {
            if (_startScreen != null) _startScreen.Show();
            ShowVista();
            Debug.Log("[GameBootstrap] 序章《最后的火种》播放完成，进入主菜单。");
        }

        private void Update()
        {
            if(!_battleStarted || _battleFinished) {
                if(_cutscene!=null && _cutscene.IsPlaying && Input.GetKeyDown(KeyCode.Space)) _cutscene.Skip();
                return;
            }
            if (!_automated && !Application.isFocused)
            {
                if (!_focusPaused && !IsPaused()) SetBattleFocus(false);
                return;
            }
            if (_focusPaused) SetBattleFocus(true);
            if(_hero.Boons.Pending)
            {
                if(Input.GetKeyDown(KeyCode.Escape))TogglePause();
                else if(!_pausePanel.activeSelf && Time.frameCount>_draftFrame)
                {
                    if(Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))ChooseBoon(0);
                    else if(Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))ChooseBoon(1);
                    else if(Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3))ChooseBoon(2);
                }
                return;
            }
            if(Time.frameCount==_draftFrame)return;
            if (_trial && (_hero.IsDead || !_duelist || _duelist.IsDead || !_duelist.gameObject.activeInHierarchy))
            {
                FinishBattle(!_hero.IsDead);
                return;
            }
            // A hidden menu must never strand a live battle at zero time scale.
            if(Time.timeScale<=0 && !_book.Visible && !_pausePanel.activeSelf)
                CloseBook();
            if(_book.Visible)
            {
                if(Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.K)) ToggleBook();
                return;
            }
            if(!IsPaused() && Input.GetKeyDown(KeyCode.K)) { ToggleBook(); return; }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                TogglePause();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Space) && _cutscene != null && _cutscene.IsPlaying)
            {
                _cutscene.Skip();
            }

            if(IsPaused())return;
            if(Input.GetKeyDown(KeyCode.G))_world.Waves.CallNow();
            if(!_trial && Input.GetKeyDown(KeyCode.Alpha1))ChooseTower("arrow");
            if(!_trial && Input.GetKeyDown(KeyCode.Alpha2))ChooseTower("cannon");
            if(!_trial && Input.GetKeyDown(KeyCode.Alpha3))ChooseTower("frost");
            if(Input.GetKeyDown(KeyCode.U))UpgradeSelectedTower();
            if(Input.GetKeyDown(KeyCode.C))_world.Build.ChooseTowerType(null);
            // V：2.5D 固定俯视（塔防视角）↔ 3D 第三人称（操控英雄视角）
            if (!_trial && Input.GetKeyDown(KeyCode.V) && _cameraRig != null
                && _hud != null && _hud.gameObject.activeSelf
                && (_cutscene == null || !_cutscene.IsPlaying))
            {
                ToggleCameraMode();
            }

            if (_hero.ActionView) UpdateLock();
            UpdateAnimatorDriver();
        }

        RectTransform _actionHud, _lockMark;
        GameObject _buildTools;
        Text _focusLabel;
        Camera _viewCamera;

        void SyncView()
        {
            bool action = _battleStarted && !_battleFinished && _cameraRig &&
                          _cameraRig.Mode == CameraMode.ThirdPerson;
            var hint = _hud.transform.Find("InteractionHint") as RectTransform;
            if (hint)
            {
                hint.anchorMin = hint.anchorMax = new Vector2(.5f, action ? 1 : 0);
                hint.anchoredPosition = new Vector2(0, action ? -151 : 197);
            }
            bool playing = action && !_book.Visible && !IsPaused() && !_pausePanel.activeSelf;
            if (_cameraRig) _cameraRig.SetInput(playing);
            if (_hero) _hero.ActionView = action;
            if (!action) LockOn(null);
            _hudClicks.enabled = !action && !_book.Visible && !_hero.Boons.Pending;
            _buildTools.SetActive(!action);
            _actionHud.gameObject.SetActive(action);
            if (action) UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
        }

        void LockOn(EnemyActor enemy)
        {
            _hero.LockedTarget = enemy;
            if (_cameraRig) _cameraRig.SetLock(enemy ? enemy.transform : null);
            _focusLabel.text = enemy ? "锁定  " + (enemy.IsElite?"精英 · ":"") + (enemy.Boss?.TargetName ?? enemy.Config.DisplayName) + (_trial?"     /     中键或 Tab 解锁":"    ·    F 切敌    ·    Tab 解锁")
                                     : "自由视角     /     中键或 Tab 锁敌";
            _lockMark.gameObject.SetActive(false);
        }

        void UpdateLock()
        {
            var current = _hero.LockedTarget;
            if (current && (_hero.IsDead || current.IsDead || !current.isActiveAndEnabled ||
                (current.transform.position - _hero.transform.position).sqrMagnitude > 18 * 18))
                LockOn(null);
            // Alt+Tab 离开与返回时的 Tab 都不能改变锁敌。
            if (Time.frameCount <= _ignoreLockThrough || Input.GetKey(KeyCode.LeftAlt) ||
                Input.GetKey(KeyCode.RightAlt)) return;
            if (!_hero.IsDead && !_trial && Input.GetKeyDown(KeyCode.F))
            {
                CycleTarget();
                return;
            }
            if (_hero.IsDead || (!Input.GetKeyDown(KeyCode.Tab) &&
                !(_cameraRig.AcceptMouse && Input.GetMouseButtonDown(2)))) return;
            ToggleLock();
        }

        // 从当前目标顺时针切换，重叠的怪物按距离和实例编号稳定排序。
        void CycleTarget()
        {
            var current=_hero.LockedTarget;
            if(!current){ ToggleLock(); return; }
            var start=current.transform.position-_hero.transform.position;
            float startAngle=Mathf.Atan2(start.x,start.z)*Mathf.Rad2Deg;
            float nearest=float.MaxValue;
            EnemyActor next=null;
            var list=EnemyRegistry.Active;
            for(int i=0;i<list.Count;i++)
            {
                var e=list[i];
                if(!e || e==current || e.IsDead || !e.isActiveAndEnabled)continue;
                var offset=e.transform.position-_hero.transform.position;
                if(offset.sqrMagnitude>225)continue;
                float angle=Mathf.Repeat(Mathf.Atan2(offset.x,offset.z)*Mathf.Rad2Deg-startAngle,360);
                float delta=offset.sqrMagnitude-start.sqrMagnitude;
                if(angle==0 && (delta<0 || (delta==0 && e.GetInstanceID()<current.GetInstanceID())))angle=360;
                if(angle>nearest)continue;
                if(next && angle==nearest)
                {
                    float other=(next.transform.position-_hero.transform.position).sqrMagnitude;
                    if(offset.sqrMagnitude>other || (offset.sqrMagnitude==other && e.GetInstanceID()>next.GetInstanceID()))continue;
                }
                next=e;
                nearest=angle;
            }
            if(next)LockOn(next);
            else _hud.SetInteractionHint("附近没有其他目标");
        }

        void ToggleLock()
        {
            if (_hero.LockedTarget) { LockOn(null); return; }
            EnemyActor best = null;
            float score = float.PositiveInfinity;
            var enemies = EnemyRegistry.Active;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (!e || e.IsDead || !e.isActiveAndEnabled) continue;
                float d = Vector3.Distance(e.transform.position, _hero.transform.position);
                if (d > 15f) continue;
                var p = _viewCamera.WorldToViewportPoint(AimPoint(e));
                bool visible = p.z > 0 && p.x >= 0 && p.x <= 1 && p.y >= 0 && p.y <= 1;
                if (!visible && d > 3.5f) continue;
                float rank = visible ? Mathf.Abs(p.x - .5f) * 2 + Mathf.Abs(p.y - .5f) * .6f + d * .038f : 2 + d;
                if (rank < score) { score = rank; best = e; }
            }
            LockOn(best);
            if (!best) _hud.SetInteractionHint("朝向敌人，在 15 米内锁定");
        }

        static Vector3 AimPoint(EnemyActor e) =>
            e.transform.position + Vector3.up * (e.Config.VisualScale.y * .63f + (e.Boss?.Motion.y ?? 0));

        void DrawLock()
        {
            if (!_lockMark) return;
            var enemy = _hero.LockedTarget;
            if (!enemy) { if (_lockMark.gameObject.activeSelf) LockOn(null); return; }
            var p = _viewCamera.WorldToViewportPoint(AimPoint(enemy));
            bool visible = p.z > 0 && p.x >= 0 && p.x <= 1 && p.y >= 0 && p.y <= 1;
            if (_lockMark.gameObject.activeSelf != visible) _lockMark.gameObject.SetActive(visible);
            if (visible) _lockMark.anchorMin = _lockMark.anchorMax = new Vector2(p.x,p.y);
        }

        /// <summary>切换相机视角：塔防阶段 2.5D 固定俯瞰，操控英雄时切第三人称跟随。</summary>
        private void ToggleCameraMode()
        {
            if (_cameraRig == null) return;

            _hero.DiscardHeldButtons();
            _cameraRig.ToggleMode();
            bool thirdPerson = _cameraRig.Mode == CameraMode.ThirdPerson;
            if (thirdPerson) _world.Build.ChooseTowerType(null);
            SyncView();

            if (_hud != null)
            {
                _hud.SetInteractionHint(thirdPerson
                    ? "鼠标转向    ·    WASD 移动    ·    中键锁敌    ·    滚轮调远近"
                    : "俯视布防    ·    1 / 2 / 3 选塔    ·    V 返回英雄视角");
            }

            PlaySfx("sfx_ui_click");
            Debug.Log($"[GameBootstrap] 视角切换 → {_cameraRig.Mode}");
        }

        private void BeginBattle()
        {
            if (_battleStarted) return;
            HideVista();
            _hero.enabled = true;
            if(!_trial)_hud.SetInteractionHint("1 / 2 / 3 选塔，点加号建造    ·    波后选择强化    ·    V 切视角    ·    K 成长");
            _battleStarted = true;
            _world.Root.gameObject.AddComponent<SpikeLine>().Begin(_hero);

            // 结算统计在开战时清零，战斗期间持续累计
            _killedEnemies = 0;
            _built = _upgraded = 0;
            if (!_trial) _campaign = _hero.Progress;
            _earnedAtStart = _hero.Progress.SessionEarned;
            _won = false;
            _leakedEnemies = 0;
            _battleStartTime = Time.time;

            Debug.Log("[GameBootstrap] 战斗开始，波次调度启动。");

            if (_world != null && _world.Waves != null)
            {
                if (_trial)
                {
                    _duelist=_world.Waves.BeginTrial(_hero.transform.position+Vector3.forward*4.6f);
                    if(!_duelist){ ReturnToMenu(); return; }
                    ToggleCameraMode();
                    LockOn(_duelist);
                    _hud.SetInteractionHint("");
                }
                else
                {
                    _world.Waves.BeginLevel(_mode);
                    if(_mode==DefenseMode.Endless)_hud.SetInteractionHint($"每 {_world.Waves.WaveCount} 波迎战首领    ·    历史最佳  {_previousBest} 波");
                    if(_mode==DefenseMode.Challenge)_hud.SetInteractionHint("极限强度    ·    英雄阵亡或基地失守即挑战失败");
                }
            }
            if (!Application.isFocused) SetBattleFocus(false);
        }

        private void OnBattleStateChanged(BattleState state)
        {
            switch (state)
            {
                case BattleState.Idle:
                    // 过场结束（或没有过场）→ 归还镜头控制并正式开战。BattleState.Idle 仅由过场结束广播。
                    if (_cameraRig != null) _cameraRig.SetExternalControl(false);
                    if (!_battleStarted) BeginBattle();
                    break;
                case BattleState.WaveSettled:
                    BeginDraft();
                    break;
                case BattleState.Victory:
                    FinishBattle(true);
                    break;
                case BattleState.Defeat:
                    FinishBattle(false);
                    break;
            }
        }

        // 由波次结算触发。选择时沿用当前关卡和镜头，暂停页只遮住本次候选。
        private void BeginDraft()
        {
            if(_trial || !_battleStarted || _battleFinished)return;
            var waves=_world.Waves;
            int wave=waves.CurrentWaveIndex;
            if(waves.Endless)_hero.Progress.RecordDefense(waves.Level.LevelId,_mode,waves.ClearedWaves);
            if((!waves.Endless && wave+1>=waves.WaveCount) || wave!=_hero.Boons.Picks || !_hero.Boons.Draw())return;
            _draftSpeed=Time.timeScale>0 ? Time.timeScale : 1f;
            Time.timeScale=0;
            _hudLayer.enabled=false;
            SyncBookInput();
            _audio?.PauseAll();
            ShowDraft();
        }

        private void ShowDraft()
        {
            _draftFrame=Time.frameCount;
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
            var waves=_world.Waves;
            _boonPanel.Show(_hero.Boons,waves.ClearedWaves,waves.WaveCount,waves.NextWaveNotice,waves);
        }

        private void ChooseBoon(int slot)
        {
            if(!_battleStarted || _battleFinished || _pausePanel.activeSelf || Time.frameCount<=_draftFrame ||
                (!_automated && !Application.isFocused))return;
            var run=_hero.Boons;
            int id=run.Pick(slot);
            if(id<0)return;
            ref readonly var item=ref BoonCatalog.Get(id);
            bool unlock=run.SchoolRank(item.School)==2;
            if(unlock)foreach(var tower in TowerRegistry.All)
            {
                if(!tower || !tower.IsAlive || tower.Evolved)continue;
                tower.RefreshEvolution();
            }
            _draftFrame=Time.frameCount;
            _boonPanel.Hide();
            _hero.DiscardHeldButtons();
            _hudLayer.enabled=true;
            Time.timeScale=_draftSpeed;
            SyncBookInput();
            _audio?.ResumeAll();
            bool fused=run.Discovered!=Fusion.None;
            _hero.ShowcaseBoon(id);
            PlaySfx(unlock || fused?"sfx_evolve":"sfx_boon");
            string tip=unlock?$"已解锁{BoonPanel.Evolutions[item.School]}    ·    三级自动进化":"K 查看本关强化";
            string reward=$"{BoonPanel.Qualities[(int)item.Quality]}  {item.Name}  Lv.{run.Rank(id)}";
            string discovery=BoonPanel.FusionText(run.Discovered,true);
            _hud.SetInteractionHint(fused?$"发现融合  ·  {discovery}    /    {item.Name}":$"获得  {reward}     ·     {tip}");
            Debug.Log($"[RunBoons] 第 {run.Picks} 次选择  {reward}  {discovery}");
        }

        private void FinishBattle(bool victory)
        {
            if (_battleFinished) return;
            if(_book.Visible)ToggleBook();
            _won = victory;
            var level = _levels[_levelIndex];
            bool record = !_trial && _mode==DefenseMode.Campaign && victory && _hero.Progress.RecordVictory(level.LevelId, _leakedEnemies);
            if(victory && _mode==DefenseMode.Challenge)
                _hero.Progress.RecordDefense(level.LevelId,_mode,_world.Waves.ClearedWaves);
            SaveCampaign();
            _hero.enabled = false;
            _battleFinished = true;
            _focusPaused = false;
            SyncView();
            _world.Waves.StopAllCoroutines();
            _hud.gameObject.SetActive(false);
            Time.timeScale=0;
            if (_world.Root.TryGetComponent<SpikeLine>(out var spikes)) spikes.enabled = false;

            if (_world != null && _world.Waves != null) _world.Waves.enabled = false;

            Debug.Log(victory
                ? "[GameBootstrap] 战斗胜利，展示结算界面。"
                : "[GameBootstrap] 战斗失败，展示结算界面。");

            if (_endScreen != null)
            {
                if(_trial)_endScreen.ShowTrial(victory,_hero,Time.time-_battleStartTime);
                else if(_mode!=DefenseMode.Campaign)
                {
                    RefreshRecords();
                    _endScreen.ShowDefense(_world.Waves,victory,_hero.IsDead,_previousBest,_hero.Progress.BestEndless(level.LevelId),
                        _killedEnemies,_leakedEnemies,Time.time-_battleStartTime,_built,_upgraded,_hero.Progress.SessionEarned-_earnedAtStart,
                        BoonPanel.InventoryText(_hero.Boons));
                }
                else
                {
                    RefreshRecords();
                    var next = victory && _levelIndex + 1 < _levels.Length ? _levels[_levelIndex + 1] : null;
                    _endScreen.Show(victory, _killedEnemies, _leakedEnemies, Time.time - _battleStartTime,
                        level.DisplayName, next ? next.DisplayName : null, record, _hero.Progress.SessionEarned - _earnedAtStart,
                        _built, _upgraded, BoonPanel.InventoryText(_hero.Boons));
                }
            }

            if (_audio != null) _audio.PlaySfx(victory ? "sfx_victory" : "sfx_leak_base", 0.9f);
        }

        private void NextLevel()
        {
            if (!_battleFinished || !_won || _trial || _mode!=DefenseMode.Campaign || _levelIndex + 1 >= _levels.Length || !_levels[_levelIndex + 1]) return;
            SetPaused(false);
            _endScreen.Hide();
            LoadLevel(_levelIndex + 1);
            OnStartRequested();
        }

        private void RestartLevel()
        {
            SetPaused(false);
            if (_endScreen != null) _endScreen.Hide();
            bool again=_trial;
            var mode=_mode;
            int selected = _startScreen.SelectedLevel;
            LoadLevel(_levelIndex);
            if(again){ _startScreen.SelectLevel(selected, false); StartTrial(); return; }
            if(mode!=DefenseMode.Campaign){StartDefense(mode);return;}
            if (_hud != null) _hud.gameObject.SetActive(true);
            OnStartRequested();
        }

        private void ReturnToMenu()
        {
            SetPaused(false);
            if (_endScreen != null) _endScreen.Hide();
            if (_hud != null) _hud.gameObject.SetActive(false);
            LoadLevel(_trial && _startScreen ? _startScreen.SelectedLevel : _levelIndex);
            if (_startScreen != null) _startScreen.Show();
            ShowVista();
        }

        // ------------------------------------------------------------------
        // 暂停
        // ------------------------------------------------------------------

        private void OnApplicationFocus(bool focused)
        {
            if (focused) _ignoreLockThrough = Time.frameCount + 1;
            SetBattleFocus(focused);
        }

        private void SetBattleFocus(bool focused)
        {
            if (_automated || !_battleStarted || _battleFinished || !_pausePanel || _book == null) return;
            if (!focused)
            {
                if (_focusPaused || IsPaused() || _pausePanel.activeSelf || _book.Visible) return;
                SetPaused(true);
                _focusPaused = true;
            }
            else if (_focusPaused)
            {
                _focusPaused = false;
                if (IsPaused() && !_book.Visible) SetPaused(false);
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveCampaign();
        }

        private void OnApplicationQuit()
        {
            SaveCampaign();
        }

        private void SaveCampaign()
        {
            if (_hero != null && _hero.Progress != null && !_hero.Progress.IsTemporary)
                _hero.Progress.Save();
        }

        private void TogglePause()
        {
            if(_hero.Boons.Pending)
            {
                bool pause=!_pausePanel.activeSelf;
                _pausePanel.SetActive(pause);
                if(pause)_boonPanel.Hide();
                else ShowDraft();
                return;
            }
            SetPaused(!IsPaused());
        }

        private bool IsPaused()
        {
            return Time.timeScale <= 0.01f;
        }

        private void SetPaused(bool paused)
        {
            _focusPaused = false;
            if (paused && Time.timeScale > 0f) _pauseSpeed = Time.timeScale;
            bool resuming = _pausePanel && _pausePanel.activeSelf;
            Time.timeScale = paused ? 0f : (resuming && !_hero.Boons.Pending ? _pauseSpeed : 1f);
            if (!paused && _hero) _hero.DiscardHeldButtons();
            if (_pausePanel != null) _pausePanel.SetActive(paused);
            SyncView();
            if(_hud && _battleStarted && !_battleFinished)_hud.gameObject.SetActive(!paused);
            if (_audio != null)
            {
                if (paused) _audio.PauseAll();
                else _audio.ResumeAll();
            }
        }

        // ------------------------------------------------------------------
        // 玩家操作
        // ------------------------------------------------------------------

        private void ChooseTower(string towerId)
        {
            if (_world == null || _world.Build == null) return;
            if (_towerConfigs == null) return;

            foreach (var cfg in _towerConfigs)
            {
                if (cfg != null && cfg.TowerId == towerId)
                {
                    _world.Build.ChooseTowerType(cfg);
                    // 选塔即进入塔防操作：自动切回 2.5D 固定视角，便于点插槽落塔
                    if (_cameraRig != null) _cameraRig.SetMode(CameraMode.Tactical);
                    SyncView();
                    if (_hud != null) _hud.SetInteractionHint(cfg.SlowPercent>0 ? "冰塔减速时，石卫护甲减半    ·    点击建造位放置    ·    C 取消" : $"已选择 {cfg.DisplayName}，点击建造位放置，C 取消");
                    PlaySfx("sfx_ui_click");
                    return;
                }
            }
        }

        private void UpgradeSelectedTower()
        {
            if (_world == null || _world.Build == null) return;
            if (_world.Build.TryUpgradeSelected())
            {
                PlaySfx("sfx_upgrade_tower");
                var tower=_world.Build.SelectedSlot.Tower;
                int school=tower.EvolutionSchool;
                if (_hud != null) _hud.SetInteractionHint(tower.Evolved?
                    $"进化为{BoonPanel.Evolutions[school]}    ·    {BoonPanel.EvolutionDetails[school]}":
                    $"已升至 {tower.Level} 级    ·    {BoonPanel.Schools[school]}选满 2 次，三级塔自动进化");
            }
        }

        void SyncBookInput()
        {
            // 书页切换不改变视角，不重复布局 HUD 或重置锁敌。
            if(_cameraRig)_cameraRig.SetInput(_hero.ActionView && !_book.Visible && !IsPaused() && !_pausePanel.activeSelf);
            _hudClicks.enabled=!_hero.ActionView && !_book.Visible && !_hero.Boons.Pending;
        }

        private void CloseBook()
        {
            _book.Hide();
            _hero.DiscardHeldButtons();
            _hudLayer.enabled=true;
            Time.timeScale=_resumeSpeed>0 ? _resumeSpeed : 1f;
            SyncBookInput();
            if(_audio!=null)_audio.ResumeAll();
        }

        private void ToggleBook()
        {
            if(!_battleStarted || _battleFinished)return;
            if(_trial){_hud.SetInteractionHint("试炼无装备加成，返回战役后可升级");return;}
            if(_book.Visible) CloseBook();
            else if(!IsPaused() && _book.Available)
            {
                _resumeSpeed=Time.timeScale;
                _book.Show(_hero);
                if (!_book.Visible) return;
                _hudLayer.enabled=false;
                Time.timeScale=0;
                SyncBookInput();
                if(_audio!=null)_audio.PauseAll();
            }
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
        }

        Text _relicPrompt;
        enum RelicMessage { None, Shard, Cooling, NoTower, Ready, Drum }
        RelicMessage _lastPrompt;
        int _lastValue;

        // 战场指引单独占一行，不覆盖波次、选卡和格挡反馈。只在状态变化时重建文字。
        void LateUpdate()
        {
            if (!_relicPrompt) return;
            if (!_battleStarted || _battleFinished || _trial || _world == null ||
                !_hero || _hero.IsDead || !Application.isFocused || Time.timeScale <= 0f)
            {
                RelicHint(RelicMessage.None);
                return;
            }
            foreach (var shard in _world.Shards)
                if (shard && shard.isActiveAndEnabled && shard.CanPickUp)
                {
                    RelicHint(RelicMessage.Shard, shard.GoldValue);
                    return;
                }
            foreach (var crystal in _world.Crystals)
                if (crystal && crystal.isActiveAndEnabled && crystal.InReach)
                {
                    if (!crystal.IsReady) RelicHint(RelicMessage.Cooling, crystal.CooldownSeconds);
                    else if (TowerRegistry.All.Count == 0) RelicHint(RelicMessage.NoTower);
                    else RelicHint(RelicMessage.Ready, Mathf.RoundToInt(crystal.BuffDuration));
                    return;
                }
            foreach (var drum in _world.Drums)
                if (drum && drum.isActiveAndEnabled && (drum.transform.position - _hero.transform.position).sqrMagnitude <= 5f)
                {
                    RelicHint(RelicMessage.Drum);
                    return;
                }
            RelicHint(RelicMessage.None);
        }

        void RelicHint(RelicMessage kind, int value=0)
        {
            if (kind == _lastPrompt && value == _lastValue) return;
            _lastPrompt = kind;
            _lastValue = value;
            _relicPrompt.transform.parent.gameObject.SetActive(kind != RelicMessage.None);
            switch (kind)
            {
                case RelicMessage.Shard: _relicPrompt.text=$"E    拾取晶片     ·     金币 +{value}"; break;
                case RelicMessage.Cooling: _relicPrompt.text=$"共鸣水晶     ·     {value} 秒后可用"; break;
                case RelicMessage.NoTower: _relicPrompt.text="共鸣水晶     ·     建塔后可激活"; break;
                case RelicMessage.Ready: _relicPrompt.text=$"E    共鸣     ·     全塔攻速 +30%    持续 {value} 秒"; break;
                case RelicMessage.Drum: _relicPrompt.text="石鼓     ·     迎面推动，撞击敌人"; break;
            }
        }

        private void FixedUpdate()
        {
            if (!_battleStarted || _battleFinished || _trial || _world == null ||
                !_hero || !_hero.isActiveAndEnabled || _hero.IsDead) return;
            var velocity = _hero.TravelVelocity;
            if (velocity.sqrMagnitude < .01f) return;

            for (int i = 0; i < _world.Drums.Count; i++)
            {
                var drum = _world.Drums[i];
                if (!drum || !drum.isActiveAndEnabled) continue;

                Vector3 toDrum = drum.transform.position - _hero.transform.position;
                toDrum.y = 0f;
                if (toDrum.sqrMagnitude > 2.25f || toDrum.sqrMagnitude < .001f) continue;
                Vector3 direction = toDrum.normalized;
                float approach = Vector3.Dot(direction, velocity);
                if (approach > .1f) drum.Push(direction, Mathf.Min(10f, approach * 1.35f));
            }
        }

        private void UpdateAnimatorDriver()
        {
            if (_heroAnimatorDriver == null || _hero == null) return;

            bool moving = _hero.State == HeroState.Moving;
            _heroAnimatorDriver.SetMoving(moving, moving ? 1f : 0f);
            _heroAnimatorDriver.SetDead(_hero.IsDead);
        }

        // ------------------------------------------------------------------
        // 事件订阅
        // ------------------------------------------------------------------

        private void OnEnable()
        {
            if (_cameraRig) _cameraRig.Framed += DrawLock;
            if (_battleStarted && !_battleFinished && _book != null && _hudClicks && _hero && _pausePanel)
                SyncBookInput();
            GameEvents.BattleStateChanged += OnBattleStateChanged;
            GameEvents.ActorSpawned += OnActorSpawned;
            GameEvents.TowerBuilt += OnTowerBuilt;
            GameEvents.TowerUpgraded += CountUpgrade;
            GameEvents.EnemyKilled += OnEnemyKilled;
            GameEvents.SummonRemoved += UnlockRemoved;
            GameEvents.EnemyLeaked += OnEnemyLeaked;
            GameEvents.EnemyDamaged += OnEnemyDamaged;
            GameEvents.WaveStarted += OnWaveStarted;
            GameEvents.ShardPickedUp += OnShardPickedUp;
            GameEvents.ResonanceActivated += OnResonanceActivated;
            GameEvents.TowerDestroyed += OnTowerDestroyed;
        }

        private void OnDisable()
        {
            if (_cameraRig)
            {
                _cameraRig.Framed -= DrawLock;
                _cameraRig.SetInput(false);
            }
            GameEvents.BattleStateChanged -= OnBattleStateChanged;
            GameEvents.ActorSpawned -= OnActorSpawned;
            GameEvents.TowerBuilt -= OnTowerBuilt;
            GameEvents.TowerUpgraded -= CountUpgrade;
            GameEvents.EnemyKilled -= OnEnemyKilled;
            GameEvents.SummonRemoved -= UnlockRemoved;
            GameEvents.EnemyLeaked -= OnEnemyLeaked;
            GameEvents.EnemyDamaged -= OnEnemyDamaged;
            GameEvents.WaveStarted -= OnWaveStarted;
            GameEvents.ShardPickedUp -= OnShardPickedUp;
            GameEvents.ResonanceActivated -= OnResonanceActivated;
            GameEvents.TowerDestroyed -= OnTowerDestroyed;
        }

        private void OnActorSpawned(ActorKind kind, int instanceId)
        {
            if (kind != ActorKind.Enemy) return;

            var enemy = EnemyRegistry.Find(instanceId);
            if (enemy == null) return;

            if(_trial || enemy.GetComponentInChildren<WorldHealthBar>(true))return;
            var barGo = new GameObject("EnemyHealthBar");
            barGo.transform.SetParent(enemy.transform, false);
            var bar = barGo.AddComponent<WorldHealthBar>();
            bar.Initialize(enemy, _hud);
        }

        private void CountUpgrade(string id)
        {
            _upgraded++;
        }
        private void OnTowerBuilt(string towerId) {
            _built++; PlaySfx("sfx_build_tower"); if(_hud)_hud.SetInteractionHint("已建造   ·   点击塔身后按 U 升级"); }
        private void UnlockRemoved(int enemyId)
        {
            if (_hero.LockedTarget && _hero.LockedTarget.GetInstanceID() == enemyId) LockOn(null);
        }
        private void OnEnemyKilled(int enemyId)
        {
            UnlockRemoved(enemyId);
            _killedEnemies++;
            PlaySfx("sfx_enemy_death", 0.5f);
        }

        /// <summary>漏怪计入结算统计（漏怪会扣基地血，但只有漏怪事件能准确计数）。</summary>
        private void OnEnemyLeaked(int enemyId)
        {
            UnlockRemoved(enemyId);
            _leakedEnemies++;
        }
        int lastHitFrame=-1;
        private void OnEnemyDamaged(int enemyId, int damage)
        {
            if(lastHitFrame==Time.frameCount)return;
            lastHitFrame=Time.frameCount;
            PlaySfx("sfx_hit_flesh", 0.3f);
        }
        private void OnWaveStarted(int levelIndex, int waveIndex)
        {
            _hero.Progress.Save();
            var map = _world.Waves.Level;
            bool brood = map.LevelId == "L2" && _world.Waves.IsBossWave(waveIndex);
            bool twins = map.LevelId == "L3" && _world.Waves.IsBossWave(waveIndex);
            PlaySfx(brood ? "sfx_brood" : twins ? "sfx_caldera" : "sfx_enemy_spawn", .6f);
        }
        private void OnShardPickedUp(int goldValue)
        {
            PlaySfx("sfx_pickup_shard", .7f);
            if (_hud) _hud.SetInteractionHint($"晶片入袋    ·    金币 +{goldValue}");
        }

        private void OnResonanceActivated()
        {
            PlaySfx("sfx_switch_resonante");
            if (_hud) _hud.SetInteractionHint("共鸣已激活    ·    全塔攻速 +30%");
        }

        /// <summary>塔被摧毁时同步触发烟火与爆炸声。</summary>
        private void OnTowerDestroyed(Vector3 position)
        {
            GameEvents.RaiseSplashEffect(position, 2.2f);
            GameEvents.RaiseCombatCue("blast",position);
        }

        private void PlaySfx(string id, float volume = 0.8f)
        {
            if (_audio != null) _audio.PlaySfx(id, volume);
        }
    }
}
