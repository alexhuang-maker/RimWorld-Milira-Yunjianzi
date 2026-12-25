#if NET10_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MilianModification;
using Verse;
using U = MilianModification.MilianModificationUtility;
using Slot = MilianModification.ComponentSlot;

namespace Yunjianzi
{
    // Only Shenji use a single torso slot. Leave the shared Milian definitions intact.
    [HarmonyPatch]
    internal static class ShenjiChest
    {
        private const Slot Chest = Slot.TorsoA, Legacy = Slot.TorsoB;
        // The original second chest key stores an accessory on Shenji, including in saves.
        private static bool IsAccessory(MilianComponentDef def) => def?.milianComponent.possibleSlots.Contains(Slot.Accessory) == true;
        private static bool Single(Pawn pawn) => pawn?.TryGetComp<CompYunjianziShenji>() != null;

        internal static void Migrate(Pawn pawn)
        {
            var comp = pawn.TryGetComp<CompModification>();
            if (comp == null || !pawn.Spawned) return;
            var installed = comp.componentSlotInstalled;
            var pending = comp.componentSlotInRecipe;
            var uninstall = comp.slotUninstallRecipe;
            if (!installed.ContainsKey(Legacy) && !pending.ContainsKey(Legacy) && !uninstall.ContainsKey(Legacy)) return;

            // Old native two-slot fittings have two entries pointing at ONE physical item.
            installed.TryGetValue(Chest, out var first);
            installed.TryGetValue(Legacy, out var second);
            if (first != null && second != null && !IsAccessory(second) && first != second)
            {
                var drop = first.defName == "YJZ_ReactorDamaged" && second.defName == "YJZ_ReactorIntact"
                    ? Chest : Legacy;
                var removed = installed[drop];
                if (pawn.Faction == RimWorld.Faction.OfPlayer) comp.Notify_SlotUninstalled(drop);
                else comp.RemoveSlot(drop, true);
                var effects = pawn.health.hediffSet.hediffs;
                for (int i = effects.Count-1; i >= 0; i--)
                    if (effects[i].def == removed.milianComponent.installHediff)
                        pawn.health.RemoveHediff(effects[i]);
            }
            Fold(installed);
            Fold(pending);
            Fold(uninstall);
            installed.TryGetValue(Chest, out var kept);
            if (pending.TryGetValue(Chest, out var next) && next == kept) pending.Remove(Chest);
            if (uninstall.TryGetValue(Chest, out var old) && old != kept) uninstall.Remove(Chest);
        }

        private static void Fold(Dictionary<Slot,MilianComponentDef> entries)
        {
            if (!entries.TryGetValue(Legacy, out var value) || IsAccessory(value)) return;
            entries.Remove(Legacy);
            if (value != null) entries.TryAdd(Chest, value);
        }

        [HarmonyPrefix, HarmonyPatch(typeof(ITab_Pawn_MilianModification), nameof(ITab_Pawn_MilianModification.DrawComponentSlot))]
        private static void Label(ITab_Pawn_MilianModification __instance, Slot slot, ref string slotLabel)
        {
            if (slot == Legacy && Single(__instance.Comp?.parent as Pawn))
                slotLabel = "Milian.AccessorySlot".Translate();
        }

        // Keep the original discovery, availability and duplicate checks. Route only the
        // clicked menu action to its own destination, never a later order from the other slot.
        [ThreadStatic] private static Pawn extraAccessoryTarget;

        [HarmonyPrefix, HarmonyPatch(typeof(U), nameof(U.GetComponentInstallFloatMenu))]
        private static bool Menu(Pawn pawn, Slot slot, ref List<FloatMenuOption> __result)
        {
            if (slot != Legacy || !Single(pawn)) return true;
            __result = U.GetComponentInstallFloatMenu(pawn, Slot.Accessory);
            foreach (var option in __result)
            {
                var action = option.action;
                if (action == null) continue;
                option.action = () =>
                {
                    var previous = extraAccessoryTarget;
                    extraAccessoryTarget = pawn;
                    try { action(); }
                    finally { extraAccessoryTarget = previous; }
                };
            }
            return false;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(U), nameof(U.AddSlotToInstallRecipe))]
        private static bool Queue(Pawn pawn, ref Slot slot, MilianComponentDef componentDef)
        {
            // Clipboard entries can cross between ordinary Milian and Shenji.
            if (!Single(pawn)) return slot != Legacy || !IsAccessory(componentDef);
            if (slot == Slot.Accessory && pawn == extraAccessoryTarget) slot = Legacy;
            return slot == Legacy ? IsAccessory(componentDef) : componentDef.milianComponent.possibleSlots.Contains(slot);
        }

        [HarmonyPrefix, HarmonyPatch(typeof(U), nameof(U.InstallComponent))]
        private static bool Install(Pawn milian, MilianComponentDef component)
        {
            if (!Single(milian)) return true;
            var orders = milian.GetComp<CompModification>().componentSlotInRecipe;
            if (IsAccessory(component))
                return (orders.TryGetValue(Legacy, out var extra) && extra == component) ||
                    (orders.TryGetValue(Slot.Accessory, out var main) && main == component);
            if (!component.milianComponent.possibleSlots.Contains(Chest)) return true;
            return orders.TryGetValue(Chest, out var order) && order == component;
        }

        // Native "occupy all" torso parts must not write to the accessory key, even
        // temporarily. All three order methods take the target pawn as argument zero.
        [HarmonyPatch]
        private static class NativeSlotCount
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(U), nameof(U.AddSlotToInstallRecipe));
                yield return AccessTools.Method(typeof(U), nameof(U.AddSlotToUninstallRecipe));
                yield return AccessTools.Method(typeof(U), nameof(U.AddSlotsToUninstallRecipeSync));
            }

            private static bool ReserveBoth(bool original, Pawn pawn) => original && !Single(pawn);

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var field = AccessTools.Field(typeof(MilianComponent), nameof(MilianComponent.occupyAllPossibleSlots));
                foreach (var instruction in instructions)
                {
                    yield return instruction;
                    if (!instruction.LoadsField(field)) continue;
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(NativeSlotCount), nameof(ReserveBoth)));
                }
            }
        }
    }
}
#endif
