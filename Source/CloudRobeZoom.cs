using HarmonyLib;
using Verse;

namespace Yunjianzi
{
    // The flattened pawn atlas produces black fringes around translucent hair
    // and robe seams when minified. Keep the layered renderer for this pawn only.
    [HarmonyPatch(typeof(PawnRenderer), "ParallelGetPreRenderResults")]
    internal static class CloudRobeZoom
    {
        static void Prefix(Pawn ___pawn, ref bool disableCache, ref UnityEngine.Vector3 drawLoc, ref bool neverAimWeapon)
        {
            if (___pawn?.kindDef?.defName != "YJZ_Yunjianzi") return;
            disableCache = true;
            if(___pawn.CurJobDef==HolyDefs.YJZ_HolyPrayer &&
                ___pawn.TryGetComp<CompYunjianziCultivation>() is {Praying:true} c)
            {
                // Lift the whole worn render tree, leaving the ground shadow
                // and the pawn's real position at the centre of the lotus.
                drawLoc.z+=c.PrayerLift;
                neverAimWeapon=true;
            }
        }
    }
}
