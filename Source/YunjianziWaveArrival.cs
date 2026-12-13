using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    internal static class YunjianziWaveArrival
    {
        // A surface pursuit walks in from one edge. Node defenders and orbital
        // pursuers can manifest locally, but still need a route to the defenders.
        internal static List<IntVec3> FindCells(Map map, bool nodeDefense)
        {
            Pawn defender = GameComponent_YunjianziPursuit.Instance?.target;
            if (defender?.Map != map || defender.Dead || defender.Downed || defender.Faction != Faction.OfPlayer)
                defender = map.mapPawns.AllPawnsSpawned.FirstOrDefault(p => p.Faction == Faction.OfPlayer && !p.Dead && !p.Downed);
            if (defender == null) return null;

            bool edge = !nodeDefense && !map.Tile.LayerDef.isSpace;
            var traversal = TraverseParms.For(TraverseMode.PassDoors);
            bool Valid(IntVec3 c) => c.InBounds(map) && c.Standable(map) && !c.Fogged(map)
                && c.DistanceToSquared(defender.Position) > 144
                && map.reachability.CanReach(c, defender, PathEndMode.Touch, traversal);
            IntVec3 origin;
            bool found = edge
                ? CellFinder.TryFindRandomEdgeCellWith(Valid, map, 0f, out origin)
                : CellFinder.TryFindRandomCell(map, Valid, out origin);
            if (!found) return null;

            var cells = GenRadial.RadialCellsAround(origin, 9f, true)
                .Where(c => c.InBounds(map) && (!edge || c.OnEdge(map)) && Valid(c)).ToList();
            cells.Shuffle();
            return cells;
        }
    }
}
