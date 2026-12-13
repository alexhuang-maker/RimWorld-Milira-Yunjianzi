using System.Collections.Generic;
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

    public sealed class CompCloudWardrobe : ThingComp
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
        }

        private bool IsRobe => parent is Apparel;
        internal bool Available => parent.Spawned && !parent.Destroyed && parent.stackCount == 1 &&
            (!(parent is Apparel robe) || robe.Wearer == null);

        public override string TransformLabel(string label) =>
            IsRobe && cut > 0 ? label + " · " + Names[cut] : label;

        private static Texture2D Icon(int i) => ContentFinder<Texture2D>.Get(
            i == 0 ? "Yunjianzi/UI/YunjianziRobe" : Folder + "Icon" + i);

        internal static bool IsTailor(Pawn p) => p?.Faction == Faction.OfPlayer &&
            p.TryGetComp<CompYunjianziCultivation>()?.IsYunjianzi == true;

        private void Order(int index, Pawn selected)
        {
            if (!Available) return;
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
            if (!IsTailor(tailor) || tailor.Map != parent.Map || tailor.Downed || tailor.InMentalState ||
                !tailor.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation))
            {
                Messages.Message("需要能行动的云间子来裁衣。", parent, MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (!tailor.CanReserveAndReach(parent, PathEndMode.ClosestTouch, Danger.Deadly))
            {
                Messages.Message("云间子无法抵达，或衣料已被占用。", parent, MessageTypeDefOf.RejectInput, false);
                return;
            }
            var job = JobMaker.MakeJob(CloudTailorDefOf.YJZ_TailorCloudRobe, parent);
            job.count = index + 2; // Serialized choice, including -1 (unweave) and 0 (original).
            if (!tailor.jobs.TryTakeOrderedJob(job, JobTag.Misc))
                Messages.Message("云间子暂时无法接下裁衣任务。", tailor, MessageTypeDefOf.RejectInput, false);
        }

        internal void Shape(int index)
        {
            if (!Available || index < -1 || index >= Names.Length) return;
            if (IsRobe && index >= 0)
            {
                cut = index;
                parent.DirtyMapMesh(parent.Map);
                return;
            }
            if (!IsRobe && index < 0) return;
            var next = ThingMaker.MakeThing(index < 0 ? YJZDefOf.YJZ_Item_CloudBrocade : YJZDefOf.YJZ_Apparel_YunjianRobe);
            if (index >= 0) next.TryGetComp<CompCloudWardrobe>().cut = index;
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
                options.Add(new FloatMenuOption(Names[i] + (IsRobe && cut == i ? "（当前）" : ""),
                    IsRobe && cut == i ? null : () => Order(choice, selected), Icon(i), Color.white));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (!Available) yield break;
            for (int i = 0; i < Groups.Length; i++)
            {
                int group = i;
                yield return new Command_Action {
                    defaultLabel = (IsRobe ? "改裁 · " : "裁制 · ") + Groups[i],
                    defaultDesc = "请云间子前来裁制，可选" + string.Join("、", Names, 3*i+1, 3) + "。制成后可穿戴。",
                    icon = Icon(3*i+1), action = () => ShowCuts(group, null)
                };
            }
            if (IsRobe)
                yield return new Command_Action { defaultLabel = "还原云锦", defaultDesc = "将道袍还原为一匹云锦。",
                    icon = ContentFinder<Texture2D>.Get("Yunjianzi/Items/CloudBrocade"), action = () => Order(-1, null) };
        }

        public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
        {
            if (!Available || !IsTailor(selPawn)) yield break;
            for (int i = 0; i < Groups.Length; i++)
            {
                int group = i;
                yield return new FloatMenuOption((IsRobe ? "改裁 · " : "裁制 · ") + Groups[i],
                    () => ShowCuts(group, selPawn), Icon(3*i+1), Color.white);
            }
            if (!IsRobe || cut != 0)
                yield return new FloatMenuOption("依旧样裁制 · 云间道袍", () => Order(0, selPawn), Icon(0), Color.white);
            if (IsRobe) yield return new FloatMenuOption("还原云锦", () => Order(-1, selPawn));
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
            pawn.Reserve(Cloth, job, 1, -1, null, errorOnFailed);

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
                    Cloth.TryGetComp<CompCloudWardrobe>().Shape(job.count - 2);
                else EndJobWith(JobCondition.Incompletable);
            });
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
