using RimWorld;
using UnityEngine;
using Verse;
using static Yunjianzi.SpringView.Art;

namespace Yunjianzi
{
    public sealed class Building_QibaoTree : Building
    {
        internal const int Cycle = 3 * GenDate.TicksPerDay;
        private int ticksLeft = Cycle;
        private int seed, observations, lastCount, jadeHeld, goldHeld;
        private ThingDef lastFruit;

        public override void PostMake()
        {
            base.PostMake();
            seed = Rand.Int;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref ticksLeft, "ticksLeft", Cycle);
            Scribe_Values.Look(ref seed, "seed");
            Scribe_Values.Look(ref observations, "observations");
            Scribe_Defs.Look(ref lastFruit, "lastFruit");
            Scribe_Values.Look(ref lastCount, "lastCount");
            Scribe_Values.Look(ref jadeHeld, "jadeHeld");
            Scribe_Values.Look(ref goldHeld, "goldHeld");
        }

        // One roll per cycle, independent of other events, saving, and moving the tree.
        internal static (ThingDef fruit, int count) Observe(int rollSeed)
        {
            Rand.PushState(rollSeed);
            try
            {
                int roll = Rand.Range(0, 100);
                if (roll >= 60) return (null, 0);
                int count = Rand.Range(0, 10) < 7 ? Rand.RangeInclusive(20, 29) : Rand.RangeInclusive(30, 50);
                return (roll < 30 ? ThingDefOf.Jade : ThingDefOf.Gold, count);
            }
            finally { Rand.PopState(); }
        }

        protected override void Tick()
        {
            base.Tick();
            if (!Spawned) return;
            if (--ticksLeft <= 0)
            {
                ticksLeft = Cycle;
                (lastFruit, lastCount) = Observe(Gen.HashCombineInt(seed, ++observations));
                if (lastFruit == ThingDefOf.Jade) jadeHeld += lastCount;
                if (lastFruit == ThingDefOf.Gold) goldHeld += lastCount;
            }
            if ((jadeHeld == 0 && goldHeld == 0) || ticksLeft % GenTicks.TickRareInterval != 0) return;
            if (jadeHeld > 0) Release(ThingDefOf.Jade, ref jadeHeld);
            if (goldHeld > 0) Release(ThingDefOf.Gold, ref goldHeld);
        }

        // Keep undelivered fruit inside the tree. Never push a drop through a wall or off the hull.
        private void Release(ThingDef fruit, ref int held)
        {
            Map map = Map;
            Room room = this.GetRoom();
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(Position, 4f, true))
            {
                if (!cell.InBounds(map) || !cell.Standable(map) || cell.GetEdifice(map) != null
                    || cell.GetTerrain(map) == TerrainDefOf.Space || cell.GetRoom(map) != room
                    || !GenSight.LineOfSight(Position, cell, map, true)) continue;
                Thing item = cell.GetFirstItem(map);
                if (item != null && (item.def != fruit || item.stackCount >= fruit.stackLimit)) continue;
                int amount = Mathf.Min(held, fruit.stackLimit - (item?.stackCount ?? 0));
                Thing drop = ThingMaker.MakeThing(fruit);
                drop.stackCount = amount;
                if (!GenPlace.TryPlaceThing(drop, cell, map, ThingPlaceMode.Direct)) continue;
                held -= amount;
                if (held == 0) return;
            }
        }

        public override string GetInspectString()
        {
            string text = base.GetInspectString();
            if (!text.NullOrEmpty()) text += "\n";
            text += "距下次观测 " + ticksLeft.ToStringTicksToPeriod();
            if (observations > 0)
                text += lastFruit == null ? "\n上次观测未结实" : $"\n上次结出{lastFruit.label} ×{lastCount}";
            if (jadeHeld + goldHeld > 0) text += $"\n树上尚存 {jadeHeld + goldHeld} 个，请在栏边腾出空地";
            return text;
        }

        private QibaoBreeze breeze;
        internal QibaoBreeze Breeze => breeze ??= new QibaoBreeze();

        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            breeze?.Release();
            breeze = null;
            base.DeSpawn(mode);
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            base.DrawAt(drawLoc, flip);
            if (!Spawned || Position.Fogged(Map)) return;
            var data = def.graphicData;
            // SpringView uses the top-left of a square sheet. Align its top edge to the portrait sprite.
            Vector3 center = drawLoc + data.drawOffset;
            center.z += (data.drawSize.y - data.drawSize.x) * .5f;
            var view = new SpringView(center, 1024, data.drawSize.x, GenTicks.TicksGame, true);
            view.Qibao(lastFruit, Cycle - ticksLeft, breeze);
        }
    }

    internal readonly partial struct SpringView
    {
        internal void Qibao(ThingDef fruit, int age, QibaoBreeze breeze)
        {
            Paint(Soft, 509, 1425, 114, 100, Aqua, .32f + .17f * Mathf.Sin(Tau * Phase(246)), 2);
            BranchLight(breeze, 278, 462, Gold, 0f);
            BranchLight(breeze, 696, 695, Aqua, .33f);
            BranchLight(breeze, 305, 940, Gold, .67f);
            for (int i = 0; i < 4; i++)
            {
                float t = Phase(207 + 13 * i, i * .29f);
                float x = 292 + 146 * i + 55 * Mathf.Sin(Tau * (t + .25f * i));
                Paint(Bead, x, 1342 - 510 * t, 17, 21, i % 2 == 0 ? Gold : Foam, .85f * Mathf.Sin(Mathf.PI * t), 3);
            }
            if (fruit == null || age >= 120) return;
            Color hue = fruit == ThingDefOf.Gold ? Gold : Aqua;
            for (int i = 0; i < 7; i++)
            {
                float t = Mathf.Clamp01((age - i * 6) / 84f);
                float x = 510 + 292 * Mathf.Cos(2.4f * i) + 44 * Mathf.Sin(Tau * t);
                Paint(StarGlint, x, 611 + 712 * t * t, 54, 76, hue, Mathf.Sin(Mathf.PI * t), 4);
            }
        }

        private void BranchLight(QibaoBreeze breeze, float x, float y, Color hue, float offset)
        {
            Vector2 shift = breeze?.Offset(x, y) ?? Vector2.zero;
            x += shift.x;
            y += shift.y;
            float light = Mathf.Pow(Mathf.Sin(Mathf.PI * Phase(311, offset)), 22);
            Paint(Soft, x, y, 138, 138, hue, .53f * light, 2);
            Paint(StarGlint, x, y, 64, 90, Foam, light, 3);
        }
    }
}
