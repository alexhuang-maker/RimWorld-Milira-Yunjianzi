using System;
using System.IO;
using System.Linq;
using RimWorld;
using Verse;
using UnityEngine;

namespace Yunjianzi
{
    public static partial class EntityRuntimeAudit
    {
        static bool directionsReload;
        static int[] directionIds;
        static void TombDirectionPreview()
        {
            map=Find.CurrentMap;
            Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
            if(!staged)
            {
                staged=true;
                var center=map.Center;
                foreach(var cell in CellRect.CenteredOn(center,15))
                {
                    foreach(var t in cell.GetThingList(map).ToList())
                        if(!(t is Pawn) && t.def.destroyable)t.Destroy();
                    map.terrainGrid.SetTerrain(cell,TerrainDefOf.Soil);
                    map.roofGrid.SetRoof(cell,null);
                }
                map.fogGrid.ClearAllFog();
                var left=Building_YunjianziTombstone.Fall(map,center+new IntVec3(-4,0,0),null);
                var right=Building_YunjianziTombstone.Fall(map,center+new IntVec3(3,0,0),null);
                Require(left!=null && right!=null && left.mirrored!=right.mirrored,"Both directions not generated");
                Require(left.OccupiedRect().Count()==4 && right.OccupiedRect().Count()==4,"Footprint changed");
                directionIds=new[]{left.thingIDNumber,right.thingIDNumber};
                results.Add("PASS opposite directions generated with unchanged 2x2 footprints");
            }
            Find.ScreenshotModeHandler.Active=true;
            Find.CameraDriver.SetRootPosAndSize(map.Center.ToVector3Shifted(),9);
            frame++;
            if(frame==90)ScreenshotTaker.TakeNonSteamShot("tombstone-two-directions");
            if(frame<150)return;
            if(!directionsReload)
            {
                directionsReload=true;frame=0;
                GameDataSaveLoader.SaveGame("邪碑双朝向验证");
                GameDataSaveLoader.LoadGame("邪碑双朝向验证");return;
            }
            var stones=map.listerThings.AllThings.OfType<Building_YunjianziTombstone>()
                .Where(t=>directionIds.Contains(t.thingIDNumber)).ToList();
            Require(stones.Count==2 && stones.All(t=>t.mirrored==Building_YunjianziTombstone.MirroredAt(t.Position)),"Directions changed on reload");
            results.Add("PASS directions persist after save/load");
            foreach(var error in errors)results.Add("ERROR "+error);
            File.WriteAllLines(FilePath,results);done=true;Application.Quit();
        }
    }
}
