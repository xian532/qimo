#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Globalization;
using System.IO;
using System.Text;
using Game.Core;
using Game.Gameplay;
using UnityEngine;
using Clock = System.Diagnostics.Stopwatch;

namespace Game.Boot
{
    // One row spans the start of Update N to the start of Update N+1.
    // Events and the closing snapshot describe the interval, not the next frame.
    [DefaultExecutionOrder(-31000)]
    [DisallowMultipleComponent]
    public sealed class BattleFrameProbe : MonoBehaviour
    {
        [Flags]
        enum Mark
        {
            None = 0, WaveStart = 1, WaveClear = 2, Spawn = 4, FirstSpawn = 8,
            Hit = 16, Kill = 32, Leak = 64, Ability = 128,
            BookOpen = 256, BookClose = 512, PauseOpen = 1024, PauseClose = 2048,
            FocusLost = 4096, FocusBack = 8192, Victory = 16384, Defeat = 32768,
            Collection = 65536, HeroDown = 131072, HeroUp = 262144, LockChange = 524288,
            Build = 1048576, Upgrade = 2097152, Windup = 4194304, ViewChange = 8388608,
            Results = 16777216, FirstHit = 33554432, FirstKill = 67108864
        }

        enum Overlay { None, Menu, SkillBook, Pause, Results }

        struct Row
        {
            public int frame, nextFrame, level, wave, alive, pending, registered, gc, target;
            public int spawns, hits, kills, leaks;
            public long alloc;
            public double ms, toLateMs, toggleMs;
            public float scale, x, z;
            public bool focused, action, lockedCursor;
            public BattleState state;
            public Overlay overlay;
            public Mark marks;
        }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static BattleFrameProbe Current { get; private set; }
        public bool Recording { get; private set; }
        public int Count { get; private set; }
        public string Reason { get; private set; }

        Row[] rows;
        Row pending;
        GameBootstrap boot;
        Canvas book;
        Transform pause, results, menu;
        BattleState phase;
        bool seenSpawn, seenHit, seenKill;
        bool primed, allocSupported, focus, action;
        int target, lastGC, tail, remaining;
        long lastClock, lastAlloc;
        double threshold;
        Overlay overlay;

        // Start after GameBootstrap.Start, preferably two frames before starting a wave.
        // tailFrames = -1 disables auto-stop on results. Capacity is a hard stop, never a wrap.
        public static BattleFrameProbe Begin(int capacity = 54000, double longFrameMs = 50, int tailFrames = 3)
        {
            if (!Application.isPlaying) throw new InvalidOperationException("Play mode required.");
            if (capacity < 1 || capacity > 300000) throw new ArgumentOutOfRangeException(nameof(capacity));
            if (!(longFrameMs > 0) || double.IsInfinity(longFrameMs)) throw new ArgumentOutOfRangeException(nameof(longFrameMs));
            if (tailFrames < -1) throw new ArgumentOutOfRangeException(nameof(tailFrames));
            if (Current && Current.Recording) throw new InvalidOperationException("A capture is already running.");
            var host = FindObjectOfType<GameBootstrap>();
            var canvas = GameObject.Find("MainCanvas");
            if (!host || !canvas) throw new InvalidOperationException("Wait for the Main scene UI.");
            var panel = canvas.transform.Find("SkillBook");
            var bookCanvas = panel ? panel.GetComponent<Canvas>() : null;
            var pausePanel = canvas.transform.Find("PauseScreen");
            var resultPanel = canvas.transform.Find("EndScreen");
            var menuPanel = canvas.transform.Find("StartScreen");
            if (!bookCanvas || !pausePanel || !resultPanel || !menuPanel)
                throw new InvalidOperationException("MainCanvas is incomplete.");
            if (!Current) Current = new GameObject("BattleFrameProbe", typeof(BattleFrameProbe)).GetComponent<BattleFrameProbe>();
            var p = Current;
            p.boot = host;
            p.book = bookCanvas;
            p.pause = pausePanel;
            p.results = resultPanel;
            p.menu = menuPanel;
            p.rows = new Row[capacity];
            p.threshold = longFrameMs;
            p.tail = tailFrames;
            p.remaining = -1;
            p.Count = 0;
            p.Reason = "running";
            p.pending = default;
            p.primed = p.seenSpawn = p.seenHit = p.seenKill = false;
            p.allocSupported = false;
            try
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                var sample = new byte[256];
                p.allocSupported = GC.GetAllocatedBytesForCurrentThread() > before;
                GC.KeepAlive(sample);
            }
            catch (NotSupportedException) { }
            catch (NotImplementedException) { }
            p.phase = BattleState.Idle;
            p.enabled = true;
            p.Subscribe();
            p.Recording = true;
            return p;
        }

