using System.Collections.Generic;
using Game.Art;
using Game.Core;
using Game.Data;
using UnityEngine;
using Move = Game.Data.BossMove;

namespace Game.Gameplay
{
    public sealed partial class BossDuel
    {
        const float WebRadius = 2.35f;
        Transform trap, silkWarning;
        Material silk;
        Mesh threads;
        Vector3 webCenter, jumpStart, landing;
        float webTime;
        int pouncesLeft, pounceIndex;
        public bool WebActive => webTime > 0;
        public bool ClutchBroken => Skill == Move.Hatch && recovery > 0 && interrupted;
        public bool InWeb(Vector3 point)
        {
            if (!WebActive || !actor || actor.IsDead || !actor.isActiveAndEnabled) return false;
            var delta = point-webCenter;
            return delta.x*delta.x + delta.z*delta.z <= WebRadius*WebRadius;
        }

        // 一张网只用一个网格。十二道经线和四圈蛛丝构成笼罩区域。
        static Mesh SilkNet()
        {
            var points = new List<Vector3>();
            var indices = new List<int>();
            void Line(Vector3 a, Vector3 b, float width)
            {
                var x = Vector3.Cross(Vector3.up,b-a).normalized * width;
                int start=points.Count;
                points.Add(a-x); points.Add(b-x); points.Add(b+x); points.Add(a+x);
                indices.Add(start); indices.Add(start+1); indices.Add(start+2);
                indices.Add(start); indices.Add(start+2); indices.Add(start+3);
            }
            for(int i=0;i<12;i++)
            {
                var a=Quaternion.Euler(0,30*i,0)*Vector3.forward;
                var b=Quaternion.Euler(0,30,0)*a;
                Line(a*.055f,a,.009f);
                for(int j=1;j<=4;j++)
                {
                    float r=.24f*j;
                    var mid=(a+b)*(.445f*r);
                    Line(a*r,mid,.007f);
                    Line(mid,b*r,.007f);
                }
            }
            var mesh=new Mesh { name="Rift silk" };
            mesh.SetVertices(points); mesh.SetTriangles(indices,0); mesh.RecalculateBounds();
            return mesh;
        }

        void PrepareMatriarch()
        {
            if (trap) return;
            silk=VisualBuilder.CreateUnlitMaterial(new Color32(247,139,255,224));
            threads=SilkNet();
            silkWarning=Flash(root,threads,silk,.02f);
            silkWarning.gameObject.SetActive(false);
            trap=EmberForge.Root(actor.transform,"Silk trap",Vector3.zero);
            Flash(trap,circle,VisualBuilder.CreateUnlitMaterial(new Color32(94,23,125,106)),0);
            Flash(trap,threads,silk,.012f);
            Flash(trap,ring,VisualBuilder.CreateUnlitMaterial(new Color32(221,109,246,224)),.021f);
            trap.localScale=new Vector3(WebRadius,1,WebRadius);
            trap.gameObject.SetActive(false);
        }

        void ClearBrood()
        {
            webTime=0;
            pouncesLeft=pounceIndex=0;
            if (trap) trap.gameObject.SetActive(false);
            if (silkWarning) silkWarning.gameObject.SetActive(false);
        }

        // 网落地后固定在施放时的位置，蛛后扑跳或转身不能拖动减速区。
        public void AfterMovement()
        {
            if (WebActive) trap.SetPositionAndRotation(webCenter+Vector3.up*.116f,Quaternion.identity);
        }

        bool HasEggs()
        {
            var all=EnemyRegistry.Active;
            for(int i=0;i<all.Count;i++)
                if(all[i] && all[i].Summoner==actor && all[i].Config.EnemyId==BossRoster.Egg)return true;
            return false;
        }

        void LayEggs()
        {
            if (!GameEconomy.Waves) return;
            var side = Vector3.Cross(Vector3.up,forward);
            for(int i=0;i<(Phase==1?1:2);i++)
            {
                var at=center+forward*2.24f+side*(i==0?1.78f:-1.78f);
                GameEconomy.Waves.Summon(actor,BossRoster.Egg,FreeGround(at,.55f));
            }
        }

        void HatchEggs()
        {
            var all=EnemyRegistry.Active;
            var side=Vector3.Cross(Vector3.up,forward);
            for(int i=all.Count-1;i>=0;i--)
            {
                var egg=all[i];
                if(!egg || egg.Summoner!=actor || egg.Config.EnemyId!=BossRoster.Egg)continue;
                var pos=egg.transform.position;
                GameEvents.RaiseEnemyImpact(EnemyFlash.Hatch,pos,forward,1.12f);
                egg.Dismiss();
                for(int k=-1;k<=1;k+=2)
                    GameEconomy.Waves.Summon(actor,BossRoster.Hatchling,FreeGround(pos+side*(.42f*k),.32f));
            }
        }

