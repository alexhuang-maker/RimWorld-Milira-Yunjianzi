using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed partial class JadeCourtyards
    {
        private int rainReady;
        internal int RainWait => Mathf.Max(0,rainReady - Find.TickManager.TicksGame);

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref rainReady,"yjzCourtyardRainReady");
            Scribe_Values.Look(ref skyReady,"yjzSkyReady");
            Scribe_Values.Look(ref starReady,"yjzStarReady");
            Scribe_Values.Look(ref starPattern,"yjzStarPattern",-1);
        }

        private bool InHome(IntVec3 cell) => cell.InBounds(map) && map.areaManager.Home[cell] && !cell.Fogged(map);

        // Only vanilla fires. The cultivator's Suiming flames are a separate
        // Fire subclass and the gourd's pools have no Fire entity at all.
        private bool FireCell(Thing thing, out IntVec3 cell)
        {
            cell = IntVec3.Invalid;
            if (thing is not Fire fire || !fire.Spawned || fire.def != ThingDefOf.Fire) return false;
            if (fire.parent != null && (fire.parent.Map != map || fire.parent.Faction != Faction.OfPlayer)) return false;
            cell = fire.parent?.Position ?? fire.Position;
            return InHome(cell);
        }

        internal int FireCount(CompJadeSpring pool = null)
        {
            int count=0;
            foreach (var fire in map.listerThings.ThingsOfDef(ThingDefOf.Fire))
            {
                if (!FireCell(fire,out var cell)) continue;
                var link=At(cell);
                if (pool == null ? link.gate != null : link.pool == pool) count++;
            }
            return count;
        }

        private void Splash(IntVec3 cell, bool shower)
        {
            if (map != Find.CurrentMap || !Find.CameraDriver.CurrentViewRect.ExpandedBy(2).Contains(cell)) return;
            var fx = map.GetComponent<ElementFlecks>();
            var p = cell.ToVector3Shifted();
            if (shower)
            {
                map.GetComponent<ElementMotion>().Play(SpellShape.Spring,p,1.55f,1.62f,32);
                for (int i=0;i<3;i++)
                    fx.Throw(WaterDefs.YJZ_Fleck_WaterSpray,p + new Vector3((i-1)*.27f,0,.69f+i*.18f),
                        .39f,i*32,181f+i*5,2f+i*.2f,8);
            }
            fx.Throw(WaterDefs.YJZ_Fleck_TideFoam,p,.74f,cell.x*17%360,45f,.22f,14f);
        }

        private static void PutOut(Fire fire)
        {
            // Hit the attachment, never its wearer. DamageWorker_Extinguish
            // handles the vanilla fire size threshold and attachment removal.
            fire.TakeDamage(new DamageInfo(DamageDefOf.Extinguish,Mathf.Ceil(fire.fireSize*100f)+1f));
        }

        internal int Rain(CompJadeSpring gate)
        {
            if (!gate.IsGate || !gate.Online || gate.parent.Map != map || RainWait > 0) return 0;
            var fires = new List<Thing>(map.listerThings.ThingsOfDef(ThingDefOf.Fire));
            int total=0, drawn=0;
            foreach (var fire in fires)
            {
                if (!FireCell(fire,out var cell) || At(cell).gate == null) continue;
                PutOut((Fire)fire);
                total++;
                if (drawn < 24 && map == Find.CurrentMap && Find.CameraDriver.CurrentViewRect.Contains(cell))
                {
                    Splash(cell,true);
                    drawn++;
                }
            }
            if (total > 0) gate.rainReady = rainReady = Find.TickManager.TicksGame + 6*GenDate.TicksPerHour;
            return total;
        }

        internal Command_Action RainCommand(CompJadeSpring gate)
        {
            int count=FireCount();
            var cmd=new Command_Action
            {
                defaultLabel = $"甘霖救火 · {count} 处",
                defaultDesc = "同时扑灭问道仪与各聚元池覆盖内、家园区里的普通火焰。也能解救着火的己方人员。保留燧焰和葫芦地火。同图冷却六小时。",
                icon = YunjianziOptionalBuildingDefs.SpiritConvergencePool.uiIcon,
                action = () =>
                {
                    int n=Rain(gate);
                    if (n>0) Messages.Message($"甘霖已扑灭 {n} 处火焰。",gate.parent,MessageTypeDefOf.PositiveEvent,false);
                }
            };
            if (!gate.Online) cmd.Disable("问道仪已停转。");
            else if (RainWait > 0) cmd.Disable("尚需 "+RainWait.ToStringTicksToPeriod());
            else if (count == 0) cmd.Disable("各院家园区暂无火情。");
            return cmd;
        }

        private bool SwordAt(Filth dirt)
        {
            foreach (var c in map.GetComponent<HolyMap>().casters)
                if (c.WorkArray?.Sweeping(dirt)==true) return true;
            return false;
        }

        private void Wash(CompJadeSpring pool)
        {
            if (map.listerFilthInHomeArea.FilthInHomeArea.Count==0) return;
            var center=pool.parent.Position;
            int end=GenRadial.NumCellsInRadius(CompJadeSpring.PoolRadius);
            for (int i=0;i<end;i++)
            {
                var cell=center+GenRadial.RadialPattern[i];
                if (!InHome(cell)) continue;
                var things=cell.GetThingList(map);
                for (int j=0;j<things.Count;j++)
                {
                    if (things[j] is not Filth f || f.TicksSinceThickened<600 || map.reservationManager.IsReserved(f) ||
                        f.IsForbidden(Faction.OfPlayer) || !GenSight.LineOfSight(center,cell,map,true) ||
                        At(cell).pool!=pool || SwordAt(f)) continue;
                    f.ThinFilth();
                    Splash(cell,false);
                    return;
                }
            }
        }

        private void Douse(CompJadeSpring pool)
        {
            if (pool.reserve < 5) return;
            var fires=map.listerThings.ThingsOfDef(ThingDefOf.Fire);
            for (int i=fires.Count-1;i>=0;i--)
            {
                if (fires[i] is not Fire fire || fire.fireSize>.6f || !FireCell(fire,out var cell) ||
                    !cell.InHorDistOf(pool.parent.Position,CompJadeSpring.PoolRadius) || At(cell).pool!=pool ||
                    !GenSight.LineOfSight(pool.parent.Position,cell,map,true)) continue;
                PutOut(fire);
                pool.reserve-=5;
                Splash(cell,true);
                return;
            }
        }

        internal static Hediff_Injury Repairable(Pawn p)
        {
            Hediff_Injury worst=null;
            foreach (var h in p.health.hediffSet.hediffs)
                if (h is Hediff_Injury wound && !wound.IsPermanent() && (worst==null || wound.Severity>worst.Severity)) worst=wound;
            return worst;
        }

        internal static bool CanMend(Pawn p,CompYunjianziShenji unit,int now) =>
            unit?.Owner?.Faction==Faction.OfPlayer && !p.Dead && !p.Downed && !p.Drafted &&
            p.mindState?.enemyTarget==null && now-unit.sanyuanCombatTick>=600;

        internal void RestoreRain(int until) => rainReady = Mathf.Max(rainReady, until);

        // One short buff per pawn. Disappears also covers caravans, launches
        // and removing the very last spring from the map.
        internal void Soothe()
        {
            foreach (var p in map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer))
            {
                if (p.Dead || !p.RaceProps.IsFlesh) continue;
                var health = p.health;
                var comfort = health.hediffSet.GetFirstHediffOfDef(JadeGardenDefs.YJZ_JadeComfort);
                if (health.hediffSet.PainTotal > 0f && At(p.Position).pool != null)
                {
                    if (comfort == null) HolyLight.SetTimed(p, JadeGardenDefs.YJZ_JadeComfort, 1f, 90);
                    else comfort.TryGetComp<HediffComp_Disappears>().ticksToDisappear = 90;
                }
                else if (comfort != null) health.RemoveHediff(comfort);
            }
        }

        internal void ProtectCrops()
        {
            var blights = map.listerThings.ThingsOfDef(ThingDefOf.Blight);
            int drawn = 0;
            for (int i = blights.Count - 1; i >= 0; i--)
            {
                if (blights[i] is not Blight blight || blight.Plant?.sown != true) continue;
                var cell = blight.Position;
                if (At(cell).pool == null) continue;
                if (blight.Severity <= .10001f) blight.Destroy();
                else
                {
                    blight.Severity -= .1f;
                    map.mapDrawer.MapMeshDirty(cell, MapMeshFlagDefOf.Things);
                }
                if (drawn < 12 && map == Find.CurrentMap && Find.CameraDriver.CurrentViewRect.Contains(cell))
                {
                    Splash(cell, false);
                    drawn++;
                }
            }
        }

        internal void TendCourtyards(int now)
        {
            if (now % 600 == 0) ProtectCrops();
            bool hasGate=false;
            foreach (var node in nodes)
            {
                if (!node.Online) continue;
                if (node.IsGate) { hasGate=true; continue; }
                if (node.douse) Douse(node);
                if (now%600==0 && node.clean) Wash(node);
            }
            if (!hasGate || now%600!=0) return;
            foreach (var p in map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer))
            {
                if (!p.RaceProps.IsMechanoid || !CanMend(p,p.TryGetComp<CompYunjianziShenji>(),now)) continue;
                var link=At(p.Position);
                if (link.gate==null && GameComponent_YunjianziPursuit.Instance?.ExtendsGate(link,map)!=true) continue;
                var injury=Repairable(p);
                if (injury==null) continue;
                injury.Heal(Mathf.Min(.5f,injury.Severity));
                map.GetComponent<ElementFlecks>().Throw(WaterDefs.YJZ_Fleck_TidePearl,p.DrawPos,.48f,0,0,.66f,18);
            }
        }
    }
}
