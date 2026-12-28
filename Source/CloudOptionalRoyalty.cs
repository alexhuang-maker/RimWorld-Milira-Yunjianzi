using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    // The 1.7 Milira packages conditionally load the imperial quest XML but
    // declare five corresponding fields unconditionally. No changes to their
    // assemblies, to any vanilla Def, or to installations with Royalty.
    internal static class CloudOptionalRoyalty
    {
        private const string Church="Milira.MiliraDefOf", Machines="MilianModification.MilianDefOf";
        internal static void Install()
        {
            if (ModsConfig.RoyaltyActive) return;
            var harmony=new Harmony("alex.miliraprivateexpansion.yunjianzi.optionalroyalty");
            HarmonyMethod Hook(string name)=>new(typeof(CloudOptionalRoyalty),name);
            harmony.Patch(AccessTools.Method(typeof(DefOfHelper),"BindDefsFor"),
                postfix:Hook(nameof(Guards)),transpiler:Hook(nameof(FieldsForExpansion)));
            var storyteller=AccessTools.TypeByName("Milira.StorytellerComp_RandomMiliraQuest");
            if (storyteller!=null)
                harmony.Patch(AccessTools.Constructor(storyteller),postfix:Hook(nameof(AvailableScripts)));
            var rescue=AccessTools.TypeByName("Milira.QuestNode_Root_FallenAngel");
            if (rescue!=null)
                harmony.Patch(AccessTools.DeclaredMethod(rescue,"GeneratePawn"),transpiler:Hook(nameof(Arrival)));
        }

        private static IEnumerable<CodeInstruction> FieldsForExpansion(IEnumerable<CodeInstruction> instructions)
        {
            var get=AccessTools.Method(typeof(Type),nameof(Type.GetFields),new[]{typeof(BindingFlags)});
            foreach (var op in instructions)
            {
                if (op.Calls(get))
                {
                    op.opcode=OpCodes.Call;
                    op.operand=AccessTools.Method(typeof(CloudOptionalRoyalty),nameof(AvailableFields));
                }
                yield return op;
            }
        }

        private static FieldInfo[] AvailableFields(Type type, BindingFlags flags)
        {
            var fields=type.GetFields(flags);
            return type.FullName switch {
                Church=>fields.Where(f=>f.Name is not ("Abasia" or "Milira_MilianSpecific_WorldMap" or "Milira_Cluster_WorldMap")).ToArray(),
                Machines=>fields.Where(f=>f.Name is not ("Empire_Fighter_Trooper" or "Empire_Fighter_Cataphract")).ToArray(),
                _=>fields
            };
        }

        private static void Guards(Type type)
        {
            if (type.FullName!=Machines) return;
            foreach (var kind in new[]{"Trooper","Cataphract"})
                type.GetField("Empire_Fighter_"+kind)?.SetValue(null,
                    DefDatabase<PawnKindDef>.GetNamedSilentFail("Milira_Church_"+kind));
        }

        private static void AvailableScripts(List<QuestScriptDef> ___questScriptDefs) =>
            ___questScriptDefs.RemoveAll(s=>s==null);

        // FallenAngel already downs the arrival. Omit only the extra Royalty illness.
        private static IEnumerable<CodeInstruction> Arrival(IEnumerable<CodeInstruction> instructions)
        {
            var adjust=AccessTools.Method(typeof(HealthUtility),nameof(HealthUtility.AdjustSeverity));
            foreach (var op in instructions)
            {
                if (op.Calls(adjust)) op.operand=AccessTools.Method(typeof(CloudOptionalRoyalty),nameof(AdjustIfPresent));
                yield return op;
            }
        }
        private static void AdjustIfPresent(Pawn pawn,HediffDef effect,float strength)
        {
            if (effect!=null) HealthUtility.AdjustSeverity(pawn,effect,strength);
        }
    }
}
