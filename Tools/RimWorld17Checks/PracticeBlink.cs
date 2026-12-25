using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
using UnityEngine;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        internal int BlinkAuditTime=>blinkReadyTick;
        internal void BlinkAuditArm()=>autoBlink=true;
        internal bool BlinkAuditCast(Thing target)=>TryBlink(target,true);
    }

    internal static partial class PracticeRuntime
    {
        static int firstSwing,swings;
        static Thing swungAt;
        static void TraceSwing(Verb_MeleeAttack __instance)
        {
            if(__instance.CasterPawn!=pawn)return;
            if(++swings==1){firstSwing=Now;swungAt=__instance.CurrentTarget.Thing;}
        }
        static Pawn BlinkFoe(int x,int z)
        {
            var foe=PawnGenerator.GeneratePawn(PawnKindDef.Named("YJZ_Entity_Breaker"),Faction.OfEntities);
            GenSpawn.Spawn(foe,Cell(x,z),map);
            if(phase!=4022)foe.stances.stunner.StunFor(600,pawn);
            return foe;
        }
        static void BlinkSetup(int r=2)
        {
            mech.DeSpawn();
            WardRealm(r);c.AddCultivation(c.Missing,false);
            Perk(YunjianziSkills.SummonZhuxie);Perk(YunjianziSkills.BlinkStrike);
            pawn.equipment.DestroyAllEquipment();
            pawn.equipment.AddEquipment(ShareGear("YJZ_Weapon_Zhuxie"));
            pawn.drafter.Drafted=true;
            Move(pawn,Cell(-12,-12));
            for(int n=0;n<10;n++)Find.TickManager.DoSingleTick();
            c.Energy=c.EnergyMax;c.Shield=c.ShieldMax;
            swings=0;firstSwing=-1;swungAt=null;
        }
        static bool BlinkAudit()
        {
            int id=phase-4000;
            if(id==0)new Harmony("local.yjz.practice.blink").Patch(
                AccessTools.Method(typeof(Verb_MeleeAttack),"TryCastShot"),
                prefix:new HarmonyMethod(typeof(PracticeRuntime),nameof(TraceSwing)));
            if(id>=16)return BlinkSpecial(id);
            BlinkSetup();
            var enemy=BlinkFoe(6,-12);
            int style=id/4;
            if(style==1)Aim(pawn,new System.Collections.Generic.List<Pawn>{enemy});
            if(style==2)
            {
                var order=JobMaker.MakeJob(JobDefOf.Goto,Cell(15,-12));order.playerForced=true;
                pawn.jobs.StartJob(order,JobCondition.InterruptForced);
            }
            if(style==3 && id==15)pawn.stances.SetStance(new Stance_Cooldown(40,enemy,pawn.meleeVerbs.TryGetMeleeVerb(enemy)));
            Rand.PushState(34201+id);
            try
            {
                if(style==3)Check(c.BlinkAuditCast(enemy),"manual cast");
                else
                {
                    c.BlinkAuditArm();
                    for(int i=0;i<20 && c.BlinkAuditTime<=Now;i++)Find.TickManager.DoSingleTick();
                    Check(c.BlinkAuditTime>Now,"automatic cast");
                }
                int at=Now;
                var dx=pawn.Position-Cell(6,-12);
                bool touch=Standing(enemy) && pawn.CanReachImmediate(enemy,PathEndMode.Touch);
                bool reset=pawn.pather.nextCell==pawn.Position;
                string job=pawn.CurJobDef?.defName;
                int busy=(pawn.stances.curStance as Stance_Busy)?.ticksLeft??0;
                for(int i=0;i<150 && swings==0 && Standing(enemy);i++)Find.TickManager.DoSingleTick();
                int delay=firstSwing<0?-1:firstSwing-at;
                Note($"BLINK id={id} style={style} offset={dx.x},{dx.z} touch={touch} reset={reset} job={job}->{pawn.CurJobDef} busy={busy} delay={delay} strikes={swings} alive={Standing(enemy)} moved={pawn.pather.Moving}");
                if(!GenCommandLine.CommandLineArgPassed("YJZBlinkBefore"))
                {
                    Check(touch && reset && swungAt==enemy && swings==1,"reachable, one ordinary melee swing");
                    Check(id==15?delay>=39 && delay<=45:delay>=0 && delay<=4,"respect existing melee recovery; no extra pause");
                    Check(c.BlinkAuditTime>Now,"blink cooldown kept");
                }
            }
            finally{Rand.PopState();}
            if(id==15 && GenCommandLine.CommandLineArgPassed("YJZBlinkBefore"))return true;
            Reload(phase+1);return false;
        }
        static Pawn forcedKill;
        static void FinishFirstFoe(Thing __instance,DamageInfo dinfo)
        {
            // Force just the killing blow branch in a controlled fixture. All
            // follow-up decisions and weapon swings still go through gameplay.
            if(forcedKill==null || __instance!=forcedKill || dinfo.Instigator!=pawn)return;
            var victim=forcedKill;forcedKill=null;
            if(!victim.Dead)victim.Kill(dinfo);
        }

        static bool BlinkSpecial(int id)
        {
            BlinkSetup(id==19?3:2);
            var e=BlinkFoe(6,-12);
            switch(id)
            {
                case 16:
                    Place<Building>("Wall",7,-12,ThingDefOf.Steel);
                    Check(c.BlinkAuditCast(e) && pawn.Position!=Cell(7,-12) && pawn.CanReachImmediate(e,PathEndMode.Touch) &&
                        swungAt==e && firstSwing==Now,"blocked rear redirects into melee range");
                    break;
                case 17:
                    foreach(var v in GenAdj.AdjacentCells)Place<Building>("Wall",6+v.x,-12+v.z,ThingDefOf.Steel);
                    var start=pawn.Position;
                    float spirit=c.Energy;
                    Check(!c.BlinkAuditCast(e) && pawn.Position==start && c.BlinkAuditTime<=Now &&
                        c.Energy==spirit && swings==0,"no safe tile, no blink cost");
                    var accessible=BlinkFoe(8,-7);
                    c.BlinkAuditArm();
                    for(int i=0;i<20 && swings==0;i++)Find.TickManager.DoSingleTick();
                    Check(swings==1 && swungAt==accessible,"skip sealed enemy and engage available target");
                    break;
                case 18:
                case 19:
                    if(id==18)new Harmony("local.yjz.practice.blink.kill").Patch(AccessTools.Method(typeof(Thing),"TakeDamage"),
                        postfix:new HarmonyMethod(typeof(PracticeRuntime),nameof(FinishFirstFoe)));
                    else Perk(YunjianziSkills.BlinkChain);
                    var second=id==18?BlinkFoe(7,-11):BlinkFoe(16,-12);
                    forcedKill=e;c.Energy=c.EnergyMax;
                    Check(c.BlinkAuditCast(e) && e.Dead && forcedKill==null,"first strike kills target");
                    Note($"END chain={id==19} swings={swings} second={swungAt==second} at={pawn.Position} secondAlive={Standing(second)}");
                    Check(firstSwing==Now && swings==1 && swungAt==second,id==18?"switch to adjacent enemy":"one swing at the very end of the chain");
                    break;
                case 20:
                    var goal=Cell(15,-12);
                    var order=JobMaker.MakeJob(JobDefOf.Goto,goal);order.playerForced=true;
                    pawn.jobs.StartJob(order,JobCondition.InterruptForced);
                    for(int i=0;i<6;i++)Find.TickManager.DoSingleTick();
                    Check(pawn.pather.Moving && c.BlinkAuditCast(e) && pawn.CurJob==order && swings==1,"keep existing move order");
                    for(int i=0;i<275 && pawn.Position!=goal;i++)Find.TickManager.DoSingleTick();
                    Note($"MOVE goal={goal} at={pawn.Position} job={pawn.CurJobDef} moving={pawn.pather.Moving}");
                    Check(pawn.Position==goal,"move completes after swing");
                    break;
                case 21:
                    var idle=BlinkFoe(7,-11);
                    Check(c.BlinkAuditCast(e) && swungAt==e && swings==1 && pawn.stances.curStance is Stance_Cooldown,"original target gets first swing");
                    for(int i=0;i<20;i++)Find.TickManager.DoSingleTick();
                    Check(swings==1 && idle.Spawned,"no free second swing");
                    for(int i=0;i<140 && swings<2;i++)Find.TickManager.DoSingleTick();
                    Note($"NEXT secondSwingAfter={Now-firstSwing} ticks");
                    Check(swings==2,"continue attacking at normal weapon cadence");
                    break;
                case 22:
                    var pursue=JobMaker.MakeJob(JobDefOf.AttackMelee,pawn);
                    e.jobs.StartJob(pursue,JobCondition.InterruptForced);
                    for(int i=0;i<20;i++)Find.TickManager.DoSingleTick();
                    Check(e.pather.Moving || e.Position!=Cell(6,-12),"live attacker closes in");
                    c.BlinkAuditArm();
                    for(int i=0;i<20 && c.BlinkAuditTime<=Now;i++)Find.TickManager.DoSingleTick();
                    Check(c.BlinkAuditTime>Now && firstSwing==Now && swungAt==e && swings==1,"immediate opening against moving enemy");
                    return true;
            }
            Reload(phase+1);return false;
        }
    }
}