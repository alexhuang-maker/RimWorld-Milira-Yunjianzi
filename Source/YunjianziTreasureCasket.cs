using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    /// <summary>
    /// A 3x3 high-capacity storage building. Capacity is governed by the
    /// vanilla maxItemsInCell setting on its ThingDef (112 x 9 cells).
    /// </summary>
    public class Building_TreasureCasket : Building_Storage
    {
        public const int StackCapacity = 1008;

        public virtual bool StorageAvailable => true;
        public int StorageStackCapacity => def.building.maxItemsInCell * def.size.x * def.size.z;
        public override IEnumerable<Gizmo> GetGizmos()
        {
            // Building_Storage appends one selection command per stack. Use the
            // contents tab for these so a full hold cannot cover the screen.
            foreach (var command in base.GetGizmos())
            {
                if (command is Command_SelectStorage) yield break;
                if (command != null) yield return command;
            }
        }

        public virtual int StoredStackCount
        {
            get
            {
                if (!Spawned || Map == null)
                {
                    return 0;
                }

                int count = 0;
                foreach (IntVec3 cell in GenAdj.OccupiedRect(Position, Rotation, def.Size))
                {
                    if (!cell.InBounds(Map))
                    {
                        continue;
                    }

                    var things = cell.GetThingList(Map);
                    for (int i = 0; i < things.Count; i++)
                    {
                        Thing thing = things[i];
                        if (thing != this && thing.def.category == ThingCategory.Item)
                        {
                            count++;
                        }
                    }
                }

                return count;
            }
        }
    }

    /// <summary>
    /// Items stored in the casket remain ordinary spawned map items so vanilla
    /// hauling, selection and storage logic keep working, but their map graphic
    /// and stack-count overlay are suppressed. This makes them appear to be
    /// inside the casket instead of piled on its lid.
    /// </summary>
    public static class TreasureCasketDrawUtility
    {
        public static bool IsStoredInCasket(Thing thing)
        {
            if (thing == null || thing.def.category != ThingCategory.Item || !thing.Spawned)
            {
                return false;
            }

            var storage = thing.GetSlotGroup()?.parent;
            return storage is Building_TreasureCasket;
        }
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.Print))]
    public static class Patch_TreasureCasket_HidePrintedItems
    {
        public static bool Prefix(Thing __instance)
        {
            return !TreasureCasketDrawUtility.IsStoredInCasket(__instance);
        }
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.DynamicDrawPhaseAt))]
    public static class Patch_TreasureCasket_HideRealtimeItems
    {
        public static bool Prefix(Thing __instance)
        {
            return !TreasureCasketDrawUtility.IsStoredInCasket(__instance);
        }
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.DrawGUIOverlay))]
    public static class Patch_TreasureCasket_HideItemLabels
    {
        public static bool Prefix(Thing __instance)
        {
            return !TreasureCasketDrawUtility.IsStoredInCasket(__instance);
        }
    }

    // Change the temperature seen by cargo only, never the room or its occupants.
    [HarmonyPatch(typeof(Thing), nameof(Thing.AmbientTemperature), MethodType.Getter)]
    internal static class Patch_InheritanceChest_Cooling
    {
        static void Postfix(Thing __instance, ref float __result)
        {
            if (__result > -10f && __instance.def.category == ThingCategory.Item && __instance.Spawned &&
                __instance.GetSlotGroup()?.parent is Building_YunjianziInheritanceChest chest && chest.StorageReady)
                __result = Math.Max(-10f, __result - 50f);
        }
    }
}
