using System.Linq;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    internal static class YunjianziMemorialSupplies
    {
        private static readonly string[] MaterialNames = {
            "Steel", "Plasteel", "ComponentIndustrial", "Jade", "YJZ_TrueJadeSteel", "ComponentSpacer", "GravlitePanel"
        };

        // Runs only during initial map generation. Move the scenario's actual
        // stacks, so loading a save never recreates or redistributes supplies.
        internal static void Distribute(Map map, IntVec3 shrine)
        {
            var crates = YunjianziMemorialLayout.Plan.furniture.Where(f => f.def.defName == "SealedCrate")
                .Select(f => (shrine + f.offset).GetEdifice(map)).OfType<Building_Crate>().ToList();
            if (crates.Count == 0) { Log.Error("[Yunjianzi] Memorial supply crates missing."); return; }
            var apron = CellRect.CenteredOn(GenStep_YunjianziOrbitalFoundation.Dock(map), 27, 27);
            var supplies = map.listerThings.AllThings.Where(t => t.def.category == ThingCategory.Item &&
                apron.Contains(t.Position) && MaterialNames.Contains(t.def.defName))
                .OrderBy(t => t.def.defName).ThenBy(t => t.thingIDNumber).ToList();
            int next = 0;
            foreach (var item in supplies)
            {
                var crate = crates[next++ % crates.Count];
                var original = item.Position;
                item.DeSpawn();
                // Vanilla Building_Crate keeps this flag when ejecting loot.
                item.SetForbidden(false, false);
                if (!crate.TryAcceptThing(item, false))
                {
                    GenPlace.TryPlaceThing(item, original, map, ThingPlaceMode.Near);
                    Log.Error("[Yunjianzi] Could not pack starting material in memorial crate: " + item.def.defName);
                }
            }
        }
    }
}
