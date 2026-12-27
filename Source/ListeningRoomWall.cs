using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Two rooms can use opposite faces of a single wall tile. In the overhead
    // view, only north/south pairs share screen space. Fit those two pieces
    // to separate half-faces when printing the map mesh. Single mounts, icons,
    // construction ghosts and minified items keep the original Graphic_Multi.
    public sealed class CompListeningRoomWall : ThingComp
    {
        private Thing FacingMount(Map map)
        {
            if (map == null || parent.Rotation.IsHorizontal) return null;
            var cell = parent.Position + parent.Rotation.FacingCell * 2;
            if (!cell.InBounds(map)) return null;
            foreach (var other in cell.GetThingList(map))
                if (other.Rotation == parent.Rotation.Opposite && other is Building b &&
                    b.TryGetComp<CompListeningRoomWall>() != null) return b;
            return null;
        }

        // An opposite face can belong to the next map section.
        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            if (!respawningAfterLoad) FacingMount(parent.Map)?.DirtyMapMesh(parent.Map);
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            FacingMount(map)?.DirtyMapMesh(map);
        }

        public override bool DontDrawParent() => parent.Spawned && FacingMount(parent.Map) != null;

        public override void PostPrintOnto(SectionLayer layer)
        {
            if (!DontDrawParent()) return;
            var graphic = parent.Graphic;
            var rot = parent.Rotation;
            var center = parent.TrueCenter() + new Vector3(0f, 0f, rot == Rot4.North ? 0.724f : -0.68f);
            Graphic.TryGetTextureAtlasReplacementInfo(graphic.MatAt(rot, parent), parent.def.category.ToAtlasGroup(),
                false, true, out var mat, out var uv, out var color);
            Printer_Plane.PrintPlane(layer, center, graphic.drawSize * 0.68f, mat, 0f, false, uv,
                new[] { color, color, color, color });
        }
    }
}
