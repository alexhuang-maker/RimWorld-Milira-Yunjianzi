using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    [DefOf]
    public static class JadeGardenDefs
    {
        public static ThingDef YJZ_Building_JadeHerbBasin, YJZ_AlchemyFurnace;
        public static ThingDef YJZ_Plant_CloudRice, YJZ_Plant_MoonOrchid, YJZ_Plant_Lingzhi;
        public static HediffDef YJZ_JadeComfort;
        static JadeGardenDefs() => DefOfHelper.EnsureInitializedInCtor(typeof(JadeGardenDefs));
    }

    internal enum SpringFocus { Default, Garden, Practice, Home }

    // A courtyard can receive both kinds of power but only one priority.
    // Its local pool takes precedence, even inside the gate's direct radius.
    internal readonly struct SpringLink
    {
        internal readonly CompJadeSpring pool, gate;
        internal CompJadeSpring Source => pool ?? gate;
        internal SpringFocus Focus => Source?.Focus ?? SpringFocus.Default;
        internal bool Active => Source != null;
        internal float PracticeSpeed => (pool != null ? .25f : 0) + (gate != null ? .5f : 0)
            + (Focus == SpringFocus.Practice ? .25f : 0);
        internal float Growth => (pool != null ? .25f : 0) + (gate != null ? .35f : 0)
            + (Focus == SpringFocus.Garden ? .30f : 0);
        internal int FurnacePercent => (pool != null ? 15 : 0) + (gate != null ? 25 : 0)
            + (Focus == SpringFocus.Garden ? 20 : 0);
        internal int RestPerHour => (pool != null ? 1 : 0) + (gate != null ? 1 : 0)
            + (Focus == SpringFocus.Home ? 2 : 0);
        internal string Name => !Active ? "未接通" : (pool != null ? gate != null ? "池仪合流" : "聚元池" : "问道仪")
            + " · " + CompJadeSpring.Caption(Focus);

        internal SpringLink(CompJadeSpring pool, CompJadeSpring gate)
        {
            this.pool = pool;
            this.gate = gate;
        }

        internal static SpringLink At(Thing t) => t?.Spawned == true && t.Faction == Faction.OfPlayer
            ? t.Map.GetComponent<JadeCourtyards>().At(t.Position) : default;
    }

    public sealed partial class JadeCourtyards : MapComponent
    {
        // Rebuilt by the two existing structures' comps on spawn, including old saves.
        internal readonly List<CompJadeSpring> nodes = new List<CompJadeSpring>();
        public JadeCourtyards(Map map) : base(map) { }

        internal CompJadeSpring Primary
        {
            get
            {
                CompJadeSpring first = null;
                foreach (var node in nodes)
                    if (node.IsGate && node.parent.Faction == Faction.OfPlayer &&
                        (first == null || node.parent.thingIDNumber < first.parent.thingIDNumber)) first = node;
                return first;
            }
        }

        // Physical walls stop local effects but not transmission between jade cores.
        // Rebuild the shortest relay paths only when a station changes state.
        private readonly Queue<CompJadeSpring> pending = new Queue<CompJadeSpring>();
        internal bool routesDirty = true;
        internal void RefreshRoutes()
        {
            foreach (var node in nodes)
            {
                bool online = node.Online;
                if (online == node.live && node.location == node.parent.Position) continue;
                routesDirty = true;
                node.live = online;
                node.location = node.parent.Position;
            }
            if (!routesDirty) return;
            routesDirty = false;
            foreach (var node in nodes)
            {
                node.upstream = null;
                node.hops = 0;
                if (node.IsGate && node.live) pending.Enqueue(node);
            }
            while (pending.Count > 0)
            {
                var source = pending.Dequeue();
                foreach (var next in nodes)
                {
                    if (!next.live || next.IsGate || next.upstream != null ||
                        !next.location.InHorDistOf(source.location, CompJadeSpring.RelayRadius)) continue;
                    next.upstream = source;
                    next.hops = source.hops + 1;
                    pending.Enqueue(next);
                }
            }
        }

        internal SpringLink At(IntVec3 cell)
        {
            if (nodes.Count == 0 || !cell.InBounds(map)) return default;
            RefreshRoutes();
            return AtCurrentRoutes(cell);
        }

        // Gate defense resolves several positions in one pass after RefreshRoutes.
        private SpringLink AtCurrentRoutes(IntVec3 cell)
        {
            CompJadeSpring pool = null, gate = null;
            int best = int.MaxValue;
            foreach (var node in nodes)
            {
                if (!node.live) continue;
                if (node.IsGate) { gate = node; continue; }
                int d = node.location.DistanceToSquared(cell);
                if (d > best || (d == best && node.parent.thingIDNumber >= pool.parent.thingIDNumber) ||
                    !node.Covers(cell)) continue;
                pool = node;
                best = d;
            }
            if (gate != null && pool?.upstream == null && !gate.Covers(cell)) gate = null;
            return new SpringLink(pool, gate);
        }

        internal int Realm
        {
            get
            {
                int best = 0;
                foreach (var c in map.GetComponent<HolyMap>().casters)
                    if (c.HasOpenedBoundScroll && c.Pawn.Map == map && c.Pawn.Faction == Faction.OfPlayer && !c.Pawn.Dead)
                        best = Mathf.Max(best, c.Realm);
                return best;
            }
        }

        // Only actual performances reach the other courtyards. Several instruments
        // playing at once must not award multiple intervals of recreation.
        public override void MapComponentTick()
        {
            if (nodes.Count == 0) return;
            int now = Find.TickManager.TicksGame;
            if (now % 30 == 0) TickGateWards(now);
            if (now % 60 == 0) Soothe();
            if (now % 120 == 0) TendCourtyards(now);
            if (now % 250 != 0) return;
            foreach (var node in nodes) node.GatherSpirit();
            var zither = YJZGuzhengDefOf.YJZ_Building_Guzheng;
            var players = map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p.Dead || p.Drafted || p.InMentalState || p.needs == null) continue;
                var link = At(p.Position);
                if (!link.Active) continue;
                if (p.needs.rest?.Resting == true && p.InBed())
                {
                    p.needs.rest.CurLevel += link.RestPerHour * .001f;
                    continue;
                }
                if (zither == null || p.needs.joy == null || p.Downed || !p.Awake()) continue;
                foreach (var t in map.listerThings.ThingsOfDef(zither))
                {
                    if (t is not Building_MusicalInstrument z || !z.IsBeingPlayed ||
                        p.CurJob?.targetA.Thing == t || p.CurJob?.targetC.Thing == t) continue;
                    var song = SpringLink.At(t);
                    if (link.Source != song.Source && (song.gate == null || link.gate == null)) continue;
                    p.needs.joy.GainJoy(link.Focus == SpringFocus.Home ? .005f : .002f, JobDefOf.Play_MusicalInstrument.joyKind);
                    break;
                }
            }
        }
    }

    public sealed partial class CompJadeSpring
    {
        internal const int PoolRadius = 8, GateRadius = 16, RelayRadius = 24;
        internal CompJadeSpring upstream;
        internal IntVec3 location;
        internal int hops;
        internal bool live;
        internal bool qilinDew;
        private SpringFocus focus;
        internal int rainReady;
        internal bool clean = true, douse = true;
        private CompPowerTrader power;
        internal bool IsGate => parent is Building_CelestialDaoGate or Building_GravEngine;
        internal int Radius => IsGate ? GateRadius : PoolRadius;
        internal bool Standby => IsGate && parent.Spawned && parent.Map.GetComponent<JadeCourtyards>().Primary != this;
        internal bool Online => parent.Spawned && parent.Faction == Faction.OfPlayer && !Standby &&
            power != null && power.PowerOn && power.PowerOutput > .01f && !parent.IsBrokenDown() && FlickUtility.WantsToBeOn(parent);
        internal bool Covers(IntVec3 cell) => cell.InHorDistOf(parent.Position, Radius) &&
            cell.InBounds(parent.Map) && GenSight.LineOfSight(parent.Position, cell, parent.Map, true);
        internal SpringFocus Focus => focus == SpringFocus.Default ?
            (IsGate ? SpringFocus.Practice : SpringFocus.Garden) : focus;
        // The gate's own tile can lie inside a pool. Its direct service area,
        // however, only includes cells that have no local pool of their own.
        internal SpringLink Service => !Online ? default : IsGate
            ? new SpringLink(null, this) : SpringLink.At(parent);
        internal static string Caption(SpringFocus f) => f == SpringFocus.Garden ? "药圃" :
            f == SpringFocus.Practice ? "清修" : f == SpringFocus.Home ? "安居" : "无";
        internal void Choose(SpringFocus f) => focus = f;
        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref qilinDew,"yjzQilinDew");
            Scribe_Values.Look(ref focus, "yjzSpringFocus", SpringFocus.Default);
            if (!IsGate) ExposePoolSpirit();
            if (IsGate)
            {
                Scribe_Values.Look(ref rainReady, "yjzGateRainReady");
                ExposeGateWards();
            }
            Scribe_Values.Look(ref clean, "yjzSpringClean", true);
            Scribe_Values.Look(ref douse, "yjzSpringDouse", true);
        }
        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            power = parent.GetComp<CompPowerTrader>();
            var network = parent.Map.GetComponent<JadeCourtyards>();
            if (!network.nodes.Contains(this)) network.nodes.Add(this);
            if (IsGate) network.RestoreRain(rainReady);
            network.routesDirty = true;
        }
        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            var network = map.GetComponent<JadeCourtyards>();
            if (IsGate) DismissWards();
            network.nodes.Remove(this);
            network.routesDirty = true;
            upstream = null;
            base.PostDeSpawn(map, mode);
        }
        internal string Status
        {
            get
            {
                if (Standby) return "备用 · 本地已有主仪";
                if (!Online) return "已停转";
                if (IsGate) return JadeVoyage.Aboard(this) ? "飞船加持中" : "主仪运转中";
                parent.Map.GetComponent<JadeCourtyards>().RefreshRoutes();
                return upstream == null ? "独立运转" : hops == 1 ? "直连问道仪" : $"经 {hops - 1} 座池接入问道仪";
            }
        }
        public override string CompInspectStringExtra() => parent.Faction != Faction.OfPlayer ? null :
            (IsGate ? WardReadout() : SpiritReadout+"\n") + $"照拂 {Radius} 格  ·  {Caption(Focus)}  ·  {Status}" +
            (!Online ? "" : !IsGate ? "\n玉泉舒脉 · 疼痛 −35%  |  春泽祛疫 · 逐步清除作物枯萎病" :
                JadeVoyage.Aboard(this) ? "\n" + JadeVoyage.Bonus : "");

        public override void PostDrawExtraSelectionOverlays()
        {
            if (!Online) return;
            var network = parent.Map.GetComponent<JadeCourtyards>();
            network.RefreshRoutes();
            GenDraw.DrawRadiusRing(parent.Position, Radius, new Color(.38f, .89f, .78f, .55f), Covers);
            foreach (var node in network.nodes)
                if (node.upstream != null && (IsGate || node == this || node.upstream == this))
                    GenDraw.DrawLineBetween(node.parent.DrawPos, node.upstream.parent.DrawPos, SimpleColor.Cyan, .055f);
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (!parent.Spawned || parent.Faction != Faction.OfPlayer) yield break;
            yield return new Command_Action
            {
                defaultLabel = "洞府总览",
                defaultDesc = "分配药圃、清修、安居三种侧重，查阅灵药和道场。问道仪可遥调接入的聚元池。每段最多二十四格，传灵可穿墙，照拂需视线。",
                icon = YunjianziUtilityTextures.CourtyardMap,
                action = () => Find.WindowStack.Add(new CourtyardWindow(this))
            };
            if (IsGate) yield return parent.Map.GetComponent<JadeCourtyards>().RainCommand(this);
        }
    }
}
