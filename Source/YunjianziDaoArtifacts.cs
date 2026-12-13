using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    // Opt-in classification for secondary-path artifacts. Main-path artifacts
    // have no extension and do not consume the two equipped artifact slots.
    public sealed class YunjianziDaoArtifactExtension : DefModExtension
    {
        public string daoPath;
    }

    internal static class YunjianziDaoArtifacts
    {
        internal static bool IsSecondary(ThingDef def)
        {
            return def?.GetModExtension<YunjianziDaoArtifactExtension>() != null;
        }

        internal static bool CanWear(IEnumerable<ThingDef> worn, ThingDef incoming)
        {
            if (!IsSecondary(incoming)) return true;
            return (worn ?? Enumerable.Empty<ThingDef>()).Where(IsSecondary)
                .Append(incoming).Distinct().Count() <= 2;
        }

        internal static bool CanWear(Pawn pawn, Apparel incoming)
        {
            if (pawn?.TryGetComp<CompYunjianziCultivation>()?.IsYunjianzi != true) return true;
            return CanWear(pawn.apparel?.WornApparel.Select(a => a.def), incoming?.def);
        }
    }

    [HarmonyPatch(typeof(Apparel), nameof(Apparel.PawnCanWear))]
    internal static class Patch_DaoArtifact_PawnCanWear
    {
        private static void Postfix(Apparel __instance, Pawn pawn, ref bool __result)
        {
            __result = __result && YunjianziDaoArtifacts.CanWear(pawn, __instance);
        }
    }

    [HarmonyPatch(typeof(Pawn_ApparelTracker), nameof(Pawn_ApparelTracker.Wear))]
    internal static class Patch_DaoArtifact_Wear
    {
        private static bool Prefix(Pawn_ApparelTracker __instance, Apparel newApparel)
        {
            if (YunjianziDaoArtifacts.CanWear(__instance.pawn, newApparel)) return true;
            Messages.Message("次等道途法宝最多同时佩戴两种，请先卸下一种。", __instance.pawn,
                MessageTypeDefOf.RejectInput, false);
            return false;
        }
    }
}
