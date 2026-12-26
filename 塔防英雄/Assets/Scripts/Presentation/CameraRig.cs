using System.Collections.Generic;
using UnityEngine;
using Game.Core;

namespace Game.Presentation
{
    public enum CameraMode { Tactical, ThirdPerson }

    // 固定全景与越肩镜头共用主相机，过场和菜单可临时接管。
    public sealed class CameraRig : MonoBehaviour
    {
        [SerializeField] float _height = 14f, _backDistance = 16f, _pitch = 55f;
        [SerializeField] float _tpSensitivity = 2.25f;
        public static CameraRig Active { get; private set; }
        public static Vector2 SimulatedLook;
        public CameraMode Mode { get; private set; }
        public float ThirdPersonYaw => yaw;
        public float ThirdPersonPitch => pitch;
        public bool Captured => captured && Cursor.lockState == CursorLockMode.Locked;
        public bool AcceptMouse => Captured && Time.frameCount > skipThrough;
        public event System.Action Framed;

        Camera lens;
        int normalMask, valley, skipThrough;
        float normalFov, normalNear;
        bool external, hasAnchor, captured, wantsMouse;
        Vector3 anchor, pivot;
        Transform hero, target;
        float duelAngle;
        float yaw, pitch, azimuth, elevation, distance, zoom = 5.1f, lockBlend, sideStep;
        bool hasLockBearing;
        const float PivotHeight = 1.46f;
        const float InitialPitch = 14f;

        void Awake()
        {
            Active = this;
            lens = GetComponent<Camera>();
            normalFov = lens.fieldOfView;
            normalMask = lens.eventMask & ~WorldGeometry.ViewMask;
            normalNear = lens.nearClipPlane;
        }

        void OnEnable()
        {
            if (!lens) return;
            lens.eventMask = !external && Mode == CameraMode.ThirdPerson ? 0 : normalMask;
            SyncMouse();
        }

        void OnDisable()
        {
            // 临时禁用只释放实际捕获，控制器仍可在此期间撤销请求。
            Release();
            hasLockBearing = false;
            RestoreScenery();
            if (lens) lens.eventMask = normalMask;
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
            foreach (var veil in veils.Values) if (veil) Destroy(veil);
            veils.Clear();
        }

        // 焦点丢失时绝不抢回焦点。切回游戏或关闭界面后跳过光标回中产生的增量。
        void OnApplicationFocus(bool focus)
        {
            if (!focus) Release();
            else SyncMouse();
        }

        public void SetInput(bool active)
        {
            wantsMouse = active && Mode == CameraMode.ThirdPerson && !external;
            SyncMouse();
        }

        void SyncMouse()
        {
            if (!wantsMouse || !isActiveAndEnabled || !Application.isFocused || Time.timeScale <= 0)
            {
                Release();
                return;
            }
            if (Captured && !Cursor.visible) return;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            captured = true;
            skipThrough = Time.frameCount + 1;
        }

