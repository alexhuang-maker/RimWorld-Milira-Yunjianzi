using AriandelLibrary.FA;
using FacialAnimation;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi.FA
{
    [StaticConstructorOnStartup]
    internal static class FacialAnimationBootstrap
    {
        static FacialAnimationBootstrap() =>
            new Harmony("alex.miliraprivateexpansion.yunjianzi.facialanimation")
                .PatchAll(typeof(FacialAnimationBootstrap).Assembly);
    }

    // Keep FA optional. Only the iris changes on inheritance. Milira still
    // controls blinking, eye tracking, battle expressions and injuries.
    [HarmonyPatch]
    internal static class InheritedEyes
    {
        private static readonly Color Lake = new Color32(98, 197, 232, 255);

        internal static bool Apply(EyeballControllerComp eyes, CompYunjianziCultivation cultivation)
        {
            if (eyes == null || cultivation?.HasOpenedBoundScroll != true) return false;
            var type = DefDatabase<EyeballTypeDef>.GetNamedSilentFail("Milira_EyeNormal_E");
            if (type == null) return false;
            if (eyes.FaceType == type && eyes.FaceColor == Lake && eyes.FaceSecondColor == Lake) return true;
            eyes.InitializeIfNeed();
            eyes.FaceType = type;
            eyes.FaceColor = Lake;
            eyes.FaceSecondColor = Lake;
            eyes.SetDirty();
            return true;
        }

        private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(CompYunjianziCultivation), "AcceptInheritance");
            yield return AccessTools.Method(typeof(CompYunjianziCultivation), nameof(CompYunjianziCultivation.PostSpawnSetup));
        }

        [HarmonyPostfix]
        private static void Refresh(CompYunjianziCultivation __instance)
        {
            var pawn = __instance.Pawn;
            if (pawn?.kindDef?.defName != "YJZ_Yunjianzi" || !__instance.HasOpenedBoundScroll) return;
            var eyes = pawn.TryGetComp<EyeballControllerComp>();
            if (!Apply(eyes, __instance)) return;
            eyes.ReloadIfNeed();
            pawn.Drawer.renderer.SetAllGraphicsDirty();
            PortraitsCache.SetDirty(pawn);
        }
    }

    // Ariandel's normal NPCFA route intentionally requires a registered unique
    // NPC instance. Character Editor can create unregistered duplicate previews,
    // so bind the face by PawnKindDef as well. This keeps every test generation
    // visually identical without weakening the persistent unique identity system.
    [HarmonyPatch(typeof(FacialAnimationControllerComp), "GatherPawnParam")]
    [HarmonyPriority(Priority.Last)]
    internal static class Patch_FacialAnimationControllerComp_GatherPawnParam
    {
        private static void Postfix(FacialAnimationControllerComp __instance)
        {
            Pawn pawn = __instance == null ? null : __instance.parent as Pawn;
            if (pawn == null || pawn.kindDef == null || pawn.kindDef.defName != "YJZ_Yunjianzi")
            {
                return;
            }

            var cultivation = pawn.TryGetComp<CompYunjianziCultivation>();
            foreach (ThingComp comp in pawn.AllComps)
            {
                if (comp is EyeballControllerComp eyes && InheritedEyes.Apply(eyes, cultivation)) continue;
                FATools_NPC.TrySetNPCFaceType(pawn, comp, "Yunjianzi");
            }
        }
    }
}
