using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;
using static Yunjianzi.AlchemyPillEffect;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        // Stock targets and the pills themselves belong to the vanilla pawn trackers.
        // Remember the initial setup separately so an explicit zero survives a reload.
        private bool pillCaseReady;
        private void InitializePillCase()
        {
            if (pillCaseReady || !HasOpenedBoundScroll || !IsYunjianzi ||
                Pawn.Faction != Faction.OfPlayer || Pawn.inventoryStock == null) return;
            PillCase.SetTarget(Pawn, Guiyuan, 2);
            PillCase.SetTarget(Pawn, Xumai, 2);
            pillCaseReady = true;
        }

        internal bool CanFetchPill => !SummoningBlockedByCombat;
    }

    internal static class PillCase
    {
        internal static readonly string[] Kinds = { Guiyuan, Xumai, Lingqi, Zuowang, Ningshen, Daoyuan };
        internal static InventoryStockGroupDef Group(string id) =>
            DefDatabase<InventoryStockGroupDef>.GetNamed(id + "Stock");

        internal static void SetTarget(Pawn pawn, string id, int count)
        {
            pawn.inventoryStock.SetCountForGroup(Group(id), count);
            pawn.mindState.nextInventoryStockTick = 0;
        }

        internal static bool CanOpen(Pawn p) =>
            p is { Spawned: true, Dead: false, inventory: not null, inventoryStock: not null } &&
            p.Faction == Faction.OfPlayer &&
            p.TryGetComp<CompYunjianziCultivation>() is { IsYunjianzi: true, HasOpenedBoundScroll: true };

        internal static bool CanHandle(Pawn p) =>
            CanOpen(p) && p.IsColonistPlayerControlled && !p.Downed && p.Awake() &&
            !p.InMentalState && !p.stances.stunner.Stunned &&
            p.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation);

        // Include freshly brewed pills still beside the furnace. Only query the map
        // when opening the paused window and when actually ordering a use.
        internal static (Thing nearest, int count) Available(Pawn pawn, ThingDef def)
        {
            Thing nearest = null;
            int count = 0, distance = int.MaxValue;
            foreach (var t in pawn.Map.listerThings.ThingsOfDef(def))
            {
                if (t.IsForbidden(pawn) || t.Position.Fogged(pawn.Map) || t.IsBurning() ||
                    !t.questTags.NullOrEmpty() || !pawn.CanReserveAndReach(t, PathEndMode.Touch, Danger.Some)) continue;
                count += t.stackCount;
                int d = t.Position.DistanceToSquared(pawn.Position);
                if (d < distance) { distance = d; nearest = t; }
            }
            return (nearest, count);
        }

        internal static AcceptanceReport Check(Pawn pawn, Thing pill, bool carried)
        {
            if (!CanHandle(pawn)) return "当前无法自行服丹。";
            if (!pawn.jobs.IsCurrentJobPlayerInterruptible()) return "当前事务不能中断。";
            if (pawn.CurJobDef == YJZDefOf.YJZ_UseCarriedPill) return "正在服丹。";
            if (!carried && !pawn.TryGetComp<CompYunjianziCultivation>().CanFetchPill)
                return "征召或交战中只能服用随身丹药。";
            if (pill == null || pill.Destroyed || pill.TryGetComp<AlchemyPillEffect>() == null)
                return "没有可用的丹药。";
            if (carried && !pawn.inventory.Contains(pill)) return "这枚丹药已不在身上。";
            if (!carried && (pill.Map != pawn.Map || pill.IsForbidden(pawn) || pill.IsBurning() ||
                !pawn.CanReserveAndReach(pill, PathEndMode.Touch, Danger.Some))) return "这枚丹药已无法取用。";
            return pill.TryGetComp<CompUsable>().CanBeUsedBy(pawn, false, carried);
        }

        internal static void Use(Pawn pawn, Thing pill, bool carried)
        {
            if (!Check(pawn, pill, carried)) return;
            if (!carried)
            {
                pill.TryGetComp<CompUsable>().TryStartUseJob(pawn, LocalTargetInfo.Invalid);
                return;
            }
            void Start()
            {
                if (!Check(pawn, pill, true)) return;
                var job = JobMaker.MakeJob(YJZDefOf.YJZ_UseCarriedPill, pill, pawn);
                job.count = 1;
                pawn.jobs.TryTakeOrderedJob(job);
            }
            var warning = pill.TryGetComp<AlchemyPillEffect>().ConfirmMessage(pawn);
            if (warning.NullOrEmpty()) Start();
            else Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(warning, Start));
        }
    }

    // Vanilla UseItem goes to a spawned target. Keep its use time and effect
    // checks, but wait on the spot with the original stack in the inventory.
    public sealed class JobDriver_UseCarriedPill : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed) => true;

        protected override IEnumerable<Toil> MakeNewToils()
        {
            var pill = job.targetA.Thing;
            var usable = pill?.TryGetComp<CompUsable>();
            bool Ready() => usable != null && pill.TryGetComp<AlchemyPillEffect>() != null &&
                !pill.Destroyed && PillCase.CanHandle(pawn) && pawn.inventory.Contains(pill) &&
                usable.CanBeUsedBy(pawn, false, true);
            this.FailOn(() => !Ready());
            yield return Toils_General.Wait(usable?.Props.useDuration ?? 1).WithProgressBarToilDelay(TargetIndex.B);
            yield return Toils_General.Do(() =>
            {
                if (Ready()) usable.UsedBy(pawn);
            });
        }
    }
}