        void Release()
        {
            if (!captured) return;
            captured = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void SetAnchor(Vector3 worldAnchor)
        {
            anchor = worldAnchor;
            hasAnchor = true;
            ApplyImmediate();
        }

        public void SetFollowTarget(Transform follow)
        {
            hero = follow;
            if (Mode == CameraMode.ThirdPerson) ApplyImmediate();
        }

        public void ToggleMode() => SetMode(Mode == CameraMode.Tactical ? CameraMode.ThirdPerson : CameraMode.Tactical);

        public void SetMode(CameraMode mode)
        {
            if (Mode == mode) return;
            Mode = mode;
            target = null;
            SimulatedLook = Vector2.zero;
            if (mode == CameraMode.Tactical)
            {
                SetInput(false);
                RestoreScenery();
            }
            ApplyImmediate();
        }

        public void SetExternalControl(bool value)
        {
            external = value;
            if (external)
            {
                SetInput(false);
                RestoreScenery();
                lens.orthographic = false;
                lens.eventMask = normalMask;
            }
            else ApplyImmediate();
        }

        public void FrameValley(int index)
        {
            valley = index;
            _pitch = 49f;
            _height = 27;
            _backDistance = _height / Mathf.Tan(_pitch * Mathf.Deg2Rad);
        }

        void Tactical()
        {
            if (!hasAnchor) return;
            float width = valley == 0 ? 18.7f : 21f;
            lens.orthographicSize = Mathf.Max(valley == 0 ? 10.5f : valley == 1 ? 14.7f : 17.5f, width / lens.aspect);
            transform.SetPositionAndRotation(anchor + new Vector3(0, _height, -_backDistance), Quaternion.Euler(_pitch, 0, 0));
        }

        void ApplyImmediate()
        {
            if (external) return;
            bool action = Mode == CameraMode.ThirdPerson;
            lens.orthographic = !action;
            lens.fieldOfView = action ? 53f : normalFov;
            lens.nearClipPlane = action ? .09f : normalNear;
            // 关闭 Unity 的 OnMouse 拾取，避免挥剑时建塔。
            lens.eventMask = action ? 0 : normalMask;
            if (!action) { Tactical(); return; }
            if (!hero) return;
            yaw = azimuth = hero.eulerAngles.y;
            pitch = elevation = InitialPitch;
            pivot = hero.position + Vector3.up * PivotHeight;
            distance = zoom;
            clearArm = float.PositiveInfinity;
            duelAngle = lockBlend = sideStep = 0;
            Compose();
        }

        public void NudgeLook(float x, float y)
        {
            yaw = Mathf.Repeat(yaw + x, 360);
            pitch = Mathf.Clamp(pitch - y, -9f, 58f);
        }

        public void SetLock(Transform enemy)
        {
            if (target == enemy) return;
            hasLockBearing = false;
            target = enemy;
            if (!target)
            {
                yaw = azimuth;
                pitch = elevation;
            }
        }

        public void ZoomBy(float steps) => zoom = Mathf.Clamp(zoom - steps * .48f, 3.6f, 7.6f);

        void LateUpdate()
        {
            if (external || Mode == CameraMode.Tactical || !hero || Time.timeScale <= 0)
                hasLockBearing = false;
            if (external) return;
            if (Mode == CameraMode.Tactical) { Tactical(); return; }
            SyncMouse();
            if (!hero || Time.timeScale <= 0) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .08f);
            Vector2 look = SimulatedLook;
            SimulatedLook = Vector2.zero;
            if (AcceptMouse)
            {
                if (look == Vector2.zero)
                    look = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y") * .82f) * _tpSensitivity;
                ZoomBy(Input.mouseScrollDelta.y);
            }

            bool tracking = target && target.gameObject.activeInHierarchy;
            float previousYaw = yaw;
            float range = 0f;
            if (tracking)
            {
                Vector3 delta = target.position - hero.position;
                delta.y = 0;
                range = delta.magnitude;
                // 近身擦肩时保留方向，避免两者重叠时镜头瞬间翻转。
                if (range > .55f)
                    yaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
                pitch = Mathf.Lerp(31f, 10f, Mathf.InverseLerp(1f, 10f, range));
            }
            else NudgeLook(look.x, look.y);

            // 同一目标贴身绕行时，按实际方位变化放宽转速。切敌、穿身和瞬移仍限速。
            float turnLimit = 280f * dt;
            bool validBearing = tracking && range > .55f;
            if (validBearing && hasLockBearing && range < 2f)
            {
                float step = Mathf.Abs(Mathf.DeltaAngle(previousYaw, yaw));
                if (step <= 540f * dt)
                    turnLimit = Mathf.Max(turnLimit, step + 60f * dt);
            }
            hasLockBearing = validBearing;
            float follow = 1f - Mathf.Exp(-dt * 12f);
            float turn = tracking ? follow : 1f - Mathf.Exp(-dt * 38f);
            float angle = Mathf.DeltaAngle(azimuth, yaw) * turn;
            if (tracking) angle = Mathf.Clamp(angle, -turnLimit, turnLimit);
            azimuth = Mathf.Repeat(azimuth + angle, 360);
            elevation = Mathf.Lerp(elevation, pitch, turn);
            lockBlend = Mathf.Lerp(lockBlend, tracking ? 1 : 0, follow);
            // 贴身时移到侧后方，避免英雄和目标在画面中央重叠。
            float side = tracking ? Mathf.Lerp(3.65f, .85f, Mathf.InverseLerp(1.8f, 7, range)) : 0;
            // 近战时沿圆弧转到侧面，避免单纯横移把两名角色一起拉远。
            float close = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(4.7f, 1.65f, range));
            float arc = tracking ? close * 22f : 0;
            duelAngle = Mathf.Lerp(duelAngle, arc, follow);

            sideStep = Mathf.Lerp(sideStep, side, follow);
            float goal = tracking ? Mathf.Clamp(zoom + .45f + range * .07f, 4.7f, 8.5f) : zoom;
            distance = Mathf.Lerp(distance, goal, follow);
            Vector3 next = hero.position + Vector3.up * PivotHeight;
            pivot = next + Vector3.ClampMagnitude((pivot - next) * Mathf.Exp(-dt * 23), .38f);
            Compose();
            Framed?.Invoke();
        }

        void Compose()
        {
            var orbit = Quaternion.Euler(elevation, azimuth - duelAngle, 0);
            float shoulder = Mathf.Lerp(.68f, 1.12f, lockBlend) * Mathf.Min(1, lens.aspect / 1.45f);
            var pos = pivot + orbit * new Vector3(shoulder + sideStep, 0, -distance);
            pos.y = Mathf.Max(.45f, pos.y);
            // 视轴略高于英雄，使前方路径及近身目标都留在画面内。
            float lift = Mathf.Lerp(.01f, .067f, Mathf.InverseLerp(3.6f, 5.1f, distance));
            Vector3 aim = pivot + orbit * Vector3.right * shoulder + Vector3.up * (lift * distance);
            ResolveCameraCollision(ref pos, ref aim);
            transform.SetPositionAndRotation(pos, Quaternion.LookRotation(aim - pos));
            ClearSight(pos, hero.position + Vector3.up * .98f);
        }