        float Leap => Winding && Skill==Move.Pounce ? Mathf.Clamp01((Progress-.51f)/.49f) : 0;
        float SpiderLean => Winding ? (Skill==Move.Pounce ? -14*Progress+26*Leap :
            Skill==Move.Web ? -16*Progress : 13*Progress) :
            parried || interrupted ? 18*Stagger-19*FollowThrough : 14*FollowThrough;

        public bool LeapStopped => Skill == Move.Pounce && recovery > 0 && interrupted;

        // 蓄力时玩家仍可建塔。起跳后遇到新障碍就取消这次命中和后续追扑，
        // 不能在塔后继续打出原落点的伤害，也不能把伤害圈推到未预警的位置。
        bool PositionLeap(float t)
        {
            var current=actor.transform.position;
            var next=Vector3.Lerp(jumpStart,landing,Mathf.SmoothStep(0,1,t));
            var step=next-current;
            if (step.sqrMagnitude>.000001f && Physics.SphereCast(current+Vector3.up*.78f,.68f,step.normalized,
                    out var hit,step.magnitude+.025f,WorldGeometry.SolidMask, QueryTriggerInteraction.Ignore))
            {
                float free=Mathf.Max(0,hit.distance-.025f);
                if (free+.002f < step.magnitude)
                {
                    actor.transform.position=current+step.normalized*free;
                    pouncesLeft=0;
                    InterruptChannel(.89f);
                    return false;
                }
            }
            actor.transform.position=next;
            root.position=center+Vector3.up*.134f;
            return true;
        }

        void StartBrood(HeroController hero,float distance)
        {
            if (Skill==Move.Hatch)
            {
                radius=3.26f;
                duration=Phase==3 ? 2.55f : 3.05f;
                LayEggs();
            }
            else if(Skill==Move.Web)
            {
                center=hero.transform.position; center.y=0;
                radius=WebRadius;
                duration=Phase==3 ? .92f : 1.12f;
            }
            else
            {
                jumpStart=actor.transform.position;
                float stride=Mathf.Clamp(distance-1.27f,0,5.3f);
                if (Physics.SphereCast(jumpStart+Vector3.up*.78f,.68f,forward,out var hit,stride,
                        WorldGeometry.SolidMask, QueryTriggerInteraction.Ignore))
                    stride=Mathf.Max(0,hit.distance-.025f);
                landing=jumpStart+forward*stride;
                center=landing+forward*Mathf.Min(1.27f,distance);
                radius=1.82f;
                duration=(pounceIndex==1?.96f:.79f)*(Phase==3?.91f:1);
            }
            remaining=duration;
            FaceZone(center,forward,circle,ring,new Vector3(radius,1,radius));
            if (Skill!=Move.Pounce) rim.sharedMaterial=silk;
            if (Skill==Move.Hatch) field.gameObject.SetActive(false);
        }

        bool NextBrood(HeroController hero,float sqrDistance)
        {
            if (sqrDistance>42.25f)
            {
                pouncesLeft=0;
                return false;
            }
            if (AllyPreparing()) return false;
            if (pouncesLeft==0)
            {
                int order=(sequence+++(Phase==2?2:Phase==3?1:0))%3;
                pounceIndex=0;
                if (order!=1)
                {
                    Begin(hero,order==0?Move.Web:Move.Hatch);
                    return true;
                }
                pouncesLeft=Phase==3?3:2;
            }
            pounceIndex++;
            pouncesLeft--;
            Begin(hero,Move.Pounce);
            return true;
        }

        bool ResolveBrood(HeroController hero)
        {
            if(Skill==Move.Web)
            {
                webTime=3.85f;
                webCenter=center;
                trap.gameObject.SetActive(true);
                GameEvents.RaiseEnemyImpact(EnemyFlash.Silk,center,forward,WebRadius,trap);
                AfterMovement();
                if(hero)hero.WebSource=this;
                recovery=.37f;
                cooldown=.79f;
                return true;
            }
            if(Skill==Move.Hatch)
            {
                HatchEggs();
                recovery=.68f;
                cooldown=1.45f;
                return true;
            }
            if (!PositionLeap(1)) return true;
            recovery=pouncesLeft>0?.36f:.62f;
            cooldown=pouncesLeft>0?.41f:1.31f;
            return false;
        }
    }
}
