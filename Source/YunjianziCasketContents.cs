using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    public sealed class ITab_YunjianziCasketContents : ITab_ContentsBase
    {
        public ITab_YunjianziCasketContents()
        {
            labelKey="TabTransporterContents";
            containedItemsKey="ContainedItems";
            canRemoveThings=false;
        }
        public override bool IsVisible => SelThing is Building_TreasureCasket storage && storage.Spawned && storage.StorageAvailable;
        public override IList<Thing> container => Contents(SelThing as Building_Storage);
        internal static List<Thing> Contents(Building_Storage storage) => storage?.Spawned==true
            ? storage.slotGroup.HeldThings.OrderBy(t=>t.LabelCap.ToString()).ToList() : new List<Thing>();
    }
}