        void Subscribe()
        {
            GameEvents.WaveStarted += OnWave;
            GameEvents.WaveCleared += OnClear;
            GameEvents.BattleStateChanged += OnPhase;
            GameEvents.ActorSpawned += OnSpawn;
            GameEvents.EnemyDamaged += OnHit;
            GameEvents.EnemyKilled += OnKill;
            GameEvents.EnemyLeaked += OnLeak;
            GameEvents.ActorDied += OnDeath;
            GameEvents.ActorRespawned += OnRevive;
            GameEvents.HeroAbilityUsed += OnAbility;
            GameEvents.TowerBuilt += OnBuild;
            GameEvents.TowerUpgraded += OnUpgrade;
        }

        void Finish(string reason)
        {
            if (!Recording) return;
            Recording = false;
            Reason = reason;
            GameEvents.WaveStarted -= OnWave;
            GameEvents.WaveCleared -= OnClear;
            GameEvents.BattleStateChanged -= OnPhase;
            GameEvents.ActorSpawned -= OnSpawn;
            GameEvents.EnemyDamaged -= OnHit;
            GameEvents.EnemyKilled -= OnKill;
            GameEvents.EnemyLeaked -= OnLeak;
            GameEvents.ActorDied -= OnDeath;
            GameEvents.ActorRespawned -= OnRevive;
            GameEvents.HeroAbilityUsed -= OnAbility;
            GameEvents.TowerBuilt -= OnBuild;
            GameEvents.TowerUpgraded -= OnUpgrade;
            enabled = false;
        }

        public void Stop() => Finish("manual");
        void OnDisable() => Finish("disabled");
        void OnDestroy() { if (Current == this) Current = null; }
        void OnWave(int unused, int wave) { pending.marks |= Mark.WaveStart; }
        void OnClear(int wave) { pending.marks |= Mark.WaveClear; }
        void OnPhase(BattleState state)
        {
            phase = state;
            if (state == BattleState.Victory) pending.marks |= Mark.Victory;
            if (state == BattleState.Defeat) pending.marks |= Mark.Defeat;
        }
        void OnSpawn(ActorKind kind, int id)
        {
            if (kind != ActorKind.Enemy) return;
            pending.spawns++;
            pending.marks |= Mark.Spawn;
            if (!seenSpawn) { seenSpawn = true; pending.marks |= Mark.FirstSpawn; }
        }
        void OnHit(int id, int damage)
        {
            pending.hits++;
            pending.marks |= Mark.Hit;
            if (!seenHit) { seenHit = true; pending.marks |= Mark.FirstHit; }
        }
        void OnKill(int id)
        {
            pending.kills++;
            pending.marks |= Mark.Kill;
            if (!seenKill) { seenKill = true; pending.marks |= Mark.FirstKill; }
        }
        void OnLeak(int id) { pending.leaks++; pending.marks |= Mark.Leak; }
        void OnDeath(ActorKind kind) { if (kind == ActorKind.Hero) pending.marks |= Mark.HeroDown; }
        void OnRevive(ActorKind kind) { if (kind == ActorKind.Hero) pending.marks |= Mark.HeroUp; }
        void OnBuild(string id) { pending.marks |= Mark.Build; }
        void OnUpgrade(string id) { pending.marks |= Mark.Upgrade; }
        void OnAbility(string id)
        {
            pending.marks |= Mark.Ability;
            if (id == "windup") pending.marks |= Mark.Windup;
        }

