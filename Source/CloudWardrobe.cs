using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    public sealed class CompProperties_CloudWardrobe : CompProperties
    {
        public CompProperties_CloudWardrobe() => compClass = typeof(CompCloudWardrobe);
    }

    public sealed partial class CompCloudWardrobe : ThingComp
    {
        internal const string Folder = "Yunjianzi/Apparel/CloudWardrobe/";
        internal static readonly string[] Names = { "云间道袍", "披云", "流袖", "寻山", "御霆", "惊鸿", "斜渡", "垂霄", "叠云", "凌风" };
        private static readonly string[] Groups = { "常服", "轻甲", "礼装" };
        private int cut;
        internal int Cut => cut;
        internal string Path => cut == 0 ? null : Folder + "R" + cut;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref cut, "yjzRobeCut", 0);
            if (cut < 0 || cut >= Names.Length) cut = 0;
            ExposeLoom();
            // Wait for the wearer's identity and scroll state to finish loading.
            if (Scribe.mode == LoadSaveMode.PostLoadInit && IsRobe)
                LongEventHandler.ExecuteWhenFinished(ReturnIfIneligible);
        }

        private bool IsRobe => parent is Apparel;
        internal bool Available => parent.Spawned && !parent.Destroyed && parent.stackCount == 1 &&
            (!(parent is Apparel robe) || robe.Wearer == null);

        public override string TransformLabel(string label) =>
            cut > 0 ? label + " · " + Names[cut] : label;

        internal static Texture2D Icon(int i) => ContentFinder<Texture2D>.Get(
            i == 0 ? "Yunjianzi/UI/YunjianziRobe" : Folder + "Icon" + i);

        internal const string InheritanceRequired = "仅限已研读《问道录》并接受传承的云间子使用。";
        internal static bool CanWear(Pawn p) => p?.TryGetComp<CompYunjianziCultivation>()?.CanUseCloudRobe == true;
        internal static bool IsTailor(Pawn p) => p?.Faction == Faction.OfPlayer && CanWear(p);

        private void ReturnIfIneligible()
        {
            var wearer = Owner;
            if (wearer == null || wearer.Dead || CanWear(wearer)) return;
            var robe = (Apparel)parent;
            // Move the original item, including all cuts, upgrades and cooldowns.
            if (wearer.Spawned && wearer.apparel.TryDrop(robe, out _, wearer.Position, false)) return;
            if (wearer.inventory != null)
                wearer.apparel.GetDirectlyHeldThings().TryTransferToContainer(robe, wearer.inventory.innerContainer, false);
        }

        private void Order(int index, Pawn selected)
        {
            if (!Available) return;
            if (index >= 0 && index != cut && Remaining > 0)
            {
                Messages.Message($"换形尚需{Countdown}。", parent, MessageTypeDefOf.RejectInput, false);
                return;
            }
            Pawn tailor = selected;
            if (tailor == null)
            {
                foreach (var p in parent.Map.mapPawns.FreeColonistsSpawned)
                {
                    if (!IsTailor(p) || p.Downed || p.InMentalState) continue;
                    if (tailor == null || p.Position.DistanceToSquared(parent.Position) < tailor.Position.DistanceToSquared(parent.Position))
                        tailor = p;
                }
            }
            if (!IsTailor(tailor))
            {
                Messages.Message(InheritanceRequired, parent, MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (tailor.Map != parent.Map || tailor.Downed || tailor.InMentalState ||
                !tailor.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation))
            {
                Messages.Message("需要能行动的云间子来整理道袍。", parent, MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (!tailor.CanReserveAndReach(parent, PathEndMode.ClosestTouch, Danger.Deadly))
            {
                Messages.Message("云间子无法抵达，或道袍已被占用。", parent, MessageTypeDefOf.RejectInput, false);
                return;
            }
            var job = JobMaker.MakeJob(CloudTailorDefOf.YJZ_TailorCloudRobe, parent);
            job.count = index + 2; // Serialized choice, including -1 (fold) and 0 (original).
            if (!tailor.jobs.TryTakeOrderedJob(job, JobTag.Misc))
                Messages.Message("云间子暂时无法整理道袍。", tailor, MessageTypeDefOf.RejectInput, false);
        }

        internal void Shape(int index, Pawn tailor)
        {
            if (!Available || !IsTailor(tailor) || tailor.Map != parent.Map || index < -1 || index >= Names.Length) return;
            bool change = index >= 0 && index != cut;
            if (change && Remaining>0) return;
            if (IsRobe && index >= 0)
            {
                cut = index;
                if(change) ready=Find.TickManager.TicksGame+ShiftTicks;
                parent.DirtyMapMesh(parent.Map);
                return;
            }
            if (!IsRobe && index < 0) return;
            var next = ThingMaker.MakeThing(index < 0 ? YJZDefOf.YJZ_Item_FoldedCloudRobe : YJZDefOf.YJZ_Apparel_YunjianRobe);
            var state = next.TryGetComp<CompCloudWardrobe>();
            Transfer(state);
            if (IsRobe && state.seed==0) state.seed=parent.thingIDNumber;
            if (index >= 0) state.cut = index;
            if (change && Imprinted) state.ready=Find.TickManager.TicksGame+ShiftTicks;
            ReplaceOnMap(parent,next);
        }

        internal static void ReplaceOnMap(ThingWithComps parent,Thing next)
        {
            var map = parent.Map;
            bool forbidden = parent.IsForbidden(Faction.OfPlayer);
            // Keep the source intact if no valid destination exists.
            if (!GenPlace.TryPlaceThing(next, parent.Position, map, ThingPlaceMode.Near))
            {
                next.Destroy();
                Messages.Message("附近没有放置空间，请先清理空地。", parent, MessageTypeDefOf.RejectInput, false);
                return;
            }
            next.SetForbidden(forbidden, false);
            bool selected = Find.Selector.IsSelected(parent);
            parent.Destroy();
            if (selected && Find.CurrentMap == map) Find.Selector.Select(next);
        }

        private void ShowCuts(int group, Pawn selected)
        {
            if (!Available) return;
            var options = new List<FloatMenuOption>();
            for (int i = group*3+1; i <= group*3+3; i++)
            {
                int choice = i;
                options.Add(new FloatMenuOption(Names[i] + " · " + PathAt(i).Level + "重" + (IsRobe && cut == i ? "（当前）" : ""),
                    IsRobe && cut == i ? null : () => Order(choice, selected), Icon(i), Color.white));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (!Available) yield break;
            if (!parent.Map.mapPawns.FreeColonistsSpawned.Any(IsTailor))
            {
                var locked = new Command_Action { defaultLabel = IsRobe ? "整理道袍" : "展开道袍",
                    defaultDesc = InheritanceRequired, icon = Icon(cut) };
                locked.Disable(InheritanceRequired);
                yield return locked;
                yield break;
            }
            if (!IsRobe && Imprinted)
                yield return new Command_Action { defaultLabel="展开道袍", defaultDesc="沿用原衣式，保留衣纹与换形冷却。", icon=Icon(cut), action=()=>Order(cut,null) };
            if ((!IsRobe && !Imprinted) || cut!=0)
                yield return new Command_Action { defaultLabel="均衡 · 云间道袍", icon=Icon(0),
                    defaultDesc="选择均衡衣式。已有道袍换形后须等十天。", action=()=>Order(0,null) };
            for (int i = 0; i < Groups.Length; i++)
            {
                int group = i;
                yield return new Command_Action {
                    defaultLabel = (IsRobe ? "换形 · " : "展开 · ") + Groups[i],
                    defaultDesc = "请云间子整理衣式，可选" + string.Join("、", Names, 3*i+1, 3) + "。各款独立淬炼，换回时恢复原有衣纹。",
                    icon = Icon(3*i+1), action = () => ShowCuts(group, null)
                };
            }
            if (IsRobe)
                yield return new Command_Action { defaultLabel = "折叠道袍", defaultDesc = "将道袍叠好收起，衣纹、修习与换形冷却照常保留。折叠后仍是道袍。",
                    icon = Icon(cut), action = () => Order(-1, null) };
        }

        public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
        {
            if (!Available) yield break;
            if (!IsTailor(selPawn))
            {
                if (!IsRobe) yield return new FloatMenuOption("展开道袍（须由云间子研读《问道录》后亲自展开）", null);
                yield break;
            }
            for (int i = 0; i < Groups.Length; i++)
            {
                int group = i;
                yield return new FloatMenuOption((IsRobe ? "换形 · " : "展开 · ") + Groups[i],
                    () => ShowCuts(group, selPawn), Icon(3*i+1), Color.white);
            }
            if (!IsRobe && Imprinted)
                yield return new FloatMenuOption("展开道袍", () => Order(cut, selPawn), Icon(cut), Color.white);
            if ((!IsRobe && !Imprinted) || cut != 0)
                yield return new FloatMenuOption("均衡 · 云间道袍", () => Order(0, selPawn), Icon(0), Color.white);
            if (IsRobe) yield return new FloatMenuOption("折叠道袍", () => Order(-1, selPawn));
        }
    }

    [DefOf]
    public static class CloudTailorDefOf
    {
        public static JobDef YJZ_TailorCloudRobe;
        static CloudTailorDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(CloudTailorDefOf));
    }

    public sealed class JobDriver_TailorCloudRobe : JobDriver
    {
        private Thing Cloth => job.targetA.Thing;
        public override bool? IsSameJobAs(Job other) => other.count == job.count ? (bool?)null : false;
        public override bool TryMakePreToilReservations(bool errorOnFailed) =>
            CompCloudWardrobe.IsTailor(pawn) && pawn.Reserve(Cloth, job, 1, -1, null, errorOnFailed);

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOn(() => !CompCloudWardrobe.IsTailor(pawn) ||
                Cloth?.TryGetComp<CompCloudWardrobe>()?.Available != true || Cloth.Map != pawn.Map);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.ClosestTouch);
            var sew = Toils_General.Wait(75, TargetIndex.A);
            sew.WithProgressBarToilDelay(TargetIndex.A);
            yield return sew;
            yield return Toils_General.Do(() =>
            {
                if (ReachabilityImmediate.CanReachImmediate(pawn.Position, Cloth, pawn.Map, PathEndMode.ClosestTouch, pawn))
                    Cloth.TryGetComp<CompCloudWardrobe>().Shape(job.count - 2, pawn);
                else EndJobWith(JobCondition.Incompletable);
            });
        }
    }

    // A queued Wear job can remove other clothing before the tracker checks eligibility.
    [HarmonyPatch(typeof(JobDriver_Wear), "MakeNewToils")]
    internal static class CloudRobeWearJob
    {
        private static void Prefix(JobDriver_Wear __instance)
        {
            if (__instance.job?.targetA.Thing?.def == YJZDefOf.YJZ_Apparel_YunjianRobe)
                __instance.FailOn(() => !CompCloudWardrobe.CanWear(__instance.pawn));
        }
    }

    public sealed class Graphic_CloudRobe : Graphic_Single
    {
        public override Material MatAt(Rot4 rot, Thing thing = null)
        {
            int style = thing?.TryGetComp<CompCloudWardrobe>()?.Cut ?? 0;
            return style == 0 ? base.MatAt(rot, thing)
                : GraphicDatabase.Get<Graphic_Single>(CompCloudWardrobe.Folder + "Icon" + style).MatSingle;
        }
    }

    [HarmonyPatch(typeof(Apparel), nameof(Apparel.WornGraphicPath), MethodType.Getter)]
    internal static class CloudWardrobePath
    {
        static void Postfix(Apparel __instance, ref string __result)
        {
            if (__result != "Yunjianzi/Apparel/YunjianziRobe") return;
            __result = __instance.TryGetComp<CompCloudWardrobe>()?.Path ?? __result;
        }
    }
}
