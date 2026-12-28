using System;
using System.Linq;
using HarmonyLib;
using MilianModification;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal sealed class CommandWard : IExposable
    {
        internal int encounterEnd, refill, dispatch, litUntil, barrierEnd;
        internal bool lit;

        public void ExposeData()
        {
            Scribe_Values.Look(ref encounterEnd, "encounterEnd");
            Scribe_Values.Look(ref refill, "refill");
            Scribe_Values.Look(ref dispatch, "dispatch");
            Scribe_Values.Look(ref litUntil, "litUntil");
            Scribe_Values.Look(ref barrierEnd, "barrierEnd");
            Scribe_Values.Look(ref lit, "lit");
        }
    }

    public sealed partial class JiuxiaoField
    {
        // All casters share the victim's lockout, including after a load.
        internal bool Protected(Pawn p, int now) =>
            disruption.TryGetValue(p.thingIDNumber, out var until) && now < until;
        internal void RecordDisruption(Pawn p, int now) => disruption[p.thingIDNumber] = now + 600;
    }

    public sealed partial class CompYunjianziShenji
    {
        internal bool HasCommander => Pawn.kindDef == YJZDefOf.YJZ_Shenji_Tianjiang && Pawn.Spawned &&
            !Pawn.Downed && !Pawn.Dead && ownerThingId >= 0 &&
            Pawn.health.hediffSet.HasHediff(YJZDefOf.YJZ_Hediff_CloudCommandChip) &&
            Pawn.TryGetComp<CompModification>()?.componentSlotInstalled.TryGetValue(ComponentSlot.Head, out var chip) == true &&
            chip == YJZDefOf.YJZ_MilianFitting_CloudCommandChip;

        private CommandWard Ward => ward ??= new CommandWard();

        internal void CommandTick(int now, JiuxiaoField field)
        {
            if (!field.units.Any(u => Comrade(u) && u.Fighting(now))) return;
            bool available = ReadyForChip;
            bool opening = Ward.encounterEnd <= now;
            if (opening && !available) return;
            if (opening)
            {
                ward.refill = now + 360;
                ward.dispatch = now + 360;
            }
            ward.encounterEnd = now + DisengageTicks;
            CompYunjianziShenji missing = null;
            float lowest = float.MaxValue;
            foreach (var unit in field.units)
            {
                if (!Comrade(unit)) continue;
                var lamp = unit.Ward;
                if (lamp.litUntil <= now) lamp.lit = available && opening;
                lamp.litUntil = ward.encounterEnd;
                if (lamp.lit || now < ward.refill || !available || unit.ShieldMax <= 0f) continue;
                float ratio = unit.shield / unit.ShieldMax;
                if (ratio < lowest || (ratio == lowest && unit.Pawn.thingIDNumber < missing.Pawn.thingIDNumber))
                {
                    lowest = ratio;
                    missing = unit;
                }
            }
            if (!available) return;
            if (now >= ward.refill)
            {
                ward.refill = now + 360;
                if (missing != null) missing.ward.lit = true;
            }
            if (now >= ward.dispatch)
            {
                ward.dispatch = now + 360;
                Disrupt(field, now);
            }
        }

        internal bool ProtectShield(DamageInfo hit, int now, float cost, bool melee)
        {
            if (!Pawn.Spawned || Pawn.Downed || hit.Def == DamageDefOf.EMP) return false;
            if (ward != null && now < ward.barrierEnd && !melee && !hit.Def.isExplosive &&
                (hit.Def.isRanged || hit.Weapon?.IsRangedWeapon == true))
            {
                Field.Emit(SkyFx.Lamp, Pawn.DrawPos, Pawn.DrawPos, 14, carrier: Pawn);
                return true;
            }
            if (cost < shield) return false;
            // The first hit can precede the next ten-tick formation update.
            if (hit.Instigator?.HostileTo(Pawn) == true && (ward == null || now >= ward.litUntil))
            {
                sanyuanCombatTick = now;
                foreach (var unit in Field.units)
                    if (Comrade(unit) && unit.HasCommander && unit.ReadyForChip)
                    {
                        unit.CommandTick(now, Field);
                        break;
                    }
            }
            bool lit = ward != null && ward.lit && now < ward.litUntil;
            bool rebuild = HasCommander && now >= cloudCommandBurstReadyTick;
            if (!lit && !rebuild) return false;
            if (lit)
            {
                ward.lit = false;
                ward.barrierEnd = now + 120;
            }
            shield = ShieldMax * (rebuild ? 1f : .4f);
            shieldBrokenUntil = 0;
            Field.Emit(SkyFx.Bell, Pawn.DrawPos, Pawn.DrawPos, 42, carrier: Pawn);
            if (rebuild)
            {
                cloudCommandBurstReadyTick = now + GenDate.TicksPerDay;
                Trace(SkyFx.Rebuild, Pawn.DrawPos, Pawn.DrawPos, 35);
                foreach (var enemy in Enemies(Pawn.Position, 5f))
                    if (Clear(Pawn.Position, enemy.Position)) Repel(enemy, Pawn.Position, 4);
            }
            return true;
        }

        private static readonly Func<StunHandler,DamageDef,bool> CanStun =
            AccessTools.MethodDelegate<Func<StunHandler,DamageDef,bool>>(AccessTools.Method(typeof(StunHandler), "CanBeStunnedByDamage"));
        private static readonly AccessTools.FieldRef<Building_TurretGun,int> TurretAim =
            AccessTools.FieldRefAccess<Building_TurretGun,int>("burstWarmupTicksLeft");
        private static readonly Action<Building_TurretGun> CancelTurretAim =
            AccessTools.MethodDelegate<Action<Building_TurretGun>>(AccessTools.Method(typeof(Building_TurretGun), "ResetCurrentTarget"));

        private static bool CanInterrupt(Pawn p) => !PairedMelee.Active(p) &&
            p.stances?.stunner is { } stunner && CanStun(stunner, DamageDefOf.Stun);

        private static Building_TurretGun AimingTurret(Pawn p) =>
            p.CurJob?.targetA.Thing is Building_TurretGun gun && gun.TryGetComp<CompMannable>()?.ManningPawn == p &&
            TurretAim(gun) > 0 ? gun : null;

        private static void InterruptAim(Pawn enemy)
        {
            if (AimingTurret(enemy) is { } gun) CancelTurretAim(gun);
            enemy.stances.CancelBusyStanceSoft();
        }

        private void Disrupt(JiuxiaoField field, int now)
        {
            // Score a snapshot before moving or damaging any target.
            var team = field.units.Where(Comrade).Select(u => u.Pawn).ToArray();
            var targets = Enemies(Pawn.Position, 35f)
                .Where(p => !field.Protected(p, now) && !p.stances.stunner.Stunned && CanInterrupt(p))
                .Select(p =>
                {
                    bool near = team.Any(a => a.equipment?.Primary?.def.IsRangedWeapon == true &&
                        p.Position.InHorDistOf(a.Position, 4f));
                    var aim = p.stances.curStance as Stance_Warmup;
                    bool mortar = AimingTurret(p) != null;
                    float power = p.kindDef.combatPower + (aim?.verb?.verbProps?.warmupTime ?? 0f) * 100f;
                    return new { foe = p, priority = mortar ? 4 : aim != null ? 3 : near ? 2 : 1, power };
                })
                .OrderByDescending(t => t.priority).ThenByDescending(t => t.power).Take(2).ToArray();
            foreach (var t in targets)
            {
                var enemy = t.foe;
                if (!HostileUnit(enemy)) continue;
                field.RecordDisruption(enemy, now);
                InterruptAim(enemy);
                TimedStatus(enemy, YJZDefOf.YJZ_Hediff_CloudDisrupt, 240);
                field.Emit(SkyFx.Bell, enemy.DrawPos, enemy.DrawPos, 30, carrier: enemy);
                Trace(SkyFx.TwinBlade, Pawn.DrawPos, enemy.DrawPos, 20);
                var ally = GenRadial.RadialDistinctThingsAround(enemy.Position, Pawn.Map, 4f, true)
                    .OfType<Pawn>().Where(p => !p.Dead && p.Faction == Pawn.Faction && Clear(p.Position, enemy.Position))
                    .OrderBy(p => p.Position.DistanceToSquared(enemy.Position)).FirstOrDefault();
                if (ally == null) continue;
                Repel(enemy, ally.Position, 2);
                JiuxiaoImpact.Apply(enemy, new DamageInfo(DamageDefOf.Psychic, 12f, 0f, -1, Pawn));
            }
        }

        private static void Repel(Pawn enemy, IntVec3 origin, int distance)
        {
            if (PairedMelee.Active(enemy) || enemy.Downed) return;
            var map = enemy.Map;
            var start = enemy.Position;
            var dir = (start-origin).ToVector3().normalized;
            if (dir.sqrMagnitude < .01f) dir = Vector3.forward;
            var end = start;
            for (int step = 1; step <= distance; step++)
            {
                var at = start + new IntVec3(Mathf.RoundToInt(dir.x*step), 0, Mathf.RoundToInt(dir.z*step));
                if (!JumpUtility.ValidJumpTarget(enemy, map, at) || !at.Standable(map) ||
                    at.GetFirstPawn(map) != null || !GenSight.LineOfSight(start, at, map, true)) break;
                end = at;
            }
            if (end == start) return;
            Vector3 from = enemy.DrawPos;
            enemy.Position = end;
            enemy.Notify_Teleported(false, true);
            YunjianziCombatEffects.ShowKnockback(from, enemy.DrawPos, map);
        }

        private string CommandStatus()
        {
            if (!HasCommander) return "";
            int now = GenTicks.TicksGame;
            return $"九宫护灯　{Remaining(cloudCommandBurstReadyTick-now)}　慑魂扰阵　{Remaining((ward?.dispatch ?? 0)-now)}\n";
        }
    }

    // Both combat stats have nonlinear postProcessCurves. Multiplying their
    // raw values in the HediffStage can even improve a negative raw stat.
    [HarmonyPatch(typeof(StatWorker), nameof(StatWorker.FinalizeValue))]
    internal static class CloudDisruptAccuracy
    {
        internal static float Factor(StatRequest req, StatDef stat)
        {
            if ((stat != StatDefOf.ShootingAccuracyPawn && stat != StatDefOf.MeleeHitChance) ||
                req.Thing is not Pawn p || p.health?.hediffSet.HasHediff(YJZDefOf.YJZ_Hediff_CloudDisrupt) != true) return 1f;
            return stat == StatDefOf.ShootingAccuracyPawn ? .6f : .75f;
        }
        private static void Postfix(StatRequest req, ref float val, bool applyPostProcess, StatDef ___stat)
        {
            if (applyPostProcess) val *= Factor(req, ___stat);
        }
    }

    [HarmonyPatch(typeof(StatWorker), nameof(StatWorker.GetExplanationFinalizePart))]
    internal static class CloudDisruptExplanation
    {
        private static void Postfix(StatRequest req, StatDef ___stat, ref string __result)
        {
            float factor = CloudDisruptAccuracy.Factor(req, ___stat);
            if (factor != 1f) __result = $"{YJZDefOf.YJZ_Hediff_CloudDisrupt.label} ×{factor.ToStringPercent()}\n" + __result;
        }
    }
}