        Overlay VisibleOverlay()
        {
            if (results.gameObject.activeInHierarchy) return Overlay.Results;
            if (book.isActiveAndEnabled) return Overlay.SkillBook;
            if (pause.gameObject.activeInHierarchy) return Overlay.Pause;
            return menu.gameObject.activeInHierarchy ? Overlay.Menu : Overlay.None;
        }

        void LateUpdate()
        {
            if (Recording && primed)
                pending.toLateMs = (Clock.GetTimestamp() - lastClock) * (1000.0 / Clock.Frequency);
        }

        internal void MeasureToggle(Action toggle)
        {
            long start = Clock.GetTimestamp();
            toggle();
            pending.toggleMs += (Clock.GetTimestamp() - start) * (1000.0 / Clock.Frequency);
        }

        void Update()
        {
            if (!Recording) return;
            long stamp = Clock.GetTimestamp();
            int frame = Time.frameCount;
            if (primed && frame == pending.frame) return;
            if (!boot || !book || !pause || !results || !menu) { Finish("scene-changed"); return; }
            int gc = GC.CollectionCount(0);
            long allocated = allocSupported ? GC.GetAllocatedBytesForCurrentThread() : 0;
            var w = GameEconomy.Waves;
            var hero = GameEconomy.Hero;
            int lockId = hero && hero.LockedTarget ? hero.LockedTarget.GetInstanceID() : 0;
            bool view = hero && hero.ActionView;
            bool focused = Application.isFocused;
            Overlay visible = VisibleOverlay();
            if (visible == Overlay.Menu) phase = BattleState.Idle;
            else if (visible != Overlay.Results && w && w.WaveActive) phase = BattleState.Fighting;
            else if (w && w.Preparation > 0) phase = BattleState.WavePreview;

            if (primed)
            {
                if (visible != overlay)
                {
                    if (visible == Overlay.SkillBook) pending.marks |= Mark.BookOpen;
                    if (overlay == Overlay.SkillBook) pending.marks |= Mark.BookClose;
                    if (visible == Overlay.Pause) pending.marks |= Mark.PauseOpen;
                    if (overlay == Overlay.Pause) pending.marks |= Mark.PauseClose;
                    if (visible == Overlay.Results) pending.marks |= Mark.Results;
                }
                if (focused != focus) pending.marks |= focused ? Mark.FocusBack : Mark.FocusLost;
                if (action != view) pending.marks |= Mark.ViewChange;
                if (target != lockId) pending.marks |= Mark.LockChange;
                if (gc != lastGC) pending.marks |= Mark.Collection;
                pending.nextFrame = frame;
                pending.ms = (stamp - lastClock) * (1000.0 / Clock.Frequency);
                pending.gc = gc - lastGC;
                pending.alloc = allocSupported ? allocated - lastAlloc : -1;
                pending.overlay = visible;
                pending.focused = focused;
                pending.action = view;
                pending.target = lockId;
                pending.lockedCursor = Cursor.lockState == CursorLockMode.Locked;
                pending.scale = Time.timeScale;
                pending.state = phase;
                pending.level = boot.LevelIndex + 1;
                pending.wave = w ? w.CurrentWaveIndex + 1 : 0;
                pending.alive = w ? w.AliveEnemyCount : 0;
                pending.pending = w ? w.PendingEnemyCount : 0;
                pending.registered = EnemyRegistry.Active.Count;
                if (hero)
                {
                    var pos = hero.transform.position;
                    pending.x = pos.x;
                    pending.z = pos.z;
                }
                rows[Count++] = pending;
                if (remaining > 0) remaining--;
                else if (tail >= 0 && (pending.marks & (Mark.Victory | Mark.Defeat | Mark.Results)) != 0)
                    remaining = tail;
                if (remaining == 0) { Finish("results"); return; }
                if (Count >= rows.Length) { Finish("capacity"); return; }
            }
            else
            {
                // Incomplete lead-in, including JIT and setup work, has no interval to report.
                primed = true;
                seenSpawn = seenHit = seenKill = false;
            }
            pending = new Row { frame = frame };
            lastClock = stamp;
            lastGC = gc;
            lastAlloc = allocated;
            overlay = visible;
            focus = focused;
            action = view;
            target = lockId;
        }
        void CheckStopped()
        {
            if (Recording) throw new InvalidOperationException("Stop before exporting or summarizing.");
            if (rows == null) throw new InvalidOperationException("No capture.");
        }

