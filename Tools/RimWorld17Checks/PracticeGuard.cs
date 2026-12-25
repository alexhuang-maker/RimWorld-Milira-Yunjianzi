using System;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;
using HarmonyLib;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static void RepairWork(int warm)
        {
            for(int i=0;i<warm;i++)Find.TickManager.DoSingleTick();
            if(warm>0){mech.jobs.StopAll();pawn.jobs.StopAll();}
            if(warm==240)mech.drafter.Drafted=true;
            Move(mech,Cell(-1,0));Move(pawn,Cell(0,0));
            var w=mech.health.AddHediff(HediffDefOf.Cut,mech.RaceProps.body.corePart);
            w.Severity=20;
            var job=JobMaker.MakeJob(JobDefOf.RepairMech,mech);
            job.playerForced=true;
            pawn.jobs.StartJob(job,JobCondition.InterruptForced);
            int t0=Now;
            var id=job.loadID;
            int until=Now+10000;
            while(pawn.CurJob==job && pawn.CurJob?.loadID==id && Now<until)
            {
                Find.TickManager.DoSingleTick();
                int diff=Now-t0;
                if(diff==1||diff%300==0||diff==60||diff==120||diff==180)
                    Note("repair "+diff+" job "+pawn.CurJobDef+" "+pawn.jobs.curDriver?.CurToilIndex+" "+pawn.Position+" mech "+mech.CurJobDef+" "+mech.Position+" hp "+w.Severity+" speed "+pawn.GetStatValue(StatDefOf.MechRepairSpeed)+" hediffs "+string.Join(" ",mech.health.hediffSet.hediffs.OfType<Hediff_Injury>().Select(x=>x.Severity))+" gear "+string.Join(" ",mech.apparel.WornApparel.Select(x=>x.MaxHitPoints-x.HitPoints)));
            }
            Note("native repair 20 HP in "+(Now-t0)+" ticks; left="+w.Severity+" repairable="+MechRepairUtility.CanRepair(mech));
            Note("warm "+warm+" end job "+pawn.CurJobDef+" mech "+mech.CurJobDef);
            Check(!MechRepairUtility.CanRepair(mech) && Now-t0<6000,"live repair job after "+warm+" ticks");
        }

        static Pawn watch;
        static float counter;
        static void ObserveCounter(Thing __instance,DamageInfo dinfo)
        {
            if(__instance==watch && dinfo.Instigator==mech)counter=dinfo.Amount;
        }
        static void GuardChecks()
        {
            story.locked=true;story.nextRaid=Now;
            story.nodes.Add(new YunjianziNodeState{index=1,complete=true});
            story.nodes.Add(new YunjianziNodeState{index=2,complete=true});
            Check(story.RetreatWaves(38.4f,false)==4 && story.RetreatWaves(76.8f,false)==7 &&
                story.RetreatWaves(76.8f,true)==0 && story.RetreatWaves(128,true)==3,"wave timing and one-off respite");
            story.nextRaid=Now+30000;
            Check(story.RetreatWaves(12,false)==0 && story.RetreatWaves(12.1f,false)==1,"raid boundary excluded");
            c.RealmHediff.Severity=4;c.AddCultivation(7990,false);c.Energy=c.EnergyMax;c.Shield=c.ShieldMax;
            var comp=mech.TryGetComp<CompYunjianziShenji>();
            var attacker=PawnGenerator.GeneratePawn(PawnKindDef.Named("YJZ_Entity_Blade"),Faction.OfEntities);
            GenSpawn.Spawn(attacker,Cell(-10,5),map);
            var evil=attacker.TryGetComp<CompYunjianziEntity>();
            evil.residenceRaider=true;
            float TryHit(float amount)
            {
                var info=new DamageInfo(DamageDefOf.Cut,amount,.8f,-1,attacker);
                comp.PostPreApplyDamage(ref info,out bool gone);
                return gone?0:info.Amount;
            }
            Move(mech,Cell(-2,5));
            Check(TryHit(30)==30 && c.Shield==c.ShieldMax,"no coverage outside retreat");
            Move(pawn,platform.Position);
            var close=JobMaker.MakeJob(YJZDefOf.YJZ_Breakthrough,platform.Position,platform);
            close.playerForced=true;pawn.jobs.StartJob(close,JobCondition.InterruptForced);
            for(int i=0;i<12;i++){At(Now+1);pawn.jobs.curDriver.DriverTick();}
            Check(TryHit(30)==30,"unflagged retreat");
            Flags();
            Check(c.RetreatDefense(platform,platform.TryGetComp<CompYunjianziMeditationSeat>(),true).Contains("已有追兵"),"warn for enemies already here");
            evil.residenceRaider=false;
            Check(TryHit(30)==30,"no field or site reduction");evil.residenceRaider=true;
            Move(mech,Cell(-5,5));Check(TryHit(30)==30,"15 tiles outside banner radius");
            Move(mech,Cell(-4,5));Check(TryHit(30)==0 && c.Shield==1470,"14 tiles includes boundary");
            c.Shield=760;
            Check(TryHit(30)==20 && c.Shield==750 && TryHit(15)==15,"reserve half and pass excess damage");
            c.Shield=c.ShieldMax;Move(attacker,Cell(-3,5));
            // Armor can negate a real counter. Check the hit sent to TakeDamage before mitigation.
            watch=attacker;counter=0;
            var h=new Harmony("local.yjz.guard.countercheck");
            var target=AccessTools.Method(typeof(Thing),nameof(Thing.TakeDamage),new[]{typeof(DamageInfo)});
            h.Patch(target,prefix:new HarmonyMethod(typeof(PracticeRuntime),nameof(ObserveCounter)));
            float pass=TryHit(66);
            h.Unpatch(target,HarmonyPatchType.Prefix,h.Id);
            Note("counter "+counter+" shield "+c.Shield+" through "+pass);
            Check(pass==0 && c.Shield==1434 && counter==40,"close counter capped before armor");
            Perk(YunjianziSkills.ShenjiSummon);Perk(YunjianziSkills.ShenjiShield);
            float shield=comp.ShieldEnergy;
            Check(TryHit(30)==0 && c.Shield==1434 && comp.ShieldEnergy<shield,"mech deflector takes priority");
            Note("coverage verified");
        }
    }
}
