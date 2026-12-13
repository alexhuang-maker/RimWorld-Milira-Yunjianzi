using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
namespace Yunjianzi
{
    public static class YunjianziBossRelics
    {
        public static string RelicForRole(int role)=>role==8?"YJZ_UnfinishedAxiom":role==7?"YJZ_StarTombRemains":role==10?"YJZ_LightlessCorona":null;
        public static void Drop(CompYunjianziEntity entity,Map map,IntVec3 cell)
        {
            string name=RelicForRole(entity?.Role??-1);
            if(name==null||entity.relicDropped||map==null||!cell.InBounds(map))return;
            var relic=ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed(name));relic.stackCount=1;
            if(GenPlace.TryPlaceThing(relic,cell,map,ThingPlaceMode.Near,out Thing placed))
            {entity.relicDropped=true;placed.SetForbidden(false,false);return;}
            // A crowded kill cell must not silently consume the unique drop.
            var fallback=map.AllCells.Where(c=>c.Standable(map)&&c.GetEdifice(map)==null)
                .OrderBy(c=>c.DistanceToSquared(cell)).DefaultIfEmpty(IntVec3.Invalid).First();
            if(fallback.IsValid&&GenPlace.TryPlaceThing(relic,fallback,map,ThingPlaceMode.Near,out placed))
            {entity.relicDropped=true;placed.SetForbidden(false,false);}
            else Log.Error("[Yunjianzi] No valid cell for boss relic "+name);
        }
    }
    public class Graphic_YunjianziNodeIcon:Graphic_YunjianziEntity
    {public override Material MatAt(Rot4 rot,Thing thing=null)=>MatSingle;}

    public class MapComponent_YunjianziNodeWasteland:MapComponent
    {
        List<int> applied=new List<int>();
        public const int AreaCells=1400;
        public MapComponent_YunjianziNodeWasteland(Map map):base(map){}
        public override void ExposeData()
        {base.ExposeData();Scribe_Collections.Look(ref applied,"yjzNodeWasteland",LookMode.Value);if(applied==null)applied=new List<int>();}
        public override void FinalizeInit()
        {
            base.FinalizeInit();
            // Upgrades already generated node maps once, without repeatedly erasing later player changes.
            foreach(var node in map.listerThings.AllThings.OfType<Building_YunjianziNode>().ToList())Apply(node);
        }
        public void Apply(Building_YunjianziNode node)
        {
            if(node==null||!node.Spawned||node.Map!=map||applied.Contains(node.thingIDNumber))return;
            List<IntVec3> cells;
            Rand.PushState(Gen.HashCombineInt(node.Position.GetHashCode(),170829));
            try{cells=GridShapeMaker.IrregularLump(node.Position,map,AreaCells);}finally{Rand.PopState();}
            foreach(var cell in cells)
            {
                var terrain=cell.GetTerrain(map);var building=cell.GetEdifice(map);
                if(terrain==null||terrain.IsWater||terrain.passability==Traversability.Impassable)continue;
                if(building!=null&&building!=node)continue;
                // Never turn orbital vacuum into walkable land, or replace a player's built floor.
                if(map.Tile.LayerDef.isSpace&&terrain.defName!="MechanoidPlatform"&&terrain!=TerrainDefOf.BrokenAsphalt)continue;
                if(terrain.IsFloor&&terrain.defName!="MechanoidPlatform")continue;
                foreach(var plant in cell.GetThingList(map).OfType<Plant>().ToList())plant.Destroy(DestroyMode.Vanish);
                map.terrainGrid.SetTerrain(cell,TerrainDefOf.BrokenAsphalt);
                map.snowGrid.SetDepth(cell,0);
            }
            applied.Add(node.thingIDNumber);
        }
    }
    public sealed partial class Building_YunjianziNode
    {
        public override void SpawnSetup(Map map,bool respawningAfterLoad)
        {
            base.SpawnSetup(map,respawningAfterLoad);
            if(!respawningAfterLoad)map.GetComponent<MapComponent_YunjianziNodeWasteland>().Apply(this);
        }
    }
}
