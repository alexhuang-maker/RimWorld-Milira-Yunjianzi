using System.Collections.Generic;
using HarmonyLib;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    // Restrict player orders to the temporary gate summons only. Their combat
    // controller starts AI jobs directly, as do the normal combat job drivers.
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.GetGizmos))]
    internal static class GateGuardOrders
    {
        internal static bool Automatic(Pawn pawn) => pawn is WaterSpirit {gateWard:true} ||
            pawn is MingshengGuardian {gateWard:true} || (ThunderBeastTier.IsElemental(pawn.kindDef) &&
            pawn.TryGetComp<CompThunderBeast>()?.gateWard==true);

        private static bool Prefix(Pawn __instance,ref IEnumerable<Gizmo> __result)
        {
            if(!Automatic(__instance))return true;
            __result=System.Array.Empty<Gizmo>();
            return false;
        }
    }

    [HarmonyPatch(typeof(Pawn_JobTracker),nameof(Pawn_JobTracker.TryTakeOrderedJob))]
    internal static class GateGuardManualJob
    {
        private static bool Prefix(Pawn ___pawn) => !GateGuardOrders.Automatic(___pawn);
    }
}
