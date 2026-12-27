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
        internal float BlinkAuditDamage(Thing target)=>BlinkStrikeDamage(target);
        internal int BlinkAuditWindow=>autoBlinkOpeningUntil;
        internal string BlinkAuditTip=>BlinkDescription+SwordRainDescription;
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

        static int tideSetAt, tideAttempts;
        static void CountReturningTide(Thing __instance,DamageInfo __0)
        {
            if (__instance is Pawn && __0.Instigator==pawn && __0.Def==WaterDefs.YJZ_TideImpact && __0.Amount==28f)
                tideAttempts++;
        }
        static bool BlinkSpecial(int id)
        {
            if(id==26)
            {
                WardRealm(4);c.AddCultivation(c.Missing,false);
                foreach(var node in new[]{YunjianziSkills.WindSign,YunjianziSkills.TraceWound,YunjianziSkills.WindOrder,
                        YunjianziSkills.Tread,YunjianziSkills.Wave})Perk(node);
                var foe=BlinkFoe(6,-12);
                c.Energy=c.EnergyMax;
                c.GiveWindOrder(foe);
                Check(c.UnderOrder(foe) && c.OrderDamage==6f,"wind opening");
                tideSetAt=Now;
                Move(pawn,Cell(2,-12));
                map.GetComponent<WaterMap>().LeaveUndertow(pawn,false);
                GameDataSaveLoader.SaveGame("PracticeUndertow");
                Reload(4027,"PracticeUndertow");return false;
            }
            if(id==27)
            {
                new Harmony("local.yjz.practice.undertow").Patch(AccessTools.Method(typeof(Thing),nameof(Thing.TakeDamage)),
                    prefix:new HarmonyMethod(typeof(PracticeRuntime),nameof(CountReturningTide)));
                var water=map.GetComponent<WaterMap>();
                At(tideSetAt+179);water.MapComponentTick();
                Check(tideAttempts==0 && c.OrderDamage==6f,"no early return across reload");
                At(tideSetAt+180);water.MapComponentTick();
                Check(tideAttempts==0 && c.OrderDamage==10f,"wind rises after three seconds");
                At(tideSetAt+270);water.MapComponentTick();water.MapComponentTick();
                Check(tideAttempts==1,"one returning hit after four and a half seconds");
                return true;
            }
            BlinkSetup(id>=23?4:id==19?3:2);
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
                    break;
                case 23:
                case 24:
                    Perk(YunjianziSkills.SwordShadowsI);
                    c.Energy=c.EnergyMax;
                    Check(c.AuditSwordFactors(.07f,.05f) && Mathf.Abs(c.MeleeEdge-20f)<.01f && Mathf.Abs(c.BlinkAuditDamage(e)-12.75f)<.01f,"golden core healthy opening");
                    Check(c.BlinkAuditTip.Contains("手动施展") && c.BlinkAuditTip.Contains("直击一敌"),"cast tooltips");
                    c.BlinkAuditArm();
                    for(int i=0;i<18 && c.BlinkAuditWindow==0;i++)Find.TickManager.DoSingleTick();
                    Check(c.BlinkAuditWindow==Now+120 && c.BlinkAuditTime<=Now,"open with shadows at range");
                    if(id==23)
                    {
                        c.BeginRainEcho();
                        Move(e,Cell(-7,-12));
                        for(int i=0;i<30;i++)Find.TickManager.DoSingleTick();
                        Check(c.BlinkAuditTime<=Now && swings==0,"echo holds automatic blink even in close quarters");
                        Check(c.BlinkAuditCast(e) && firstSwing==Now,"manual blink bypasses opening and echo");
                    }
                    else
                    {
                        Move(e,Cell(-7,-12));
                        for(int i=0;i<16 && c.BlinkAuditTime<=Now;i++)Find.TickManager.DoSingleTick();
                        Check(c.BlinkAuditTime>Now && firstSwing==Now,"closing foe bypasses opening");
                    }
                    c.AdvanceBlink(10000);
                    Check(c.BlinkAuditTime==Now+30 && c.BlinkAuditWindow<=Now,"cooldown refund keeps only normal 30-tick floor");
                    break;
                case 25:
                    var boss=PawnGenerator.GeneratePawn(PawnKindDef.Named("YJZ_Entity_"+YunjianziEntities.Ids[CompZhuxie.Roles[0]]),Faction.OfEntities);
                    GenSpawn.Spawn(boss,Cell(-8,12),map);
                    c.CheckSealCombinations(boss,Note);
                    break;
            }
            Reload(phase+1);return false;
        }
    }
}