using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    [DefOf]
    public static class ListeningRoomDefs
    {
        public static ThingDef YJZ_Decor_Crane;
        static ListeningRoomDefs() => DefOfHelper.EnsureInitializedInCtor(typeof(ListeningRoomDefs));
    }

    // Offer a second way of meeting the altar demand. Do not tag the floor as
    // isAltar or change its style: an ordinary study should keep its room role.
    [HarmonyPatch(typeof(IdeoBuildingPresenceDemand))]
    internal static class CraneShrine
    {
        static bool Prepare() => ModsConfig.IdeologyActive;

        static List<Thing> Candidates(IdeoBuildingPresenceDemand demand, Map map)
        {
            var precept = demand.parent;
            if (map == null || precept?.ideo == null || precept.ThingDef?.isAltar != true ||
                precept.ThingDef.ideoBuildingNamerBase?.defName != "NamerAltar" ||
                precept.ideo != Faction.OfPlayer?.ideos?.PrimaryIdeo) return null;
            return map.listerThings.ThingsOfDef(ListeningRoomDefs.YJZ_Decor_Crane);
        }

        static bool Installed(Thing thing) => thing is Building && thing.Spawned && thing.Faction == Faction.OfPlayer;

        [HarmonyPostfix, HarmonyPatch(nameof(IdeoBuildingPresenceDemand.BuildingPresent))]
        static void Present(IdeoBuildingPresenceDemand __instance, Map map, ref bool __result)
        {
            if (__result) return;
            var inlays = Candidates(__instance, map);
            if (inlays == null) return;
            foreach (var item in inlays)
                if (Installed(item)) { __result = true; return; }
        }

        // Mods that add more pillar styles can turn the vanilla count into a
        // list of alternatives. Saves keep that form even with only Column left.
        static bool IsColumnCount(RoomRequirement requirement) =>
            (requirement is RoomRequirement_ThingCount count && count.thingDef == ThingDefOf.Column) ||
            (requirement is RoomRequirement_ThingAnyOfCount any && any.things?.Contains(ThingDefOf.Column) == true);

        static bool Meets(RoomRequirement requirement, Room room, bool inlay) =>
            (inlay && IsColumnCount(requirement)) || (room != null && requirement.MetOrDisabled(room));

        static int Met(IdeoBuildingPresenceDemand demand, Room room, bool inlay)
        {
            if (demand.roomRequirements == null) return 0;
            int met = 0;
            foreach (var requirement in demand.roomRequirements)
                if (Meets(requirement, room, inlay)) met++;
            return met;
        }

        [HarmonyPostfix, HarmonyPatch(nameof(IdeoBuildingPresenceDemand.RequirementsSatisfied))]
        static void Satisfied(IdeoBuildingPresenceDemand __instance, Map map, ref bool __result)
        {
            if (__result || __instance.roomRequirements.NullOrEmpty()) return;
            var inlays = Candidates(__instance, map);
            if (inlays == null) return;
            foreach (var item in inlays)
            {
                if (!Installed(item)) continue;
                if (Met(__instance, __instance.GetEffectiveRoom(item), true) == __instance.roomRequirements.Count)
                {
                    __result = true;
                    return;
                }
            }
        }

        // Room tooltips and the disrespected-building alert need a target too.
        // Prefer a real altar on a tie and respect the caller's exclusion flag.
        [HarmonyPostfix, HarmonyPatch(nameof(IdeoBuildingPresenceDemand.BestBuilding))]
        static void Best(IdeoBuildingPresenceDemand __instance, Map map, bool ignoreFullyMetRequirements, ref Thing __result)
        {
            var inlays = Candidates(__instance, map);
            if (inlays.NullOrEmpty()) return;
            var room = __instance.GetEffectiveRoom(__result);
            int best = __result == null ? -1 : Met(__instance, room, false) + (room != null ? 1 : 0);
            foreach (var item in inlays)
            {
                if (!Installed(item)) continue;
                room = __instance.GetEffectiveRoom(item);
                int met = Met(__instance, room, true);
                if (ignoreFullyMetRequirements && met == __instance.roomRequirements?.Count) continue;
                int score = met + (room != null ? 1 : 0);
                if (score <= best) continue;
                __result = item;
                best = score;
            }
        }

        // Vanilla builds the missing-items list independently of RequirementsSatisfied.
        // Keep the exemption local to this target, including mixed unmet requirements.
        [HarmonyPrefix, HarmonyPatch(nameof(IdeoBuildingPresenceDemand.RoomRequirementsInfo), MethodType.Getter)]
        static bool RoomInfo(IdeoBuildingPresenceDemand __instance, ref List<string> __result)
        {
            var requirements = __instance.roomRequirements;
            if (requirements == null || !requirements.Exists(IsColumnCount)) return true;
            var map = Find.CurrentMap;
            if (Candidates(__instance, map).NullOrEmpty()) return true;
            var target = __instance.BestBuilding(map);
            if (target?.def != ListeningRoomDefs.YJZ_Decor_Crane || !Installed(target)) return true;
            var room = __instance.GetEffectiveRoom(target);
            __result = new List<string>();
            foreach (var requirement in requirements)
                if (!Meets(requirement, room, true)) __result.Add(requirement.LabelCap(room));
            return false;
        }
    }
}