        // All strings, sorting, and disk work happen after Stop.
        public string Summary(int maxDetails = 8)
        {
            CheckStopped();
            var s = new StringBuilder(1600);
            s.Append("frames=").Append(Count).Append(" stop=").Append(Reason);
            if (Count == 0) return s.ToString();
            var values = new double[Count];
            int over = 0, worst = 0, skipped = 0, gc = 0, unfocused = 0;
            long bytes = 0;
            for (int i = 0; i < Count; i++)
            {
                ref var r = ref rows[i];
                if (r.ms >= threshold) over++;
                if (r.ms > rows[worst].ms) worst = i;
                if (r.nextFrame != r.frame + 1) skipped++;
                if (!r.focused) unfocused++;
                gc += r.gc;
                bytes += r.alloc;
            }
            s.AppendFormat(Inv, " >= {0:F1}ms={1} discontinuities={2} unfocused={3} gc0={4} mainBytes={5}",
                threshold, over, skipped, unfocused, gc, allocSupported ? bytes : -1);
            s.Append("\npeak ");
            Detail(s, rows[worst]);
            s.Append("\nms: event n p50 p95 p99 max");
            foreach (Mark filter in Enum.GetValues(typeof(Mark)))
            {
                int n = 0;
                for (int i = 0; i < Count; i++)
                    if (filter == Mark.None || (rows[i].marks & filter) != 0) values[n++] = rows[i].ms;
                if (n == 0) continue;
                Array.Sort(values, 0, n);
                s.AppendFormat(Inv, "\n{0} {1} {2:F2} {3:F2} {4:F2} {5:F2}",
                    filter == Mark.None ? "All" : filter.ToString(), n,
                    Percentile(values, n, 50), Percentile(values, n, 95), Percentile(values, n, 99), values[n - 1]);
            }
            for (int i = 0; i < Count && maxDetails > 0; i++)
            {
                if (rows[i].ms < threshold || i == worst) continue;
                s.Append("\nlong ");
                Detail(s, rows[i]);
                maxDetails--;
            }
            return s.ToString();
        }

        static double Percentile(double[] sorted, int n, int percent)
            => sorted[(n * percent + 99) / 100 - 1];

        static void Detail(StringBuilder sb, Row r)
        {
            sb.AppendFormat(Inv, "f{0} {1:F2}ms L{2} W{3} {4}/{5} alive={6} pos=({7:F2},{8:F2}) focus={9} gc0={10} bytes={11} {12}",
                r.frame, r.ms, r.level, r.wave, r.state, r.overlay, r.alive, r.x, r.z, r.focused, r.gc, r.alloc, r.marks);
        }

        public void WriteCsv(string path)
        {
            CheckStopped();
            using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read))
            using (var output = new StreamWriter(file, new UTF8Encoding(false)))
            {
                output.WriteLine("frame,nextFrame,ms,level,wave,state,overlay,timeScale,focused,cursorLocked,actionView,lockId,heroX,heroZ,alive,pending,registered,spawns,hits,kills,leaks,gc0,mainBytes,marks,toLateMs,toggleMs");
                for (int i = 0; i < Count; i++)
                {
                    ref var r = ref rows[i];
                    output.WriteLine(string.Format(Inv,
                        "{0},{1},{2:F4},{3},{4},{5},{6},{7:R},{8},{9},{10},{11},{12:F4},{13:F4},{14},{15},{16},{17},{18},{19},{20},{21},{22},{23},{24:F4},{25:F4}",
                        r.frame, r.nextFrame, r.ms, r.level, r.wave, r.state, r.overlay, r.scale, r.focused, r.lockedCursor,
                        r.action, r.target, r.x, r.z, r.alive, r.pending, r.registered, r.spawns, r.hits, r.kills,
                        r.leaks, r.gc, r.alloc, r.marks.ToString().Replace(", ", "|"), r.toLateMs, r.toggleMs));
                }
            }
        }
    }
}
#endif

