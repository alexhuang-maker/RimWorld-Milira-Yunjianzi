using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    // Run on a fresh isolated -YJZOrbitalAudit -YJZTreeAudit game only.
    internal static class TreeAudit
    {
        static int frame, id, left, seed;
        static bool done;
        static void Report(string line) => File.AppendAllText(Path.Combine(GenFilePaths.SaveDataFolderPath,"results.txt"),line+"\n");
        static void Check(bool ok, string message) { if(!ok) throw new Exception(message); }
        static int Value(Building_QibaoTree tree,string field) => (int)AccessTools.Field(tree.GetType(),field).GetValue(tree);
        static void Advance(Thing thing,int ticks) { for (int i=0;i<ticks;i++) thing.DoTick(); }
        static void Stats()
        {
            int jade=0,gold=0,low=0,sum=0;
            var counts=new int[51];
            for(int i=0;i<100000;i++)
            {
                var (fruit,n)=Building_QibaoTree.Observe(i);
                if(fruit==null) {Check(n==0,"empty quantity");continue;}
                Check(n>=20 && n<=50,"amount");
                if(fruit==ThingDefOf.Jade) jade++;
                else if(fruit==ThingDefOf.Gold) gold++;
                else throw new Exception("unexpected product");
                counts[n]++;
                if(n<30) low++;
                sum+=n;
            }
            Check(counts.Skip(20).All(v=>v>0) && Math.Abs(jade-30000)<600 && Math.Abs(gold-30000)<600 && Math.Abs((float)low/(jade+gold)-.7f)<.01f,"distribution");
            Report($"PASS n=100000 jade={jade} gold={gold} empty={100000-gold-jade} range=20..50 P(20-29|fruit)={(float)low/(jade+gold):P2} mean={(float)sum/(jade+gold):F2}");
        }

        internal static void Step(Map map)
        {
            if(done || map==null)return;
            try
            {
                Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
                foreach(var w in Find.WindowStack.Windows.ToList())Find.WindowStack.TryRemove(w,false);
                frame++;
                var def=DefDatabase<ThingDef>.GetNamed("YJZ_QibaoTree");
                var pawn=map.mapPawns.FreeColonistsSpawned.Single(YunjianziSoleColonistUtility.IsYunjianzi);
                var engine=map.listerThings.AllThings.OfType<Building_GravEngine>().Single();
                if(frame==1)
                {
                    Stats();
                    var t=(Building_QibaoTree)map.listerThings.ThingsOfDef(def).Single();
                    id=t.thingIDNumber;
                    var shrine=GenStep_YunjianziOrbitalFoundation.Shrine(map);
                    Check(t.Position==shrine+new IntVec3(3,0,7) && t.OccupiedRect().Area==4 && t.Faction==Faction.OfPlayer,"unexpected spawn");
                    Check(t.Position.Fogged(map) && !t.GetRoom().ExposedToSpace,"room");
                    Check(!def.ConfigErrors().Any(),string.Join("|",def.ConfigErrors()));
                    Check(!def.BuildableByPlayer && def.Minifiable && def.installBlueprintDef!=null && def.bringAlongOnGravship && !def.building.IsDeconstructible,"wrong construction or install settings");
                    Check(map.listerThings.AllThings.OfType<Building_YunjianziInheritanceChest>().Count()==1 && map.listerThings.AllThings.Count(x=>x.def.defName=="SealedCrate")==8,"missing crates");
                    map.fogGrid.ClearAllFog();
                    Check(new Designator_Uninstall().CanDesignateThing(t).Accepted && pawn.CanReach(t,PathEndMode.Touch,Danger.Deadly),"uninstall or path failed");
                    Report("PASS one 2x2 tree in fog, accessible, eight crates and chest intact. "+t.GetInspectString().Replace("\n"," | "));
                    Find.Selector.ClearSelection();
                    Find.ScreenshotModeHandler.Active=true;
                    Find.CameraDriver.SetRootPosAndSize((shrine+new IntVec3(0,0,8)).ToVector3Shifted()+Vector3.right*.5f,5.4f);
                }
                if(frame==32)ScreenshotTaker.TakeNonSteamShot("qibao-shrine");
                if(frame==46)
                {
                    var t=(Building_QibaoTree)map.listerThings.ThingsOfDef(def).Single();
                    Find.ScreenshotModeHandler.Active=false;
                    Find.Selector.Select(t,false);
                    Find.CameraDriver.SetRootPosAndSize(t.DrawPos,5);
                }
                if(frame==62) ScreenshotTaker.TakeNonSteamShot("qibao-panel");
                if(frame==75)
                {
                    Find.Selector.ClearSelection();
                    var t=(Building_QibaoTree)map.listerThings.ThingsOfDef(def).Single();
                    // Choose a known sequence only on this test instance.
                    seed=Enumerable.Range(1,10000).First(s=>Building_QibaoTree.Observe(Gen.HashCombineInt(s,1)).fruit==ThingDefOf.Gold
                        && Building_QibaoTree.Observe(Gen.HashCombineInt(s,2)).fruit==ThingDefOf.Jade
                        && Building_QibaoTree.Observe(Gen.HashCombineInt(s,3)).fruit==null);
                    AccessTools.Field(t.GetType(),"seed").SetValue(t,seed);
                    Advance(t,120000);
                    left=Value(t,"ticksLeft");
                    Check(left>59000 && left<=60000 && Value(t,"observations")==0,"before day 3 "+left);
                    var mini=t.Uninstall();
                    Advance(mini,180000);
                    Check(t==mini.InnerThing && !t.Spawned && Value(t,"ticksLeft")==left,"packed timer");
                    Report("PASS two installed days, three packed days left="+left);
                    var cargo=engine.ValidSubstructure.First(c=>c.Standable(map) && c.GetEdifice(map)==null && c.GetFirstItem(map)==null && c.GetRoom(map)?.ExposedToSpace==false && !c.GetThingList(map).Any(v=>v is Building));
                    Check(pawn.CanReach(mini,PathEndMode.Touch,Danger.Deadly) && pawn.CanReach(cargo,PathEndMode.OnCell,Danger.Deadly),"cargo unreachable");
                    Check(pawn.carryTracker.TryStartCarry(mini,1,false)==1 && pawn.carryTracker.TryDropCarriedThing(cargo,ThingPlaceMode.Direct,out var result) && result==mini && engine.ValidSubstructure.Contains(mini.Position),"pack onto ship");
                    Report("PASS carry tracker accepted whole tree and dropped on ship "+cargo);
                    GameDataSaveLoader.SaveGame("QibaoTransit");
                    GameDataSaveLoader.LoadGame("QibaoTransit");return;
                }
                if(frame==90)
                {
                    var mini=map.listerThings.AllThings.OfType<MinifiedThing>().Single(m=>m.InnerThing is Building_QibaoTree);
                    var t=(Building_QibaoTree)mini.InnerThing;
                    Check(t.thingIDNumber==id && Value(t,"ticksLeft")==left && Value(t,"seed")==seed,"reload");
                    var tiles=engine.ValidSubstructure.ToList();
                    Check(tiles.Contains(mini.Position),"cargo not on ship");
                    bool Movable(Thing x)=>x is Building && x.def.Minifiable;
                    var sites=tiles.Where(a=>GenAdj.OccupiedRect(a,Rot4.North,def.size).Cells.All(c=>tiles.Contains(c) && c.GetRoom(map)?.ExposedToSpace==false)
                        && GenConstruct.CanPlaceBlueprintAt_NewTemp(def,a,Rot4.North,map,false,mini,t,skipBlockingThing:Movable).Accepted)
                        .OrderBy(a=>GenAdj.OccupiedRect(a,Rot4.North,def.size).Cells.SelectMany(c=>c.GetThingList(map)).Where(Movable).Distinct().Sum(b=>b.def.defName.Contains("Shelf")?1:5))
                        .ThenBy(a=>a.DistanceToSquared(engine.Position)).ToList();
                    Report("possible ship sites after moving furniture="+sites.Count+" ship area="+tiles.Count);
                    Check(sites.Any(),"no usable 2x2 area aboard");
                    var area=GenAdj.OccupiedRect(sites[0],Rot4.North,def.size);
                    // Simulate rearranging removable furniture only in the isolated test save.
                    foreach(var b in area.Cells.SelectMany(c=>c.GetThingList(map)).Distinct().Where(Movable).ToList())
                    {
                        Report("moving "+b+" at "+b.Position);
                        b.Uninstall();
                    }
                    foreach(var cell in area.Cells)
                    {
                        foreach(var item in cell.GetThingList(map).Where(i=>i.def.category==ThingCategory.Item).ToList())
                        {
                            item.DeSpawn();
                            Check(GenPlace.TryPlaceThing(item,engine.Position,map,ThingPlaceMode.Near,extraValidator:c=>!area.Contains(c) && tiles.Contains(c)),"move loose items");
                        }
                        var occupant=cell.GetFirstPawn(map);
                        if(occupant!=null)
                        {
                            occupant.Position=tiles.First(c=>!area.Contains(c) && c.Standable(map) && c.GetFirstPawn(map)==null && c.GetRoom(map)?.ExposedToSpace==false);
                            occupant.Notify_Teleported();
                        }
                    }
                    Check(GenConstruct.CanPlaceBlueprintAt(def,sites[0],Rot4.North,map,false,mini,t).Accepted,"placement rejected");
                    var bp=GenConstruct.PlaceBlueprintForInstall(mini,sites[0],map,Rot4.North,Faction.OfPlayer);
                    Check(bp.TryReplaceWithSolidThing(pawn,out var installed,out _) && installed==t && t.Spawned && map.listerThings.ThingsOfDef(def).Single()==t,"install");
                    Check(engine.OnValidSubstructure(t),"not on ship");
                    Report("PASS transit save/load, same object installed aboard at "+sites[0]);
                    Find.ScreenshotModeHandler.Active=true;
                    Find.CameraDriver.SetRootPosAndSize(t.DrawPos,6);
                    int Total(ThingDef d)=>map.listerThings.ThingsOfDef(d).Sum(v=>v.stackCount);
                    for(int i=1;i<=3;i++)
                    {
                        int j=Total(ThingDefOf.Jade),g=Total(ThingDefOf.Gold);
                        var (fruit,n)=Building_QibaoTree.Observe(Gen.HashCombineInt(seed,i));
                        Advance(t,Value(t,"ticksLeft")-1);
                        Check(j==Total(ThingDefOf.Jade) && g==Total(ThingDefOf.Gold) && Value(t,"observations")==i-1,"early roll");
                        t.DoTick();
                        Check(Value(t,"observations")==i && Value(t,"ticksLeft")==180000,"exact timing");
                        Check(Total(ThingDefOf.Jade)-j==(fruit==ThingDefOf.Jade?n:0) && Total(ThingDefOf.Gold)-g==(fruit==ThingDefOf.Gold?n:0),"output "+t.GetInspectString());
                        Report("PASS cycle "+i+" "+t.GetInspectString().Replace("\n"," | "));
                    }
                }
                if(frame==120)ScreenshotTaker.TakeNonSteamShot("qibao-ship");
                if(frame==138)
                {
                    var t=(Building_QibaoTree)map.listerThings.ThingsOfDef(def).Single();
                    foreach(var c in GenRadial.RadialCellsAround(t.Position,4f,true))
                        if(c.InBounds(map) && c.Standable(map) && c.GetEdifice(map)==null && c.GetRoom(map)==t.GetRoom())
                        {
                            var item=c.GetFirstItem(map);
                            if(item==null) GenSpawn.Spawn(ThingDefOf.Steel,c,map);
                            else item.stackCount=item.def.stackLimit;
                        }
                    // Repeat the known jade outcome with no space at all.
                    AccessTools.Field(t.GetType(),"observations").SetValue(t,1);
                    Advance(t,Value(t,"ticksLeft"));
                    Check(Value(t,"jadeHeld")==Building_QibaoTree.Observe(Gen.HashCombineInt(seed,2)).count,"loss on full deck");
                    GameDataSaveLoader.SaveGame("QibaoFull");
                    GameDataSaveLoader.LoadGame("QibaoFull");return;
                }
                if(frame==158)
                {
                    var t=(Building_QibaoTree)map.listerThings.ThingsOfDef(def).Single();
                    int expected=Building_QibaoTree.Observe(Gen.HashCombineInt(seed,2)).count;
                    Check(Value(t,"jadeHeld")==expected && Value(t,"observations")==2,"lost pending jade on reload");
                    int before=map.listerThings.ThingsOfDef(ThingDefOf.Jade).Sum(v=>v.stackCount);
                    foreach(var c in GenRadial.RadialCellsAround(t.Position,4f,true))
                        if(c.GetFirstItem(map)?.def==ThingDefOf.Steel && c.GetRoom(map)==t.GetRoom()) c.GetFirstItem(map).Destroy();
                    Advance(t,500);
                    Check(Value(t,"jadeHeld")==0 && map.listerThings.ThingsOfDef(ThingDefOf.Jade).Sum(v=>v.stackCount)-before==expected,"blocked output retry mismatch");
                    Report("PASS full deck saved and reloaded; freed floor, exactly "+expected+" jade delivered once");
                    Report("PASS END");done=true;Application.Quit();
                }
            }
            catch(Exception e) {Report("FAIL frame="+frame+" "+e);done=true;Application.Quit();}
        }
    }
}