        // 球形投射从英雄真实位置出发。肩位在转角或突进时可能已在墙内。
        const float LensRadius = .18f;
        float clearArm;

        static float Clearance(Vector3 origin, Vector3 direction, float length)
        {
            if (Physics.SphereCast(origin, LensRadius, direction, out var hit, length + .025f,
                WorldGeometry.ViewMask, QueryTriggerInteraction.Collide))
                return Mathf.Clamp(hit.distance - .025f, 0, length);
            return length;
        }

        void ResolveCameraCollision(ref Vector3 pos, ref Vector3 aim)
        {
            var eye = hero.position + Vector3.up * 1.35f;
            Vector3 offset = pos - eye;
            float reach = offset.magnitude;
            if (reach < .01f) return;
            Vector3 ray = offset / reach;
            float limit = Clearance(eye, ray, reach);
            clearArm = Mathf.Min(limit, clearArm + Mathf.Min(Time.unscaledDeltaTime, .05f) * 10f);
            if (clearArm >= reach) return;

            var forward = Vector3.ProjectOnPlane(aim - pos, Vector3.up).normalized;
            float tight = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.32f, 4.3f, clearArm));
            // 贴墙时移到英雄上方。上抬后再验整条视线，避免从宽于塔基的塔檐下穿出。
            Vector3 arm = ray * (clearArm * (1 - tight * tight)) + Vector3.up * (tight * 3.65f);
            float safe = Clearance(eye, arm.normalized, arm.magnitude);
            if (safe < 2.35f)
            {
                float above = Clearance(eye, Vector3.up, 3.65f);
                if (above > safe)
                {
                    arm = Vector3.up;
                    safe = above;
                    tight = 1;
                }
            }
            pos = eye + arm.normalized * safe;
            float blend = Mathf.Min(clearArm, safe) / reach * (1 - tight);
            aim = Vector3.Lerp(eye, aim, blend) + forward * (Mathf.Min(.43f, safe * .125f) * tight);
        }

        // 树冠和石鼓遮挡时保留半透明轮廓，实体仍可辨认。建筑及其附件始终用原材质。
        sealed class Occluder
        {
            public MeshRenderer mesh;
            public Material opaque, veil;
            public Bounds box;
            public float fade;
            public bool moves;
        }
        readonly List<Occluder> scenery = new List<Occluder>();
        readonly Dictionary<Material, Material> veils = new Dictionary<Material, Material>();
        MaterialPropertyBlock tint;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public void CacheScenery(Transform world)
        {
            RestoreScenery();
            scenery.Clear();
            foreach (var mesh in world.GetComponentsInChildren<MeshRenderer>())
            {
                var t = mesh.transform;
                bool drum = t.parent == world && t.name == "PushableDrum";
                if (!drum && ((t.name != "Facet" && !t.name.StartsWith("Pine ", System.StringComparison.Ordinal)) || (t.parent != world && t.parent.name != "Hearthwood"))) continue;
                var mat = mesh.sharedMaterial;
                if (!mat || mesh.bounds.max.y < .38f) continue;
                if (!veils.TryGetValue(mat, out var veil))
                {
                    veil = new Material(mat) { name = mat.name + " · sight" };
                    Game.Art.VisualBuilder.SetTransparent(veil);
                    veils.Add(mat, veil);
                }
                scenery.Add(new Occluder {mesh = mesh, opaque = mat, veil = veil, box = mesh.bounds, moves = drum});
            }
        }

        void ClearSight(Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            float length = delta.magnitude;
            var ray = new Ray(from, delta);
            bool locked = target && target.gameObject.activeInHierarchy;
            Vector3 toward = locked ? target.position + Vector3.up * .83f - from : Vector3.zero;
            var sight = new Ray(from, toward);
            float reach = toward.magnitude;
            float step = Time.unscaledDeltaTime * 9;
            foreach (var item in scenery)
            {
                if (!item.mesh) continue;
                var box = item.moves ? item.mesh.bounds : item.box;
                box.Expand(item.fade > 0 ? .48f : .22f);
                bool blocked = box.Contains(from) || (box.IntersectRay(ray, out float hit) && hit < length);
                if (locked && !blocked) blocked = box.IntersectRay(sight, out float depth) && depth < reach;
                float fade = Mathf.MoveTowards(item.fade, blocked ? 1 : 0, step);
                if (fade == item.fade) continue;
                if (fade == 0) { Restore(item); continue; }
                if (item.fade == 0) item.mesh.sharedMaterial = item.veil;
                item.fade = fade;
                if (tint == null) tint = new MaterialPropertyBlock();
                tint.SetColor(BaseColor, new Color(1, 1, 1, 1 - fade * .83f));
                item.mesh.SetPropertyBlock(tint);
            }
        }

        static void Restore(Occluder item)
        {
            if (!item.mesh || item.fade == 0) return;
            item.mesh.sharedMaterial = item.opaque;
            item.mesh.SetPropertyBlock(null);
            item.fade = 0;
        }

        void RestoreScenery()
        {
            foreach (var item in scenery) Restore(item);
        }
    }
}
