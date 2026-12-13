using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Milira's custom head node ignores HeadTypeDef.graphicPath. Replace only
    // its resolved graphic for our three fixed models, including existing saves.
    [HarmonyPatch]
    internal static class Patch_ShenjiDistinctEyes
    {
        private static MethodBase TargetMethod() => AccessTools.Method(
            "Milira.PawnRenderNode_MilianHead:GraphicFor");

        private static void Postfix(Pawn pawn, ref Graphic __result)
        {
            // Respect the original missing-head check; ordinary Milira and
            // Milian continue using the original node's result without changes.
            if (__result == null || YunjianziShenjiGearPolicy.Model(pawn?.def?.defName) == 0) return;
            __result = GraphicDatabase.Get<Graphic_Multi>(
                "Yunjianzi/Pawn/Shenji/ShenjiHead", ShaderDatabase.Cutout, Vector2.one, Color.white);
        }
    }
}
