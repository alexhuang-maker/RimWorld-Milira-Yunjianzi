using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
namespace Yunjianzi
{
    [StaticConstructorOnStartup]
    public static class NodeRelicRuntime
    {
        static bool started,staged,loading,done;
        static int frame,scarCount;
        static Map map;
        static IntVec3 restoredCell;
        static readonly List<Building_YunjianziNode> buildings=new List<Building_YunjianziNode>();
        static readonly List<string> report=new List<string>();
        static string PathName=>Path.Combine(GenFilePaths.SaveDataFolderPath,"node-relic-audit.txt");
        static NodeRelicRuntime()
        {
            if(!GenCommandLine.CommandLineArgPassed("YJZNodeRelicAudit"))return;
            var h=new Harmony("yunjianzi.node.relic.audit");
            h.Patch(AccessTools.Method(typeof(UIRoot_Entry),nameof(UIRoot_Entry.UIRootUpdate)),postfix:new HarmonyMethod(typeof(NodeRelicRuntime),nameof(Entry)));
            h.Patch(AccessTools.Method(typeof(Root_Play),"Update"),postfix:new HarmonyMethod(typeof(NodeRelicRuntime),nameof(Play)));
        }
        static void Require(bool ok,string why){if(!ok)throw new Exception(why);}
        static void Check(string label,Action body)
        {try{body();report.Add("PASS "+label);}catch(Exception e){report.Add("FAIL "+label+": "+e);}File.WriteAllLines(PathName,report);}
        static bool IsRelic(Thing t)=>t.def.defName=="YJZ_UnfinishedAxiom"||t.def.defName=="YJZ_StarTombRemains";
        static void Entry()
        {
            if(started||Find.ScreenshotModeHandler==null)return;started=true;Prefs.RunInBackground=true;Application.runInBackground=true;
            Check("node names and art definitions",()=>{
                Require(GameComponent_YunjianziPursuit.Names[0]=="曲理圣所"&&GameComponent_YunjianziPursuit.Names[1]=="葬星碑庭","names");
                for(int i=0;i<2;i++)
                {
                    var d=DefDatabase<ThingDef>.GetNamed(GameComponent_YunjianziPursuit.NodeDefNames[i]);
                    Require(d.label==GameComponent_YunjianziPursuit.Names[i]&&!d.drawDamagedOverlay&&!d.ConfigErrors().Any(),"node definition");
                    Require(d.graphicData.Graphic is Graphic_YunjianziNodeIcon&&d.graphicData.Graphic.MatSingle.mainTexture.width>500,"node icon");
                }
            });
            Check("distinct relic icons, hauling and no reforging recipes",()=>{
                foreach(var name in new[]{"YJZ_UnfinishedAxiom","YJZ_StarTombRemains"})
                {
                    var d=DefDatabase<ThingDef>.GetNamed(name);
                    Require(!d.ConfigErrors().Any(),string.Join(";",d.ConfigErrors()));
                    Require(d.stackLimit==1&&d.alwaysHaulable&&d.graphicData.Graphic.MatSingle!=BaseContent.BadMat,"item configuration");
                    Require(!DefDatabase<RecipeDef>.AllDefs.Any(r=>r.products?.Any(p=>p.thingDef==d)==true),"unexpected crafting recipe");
                }
            });
            Current.Game=null;UnityEngine.SceneManagement.SceneManager.LoadScene("Play");
        }
        static void Play()
        {
            if(!started||done||Current.ProgramState!=ProgramState.Playing||LongEventHandler.AnyEventNowOrWaiting)return;
            try
            {
                Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
                foreach(var w in Find.WindowStack.Windows.Where(w=>w.forcePause).ToList()){w.forcePause=false;Find.WindowStack.TryRemove(w,false);}
                if(loading)
                {
                    if(++frame<30)return;map=Find.CurrentMap;
                    Check("relic drops and barren ground survive save/load without reapplying",()=>{
                        Require(map.listerThings.AllThings.Count(IsRelic)==2,"relic lost or duplicated");
                        Require(restoredCell.GetTerrain(map)==TerrainDefOf.Soil,"load overwrote a later terrain change");
                        Require(map.AllCells.Count(c=>c.GetTerrain(map)==TerrainDefOf.BrokenAsphalt)==scarCount,"terrain changed on reload");
                        Require(map.listerThings.AllThings.OfType<Building_YunjianziNode>().Count()==2,"nodes lost");
                    });
                    File.WriteAllLines(PathName,report);done=true;Application.Quit();return;
                }
                if(!staged){Stage();return;}
                frame++;
                if(frame==20)ScreenshotTaker.TakeNonSteamShot("node-truth-intact-barren");
                if(frame==25)Find.CameraDriver.SetRootPosAndSize(buildings[1].DrawPos+new Vector3(0,0,1),24);
                if(frame==40)ScreenshotTaker.TakeNonSteamShot("node-tomb-intact-barren");
                if(frame==45)
                {
                    foreach(var b in buildings)b.HitPoints=b.MaxHitPoints/3;
                    Find.CameraDriver.SetRootPosAndSize(buildings[0].DrawPos+new Vector3(0,0,1),10);
                }
                if(frame==55)ScreenshotTaker.TakeNonSteamShot("node-truth-damaged");
                if(frame==60)Find.CameraDriver.SetRootPosAndSize(buildings[1].DrawPos+new Vector3(0,0,1),10);
                if(frame==70)ScreenshotTaker.TakeNonSteamShot("node-tomb-damaged");
                if(frame==75)
                {
                    GameComponent_YunjianziPursuit.Instance.nodes=new List<YunjianziNodeState>{new YunjianziNodeState{index=0,site=map.Parent,complete=true}};
                    Find.CameraDriver.SetRootPosAndSize(buildings[0].DrawPos+new Vector3(0,0,1),10);
                }
                if(frame==85)ScreenshotTaker.TakeNonSteamShot("node-truth-ruin");
                if(frame==90)Find.CameraDriver.SetRootPosAndSize(buildings[1].DrawPos+new Vector3(0,0,1),10);
                if(frame==100)ScreenshotTaker.TakeNonSteamShot("node-tomb-ruin");
                if(frame==102){buildings[0].DeSpawn();Find.CameraDriver.SetRootPosAndSize(new Vector3(65,0,91),10);}
                if(frame==106)ScreenshotTaker.TakeNonSteamShot("node-truth-ground-only");
                if(frame==108)GenSpawn.Spawn(buildings[0],new IntVec3(65,0,90),map);
                if(frame<110)return;
                GameComponent_YunjianziPursuit.Instance.nodes.Clear();
                // Save with no node-state reference: this also covers standalone debug-spawned nodes.
                restoredCell=map.AllCells.First(c=>c.GetTerrain(map)==TerrainDefOf.BrokenAsphalt&&c.GetEdifice(map)==null);
                map.terrainGrid.SetTerrain(restoredCell,TerrainDefOf.Soil);
                scarCount=map.AllCells.Count(c=>c.GetTerrain(map)==TerrainDefOf.BrokenAsphalt);
                GameDataSaveLoader.SaveGame("节点遗物验收副本");loading=true;frame=0;GameDataSaveLoader.LoadGame("节点遗物验收副本");
            }
            catch(Exception e){report.Add("FAIL runtime "+e);File.WriteAllLines(PathName,report);done=true;Application.Quit();}
        }
        static void Stage()
        {
            staged=true;map=Find.CurrentMap;Find.TickManager.DebugSetTicksGame(60000);
            foreach(var c in new CellRect(30,40,170,120).ClipInsideMap(map))
            {
                foreach(var t in c.GetThingList(map).ToList())if(!(t is Pawn)&&t.def.destroyable)t.Destroy(DestroyMode.Vanish);
                map.terrainGrid.SetTerrain(c,TerrainDefOf.Soil);map.roofGrid.SetRoof(c,null);map.fogGrid.Unfog(c);
            }
            for(int i=0;i<2;i++)
            {
                var cell=new IntVec3(65+i*100,0,90);
                map.terrainGrid.SetTerrain(cell+new IntVec3(8,0,0),DefDatabase<TerrainDef>.GetNamed("Concrete"));
                map.terrainGrid.SetTerrain(cell+new IntVec3(9,0,0),DefDatabase<TerrainDef>.GetNamed("WaterShallow"));
                for(int j=0;j<8;j++)GenSpawn.Spawn(ThingDefOf.Plant_Grass,cell+new IntVec3(j-4,0,9),map);
                var node=(Building_YunjianziNode)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed(GameComponent_YunjianziPursuit.NodeDefNames[i]));
                GenSpawn.Spawn(node,cell,map);buildings.Add(node);
            }
            Check("large barren patches use native monolith terrain and remove vegetation",()=>{
                foreach(var n in buildings)
                {
                    int count=GenRadial.RadialCellsAround(n.Position,30,true).Where(c=>c.InBounds(map)).Count(c=>c.GetTerrain(map)==TerrainDefOf.BrokenAsphalt);
                    Require(count>=1300,"patch too small: "+count);
                    Require(!GenRadial.RadialCellsAround(n.Position,10,true).Where(c=>c.InBounds(map)).Any(c=>c.GetPlant(map)!=null),"vegetation remained");
                    Require((n.Position+new IntVec3(8,0,0)).GetTerrain(map).defName=="Concrete","player floor overwritten");
                    Require((n.Position+new IntVec3(9,0,0)).GetTerrain(map).IsWater,"water filled");
                }
            });
            Check("repeat landscape initialization is idempotent",()=>{
                var c=buildings[0].Position+new IntVec3(7,0,0);map.terrainGrid.SetTerrain(c,TerrainDefOf.Soil);
                map.GetComponent<MapComponent_YunjianziNodeWasteland>().Apply(buildings[0]);Require(c.GetTerrain(map)==TerrainDefOf.Soil,"reapplied scar");
            });
            var owner=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("YJZ_Yunjianzi"),Faction.OfPlayer);GenSpawn.Spawn(owner,new IntVec3(60,0,120),map);
            var cultivation=owner.TryGetComp<CompYunjianziCultivation>();
            if(!cultivation.HasOpenedBoundScroll)
            {
                var scroll=(Thing)AccessTools.Method(typeof(CompYunjianziCultivation),"FindBoundScroll").Invoke(cultivation,null);
                cultivation.CompleteBoundScrollStudy(scroll);
            }
            cultivation.RealmHediff.Severity=4;
            var story=GameComponent_YunjianziPursuit.Instance;story.enabled=story.initialized=story.finished=true;story.target=owner;
            Check("node guardians fixed across repeated real pawn generation",()=>{
                for(int i=0;i<2;i++)for(int repeat=0;repeat<5;repeat++)
                {
                    var group=YunjianziEntities.Generate(250,true,i);var bosses=group.Where(p=>YunjianziEntityRules.IsBoss(p.TryGetComp<CompYunjianziEntity>().Role)).ToList();
                    Require(bosses.Count==1&&bosses[0].TryGetComp<CompYunjianziEntity>().Role==(i==0?8:7),"wrong guardian");
                    foreach(var p in group)p.Destroy(DestroyMode.Vanish);
                }
            });
            Check("each boss drops its own relic exactly once and no corpse",()=>{
                for(int i=0;i<2;i++)
                {
                    var boss=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed(i==0?"YJZ_Entity_Truth":"YJZ_Entity_Tomb"),Faction.OfEntities);
                    var cell=buildings[i].Position+new IntVec3(5,0,-4);GenSpawn.Spawn(boss,cell,map);
                    var comp=boss.TryGetComp<CompYunjianziEntity>();boss.Kill(null);boss.Kill(null);YunjianziBossRelics.Drop(comp,map,cell);
                    string name=YunjianziBossRelics.RelicForRole(i==0?8:7);
                    var relics=map.listerThings.AllThings.Where(t=>t.def.defName==name).ToList();
                    Require(boss.Dead&&boss.Corpse==null&&relics.Count==1&&relics[0].stackCount==1&&!relics[0].IsForbidden(Faction.OfPlayer),"wrong death result");
                    Require(comp.relicDropped,"drop flag not recorded");
                }
            });
            Check("ordinary entity retains no relic drop",()=>{
                int before=map.listerThings.AllThings.Count(IsRelic);
                var p=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("YJZ_Entity_Blade"),Faction.OfEntities);GenSpawn.Spawn(p,new IntVec3(60,0,125),map);p.Kill(null);
                Require(map.listerThings.AllThings.Count(IsRelic)==before,"ordinary mob dropped relic");
            });
            Check("relic can enter inventory and return to map",()=>{
                var relic=map.listerThings.AllThings.First(IsRelic);relic.DeSpawn();
                Require(owner.inventory.innerContainer.TryAdd(relic),"inventory rejected relic");
                Require(owner.inventory.innerContainer.TryDrop(relic,owner.Position,map,ThingPlaceMode.Near,out Thing dropped)&&dropped.Spawned,"cannot drop relic");
            });
            Find.CameraDriver.SetRootPosAndSize(buildings[0].DrawPos+new Vector3(0,0,1),24);
        }
    }
}
