using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        // The cooldown belongs to the caller, so swapping artifacts cannot reset it.
        internal int rallyReady;
        private const int RallyPrice = 4, RallyCooldown = 30;
        private const float RallyRadius = 5f;
        private string RallyBlock(CompSanyuan instrument)
        {
            if (instrument?.Active != true || instrument != Sanyuan || !CanDirect || Pawn.stances.stunner.Stunned)
                return "需要清醒且能行动的云间子，闭关时不可集结。";
            if (Pawn.Map.GetComponent<MapComponent_SanyuanGates>().Opening(Pawn)) return "三垣星阵正在接引神机。";
            if (rallyReady > GenTicks.TicksGame)
                return $"集结冷却还剩 {(rallyReady-GenTicks.TicksGame)/60f:0.0} 秒。";
            float price = SpiritPrice(RallyPrice);
            return Energy + .001f < price ? $"灵力不足，需要 {price:0} 点。" : null;
        }

        internal Command_Action RallyCommand(CompSanyuan instrument)
        {
            var cmd = new Command_Action
            {
                defaultLabel = "三垣集结" + (instrument.CoverTicks > 0 ? $" · 护道 {instrument.CoverTicks/60f:0.0}" : ""),
                defaultDesc = "悬停预览身旁五格内的落点。点击后每机一阵，0.2 秒后隔墙接引本图可调度的契属神机。落地时玉星随行，悬停集结消息可高亮归队神机。中止原指令，云间子已征召时一同征召。\n\n" +
                    $"落地冲阵 3 秒，移速升至 2.5 倍，随后 5 秒提高 20%。前 {CompYunjianziShenji.RushSeconds} 秒内首次瞄准或近战收招时间缩短 75%。\n" +
                    $"消耗灵力上限的 {RallyPrice}%（{SpiritPrice(RallyPrice):0} 点），冷却 {RallyCooldown} 秒。无需三曜充能。\n\n" +
                    "百工同调 · 佩戴时，18 格内我方机械族（含神机）全局工作速度提高 15%，无需集结，不可叠加。\n" +
                    "同契护道 · 神机击伤敌人后，三秒内你受到的敌方伤害降低 20%。再次命中刷新，不能叠加。\n\n" +
                    "倒地、昏迷、失控、充电和正在背负生灵的神机留在原地。无可用落点时不消耗灵力。",
                icon = YunjianziAbilityTextures.SummonShenji,
                action = () => Rally(instrument)
            };
            string reason = RallyBlock(instrument);
            if (reason != null) cmd.Disable(reason);
            else cmd.onHover = PreviewRally;
            return cmd;
        }

        private bool CanRally(Pawn p) =>
            p.TryGetComp<CompYunjianziShenji>()?.IsBoundTo(Pawn) == true &&
            p.Faction == Faction.OfPlayer && p.Spawned && p.Map == Pawn.Map && !p.Dead && !p.Downed &&
            !p.InMentalState && p.Awake() && !p.stances.stunner.Stunned && p.carryTracker?.CarriedThing is not Verse.Pawn &&
            p.needs?.energy?.currentCharger == null && p.GetOverseer() == Pawn && MechanitorUtility.CanDraftMech(p);

        private bool SafeLanding(IntVec3 cell, IntVec3 origin)
        {
            Map map = Pawn.Map;
            return cell.InBounds(map) && !cell.Fogged(map) && cell.Standable(map) &&
                cell.GetEdifice(map) == null && cell.GetFirstPawn(map) == null &&
                !cell.GetThingList(map).Any(t => t is Fire || t is Building_Trap) &&
                GenSight.LineOfSight(origin,cell,map,true);
        }

        // Present a pair on the flanks and larger groups around the wearer.
        // Fall back to close open cells in corridors and crowded rooms.
        private IEnumerable<IntVec3> RallySlots(int count)
        {
            float radius = count == 4 ? 2.5f : count <= 6 ? 2f : 3f;
            float offset = count <= 2 ? Mathf.PI*.5f : count == 4 ? Mathf.PI*.25f : 0f;
            for (int i=0; i<count; i++)
            {
                // Use equal and opposite angles to round half-cell boundaries symmetrically.
                float a = offset + 2*Mathf.PI*(i > count/2 ? i-count : i)/count;
                yield return Pawn.Position + new IntVec3(Mathf.RoundToInt(radius*Mathf.Sin(a)),0,
                    Mathf.RoundToInt(radius*Mathf.Cos(a)));
            }
            foreach (var cell in GenRadial.RadialCellsAround(Pawn.Position,RallyRadius,false))
                yield return cell;
        }

        private List<IntVec3> RallyLandings(int count) => RallySlots(count).Distinct()
            .Where(cell => SafeLanding(cell,Pawn.Position)).Take(count).ToList();

        private List<IntVec3> previewLandings;
        private int previewAtTick = -1;
        private int previewOnMap = -1;
        private IntVec3 previewOrigin;

        private void PreviewRally()
        {
            if (!Pawn.Spawned || Pawn.Map != Find.CurrentMap) return;
            // Reuse the plan while paused. The click always validates a fresh set of cells.
            if (previewAtTick != GenTicks.TicksGame || previewOrigin != Pawn.Position || previewOnMap != Pawn.Map.uniqueID)
            {
                previewAtTick = GenTicks.TicksGame;
                previewOrigin = Pawn.Position;
                previewOnMap = Pawn.Map.uniqueID;
                previewLandings = RallyLandings(Pawn.Map.mapPawns.AllPawnsSpawned.Count(CanRally));
            }
            foreach (var cell in previewLandings) SanyuanSealArt.Preview(cell);
        }

        internal int Rally(CompSanyuan instrument)
        {
            if (RallyBlock(instrument) != null) return 0;
            // Give priority to the most distant machines when space is tight.
            var team = Pawn.Map.mapPawns.AllPawnsSpawned.Where(CanRally)
                .OrderByDescending(p => p.Position.DistanceToSquared(Pawn.Position)).ToList();
            var cells = RallyLandings(team.Count);
            if (cells.Count == 0)
            {
                Messages.Message(team.Count == 0 ? "本图没有可集结的契属神机。" : "身旁五格内没有安全落点。",
                    Pawn,MessageTypeDefOf.RejectInput,false);
                return 0;
            }
            Pawn.Map.GetComponent<MapComponent_SanyuanGates>().Open(Pawn,instrument.parent,team,cells);
            return cells.Count;
        }

        internal bool ResolveRally(SanyuanGate gate)
        {
            if (RallyBlock(Sanyuan) != null) return false;
            var cells = gate.cells;
            var team = gate.team;
            int requested = team.Count;
            // Keep the one-to-one pairing even if a destination becomes occupied
            // or a mech is knocked down while its seal is forming.
            for (int i=cells.Count-1; i>=0; i--)
                if (team[i] == null || !CanRally(team[i]) || !SafeLanding(cells[i],gate.origin))
                {
                    cells.RemoveAt(i);
                    team.RemoveAt(i);
                }
            if (cells.Count == 0)
            {
                Messages.Message("星阵已散，未能接引神机。",Pawn,MessageTypeDefOf.RejectInput,false);
                return false;
            }
            if (!TrySpend(SpiritPrice(RallyPrice))) return false;
            rallyReady = GenTicks.TicksGame + RallyCooldown * 60;
            for (int i=0; i<cells.Count; i++)
            {
                Pawn mech = team[i];
                FleckMaker.Static(mech.Position,mech.Map,FleckDefOf.PsycastSkipFlashEntry,.7f);
                mech.jobs.ClearQueuedJobs();
                mech.stances.CancelBusyStanceSoft();
                if (Pawn.Drafted && !mech.Drafted) mech.drafter.Drafted = true;
                mech.Position = cells[i];
                // Notify_Teleported may immediately start a combat wait and its first aim.
                mech.GetComp<CompYunjianziShenji>().BeginRush();
                mech.Notify_Teleported();
            }
            // Machines beyond the last usable slot never travelled. Only mark actual arrivals.
            if (team.Count > cells.Count) team.RemoveRange(cells.Count,team.Count-cells.Count);
            string shortage = cells.Count < requested ? $"，另有 {requested-cells.Count} 台未能抵达" : "";
            Messages.Message($"三垣集结 · {cells.Count} 台神机归位{shortage}。",new LookTargets(team),MessageTypeDefOf.NeutralEvent,false);
            return true;
        }
    }

    public sealed partial class CompYunjianziShenji
    {
        // rallyReady remains on the caster. Only a manual landing grants the
        // faster first attack; sensing enemies only changes movement.
        internal const int RushSeconds = 8;
        internal const int BurstTicks = 3 * 60, DisengageTicks = 5 * 60;
        internal const float BurstFactor = 2.5f, CombatFactor = 1.20f, SenseRange = 28f;
        internal int rushUntil, burstUntil, contactUntil;
        internal bool quickOpening;

        internal void BeginRush()
        {
            int now = GenTicks.TicksGame;
            rushUntil = now + RushSeconds * 60;
            burstUntil = now + BurstTicks;
            contactUntil = rushUntil;
            quickOpening = true;
        }

        internal void QuickStart(Stance_Busy stance)
        {
            if (!quickOpening || GenTicks.TicksGame >= rushUntil || stance.focusTarg.Thing == null ||
                !stance.focusTarg.Thing.HostileTo(Pawn) || stance.verb?.CasterPawn != Pawn) return;
            if (stance is not Stance_Warmup && !(stance is Stance_Cooldown && stance.verb.IsMeleeAttack)) return;
            stance.ticksLeft = Mathf.Max(1,Mathf.RoundToInt(stance.ticksLeft * .25f));
            quickOpening = false;
        }

        private bool InService(Pawn owner) =>
            Pawn.Spawned && !Pawn.Dead && !Pawn.Downed && !Pawn.InMentalState && Pawn.Faction == Faction.OfPlayer &&
            owner?.Spawned == true && owner.Map == Pawn.Map && !owner.Dead && !owner.Downed &&
            owner.Faction == Pawn.Faction && Pawn.GetOverseer() == owner;

        internal void SenseBattle()
        {
            Pawn unit = Pawn;
            if (!unit.Spawned || unit.stances.stunner.Stunned || !unit.Awake() ||
                unit.needs?.energy?.currentCharger != null) return;
            Pawn owner = Owner;
            if (!InService(owner)) return;
            // Share the caller's sight with escorts and mobilised units. A worker
            // elsewhere on the same map does not sprint just because its owner fights.
            var job = unit.CurJobDef;
            bool escort = (job == JobDefOf.FollowClose || job == JobDefOf.Follow) && unit.CurJob.targetA.Thing == owner;
            bool mobilised = unit.Drafted || escort || unit.mindState?.enemyTarget != null ||
                job == JobDefOf.AttackMelee || job == JobDefOf.AttackStatic || job == JobDefOf.Wait_Combat;
            if (!mobilised && unit.CurJob?.workGiverDef != null) return;

            foreach (var entry in unit.Map.attackTargetsCache.TargetsHostileToColony)
            {
                var target = entry.Thing;
                if (target?.Spawned != true || target.Map != unit.Map || target is Pawn { Downed: true }) continue;
                bool near = unit.Position.InHorDistOf(target.Position,SenseRange);
                bool nearOwner = mobilised && owner.Position.InHorDistOf(target.Position,SenseRange);
                if ((!near && !nearOwner) || !GenHostility.IsActiveThreatToPlayer(entry) ||
                    !target.HostileTo(unit)) continue;
                if (!(near && GenSight.LineOfSight(unit.Position,target.Position,unit.Map,true)) &&
                    !(nearOwner && GenSight.LineOfSight(owner.Position,target.Position,unit.Map,true))) continue;

                int now = GenTicks.TicksGame;
                // Latch one burst per encounter. Changing jobs, opponents or draft
                // state never resets it. Brief losses of sight only prolong the tail.
                if (now >= contactUntil) burstUntil = now + BurstTicks;
                contactUntil = Mathf.Max(contactUntil, now + DisengageTicks);
                return;
            }
        }

        internal float MarchFactor()
        {
            int now = GenTicks.TicksGame;
            if (now >= contactUntil || !InService(Owner)) return 1f;
            return now < burstUntil ? BurstFactor : CombatFactor;
        }

        internal string MarchStatus()
        {
            float factor = MarchFactor();
            if (factor == 1f) return "";
            int now = GenTicks.TicksGame;
            string pace = factor == BurstFactor
                ? $"神行 · 冲阵 ×2.5　{(burstUntil-now)/60f:0.0} 秒"
                : "神行 · 接战移速 +20%";
            return pace + (quickOpening && now < rushUntil ? " · 先机待发" : "") + "\n";
        }
    }

    // Vanilla adds flight progress separately from MoveSpeed. Keep the ability to
    // cross terrain and normal stagger penalties without multiplying realm bonuses.
    [HarmonyPatch(typeof(Pawn_PathFollower),"CostToPayThisTick")]
    internal static class CultivatorFlight
    {
        private static void Postfix(Pawn ___pawn,ref float __result)
        {
            if (___pawn.Flying && ___pawn.RaceProps.flightSpeedFactor > 1.05f &&
                ___pawn.TryGetComp<CompYunjianziCultivation>() is { IsYunjianzi: true, HasOpenedBoundScroll: true })
                __result *= 1.05f / ___pawn.RaceProps.flightSpeedFactor;
        }
    }
}