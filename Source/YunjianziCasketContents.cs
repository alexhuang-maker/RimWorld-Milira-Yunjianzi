using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed class ITab_YunjianziCasketContents : ITab_ContentsBase
    {
        public ITab_YunjianziCasketContents()
        {
            labelKey="TabTransporterContents";
            containedItemsKey="ContainedItems";
            // These are spawned stacks, not a ThingOwner. Draw explicit
            // withdrawal buttons in place of the generic discard controls.
            canRemoveThings=false;
        }
        public override bool IsVisible => SelThing is Building_TreasureCasket storage && storage.Spawned && storage.StorageAvailable;
        public override IList<Thing> container => Contents(SelThing as Building_Storage);
        internal static List<Thing> Contents(Building_Storage storage) => storage?.Spawned==true
            ? storage.slotGroup.HeldThings.OrderBy(t=>t.LabelCap.ToString()).ToList() : new List<Thing>();

        protected override void UpdateSize() => size.y = Mathf.Min(450f, PaneTopY - 34f);

        protected override void FillTab()
        {
            // Native item rows draw light text and their own icons. Use dark wood
            // under them and keep the top right clear for the tab's close button.
            var list = new Rect(5, 29, size.x - 10, size.y - 34);
            Widgets.DrawBoxSolid(list, BookInk.Ink);
            CloudBookFrame.Frame(list, BookInk.Umber);
            var title = new Rect(5, 4, size.x - 37, 26);
            BookInk.Strip(title);
            var saved = GUI.color;
            var anchor = Text.Anchor;
            GUI.color = BookInk.Walnut;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(title, SelThing.LabelShortCap.Truncate(title.width - 24));
            Text.Anchor = anchor;
            GUI.color = saved;
            base.FillTab();
        }

        protected override void DoItemsLists(Rect rect, ref float y)
        {
            var chest = SelThing as Building_TreasureCasket;
            var items = Contents(chest);
            Widgets.BeginGroup(rect);
            Widgets.ListSeparator(ref y, rect.width, containedItemsKey.Translate());
            if (items.Count == 0) Widgets.NoneLabel(ref y, rect.width);
            foreach (Thing item in items)
            {
                float top = y;
                tmpSingleThing.Clear();
                tmpSingleThing.Add(item);
                DoThingRow(item.def, item.stackCount, tmpSingleThing, rect.width - 124f, ref y, null);
                tmpSingleThing.Clear();
                if (item.stackCount > 1 && BookInk.ActionButton(new Rect(rect.width - 120f, top, 66f, 26f), "取部分", BookInk.Umber))
                    Find.WindowStack.Add(new Dialog_Slider("取出" + item.LabelNoCount + "的数量", 1,
                        item.stackCount, n => Withdraw(chest, item, n)));
                if (BookInk.ActionButton(new Rect(rect.width - 50f, top, 50f, 26f), "取出", BookInk.Jade))
                    Withdraw(chest, item, item.stackCount);
            }
            Widgets.EndGroup();
        }

        static void Withdraw(Building_TreasureCasket chest, Thing item, int count)
        {
            string error = TryWithdraw(chest, item, count);
            if (error != null) Messages.Message(error, MessageTypeDefOf.RejectInput, false);
        }

        internal static string TryWithdraw(Building_TreasureCasket chest, Thing item, int count)
        {
            // The dialog can outlive the selection, stack or building.
            if (chest?.Spawned != true || !chest.StorageAvailable || chest.Faction != Faction.OfPlayer ||
                item?.Spawned != true || item.GetSlotGroup()?.parent != chest || count < 1 || count > item.stackCount)
                return "匣中物品已变动，请重新选择。";
            Map map = chest.Map;
            if (map.reservationManager.IsReservedByAnyoneOf(item, Faction.OfPlayer))
                return "有人正在使用这组物品。";
            foreach (var cell in GenAdj.CellsAdjacentCardinal(chest).Concat(GenAdj.CellsAdjacent8Way(chest)))
            {
                if (!cell.InBounds(map) || cell.Fogged(map) || !cell.Standable(map) || cell.GetSlotGroup(map) != null ||
                    cell.GetItemCount(map) > 0 || GenPlace.HaulPlaceBlockerIn(item, cell, map, true) != null ||
                    !GenSight.LineOfSight(chest.Position, cell, map)) continue;
                IntVec3 source = item.Position;
                bool forbidden = item.IsForbidden(Faction.OfPlayer);
                Thing part = item.SplitOff(count);
                if (!GenPlace.TryPlaceThing(part, cell, map, ThingPlaceMode.Direct))
                {
                    if (!item.Spawned || !item.TryAbsorbStack(part, true)) GenSpawn.Spawn(part, source, map);
                    break;
                }
                if (forbidden) part.SetForbidden(true, false);
                return null;
            }
            return "请先在宝匣旁留出一格空地。";
        }
    }
}
