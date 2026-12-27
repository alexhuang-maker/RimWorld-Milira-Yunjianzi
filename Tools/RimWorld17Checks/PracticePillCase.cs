using System;
using System.IO;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using static Yunjianzi.AlchemyPillEffect;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static bool PillCaseAudit()
        {
            int Target(string id) => pawn.inventoryStock.GetDesiredCountForGroup(PillCase.Group(id));
            Thing Held(string id) => pawn.inventory.innerContainer.FirstOrDefault(t=>t.def==Def(id));
            void Carry(string id,int n)
            {
                var t=ThingMaker.MakeThing(Def(id));t.stackCount=n;
                Check(pawn.inventory.innerContainer.TryAdd(t),"carry "+id);
            }
            void TickJob(int n)
            {
                var job=pawn.CurJob;
                for(int i=0;i<n && pawn.CurJob==job;i++){At(Now+1);pawn.jobs.curDriver.DriverTick();}
            }
            if(phase==0)
            {
                Setup(()=>Check(!PillCase.CanOpen(pawn),"locked before study"));
                Check(PillCase.CanOpen(pawn) && Target(Guiyuan)==2 && Target(Xumai)==2 &&
                    PillCase.Kinds.Skip(2).All(id=>Target(id)==0),"only two default reserves");
                var supply=Place<Thing>(Guiyuan,2,1);supply.stackCount=6;supply.SetForbidden(false,false);
                var near=Place<Thing>(Lingqi,-3,1);near.stackCount=4;near.SetForbidden(false,false);
                var far=Place<Thing>(Lingqi,-6,1);far.stackCount=2;far.SetForbidden(true,false);
                Check(PillCase.Available(pawn,near.def)==(near,4),"forbidden ignored");
                far.SetForbidden(false,false);
                Check(PillCase.Available(pawn,near.def)==(near,6),"nearest reachable stack and sum");
                var refill=new JobGiver_TakeForInventoryStock().TryIssueJobPackage(pawn,default).Job;
                Check(refill?.def==JobDefOf.TakeCountToInventory && refill.targetA.Thing==supply && refill.count==2,
                    "vanilla auto refill for two");
                Carry(Guiyuan,2);Carry(Xumai,2);Carry(Zuowang,1);
                PillCase.SetTarget(pawn,Zuowang,1);
                Check(pawn.inventory.FirstUnloadableThing.Thing==null,"stock retained in inventory");
                c.Energy=1;
                Find.Selector.ClearSelection();Find.Selector.Select(pawn);
                Find.CameraDriver.SetRootPosAndSize(pawn.DrawPos,8);
                Messages.Clear();
                foreach(var w in Find.WindowStack.Windows.Where(w=>w.forcePause).ToList())Find.WindowStack.TryRemove(w,false);
                Find.WindowStack.Add(new PillCaseWindow(c));
                phase=1;frame=0;return false;
            }
            if(phase==1)
            {
                Check(Find.WindowStack.WindowOfType<PillCaseWindow>()!=null,"window open");
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"pill-case.png"));
                phase=2;frame=0;return false;
            }
            if(phase==2)
            {
                Find.WindowStack.WindowOfType<PillCaseWindow>().Close();
                pawn.drafter.Drafted=true;
                var ground=PillCase.Available(pawn,Def(Lingqi)).nearest;
                Check(!PillCase.Check(pawn,ground,false),"no fetch while drafted");
                var pos=pawn.Position;
                int washes=c.WornRobe.washes;
                var dose=Held(Guiyuan);
                Check(PillCase.Check(pawn,dose,true),"can use in place while drafted");
                PillCase.Use(pawn,dose,true);
                Check(pawn.CurJobDef==YJZDefOf.YJZ_UseCarriedPill,"carried pill order "+pawn.CurJob);
                TickJob(40);
                Check(dose.stackCount==2 && c.Energy==1,"no early consumption");
                c.Energy=c.EnergyMax;TickJob(65);
                Check(dose.stackCount==2 && !PillCase.Check(pawn,dose,true),"recovered before use keeps pill");
                c.Energy=1;
                PillCase.Use(pawn,dose,true);TickJob(100);
                Check(dose.stackCount==1 && Math.Abs(c.Energy-5)<.001f && pawn.Position==pos && pawn.Drafted,
                    "one dose in place energy="+c.Energy+" count="+dose.stackCount);
                Check(c.WornRobe.washes==washes,"recovery pill does not grant a wash");
                PillCase.SetTarget(pawn,Guiyuan,0);PillCase.SetTarget(pawn,Zuowang,4);
                PillCase.Use(pawn,Held(Zuowang),true);TickJob(30);
                Check(pawn.CurJobDef==YJZDefOf.YJZ_UseCarriedPill,"save mid dose");
                Save(3,"PillCase");return false;
            }
            Bind();
            Check(Target(Guiyuan)==0 && Target(Zuowang)==4 && Held(Guiyuan).stackCount==1,
                "stock targets including zero and held stack survive reload");
            Check(pawn.CurJobDef==YJZDefOf.YJZ_UseCarriedPill,"job survives reload");
            TickJob(80);
            Check(Held(Zuowang)==null && c.zuowangTicks>0,"last pill consumed after reload");
            Carry(Ningshen,1);
            c.WornRobe.washes=3;
            PillCase.Use(pawn,Held(Ningshen),true);
            var warning=Find.WindowStack.WindowOfType<Dialog_MessageBox>();
            Check(warning!=null && Held(Ningshen)!=null,"confirmation for partial robe benefit");
            warning.Close();
            c.WornRobe.washes=0;
            PillCase.Use(pawn,Held(Ningshen),true);TickJob(100);
            Check(c.WornRobe.washes==1 && Held(Ningshen)==null,"robe gains one wash");
            Carry(Daoyuan,1);
            Check(!PillCase.Check(pawn,Held(Daoyuan),true),"no reset before choosing a path");
            WardRealm(4);c.AddCultivation(c.Missing,false);Perk(YunjianziSkills.Prayer);
            PillCase.Use(pawn,Held(Daoyuan),true);
            warning=Find.WindowStack.WindowOfType<Dialog_MessageBox>();
            Check(warning!=null,"confirm before resetting dao");
            warning.Close();
            Check(c.HasDaoChoice && Held(Daoyuan)!=null && pawn.CurJobDef!=YJZDefOf.YJZ_UseCarriedPill,
                "cancel keeps dao and pill");
            WardRealm(5);
            pawn.drafter.Drafted=false;
            var fetch=PillCase.Available(pawn,Def(Lingqi)).nearest;
            PillCase.Use(pawn,fetch,false);
            Check(pawn.CurJobDef?.defName=="UseItem" && pawn.CurJob.targetA.Thing==fetch,"normal use job from ground");
            return true;
        }
    }
}
