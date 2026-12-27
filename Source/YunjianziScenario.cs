using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
namespace Yunjianzi
{
    // Kept only so existing saves can deserialize their scenario.
    public sealed class ScenPart_YunjianziSoleColonist : ScenPart
    {
        public override string Summary(Scenario scen) { return "可接纳新的同伴。"; }
    }
    internal static class YunjianziSoleColonistUtility
    {
        internal static bool RuleActive => false;
        internal static bool IsYunjianzi(Pawn p) => p?.kindDef?.defName == "YJZ_Yunjianzi";
    }
    public sealed class YunjianziStartingResearch : DefModExtension
    {
        public List<ResearchProjectDef> projects = new List<ResearchProjectDef>();
    }

    // Keep the original part name and defName for saved scenarios.
    public sealed class ScenPart_UnlockBaseMiliraResearch : ScenPart
    {
        public override string Summary(Scenario scen)
        {
            return "初始掌握精密装配、高级装配、矿物勘探、太阳熔炉、浮游单元和米莉安培育、改装等技术。"
                + (ModsConfig.OdysseyActive ? "另掌握标准逆重科技。" : "");
        }

        public override void PostGameStart()
        {
            foreach (var project in def.GetModExtension<YunjianziStartingResearch>().projects)
            {
                // FinishProject also grants prerequisites and required analyses.
                if (project != null && !project.IsFinished)
                    Find.ResearchManager.FinishProject(project, doCompletionDialog: false, null,
                        doCompletionLetter: false);
            }
        }
    }

    // Game.InitNewGame applies faction and ideology grants after scenario parts.
    // Only this starting rule replaces those grants, including free techprints.
    [HarmonyPatch(typeof(ResearchUtility), nameof(ResearchUtility.ApplyPlayerStartingResearch))]
    internal static class YunjianziScenarioResearchPatch
    {
        private static bool Prefix() => Find.GameInitData == null ||
            Find.Scenario?.AllParts.Any(p => p is ScenPart_UnlockBaseMiliraResearch) != true;
    }
}
