using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    // Knowledge is colony-wide and persists after the cultivator leaves the map.
    public sealed class YunjianziArtifactKnowledge : GameComponent
    {
        private List<string> unlockedProjects = new List<string>();

        public YunjianziArtifactKnowledge(Game game) { }

        internal bool Contains(string project) => unlockedProjects?.Contains(project) == true;

        internal void Unlock(string project)
        {
            if (unlockedProjects == null) unlockedProjects = new List<string>();
            if (!unlockedProjects.Contains(project)) unlockedProjects.Add(project);
        }

        public override void FinalizeInit()
        {
            base.FinalizeInit();
            // Older versions let any pawn equip artifacts. Wait for all gear,
            // realm hediffs, and saved path selections to finish loading.
            foreach (var pawn in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive.ToArray())
            {
                YunjianziDaoArtifacts.ReturnUnattuned(pawn);
                YunjianziDaoArtifacts.ResolveLegacySlots(pawn);
            }
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref unlockedProjects, "yjz_artifactRecipes", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && unlockedProjects == null)
                unlockedProjects = new List<string>();
        }
    }

    internal static class ArtifactCrafting
    {
        internal static readonly Dictionary<string,string> Recipes = new()
        {
            {"YJZ_Make_WindBell",YunjianziSkills.WindBell},
            {"YJZ_Make_WaterJade",YunjianziSkills.Jade},
            {"YJZ_Make_WishNecklace",YunjianziSkills.Necklace},
            {"YJZ_Make_FireGourd",YunjianziSkills.FireGourd},
            {"YJZ_Make_SanyuanMiyi",YunjianziSkills.SanyuanMiyi},
            {"YJZ_Make_CloudSwordArray",YunjianziSkills.CloudSwordArray},
            {"YJZ_Make_JiuxiaoXianxu",YunjianziSkills.JiuxiaoXianxu}
        };

        internal static bool IsArtifact(string skill) => Recipes.ContainsValue(skill);

        internal static void UnlockLearned(IEnumerable<string> skills)
        {
            var knowledge = Current.Game?.GetComponent<YunjianziArtifactKnowledge>();
            if (knowledge == null || skills == null) return;
            foreach (string skill in skills)
                if (skill==YunjianziSkills.Alchemy || IsArtifact(skill)) knowledge.Unlock(skill);
        }

        internal static bool Allowed(RecipeDef recipe) =>
            recipe?.defName==null || !Recipes.TryGetValue(recipe.defName,out var skill) ||
            Current.Game?.GetComponent<YunjianziArtifactKnowledge>()?.Contains(skill)==true;
    }

    [HarmonyPatch(typeof(RecipeDef),nameof(RecipeDef.AvailableNow),MethodType.Getter)]
    internal static class Patch_ArtifactRecipes
    {
        static void Postfix(RecipeDef __instance,ref bool __result)
        {
            if(__result)__result=ArtifactCrafting.Allowed(__instance);
        }
    }
}
