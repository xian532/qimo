using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    // 实体和鼠标拾取分开。碰撞代理随关卡或塔一起销毁，无需维护静态注册表。
    public static class BuildingCollider
    {
        const float Skin = .012f;
        static readonly Collider[] overlaps = new Collider[16];

        static void Box(GameObject body, Vector3 center, Vector3 size)
        {
            var box = body.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            box.isTrigger = body.layer == WorldGeometry.ViewLayer;
        }

        public static void AttachTower(Transform root, float height)
        {
            float wall = Mathf.Max(1.25f, height) + .55f;
            Box(WorldGeometry.Body(root), Vector3.up * (wall * .5f), new Vector3(2.1f, wall, 2.1f));
            // 转台旋转时扫过塔檐，比塔基宽。单独保护镜头，不扩大地面的阻挡范围。
            Box(WorldGeometry.Body(root, WorldGeometry.ViewLayer), Vector3.up * (wall + .78f),
                new Vector3(2.68f, 2.06f, 2.68f));
        }

        public static void AttachBase(Transform root)
        {
            var body = WorldGeometry.Body(root);
            Box(body, Vector3.up * 1.32f, new Vector3(3.16f, 2.64f, 3.16f));
            Box(body, Vector3.up * 3.56f, new Vector3(2.64f, 2.52f, 1.12f));
            for (int i = -1; i <= 1; i += 2)
                for (int j = -1; j <= 1; j += 2)
                    Box(body, new Vector3(i, 2.7f, j), new Vector3(.93f, 1.21f, .93f));
        }

        public static void AttachGate(Transform root)
        {
            var body = WorldGeometry.Body(root);
            for (int side = -1; side <= 1; side += 2)
                Box(body, new Vector3(side * 1.65f, 2.35f, 0), new Vector3(1.35f, 4.7f, 1.35f));
            Box(body, Vector3.up * 3.45f, new Vector3(3.8f, 1.05f, .94f));
        }

        public static void AttachCrystal(Transform root)
        {
            var crystal = WorldGeometry.Body(root).AddComponent<CapsuleCollider>();
            crystal.center = Vector3.up * .83f;
            crystal.radius = .63f;
            crystal.height = 1.85f;
        }

        // 英雄由 Update 在水平面移动。先处理原地建塔造成的重叠，再沿整段位移扫掠，
        // 触墙后只保留切向分量。跑动、击退和突进统一通过这里。
        public static Vector3 ResolveHeroPosition(CapsuleCollider hero, Vector3 desired, float bound = float.PositiveInfinity)
        {
            if (!hero) return desired;
            var t = hero.transform;
            Vector3 position = t.position;
            Vector3 step = desired - position;
            step.y = position.y = 0;
            Vector3 center = t.TransformVector(hero.center);
            float radius = hero.radius * Mathf.Max(t.lossyScale.x, t.lossyScale.z);
            Vector3 axis = Vector3.up * Mathf.Max(0, hero.height * t.lossyScale.y * .5f - radius);
            Vector3 lower = center - axis, upper = center + axis;

            for (int pass = 0; pass < 4; pass++)
            {
                int count = Physics.OverlapCapsuleNonAlloc(position + lower, position + upper, radius,
                    overlaps, WorldGeometry.SolidMask, QueryTriggerInteraction.Ignore);
                if (count == 0) break;
                bool moved = false;
                for (int i = 0; i < count; i++)
                {
                    var obstacle = overlaps[i];
                    overlaps[i] = null;
                    var other = obstacle.transform;
                    if (!Physics.ComputePenetration(hero, position, t.rotation, obstacle, other.position,
                        other.rotation, out var normal, out var depth)) continue;
                    normal.y = 0;
                    if (normal.sqrMagnitude < .0001f)
                    {
                        normal = Vector3.ProjectOnPlane(position - obstacle.bounds.center, Vector3.up);
                        if (normal.sqrMagnitude < .0001f) normal = Vector3.right;
                    }
                    position += normal.normalized * (depth + Skin);
                    position = Clamp(position, bound);
                    moved = true;
                }
                if (!moved) break;
            }

            for (int pass = 0; pass < 3 && step.sqrMagnitude > .0000001f; pass++)
            {
                float length = step.magnitude;
                Vector3 direction = step / length;
                if (!Physics.CapsuleCast(position + lower, position + upper, radius, direction, out var hit,
                        length + Skin, WorldGeometry.SolidMask, QueryTriggerInteraction.Ignore))
                    return Clamp(position + step, bound);

                float travel = Mathf.Max(0, hit.distance - Skin);
                position += direction * travel;
                var normal = hit.normal;
                normal.y = 0;
                if (normal.sqrMagnitude < .0001f) break;
                step = Vector3.ProjectOnPlane(step - direction * travel, normal.normalized);
                step = Clamp(position + step, bound) - position;
            }
            return Clamp(position, bound);
        }

        static Vector3 Clamp(Vector3 p, float bound) =>
            new Vector3(Mathf.Clamp(p.x, -bound, bound), 0, Mathf.Clamp(p.z, -bound, bound));
    }
}
