using System.Collections.Generic;
using Verse;

namespace Yunjianzi
{
    // The cells are locked when the seals open. Resolve the transfer on simulation
    // ticks even on an off-screen map, never in a rendering callback.
    internal sealed class SanyuanGate : IExposable
    {
        internal const int OpenTicks = 12, Life = OpenTicks + 44;
        internal Pawn caller;
        internal Thing instrument;
        internal List<Pawn> team;
        internal List<IntVec3> cells;
        internal IntVec3 origin;
        internal int start;
        internal bool landed;

        public void ExposeData()
        {
            Scribe_References.Look(ref caller,"caller");
            Scribe_References.Look(ref instrument,"instrument");
            Scribe_Collections.Look(ref team,"team",LookMode.Reference);
            Scribe_Collections.Look(ref cells,"cells",LookMode.Value);
            Scribe_Values.Look(ref origin,"origin");
            Scribe_Values.Look(ref start,"start");
            Scribe_Values.Look(ref landed,"landed");
        }
    }

    public sealed class MapComponent_SanyuanGates : MapComponent
    {
        private List<SanyuanGate> gates = new List<SanyuanGate>();
        public MapComponent_SanyuanGates(Map map) : base(map) { }

        internal bool Opening(Pawn caller)
        {
            foreach (var gate in gates)
                if (!gate.landed && gate.caller == caller) return true;
            return false;
        }

        internal void Open(Pawn caller, Thing instrument, List<Pawn> team, List<IntVec3> cells)
        {
            gates.Add(new SanyuanGate
            {
                caller=caller, instrument=instrument, team=team, cells=cells,
                origin=caller.Position, start=GenTicks.TicksGame
            });
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref gates,"yjzSanyuanGates",LookMode.Deep);
            if (Scribe.mode==LoadSaveMode.PostLoadInit) gates ??= new List<SanyuanGate>();
        }

        public override void MapComponentTick()
        {
            for (int i=gates.Count-1; i>=0; i--)
            {
                var gate=gates[i];
                int age=GenTicks.TicksGame-gate.start;
                if (age>=SanyuanGate.Life || gate.cells==null || gate.cells.Count==0)
                {
                    gates.RemoveAt(i);
                    continue;
                }
                if (gate.landed) continue;
                var owner=gate.caller?.TryGetComp<CompYunjianziCultivation>();
                if (owner==null || gate.caller.Map!=map || gate.instrument==null ||
                    owner.Sanyuan?.parent!=gate.instrument || gate.team==null || gate.team.Count<gate.cells.Count)
                {
                    gates.RemoveAt(i);
                    continue;
                }
                if (age<SanyuanGate.OpenTicks) continue;
                gate.landed=true;
                if (!owner.ResolveRally(gate)) gates.RemoveAt(i);
            }
        }

        public override void MapComponentDraw()
        {
            if (gates.Count==0 || map!=Find.CurrentMap || Find.CameraDriver==null) return;
            var view=Find.CameraDriver.CurrentViewRect.ExpandedBy(2);
            foreach (var gate in gates)
            {
                int age=GenTicks.TicksGame-gate.start;
                foreach (var cell in gate.cells)
                    if (view.Contains(cell) && cell.InBounds(map) && !cell.Fogged(map))
                        SanyuanSealArt.Draw(cell,age);
            }
        }
    }
}