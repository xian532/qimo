using Game.Art;
using Game.Core;
using Game.Data;
using UnityEngine;
using Move = Game.Data.BossMove;

namespace Game.Gameplay
{
    public sealed partial class BossDuel
    {
        float ForgeLean => Winding ? (Skill == Move.Charge ? 24 : Skill == Move.Hammer ? -10 : -21)*WindPose +
            (Skill == Move.Charge ? 24 : Skill == Move.Hammer ? 19 : 34)*Release :
            ram > 0 ? 24 : CoreOpen ? 9 * Stagger + 25 * FollowThrough :
            parried ? 16 * Stagger - 29 * FollowThrough : (Skill == Move.Hammer ? 19 : 12) * FollowThrough;

        const float HalfLane = 1.12f;
        const float RamTime = .32f;
        float ram, travel;
        bool struck;
        TowerActor obstruction;
        Mesh lane, laneRim, arrows;
        Transform directionMark;
        Transform core;

        // 冲锋直道从脚下到停止点前缘。边框、内部填充和倒计时共用同一局部矩形。
        static Mesh Lane(bool outline)
        {
            var a = new Vector3(-1, 0, 0);
            var b = new Vector3(-1, 0, 1);
            var c = new Vector3(1, 0, 1);
            var d = new Vector3(1, 0, 0);
            var mesh = new Mesh { name = "Ram lane" };
            if (!outline)
            {
                mesh.vertices = new[] { a, b, c, d };
                mesh.triangles = new[] { 0,1,2, 0,2,3 };
            }
            else
            {
                mesh.vertices = new[] { a,b,c,d, new Vector3(-.93f,0,.017f),new Vector3(-.93f,0,.983f),
                    new Vector3(.93f,0,.983f),new Vector3(.93f,0,.017f) };
                mesh.triangles = new[] {0,1,5,0,5,4,1,2,6,1,6,5,2,3,7,2,7,6,3,0,4,3,4,7};
            }
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh DirectionArrows()
        {
            var points = new Vector3[18];
            var triangles = new int[36];
            for (int i = 0; i < 3; i++)
            {
                float z = .25f + i * .27f;
                int p = i * 6;
                points[p] = new Vector3(-.61f,0,z);
                points[p+1] = new Vector3(0,0,z+.086f);
                points[p+2] = new Vector3(.61f,0,z);
                for (int j = 0; j < 3; j++)
                    points[p+3+j] = points[p+j] - Vector3.forward*.038f;
                for (int j = 0; j < 2; j++)
                {
                    int k = i * 12 + j * 6;
                    int a = p + j;
                    triangles[k]=a; triangles[k+1]=a+1; triangles[k+2]=a+3;
                    triangles[k+3]=a+1; triangles[k+4]=a+4; triangles[k+5]=a+3;
                }
            }
            var mesh = new Mesh { name="Charge direction", vertices=points, triangles=triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        void PrepareLane()
        {
            if (lane) return;
            lane=Lane(false);
            laneRim=Lane(true);
            arrows=DirectionArrows();
        }

        void PrepareColossus(EnemySculpt model)
        {
            PrepareLane();
            if (!directionMark)
            {
                directionMark = Flash(root, arrows, countDodge, .046f);
                directionMark.gameObject.SetActive(false);
            }
            if (!model || (core && core.parent == model.Chest)) return;
            // 炉心的外环在破绽期亮起。它跟随胸口，背向玩家时也能看见标记。
            core = EmberForge.Root(model.Chest, "Open furnace", Vector3.zero);
            for (int side = -1; side <= 1; side += 2)
            {
                var arc = Flash(core, ring, gold, 0);
                arc.localPosition = new Vector3(0, .494f, side > 0 ? .566f : -.694f);
                arc.localScale = new Vector3(.333f, 1, .414f);
                for (int i=0; i<4; i++)
                {
                    float a=i*Mathf.PI*.5f;
                    var pin=EmberForge.Part(core,.385f*Mathf.Cos(a),.494f+.487f*Mathf.Sin(a),
                        arc.localPosition.z,.042f,.09f,0,EmberForge.Fire,4);
                    pin.GetComponent<MeshRenderer>().sharedMaterial=gold;
                    pin.localRotation=Quaternion.Euler(0,0,i*90+90);
                }
                arc.localRotation = Quaternion.Euler(side * 90,0,0);
            }
            core.gameObject.SetActive(false);
        }

        void PlanCharge(float distance)
        {
            travel = Mathf.Clamp(distance + 1, 2.3f, 5.9f);
            obstruction = null;
            if (Physics.SphereCast(center + Vector3.up * .93f, .82f, forward, out var hit,
                    travel, WorldGeometry.SolidMask, QueryTriggerInteraction.Ignore))
            {
                obstruction = hit.collider.GetComponentInParent<TowerActor>();
                travel = Mathf.Max(0, hit.distance - .035f);
            }
            float bound = GameEconomy.Waves ? GameEconomy.Waves.Level.GroundSize * .5f - .6f : 19;
            if (Mathf.Abs(forward.x) > .001f) travel = Mathf.Min(travel, (Mathf.Sign(forward.x)*bound-center.x)/forward.x);
            if (Mathf.Abs(forward.z) > .001f) travel = Mathf.Min(travel, (Mathf.Sign(forward.z)*bound-center.z)/forward.z);
            travel = Mathf.Max(0, travel);
        }

        // 判定跟随冲锋前缘，每次冲锋对英雄至多命中一次，冲出预警区仍可躲开。
        void AdvanceRam(HeroController hero, float dt)
        {
            float before = travel * (1 - ram/RamTime);
            ram = Mathf.Max(0, ram - dt);
            float step = travel * (1 - ram/RamTime);
            // 蓄力后也允许建塔。冲锋中若出现新障碍，只能缩短此次位移。
            if (step > before && Physics.SphereCast(center + Vector3.up*.93f + forward*before,
                    .82f, forward, out var hit, step-before+.035f, WorldGeometry.SolidMask, QueryTriggerInteraction.Ignore))
            {
                obstruction = hit.collider.GetComponentInParent<TowerActor>();
                step = before + Mathf.Max(0,hit.distance-.035f);
                ram = 0;
            }
            actor.transform.position = center + forward * step;
            if (!struck && hero && !hero.IsDead && Threatens(hero.transform.position))
            {
                float z = Vector3.Dot(hero.transform.position - center, forward);
                if (z >= before - .08f && z <= step + .85f)
                {
                    struck = true;
                    hero.TakeDamage(Power(hero,1.18f), actor.transform.position);
                }
            }
            if (ram > 0)
            {
                GameEvents.RaiseEnemyImpact(EnemyFlash.Ram,center,actor.transform.position,HalfLane,actor.transform);
                return;
            }
            if (obstruction && obstruction.IsAlive) obstruction.TakeDamage(Mathf.RoundToInt(actor.AttackPower));
            obstruction = null;
            recovery = .72f;
            cooldown = recovery + .58f;
            Burst(actor.transform.position, 1.45f);
        }

        Move NextColossus(float distance)
        {
            int index = sequence % 3;
            if (distance > 3.1f) return Move.Charge;
            if (Phase == 2) return index == 0 ? Move.Charge : index == 1 ? Move.Hammer : Move.Furnace;
            if (Phase == 3) return index == 0 ? Move.Furnace : index == 1 ? Move.Hammer : Move.Charge;
            return index == 0 ? Move.Hammer : index == 1 ? Move.Charge : Move.Furnace;
        }

        void StartColossus(float distance)
        {
            if (Skill == Move.Charge)
            {
                PlanCharge(distance);
                if (travel < .7f && distance <= 3.1f)
                {
                    Skill = Move.Hammer;
                    obstruction = null;
                }
            }
            bool ramAttack = Skill == Move.Charge;
            bool fist = Skill == Move.Hammer;
            radius = ramAttack ? travel + .85f : fist ? 3.35f : 4.1f;
            duration = (ramAttack ? 1.18f : fist ? .93f : 1.32f) * (Phase == 3 ? .84f : Phase == 2 ? .93f : 1);
            remaining = duration;
            FaceZone(center, forward, ramAttack ? lane : fist ? fan : circle, ramAttack ? laneRim : fist ? arc : ring,
                new Vector3(ramAttack ? HalfLane : radius, 1, radius));
        }
    }
}
