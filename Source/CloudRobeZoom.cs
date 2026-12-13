using HarmonyLib;
using Verse;

namespace Yunjianzi
{
    // The flattened pawn atlas produces black fringes around translucent hair
    // and robe seams when minified. Keep the layered renderer for this pawn only.
    [HarmonyPatch(typeof(PawnRenderer), "ParallelGetPreRenderResults")]
    internal static class CloudRobeZoom
    {
        static void Prefix(Pawn ___pawn, ref bool disableCache)
        {
            if (___pawn?.kindDef?.defName == "YJZ_Yunjianzi") disableCache = true;
        }
    }
}
