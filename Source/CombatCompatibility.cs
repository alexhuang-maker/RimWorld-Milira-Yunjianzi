using HarmonyLib;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    // Melee Animation owns both participants during a paired action. Let
    // damage resolve, but don't displace them or change their jobs mid-action.
    internal static class PairedMelee
    {
        internal static bool Active(Pawn pawn) => pawn?.CurJobDef?.defName is
            "AM_InAnimation" or "AM_ChannelAnimation" or "AM_GrapplePawn";
    }

    // The vanilla death-on-downing roll removes the brain of a death-protected
    // pawn. Adding that missing part checks the pawn's state again, before it
    // has been downed. A second roll would add a MissingBodyPart with no part.
    [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.CheckForStateChange))]
    internal static class MissingBrainDowning
    {
        private static void Prefix(Pawn_HealthTracker __instance, DamageInfo? dinfo, out bool __state)
        {
            __state = false;
            if (!dinfo.HasValue || __instance.forceDowned || __instance.Downed || __instance.Dead ||
                __instance.isBeingKilled) return;

            // A shadow, a companion and a reflected shot can reach the same
            // health code. Scope the guard to our attacks, not a damage type
            // shared with every other Milira weapon.
            var source = dinfo.Value.Instigator;
            if (source == null || (!source.def.defName.StartsWith("YJZ_", System.StringComparison.Ordinal) &&
                source.TryGetComp<CompYunjianziCultivation>()?.IsYunjianzi != true)) return;

            var parts = __instance.hediffSet;
            if (!parts.HasPreventsDeath && !(ModsConfig.BiotechActive &&
                parts.pawn.genes?.HasActiveGene(GeneDefOf.Deathless) == true)) return;
            if (parts.GetBrain() != null) return;

            // Preserve normal lethal checks and let vanilla finish MakeDowned.
            // Only bypass the impossible repeat roll, never the original one.
            __state = true;
            __instance.forceDowned = true;
        }

        private static void Finalizer(Pawn_HealthTracker __instance, bool __state)
        {
            if (__state) __instance.forceDowned = false;
        }
    }
}
