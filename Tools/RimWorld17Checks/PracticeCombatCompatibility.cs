using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        internal bool AnimationBlocksMovement(Pawn target)
        {
            float energy=Energy;
            int charge=swordRainCharges;
            var pos=Pawn.Position;
            if(CanBeginSwordRainJump || TryBlink(target,true))return false;
            TryAutoBlink();
            return Pawn.Position==pos && Energy==energy && charge==swordRainCharges;
        }
    }

    internal static partial class PracticeRuntime
    {
        static PawnHealthCounter combatHealthProbe;
        sealed class PawnHealthCounter
        {
            public Pawn_HealthTracker health;
            public int brainLosses, emptyParts;
        }

        // The unguarded control reaches the invalid second removal. Record the
        // request before vanilla creates a null-part hediff in the test game.
        static bool ProbeMissing(Pawn_HealthTracker __instance,HediffDef __0,BodyPartRecord __1)
        {
            if(combatHealthProbe?.health!=__instance || __0!=HediffDefOf.MissingBodyPart)return true;
            if(__1!=null){combatHealthProbe.brainLosses++;return true;}
            combatHealthProbe.emptyParts++;
            return false;
        }

        static void RunCombatChecks()
        {
            var h=new Harmony("local.yjz.practice.missing");
            var target=AccessTools.Method(typeof(Pawn_HealthTracker),nameof(Pawn_HealthTracker.AddHediff),
                new[]{typeof(HediffDef),typeof(BodyPartRecord),typeof(DamageInfo?),typeof(DamageWorker.DamageResult)});
            var probe=AccessTools.Method(typeof(PracticeRuntime),nameof(ProbeMissing));
            h.Patch(target,prefix:new HarmonyMethod(probe));
            try
            {
                var faction=Find.FactionManager.AllFactionsListForReading.First(f=>f.def.defName=="AncientsHostile" && f.HostileTo(Faction.OfPlayer));
                var laser=YJZDefOf.YJZ_Projectile_ShenjiLaser.projectile.damageDef;
                var chain=YJZDefOf.YJZ_Projectile_ShenjiChainLaser.projectile.damageDef;
                var protection=new HediffDef{defName="YJZ_Probe_Protected",label="protected",hediffClass=typeof(Hediff),preventsDeath=true};
                void Trial(ThingDef gun,DamageDef damage,bool protect,bool control,bool allowRoll)
                {
                    var p=PawnGenerator.GeneratePawn(PawnKindDef.Named("Tribal_Warrior"),faction);
                    var at=GenRadial.RadialCellsAround(pawn.Position,14f,true).First(q=>q.InBounds(map)&&q.Standable(map)&&q.GetFirstPawn(map)==null&&!q.Fogged(map)&&q.DistanceTo(pawn.Position)>5);
                    GenSpawn.Spawn(p,at,map);
                    if(protect)p.health.AddHediff(protection);
                    p.health.forceDowned=false;
                    p.health.overrideDeathOnDownedChance=allowRoll?1f:0f;
                    Check(p.health.hediffSet.GetBrain()!=null && Standing(p) && p.health.hediffSet.HasPreventsDeath==protect,"starting target");
                    var di=new DamageInfo(damage,4,.85f,-1,control?p:gun==null?pawn:mech,null,gun);
                    combatHealthProbe=new PawnHealthCounter{health=p.health};
                    p.health.AddHediff(HediffDefOf.Anesthetic,null,di);
                    var result=combatHealthProbe;
                    combatHealthProbe=null;
                    Note($"HEALTH {gun?.defName??"sword shadow"} {damage.defName} protected={protect} roll={allowRoll} missing={result.brainLosses} empty={result.emptyParts} down={p.Downed} dead={p.Dead}");
                    if(control)
                        Check(result.emptyParts==1 && result.brainLosses==1,"unrelated weapon still reaches vanilla double roll");
                    else if(!allowRoll)
                        Check(result.emptyParts==0 && result.brainLosses==0 && p.Downed && p.health.hediffSet.GetBrain()!=null,"normal down with brain preserved");
                    else if(!protect)
                        Check(result.emptyParts==0 && result.brainLosses==0 && p.Dead,"normal lethal roll");
                    else
                        Check(result.emptyParts==0 && result.brainLosses==1 && p.Downed && !p.Dead &&
                            p.health.hediffSet.GetBrain()==null && !p.health.forceDowned,"one valid removal and normal down");
                    if(p.Spawned)p.DeSpawn();
                }
                Trial(Def("Gun_AssaultRifle"),laser,true,true,true);
                Trial(YJZDefOf.YJZ_Weapon_Shenji_Gauss,laser,true,false,true);
                Trial(null,DamageDefOf.Cut,true,false,true);
                Trial(YJZDefOf.YJZ_Weapon_Shenji_Legendary,chain,true,false,true);
                Trial(YJZDefOf.YJZ_Weapon_Shenji_Legendary,laser,true,false,false);
                Trial(YJZDefOf.YJZ_Weapon_Shenji_Legendary,laser,false,false,true);

                pawn.drafter.Drafted=true;
                var enemy=PawnGenerator.GeneratePawn(PawnKindDef.Named("Tribal_Warrior"),faction);
                var cell=GenRadial.RadialCellsAround(pawn.Position,14f,true).First(q=>q.InBounds(map)&&q.Standable(map)&&q.GetFirstPawn(map)==null&&!q.Fogged(map)&&q.DistanceTo(pawn.Position)>5&&GenSight.LineOfSight(pawn.Position,q,map,true));
                GenSpawn.Spawn(enemy,cell,map);
                var enemies=new List<Pawn>{enemy};
                var old=pawn.jobs.curJob;
                try
                {
                    foreach(var name in new[]{"AM_InAnimation","AM_ChannelAnimation","AM_GrapplePawn"})
                    {
                        var jobDef=DefDatabase<JobDef>.GetNamedSilentFail(name)??new JobDef{defName=name,playerInterruptible=false};
                        var locked=new Job{def=jobDef};
                        pawn.jobs.curJob=locked;
                        var pos=pawn.Position;
                        WaterSurge.Push(pawn,enemy.Position,4);
                        MingshengGuardian.Pursue(pawn,enemy);
                        Check(pawn.Position==pos && pawn.CurJob==locked,"hold both participants during "+name);
                        Aim(pawn,enemies);
                        Check(pawn.CurJob==locked && c.AnimationBlocksMovement(enemy),"retarget and skills wait for "+name);
                    }
                }
                finally{pawn.jobs.curJob=old;}
                Check(c.BlinkAuditCast(enemy),"manual blink resumes after animation");
            }
            finally
            {
                combatHealthProbe=null;
                h.Unpatch(target,probe);
            }
        }
    }
}
