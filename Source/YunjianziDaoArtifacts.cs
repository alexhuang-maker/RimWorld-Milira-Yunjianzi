using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    // Only the five path artifacts opt in. The sword case and Sanyuan remain independent.
    public sealed class YunjianziDaoArtifactExtension : DefModExtension
    {
        public string daoPath;
        internal string Art => daoPath switch
        {
            "thunder" => YunjianziSkills.JiuxiaoXianxu,
            "fire" => YunjianziSkills.FireGourd,
            "holy" => YunjianziSkills.Necklace,
            "water" => YunjianziSkills.Jade,
            "wind" => YunjianziSkills.WindBell,
            _ => null
        };

        // Use the same starting skill as the artifact's 丹器 node. Temporary
        // skill grants, colony research and retained craft knowledge are not a path.
        internal bool HasPath(CompYunjianziCultivation c)
        {
            if (c?.IsYunjianzi != true || !c.HasOpenedBoundScroll ||
                (c.GatePath(0) != daoPath && c.GatePath(1) != daoPath)) return false;
            var node = YunjianziSkills.Get(Art);
            return node?.Prerequisites.Length > 0 && c.HasLearned(node.Prerequisites[0]);
        }

        internal bool Attuned(CompYunjianziCultivation c) => c?.Realm >= 4 && HasPath(c);

        internal string Requirement => $"需金丹境及以上、当前实修「{YunjianziSkills.DaoName(daoPath)}」的云间子";
    }

    internal static class YunjianziDaoArtifacts
    {
        internal static bool IsSecondary(ThingDef def) =>
            def?.GetModExtension<YunjianziDaoArtifactExtension>() != null;

        internal static bool CanWear(IEnumerable<ThingDef> worn, ThingDef incoming)
        {
            if (!IsSecondary(incoming)) return true;
            return (worn ?? Enumerable.Empty<ThingDef>()).Where(IsSecondary)
                .Append(incoming).Distinct().Count() <= 2;
        }

        internal static string WearBlock(Pawn pawn, ThingDef incoming)
        {
            var path = incoming?.GetModExtension<YunjianziDaoArtifactExtension>();
            if (path == null) return null;
            var c = pawn?.TryGetComp<CompYunjianziCultivation>();
            if (!path.HasPath(c)) return "尚未被法宝认可！";
            if (c.Realm < 4) return "须至金丹境方可佩戴此宝。";
            return CanWear(pawn.apparel?.WornApparel.Select(a => a.def), incoming)
                ? null : "道途法宝最多同时佩戴两种，请先卸下一种。";
        }

        // Save loading restores the apparel container without calling Wear.
        // Reconcile only the two formerly private slots once all gear is loaded.
        internal static void ResolveLegacySlots(Pawn pawn)
        {
            var apparel = pawn?.apparel;
            if (apparel == null || pawn.Dead || apparel.WornApparel.Count < 2) return;
            var worn = apparel.WornApparel;
            Resolve(worn.FirstOrDefault(a => a.def == YJZDefOf.YJZ_Apparel_CloudSwordArray));
            Resolve(worn.FirstOrDefault(a => a.def.defName == "YJZ_Apparel_SanyuanMiyi"));

            void Resolve(Apparel artifact)
            {
                if (artifact == null) return;
                for (int i = worn.Count - 1; i >= 0; --i)
                {
                    var other = worn[i];
                    if (other == artifact || ApparelUtility.CanWearTogether(artifact.def, other.def, pawn.RaceProps.body)) continue;
                    if (apparel.IsLocked(other))
                    {
                        ReturnItem(pawn, artifact);
                        return;
                    }
                    ReturnItem(pawn, other);
                }
            }
        }

        internal static void ReturnUnattuned(Pawn pawn)
        {
            if (pawn?.apparel == null || pawn.Dead) return;
            var worn = pawn.apparel.WornApparel;
            for (int i = worn.Count - 1; i >= 0; --i)
            {
                var item = worn[i];
                var path = item.def.GetModExtension<YunjianziDaoArtifactExtension>();
                if (path == null || path.Attuned(pawn.TryGetComp<CompYunjianziCultivation>())) continue;
                ReturnItem(pawn, item);
            }
        }

        // Keep the original item and its charge. Off-map pawns keep it in their inventory.
        private static void ReturnItem(Pawn pawn, Apparel item)
        {
            if (pawn.Spawned && pawn.apparel.TryDrop(item, out _, pawn.Position, false)) return;
            if (pawn.inventory != null)
                pawn.apparel.GetDirectlyHeldThings().TryTransferToContainer(item, pawn.inventory.innerContainer, false);
        }
    }

    [HarmonyPatch(typeof(Apparel), nameof(Apparel.PawnCanWear))]
    internal static class Patch_DaoArtifact_PawnCanWear
    {
        private static void Postfix(Apparel __instance, Pawn pawn, ref bool __result)
        {
            if (__result && YunjianziDaoArtifacts.WearBlock(pawn, __instance.def) != null) __result = false;
        }
    }

    [HarmonyPatch(typeof(JobDriver_Wear), "MakeNewToils")]
    internal static class Patch_DaoArtifact_WearJob
    {
        private static void Prefix(JobDriver_Wear __instance)
        {
            var def = __instance.job.targetA.Thing?.def;
            if (YunjianziDaoArtifacts.IsSecondary(def))
                __instance.FailOn(() => YunjianziDaoArtifacts.WearBlock(__instance.pawn, def) != null);
        }
    }

    [HarmonyPatch(typeof(Pawn_ApparelTracker), nameof(Pawn_ApparelTracker.Wear))]
    internal static class Patch_DaoArtifact_Wear
    {
        private static bool Prefix(Pawn_ApparelTracker __instance, Apparel newApparel)
        {
            var reason = YunjianziDaoArtifacts.WearBlock(__instance.pawn, newApparel?.def);
            if (reason == null) return true;
            YunjianziShenjiGearPolicy.PreserveRejectedItem(newApparel, __instance.pawn);
            Messages.Message(reason, __instance.pawn, MessageTypeDefOf.RejectInput, false);
            return false;
        }
    }
}
