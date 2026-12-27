using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal enum Radiance
    {
        Edge, Praise, Return, Release, Block, Break, Arrival, Push, Departure,
        Swap, Borrow, Mend, Answer, Pillar
    }

    public sealed partial class CompYunjianziCultivation
    {
        internal float PrayerLift
        {
            get
            {
                float age=HolyLight.Now-prayerStart;
                return -.085f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(age/32f))+
                    Mathf.SmoothStep(0,1,(age-22)/56f)*(.14f+.047f*Mathf.Sin(age*.057f));
            }
        }
        internal void DrawHoly(int now,CellRect view)
        {
            bool visible=view.Contains(Pawn.Position) && !Pawn.Position.Fogged(Pawn.Map);
            if (Praying)
            {
                int age=now-prayerStart;
                if(visible)HolyArt.Prayer(Pawn.DrawPos,age,PrayerLift);
                foreach(var h in mandates)
                {
                    var ally=h.pawn;
                    if(ally.Map!=Pawn.Map || !view.Contains(ally.Position) || ally.Position.Fogged(Pawn.Map) ||
                        !h.Linked || ally.Downed)continue;
                    HolyArt.Mandate(ally.DrawPos,age,ally.thingIDNumber,h.CurStageIndex,
                        h.reserve/24f,visible && Pawn.Position.InHorDistOf(ally.Position,10)?Pawn.DrawPos:default);
                }
            }
            else if (visible && wishUntil > now)
                HolyArt.Wish(Pawn.DrawPos, 1200 - (wishUntil - now));
        }
    }

    // Only the caster timers and the actual ward hediff own lasting effects.
    // Short-lived strokes never schedule damage, spend wishes or enter the save.
    public sealed partial class HolyMap
    {
        private struct Flash
        {
            internal Radiance kind;
            internal Pawn follow;
            internal Vector3 at, from;
            internal int start, life, seed;
            internal float power;
        }
        private readonly List<Flash> flashes = new List<Flash>();
        private readonly List<Hediff> wards = new List<Hediff>();

        internal void WatchWard(Hediff ward)
        {
            if (!wards.Contains(ward)) wards.Add(ward);
        }

        public override void FinalizeInit()
        {
            foreach (var pawn in map.mapPawns.AllPawnsSpawned)
            {
                var h=Hediff_HolyMandate.On(pawn);
                h?.source?.TryGetComp<CompYunjianziCultivation>()?.RememberMandate(h);
                var ward = pawn.health?.hediffSet.GetFirstHediffOfDef(HolyDefs.YJZ_HolyWard);
                if (ward != null) WatchWard(ward);
            }
        }

        private bool Known(Vector3 p)
        {
            var cell = p.ToIntVec3();
            return cell.InBounds(map) && !cell.Fogged(map);
        }

        internal void Shine(Radiance kind, Vector3 at, int life, Pawn follow = null,
            Vector3 from = default, int seed = 0, float power = 1f)
        {
            if (map != Find.CurrentMap) return;
            var view = Find.CameraDriver.CurrentViewRect.ExpandedBy(5);
            bool visible = view.Contains(at.ToIntVec3()) && Known(at);
            if (!visible && (kind != Radiance.Swap || !view.Contains(from.ToIntVec3()) || !Known(from))) return;
            if (flashes.Count >= 64 && kind != Radiance.Pillar && kind != Radiance.Answer) return;
            if (flashes.Count >= 96) flashes.RemoveAt(0);
            int now = HolyLight.Now;
            if (kind == Radiance.Block || kind == Radiance.Borrow || kind == Radiance.Praise)
            {
                int donors = 0;
                for (int i = flashes.Count - 1; i >= 0; i--)
                {
                    var past = flashes[i];
                    if (past.kind != kind || past.follow != follow) continue;
                    // Several rescues in one tick should leave one readable stack count.
                    if (kind == Radiance.Praise) { flashes.RemoveAt(i); break; }
                    if (kind == Radiance.Block && now - past.start < 6) return;
                    if (kind == Radiance.Borrow && ++donors >= 8) return;
                }
            }
            flashes.Add(new Flash { kind = kind, at = at, from = from, follow = follow,
                start = now, life = life, seed = seed, power = power });
        }

        public override void MapComponentTick()
        {
            int now = HolyLight.Now;
            for (int i = flashes.Count - 1; i >= 0; i--)
                if (now - flashes[i].start >= flashes[i].life || now < flashes[i].start)
                    flashes.RemoveAt(i);
            for (int i = wards.Count - 1; i >= 0; i--)
            {
                var ward = wards[i];
                if (ward.pawn.Map != map || !ward.pawn.health.hediffSet.hediffs.Contains(ward))
                    wards.RemoveAt(i);
            }
        }

        public override void MapComponentUpdate()
        {
            if (map != Find.CurrentMap || (casters.Count == 0 && flashes.Count == 0 && wards.Count == 0)) return;
            int now = HolyLight.Now;
            var view = Find.CameraDriver.CurrentViewRect.ExpandedBy(5);
            HolyArt.Begin();
            foreach (var c in casters)
            {
                var p = c.Pawn;
                if (p.Map == map) c.DrawHoly(now,view);
            }
            foreach (var ward in wards)
            {
                var p = ward.pawn;
                if (p.Map != map || !view.Contains(p.Position) || p.Position.Fogged(map)) continue;
                int left = ward.TryGetComp<HediffComp_Disappears>().ticksToDisappear;
                if (left > 0 && ward.Severity > 0)
                    HolyArt.Ward(p.DrawPos, left, ward.Severity / 24f);
            }
            foreach (var f in flashes)
            {
                int age = now - f.start;
                if (age < 0 || age >= f.life) continue;
                var at = f.follow?.Map == map ? f.follow.DrawPos : f.at;
                bool seen = view.Contains(at.ToIntVec3()) && Known(at);
                float t = age / (float)f.life;
                if (f.kind == Radiance.Swap)
                {
                    bool other = view.Contains(f.from.ToIntVec3()) && Known(f.from);
                    if (seen) HolyArt.Crossing(at, t, false);
                    if (other) HolyArt.Crossing(f.from, t, true);
                    if (seen && other)
                    {
                        HolyArt.Stream(at, f.from, t, 1.5f);
                        HolyArt.Stream(f.from, at, t, 1.5f);
                    }
                    continue;
                }
                if (!seen) continue;
                switch (f.kind)
                {
                    case Radiance.Edge: HolyArt.Edge(at, t, f.seed, f.power); break;
                    case Radiance.Pillar: HolyArt.Pillar(at, t, f.seed); break;
                    case Radiance.Release: HolyArt.Release(at, t, f.seed); break;
                    case Radiance.Block:
                    case Radiance.Break: HolyArt.Deflect(at, f.from, t, f.kind == Radiance.Break); break;
                    case Radiance.Praise: HolyArt.Praise(at, t, f.seed); break;
                    case Radiance.Push: HolyArt.Push(at, f.from, t); break;
                    case Radiance.Departure: HolyArt.Depart(at, t); break;
                    case Radiance.Answer: HolyArt.Answer(at, t); break;
                    case Radiance.Mend: HolyArt.Mend(at, t); break;
                    case Radiance.Arrival:
                    case Radiance.Borrow:
                    case Radiance.Return:
                        if (f.kind == Radiance.Arrival) HolyArt.Arrive(at, t);
                        if (f.kind == Radiance.Return) HolyArt.Praise(at, t, 3);
                        if (Known(f.from) && view.Contains(f.from.ToIntVec3()))
                            HolyArt.Stream(f.from, at, t, (f.seed % 2 == 0 ? 1 : -1) * (.65f + .22f * f.power));
                        break;
                }
            }
            HolyArt.Flush();
        }
    }
}
