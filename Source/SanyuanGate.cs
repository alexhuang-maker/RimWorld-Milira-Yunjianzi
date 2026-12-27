using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace Yunjianzi
{
    // The cells are locked when the seals open. Resolve the transfer on simulation
    // ticks even on an off-screen map, never in a rendering callback.
    internal sealed class SanyuanGate : IExposable
    {
        internal const int OpenTicks = 12, ExpireTicks = OpenTicks + 44;
        internal const float MarkSeconds = 2.6f;
        internal Pawn caller;
        internal Thing instrument;
        internal List<Pawn> team;
        internal List<IntVec3> cells;
        internal IntVec3 origin;
        internal int start;
        internal bool landed;
        internal float visibleSeconds; // Visual time only. Never delay a teleport or replay one on load.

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
            if (map==Find.CurrentMap)
                Cue(SoundDefOf.Psycast_Skip_Entry,caller.Position,.7f,.93f);
        }

        private void Cue(SoundDef sound,IntVec3 cell,float volume,float pitch)
        {
            if (sound==null) return;
            var info=SoundInfo.InMap(new TargetInfo(cell,map));
            info.volumeFactor=volume;
            info.pitchFactor=pitch;
            sound.PlayOneShot(info);
        }

        private void Touchdown(SanyuanGate gate)
        {
            // One beat for the whole formation. Let the vanilla shaker respect the player's settings.
            int count=gate.cells.Count;
            Cue(DefDatabase<SoundDef>.GetNamedSilentFail("Longjump_Land"),gate.origin,.78f,.79f);
            Cue(SoundDefOf.Psycast_Skip_Exit,gate.origin,.65f,.90f);
            var camera=Find.CameraDriver;
            if (camera==null) return;
            foreach (var cell in gate.cells)
            {
                if (!camera.CurrentViewRect.Contains(cell)) continue;
                camera.shaker.DoShake(.055f+.005f*Mathf.Min(7,count));
                break;
            }
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref gates,"yjzSanyuanGates",LookMode.Deep);
            if (Scribe.mode==LoadSaveMode.PostLoadInit)
            {
                gates ??= new List<SanyuanGate>();
                gates.RemoveAll(g => g==null || g.landed);
            }
        }

        public override void MapComponentTick()
        {
            for (int i=gates.Count-1; i>=0; i--)
            {
                var gate=gates[i];
                if (gate.landed) continue;
                int age=GenTicks.TicksGame-gate.start;
                var owner=gate.caller?.TryGetComp<CompYunjianziCultivation>();
                if (age>=SanyuanGate.ExpireTicks || owner==null || gate.caller.Map!=map || gate.instrument==null ||
                    owner.Sanyuan?.parent!=gate.instrument || gate.cells==null || gate.cells.Count==0 ||
                    gate.team==null || gate.team.Count<gate.cells.Count)
                {
                    gates.RemoveAt(i);
                    continue;
                }
                if (age<SanyuanGate.OpenTicks) continue;
                gate.landed=true;
                if (!owner.ResolveRally(gate) || map!=Find.CurrentMap) gates.RemoveAt(i);
                else Touchdown(gate);
            }
        }

        public override void MapComponentUpdate()
        {
            if (gates.Count==0 || Find.TickManager.Paused) return;
            AdvanceMarks(Mathf.Min(.10f,Time.unscaledDeltaTime));
        }

        // A 3x-speed rush must not compress the player's opportunity to locate a machine.
        internal void AdvanceMarks(float seconds)
        {
            for (int i=gates.Count-1; i>=0; i--)
            {
                var gate=gates[i];
                if (!gate.landed) continue;
                gate.visibleSeconds+=seconds;
                if (gate.visibleSeconds>=SanyuanGate.MarkSeconds || map!=Find.CurrentMap)
                    gates.RemoveAt(i);
            }
        }

        public override void MapComponentDraw()
        {
            if (gates.Count==0 || map!=Find.CurrentMap || Find.CameraDriver==null) return;
            var view=Find.CameraDriver.CurrentViewRect.ExpandedBy(4);
            foreach (var gate in gates)
            {
                int age=GenTicks.TicksGame-gate.start;
                for (int i=0;i<gate.cells.Count;i++)
                {
                    var cell=gate.cells[i];
                    if (view.Contains(cell) && cell.InBounds(map) && !cell.Fogged(map))
                    {
                        if (!gate.landed) SanyuanSealArt.Open(cell,age);
                        else SanyuanSealArt.Land(cell,gate.visibleSeconds,gate.cells.Count);
                    }
                    if (!gate.landed) continue;
                    var mech=gate.team[i];
                    if (mech?.Spawned==true && mech.Map==map && !mech.Dead && view.Contains(mech.Position)
                        && !mech.Position.Fogged(map))
                        SanyuanSealArt.Mark(mech.DrawPos,gate.visibleSeconds);
                }
            }
        }
    }
}
