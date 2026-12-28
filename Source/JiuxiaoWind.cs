using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziShenji
    {
        private bool CanCharge(int now) => ReadyForChip && !(wind?.Moving ?? false) &&
            now >= (wind?.ready ?? 0) && Pawn.equipment?.Primary?.def.IsMeleeWeapon == true &&
            Pawn.stances.curStance is not (Stance_Warmup or Stance_ShenjiThrow) &&
            Pawn.carryTracker?.CarriedThing == null && ActiveChip?.defName == WindChip;

        private Command_Target ChargeCommand()
        {
            var cmd = new Command_Target
            {
                defaultLabel = "踏云冲阵",
                defaultDesc = ActiveChip.description,
                icon = ActiveChip.uiIcon,
                targetingParams = new TargetingParameters
                {
                    canTargetLocations = true, canTargetPawns = true, canTargetBuildings = false,
                    validator = t => (!t.HasThing || t.Thing is Pawn) &&
                        Landing(t.Cell, t.Thing as Pawn).IsValid
                },
                action = t => TryCharge(t.Cell, t.Thing as Pawn),
                onUpdate = _ => { if (Pawn.Spawned) GenDraw.DrawRadiusRing(Pawn.Position, 12f); }
            };
            if (!CanCharge(GenTicks.TicksGame))
                cmd.Disable(wind?.ready > GenTicks.TicksGame ? Remaining(wind.ready - GenTicks.TicksGame) : "需持近战主武器且能行动。");
            return cmd;
        }

        private bool ClearRoute(IntVec3 cell) => cell.InBounds(Pawn.Map) && !cell.Fogged(Pawn.Map) &&
            GenSight.LineOfSight(Pawn.Position, cell, Pawn.Map, true, c => !c.Fogged(Pawn.Map) && !c.Impassable(Pawn.Map));

        private bool SafeStep(IntVec3 cell) => JumpUtility.ValidJumpTarget(Pawn, Pawn.Map, cell) &&
            cell.Standable(Pawn.Map) && cell.GetFirstPawn(Pawn.Map) == null &&
            !cell.GetThingList(Pawn.Map).Any(t => t is Fire or Building_Trap);

        private IntVec3 Landing(IntVec3 cell, Pawn target)
        {
            if (!Pawn.Spawned || !cell.IsValid || !cell.InBounds(Pawn.Map) ||
                Pawn.Position.DistanceToSquared(cell) is < 16 or > 144 || !ClearRoute(cell))
                return IntVec3.Invalid;
            if (target == null) return SafeStep(cell) ? cell : IntVec3.Invalid;
            if (!HostileUnit(target) || target.Position != cell) return IntVec3.Invalid;
            foreach (var at in GenAdj.CellsAdjacent8Way(target).OrderBy(c => c.DistanceToSquared(Pawn.Position)))
                if (at.DistanceToSquared(Pawn.Position) < cell.DistanceToSquared(Pawn.Position) &&
                    ClearRoute(at) && SafeStep(at) && Clear(at, cell)) return at;
            return IntVec3.Invalid;
        }

        internal bool TryCharge(IntVec3 cell, Pawn target = null)
        {
            int now = GenTicks.TicksGame;
            if (!CanCharge(now)) return false;
            var landing = Landing(cell, target);
            if (!landing.IsValid) return false;
            wind ??= new WindFormation();
            wind.ready = now + 720;
            wind.hits = 0;
            wind.destination = landing;
            wind.targetId = target?.thingIDNumber ?? 0;
            Pawn.rotationTracker.FaceCell(cell);
            Trace(SkyFx.Dash, Pawn.DrawPos, landing.ToVector3Shifted(), 17);
            AdvanceCharge(now);
            return true;
        }

        // Keep the pawn spawned with its original stance, cooldown and attack
        // order. Revalidate every step in case a door shuts or an ally moves.
        private void AdvanceCharge(int now)
        {
            var end = wind.destination;
            if (!ReadyForChip || !ClearRoute(end) || !SafeStep(end) ||
                Pawn.equipment?.Primary?.def.IsMeleeWeapon != true)
            {
                wind.destination = IntVec3.Invalid;
                return;
            }
            var start = Pawn.Position;
            int dx = end.x - start.x, dz = end.z - start.z;
            int distance = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz));
            for (int i = 1; i <= distance; i++)
            {
                var step = start + new IntVec3(Mathf.RoundToInt(dx*i/(float)distance), 0, Mathf.RoundToInt(dz*i/(float)distance));
                if (!ClearRoute(step)) { wind.destination = IntVec3.Invalid; return; }
                if (!SafeStep(step)) continue;
                Pawn.Position = step;
                Pawn.Notify_Teleported(false, true);
                break;
            }
            if (Pawn.Position != end) return;
            wind.destination = IntVec3.Invalid;
            Trace(SkyFx.Shock, Pawn.DrawPos, Pawn.DrawPos, 24);
            RestoreWaterShield(ShieldMax * .12f);
            foreach (var enemy in Enemies(end, 2.5f))
            {
                if (!Clear(end, enemy.Position) || !CanInterrupt(enemy)) continue;
                InterruptAim(enemy);
                enemy.stances.stunner.StunFor(enemy.thingIDNumber == wind.targetId ? 90 : 48, Pawn, false, false);
            }
            OpenGate(now);
        }

        private void TickWind(int now)
        {
            if (wind != null)
            {
                if (wind.gateEnd > now && now % 10 == 0) PulseGate();
                if (wind.Moving) { AdvanceCharge(now); return; }
                if (now < wind.ready) return;
                wind.hits = 0;
            }
            if (!Pawn.IsHashIntervalTick(3) || !CanCharge(now)) return;
            // The opening spear starts after TickRelics in CompTick. Wait for
            // its release and its throw stance before closing the distance.
            if (HasSpearChargeOrder(Pawn) && spearLastJob != Pawn.CurJob.loadID && now >= spearReadyAt) return;
            var target = Focus(Pawn);
            if (HostileUnit(target))
            {
                TryCharge(target.Position, target);
                return;
            }
            if (!Fighting(now) || (!Pawn.Drafted && Pawn.CurJobDef != JobDefOf.Wait_Combat)) return;
            foreach (var enemy in Enemies(Pawn.Position, 12f))
            {
                if (enemy.Position.DistanceToSquared(Pawn.Position) < 16) break;
                if (TryCharge(enemy.Position, enemy)) break;
            }
        }
    }
}
