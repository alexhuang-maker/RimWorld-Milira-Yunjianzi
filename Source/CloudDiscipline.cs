using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    // Snapshot before Kill clears guest status or changes faction. Unknown old corpses
    // keep the ordinary precept. Reviving and dying again creates a different corpse.
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    internal static class CloudCasualty
    {
        private sealed class Record { }
        private static readonly ConditionalWeakTable<Corpse, Record> enemies = new();
        private static void Prefix(Pawn __instance, out bool __state)
        {
            Pawn p = __instance;
            __state = ModsConfig.IdeologyActive && !p.Dead && p.RaceProps.Humanlike &&
                p.kindDef.isFighter && !p.IsPrisoner && !p.IsSlave && p.Faction != null &&
                Faction.OfPlayer != null && p.Faction.HostileTo(Faction.OfPlayer);
        }
        private static void Postfix(Pawn __instance, bool __state)
        {
            if (__state && __instance.Corpse is Corpse corpse) enemies.GetOrCreateValue(corpse);
        }

        [HarmonyPatch(typeof(Corpse), nameof(Corpse.ExposeData))]
        internal static class Save
        {
            private static void Postfix(Corpse __instance)
            {
                bool hostile = enemies.TryGetValue(__instance, out _);
                Scribe_Values.Look(ref hostile, "yjzHostileCombatantAtDeath");
                if (hostile && Scribe.mode == LoadSaveMode.LoadingVars) enemies.GetOrCreateValue(__instance);
            }
        }

        [HarmonyPatch(typeof(Corpse), nameof(Corpse.GiveObservedHistoryEvent))]
        internal static class Sight
        {
            private static void Postfix(Corpse __instance, Pawn observer, ref HistoryEventDef __result)
            {
                if ((__result == HistoryEventDefOf.ObservedLayingCorpse || __result == HistoryEventDefOf.ObservedLayingRottingCorpse) &&
                    observer?.Ideo != null && observer.Ideo == CloudFaith.Instance?.ideo && enemies.TryGetValue(__instance, out _))
                    __result = null;
            }
        }
    }

    // Only passive decay from SkillRecord.Interval. Skill destruction, respec
    // and other explicit negative Learn calls retain their original amounts.
    [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.Interval))]
    internal static class CloudRetention
    {
        [System.ThreadStatic] private static SkillRecord decaying;
        private static void Prefix(SkillRecord __instance, out SkillRecord __state)
        {
            __state = decaying;
            decaying = __instance;
        }
        private static void Finalizer(SkillRecord __state) => decaying = __state;

        [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.Learn))]
        internal static class Decay
        {
            private static void Prefix(SkillRecord __instance, ref float xp)
            {
                if (xp < 0 && decaying == __instance && __instance.Pawn?.Ideo != null &&
                    __instance.Pawn.Ideo == CloudFaith.Instance?.ideo) xp *= .75f;
            }
        }
    }
}
