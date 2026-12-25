using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static int savedRobe, savedCooldown;
        static CompCloudWardrobe foldedTest;
        static Pawn otherWearer;
        static void DeniedRobe(Pawn p,Apparel robe)
        {
            Check(!robe.PawnCanWear(p,true) && JobGiver_OptimizeApparel.ApparelScoreRaw(p,robe)<0,"outfit AI refuses "+p);
            Check(!EquipmentUtility.CanEquip(robe,p,out var reason) && reason==CompCloudWardrobe.InheritanceRequired,"manual wear reason "+p);
            var before=p.apparel.WornApparel.ToList();
            p.apparel.Wear(robe,true);
            Check(robe.Spawned && robe.Wearer==null && before.SequenceEqual(p.apparel.WornApparel),"direct wear preserves robe and clothing");
            Check(foldedTest.CompFloatMenuOptions(p).All(o=>o.Disabled),"no usable unfold option");
            foldedTest.Shape(4,p);
            Check(foldedTest.Available && foldedTest.Cut==0,"no direct unfolding");
        }

        static void BeforeRobeStudy()
        {
            Check(c.AwaitingInheritance && c.IsYunjianzi && !c.CanUseCloudRobe,"identified before inheritance");
            var robe=Place<Apparel>(YJZDefOf.YJZ_Apparel_YunjianRobe.defName,1,0);
            foldedTest=Place<Thing>(YJZDefOf.YJZ_Item_FoldedCloudRobe.defName,-1,0).TryGetComp<CompCloudWardrobe>();
            Check(foldedTest.CompGetGizmosExtra().Single().Disabled,"ground command locked");
            DeniedRobe(pawn,robe);
            var cloak=pawn.apparel.WornApparel.ToList();
            var wear=JobMaker.MakeJob(JobDefOf.Wear,robe);
            wear.playerForced=true;
            pawn.jobs.StartJob(wear,JobCondition.InterruptForced);
            for(int i=0;i<12 && pawn.CurJobDef==JobDefOf.Wear;i++)pawn.jobs.curDriver.DriverTick();
            Check(pawn.CurJobDef!=JobDefOf.Wear && robe.Spawned && cloak.Count>0 &&
                cloak.SequenceEqual(pawn.apparel.WornApparel),"queued wear stopped before undressing");
            otherWearer=map.mapPawns.FreeColonistsSpawned.First(p=>p!=pawn && !CompCloudWardrobe.CanWear(p));
            DeniedRobe(otherWearer,robe);
        }

        static bool RobeAccessAudit()
        {
            if(phase==0)
            {
                Setup(BeforeRobeStudy);
                var worn=c.WornRobe;
                Check(c.CanUseCloudRobe && worn!=null && worn.CanUse(pawn) && c.RobeEnergyRecoveryFactor==1.5f,
                    "reading the bound scroll enables wearing and recovery");
                var ground=(Apparel)map.listerThings.ThingsOfDef(YJZDefOf.YJZ_Apparel_YunjianRobe).Single();
                DeniedRobe(otherWearer,ground);
                Check(ground.PawnCanWear(pawn,true) && EquipmentUtility.CanEquip(ground,pawn) &&
                    foldedTest.CompFloatMenuOptions(pawn).Any(o=>!o.Disabled),"wear and unfolding available after study");
                foldedTest.Shape(4,pawn);
                Check(foldedTest.parent.Destroyed && map.listerThings.ThingsOfDef(ground.def)
                    .Any(t=>t.TryGetComp<CompCloudWardrobe>().Cut==4),"inheritor unfolds chosen style");
                Check(worn.Shift(pawn,5),"change form");
                savedRobe=worn.parent.thingIDNumber;
                savedCooldown=worn.ready;
                worn.focus=3456;worn.Active.xp=900;worn.Active.picks.Add((int)Stitch.Spring*4+1);
                Check(c.ThreadPower(Stitch.Spring)>0 && c.RobeEnergyRecoveryFactor>1.5f,"active stitch");
                GameDataSaveLoader.SaveGame("RobeAuthorized");
                Reload(1,"RobeAuthorized");return false;
            }
            Bind();
            if(phase==1)
            {
                var worn=c.WornRobe;
                Check(worn?.parent.thingIDNumber==savedRobe && worn.CanUse(pawn),"legitimate wearer kept robe on reload");
                // Reproduce an older save that already had the robe equipped before study.
                AccessTools.Field(c.GetType(),"boundScrollConsumed").SetValue(c,false);
                Check(!worn.CanUse(pawn) && c.WornRobe==null && c.ThreadPower(Stitch.Spring)==0 &&
                    c.RobeEnergyRecoveryFactor==1 && !worn.Pick(0) && !RobeOffering.Consume(pawn,worn,worn.Cut,ThingDefOf.Steel,1),
                    "no pre-inheritance perks, recovery or spending");
                GameDataSaveLoader.SaveGame("RobeBeforeStudy");
                Reload(2,"RobeBeforeStudy");return false;
            }
            var restored=map.listerThings.ThingsOfDef(YJZDefOf.YJZ_Apparel_YunjianRobe)
                .Single(t=>t.thingIDNumber==savedRobe).TryGetComp<CompCloudWardrobe>();
            Check(restored.Owner==null && restored.Cut==5 && restored.focus==3456 && restored.Active.xp==900 &&
                restored.Active.picks.Single()==(int)Stitch.Spring*4+1 && restored.ready==savedCooldown,
                "invalid legacy wearer released original robe, preserving progress and cooldown");
            return true;
        }
    }
}
