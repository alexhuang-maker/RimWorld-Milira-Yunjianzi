using RimWorld;
using Verse;

namespace Yunjianzi
{
    internal static class YunjianziChestLoot
    {
        // Like vanilla Building_Crate.EjectContents, keep loot off buildings.
        // Also exclude storage zones so released stacks can be hauled away.
        // Failed drops remain saved in the owner and can be retried safely.
        internal static bool DropOutside(ThingOwner contents, Building chest) =>
            contents.TryDropAll(chest.Position, chest.Map, ThingPlaceMode.Near,
                (thing, count) => thing.SetForbidden(false, false),
                cell => cell.GetEdifice(chest.Map) == null && cell.GetSlotGroup(chest.Map) == null);
    }

}
