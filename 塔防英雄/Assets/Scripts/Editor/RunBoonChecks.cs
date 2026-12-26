using System;
using System.Collections.Generic;
using Game.Gameplay;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    public static class RunBoonChecks
    {
        static void Require(bool ok,string message)
        {
            if(!ok)throw new InvalidOperationException(message);
        }

        [MenuItem("EmberWatch/验证/局内强化与融合")]
        public static void Run()
        {
            var names=new HashSet<string>();
            var counts=new int[3,4];
            for(int i=0;i<RunBoons.Count;i++)
            {
                var card=BoonCatalog.Get(i);
                counts[card.School,(int)card.Quality]++;
                Require(names.Add(card.Name) && card.Value(1)>0 && card.Bonus(3).Length>0,"强化目录 "+i);
            }
            for(int s=0;s<3;s++)
                for(int q=0;q<4;q++)Require(counts[s,q]>0,"流派缺少品质");
            var run=new RunBoons(735);
            int[,] tiers=new int[2,4];
            var seen=new HashSet<int>();
            for(int i=0;i<10000;i++)
            {
                run.Reset();
                for(int wave=0;wave<5;wave++)
                {
                    Require(run.Draw() && !run.Draw() && run.Pick(-1)==-1 && run.Pending,"候选不应重抽或越界");
                    for(int s=0;s<3;s++)
                    {
                        int id=run.Offer(s);
                        var card=BoonCatalog.Get(id);
                        Require(card.School==s && run.Rank(id)<RunBoons.Cap,"流派或满级筛选");
                        tiers[wave<3?0:1,(int)card.Quality]++;
                        seen.Add(id);
                    }
                    int slot=i%3;
                    var expected=run.PreviewFusion(slot);
                    Require(run.Pick(slot)>=0 && run.Discovered==expected && run.Pick(slot)==-1,"重复选取");
                    Require(run.Picks==wave+1 && run.SchoolRank(slot)==run.Picks,"流派进度");
                }
            }
            Require(seen.Count==RunBoons.Count,"存在无法抽取的强化");
            var rates=new[,]{{55,28,13,4},{40,32,20,8}};
            for(int phase=0;phase<2;phase++)
                for(int q=0;q<4;q++)
                    Require(Math.Abs(tiers[phase,q]*100f/(phase==0?90000:60000)-rates[phase,q])<1f,"品质分布异常");
            void Pick(int school,Fusion expected=Fusion.None)
            {
                Require(run.Draw() && run.PreviewFusion(school)==expected,"融合预告");
                run.Pick(school);
                Require(run.Discovered==expected,"融合揭晓");
            }
            var pairs=new[]{Fusion.ThunderShell,Fusion.StormGuard,Fusion.ColdFire};
            for(int i=0;i<3;i++)
            {
                run.Reset();
                int j=(i+1)%3,k=(i+2)%3;
                Pick(i);Pick(j);Pick(k,Fusion.Triad);Pick(i);Pick(j,pairs[i]);
                Require(run.Active==(Fusion.Triad|pairs[i]),"复合流派");
                run.Reset();
                Pick(i);Pick(i);Pick(j);Pick(j,pairs[i]);Pick(i);
                Require(run.Active==pairs[i],"双派融合");
            }
            run.Reset();
            Require(!run.Pending && run.Picks==0 && run.Active==Fusion.None && run.Discovered==Fusion.None,"重开残留");
            // 无尽长局可以将所有流派升满。收尾时允许只剩 1 或 2 张有效牌。
            while(run.Draw())
            {
                var ids=new HashSet<int>();
                int slot=-1;
                for(int i=0;i<3;i++)
                {
                    int id=run.Offer(i);
                    if(id<0)continue;
                    Require(ids.Add(id) && run.Rank(id)<RunBoons.Cap,"候选重复或满级");
                    if(slot<0)slot=i;
                }
                Require(slot>=0 && run.Pick(slot)>=0,"无尽选卡无法完成");
            }
            Require(run.Picks==RunBoons.Count*RunBoons.Cap && !run.Pending,"未能抽完全部强化");
            var peak=WavePressure.Peak;
            Require(peak.Health==48 && peak.Attack==17 && peak.Speed==19 && peak.IntervalCut==12,"挑战强度");
            var late=WavePressure.Endless(10000,6,"L3");
            Require(late.Health>WavePressure.Endless(12,6,"L3").Health && late.Spacing(.5f)>0 && late.Speed<=40,"无尽成长");
            var progress=HeroProgress.Simulation();
            progress.RecordDefense("L1",DefenseMode.Endless,12);
            progress.RecordDefense("L1",DefenseMode.Endless,2);
            progress.RecordDefense("L2",DefenseMode.Challenge,6);
            Require(progress.BestEndless("L1")==12 && progress.BestEndless("L2")==0 &&
                progress.ChallengeWon("L2") && !progress.ChallengeWon("L1") && progress.BestStars("L2")==0,"模式纪录混用");
            Debug.Log($"[RunBoonChecks] PASS {seen.Count} 种强化，150000 张候选，4 种融合。传说出现次数 {tiers[0,3]} / 90000，{tiers[1,3]} / 60000");
        }
    }
}
