using System;
using System.IO;
using System.Collections.Generic;
using HarmonyLib;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static bool ListeningRoomAudit()
        {
            var n=Rot4.North;var e=Rot4.East;var s=Rot4.South;var w=Rot4.West;
            void Shot(string name)=>ScreenCapture.CaptureScreenshot(Path.Combine(Folder,name+".png"));
            void Focus(int x,int z,float size)=>Find.CameraDriver.SetRootPosAndSize(Cell(x,z).ToVector3Shifted(),size);
            void Next(){phase++;frame=0;}
            ThingDef Piece(string name)=>Def("YJZ_Decor_"+name);
            Thing Put(ThingDef def,int x,int z,Rot4 rot,ThingDef stuff=null)
            {
                var item=ThingMaker.MakeThing(def,stuff);
                if(item.def.CanHaveFaction)item.SetFaction(Faction.OfPlayer);
                return GenSpawn.Spawn(item,Cell(x,z),map,rot);
            }
            bool Can(string name,int x,int z,Rot4 rot)=>GenConstruct.CanPlaceBlueprintAt(Piece(name),Cell(x,z),rot,map);
            Thing Decor(string name,int x,int z,Rot4 rot)
            {
                var report=GenConstruct.CanPlaceBlueprintAt(Piece(name),Cell(x,z),rot,map);
                if(!report.Accepted)throw new Exception($"placement: {name} {x},{z} {rot}: {report.Reason}");
                var result=Put(Piece(name),x,z,rot);
                if(result==null||result.Rotation!=rot)throw new Exception("spawn: "+name);
                return result;
            }
            if(phase==0)
            {
                map=Find.CurrentMap;At(60000);map.fogGrid.ClearAllFog();
                At(Now+((12-GenLocalDate.HourOfDay(map)+24)%24)*GenDate.TicksPerHour);
                Find.CameraDriver.config.sizeRange.min=2.5f;
                WardGround(0,0,33);
                foreach(var win in Find.WindowStack.Windows.Where(win=>win.forcePause).ToList())Find.WindowStack.TryRemove(win,false);
                Find.Selector.ClearSelection();Messages.Clear();Find.ScreenshotModeHandler.Active=true;
                var things=DefDatabase<ThingDef>.AllDefsListForReading.Where(d=>d.defName.StartsWith("YJZ_Decor_")&&d.canGenerateDefaultDesignator).ToList();
                Check(things.Count==24,"twenty-four active listening room designs");
                foreach(var d in things)
                {
                    Check(d.costList.Count==1 && d.costList[0].thingDef==Def("Milira_SplendidSteel") && !d.MadeFromStuff &&
                        (d.designatorDropdown!=null)==(d!=Piece("Crane")) && d.designationCategory.defName=="YJZ_QinglingJade" &&
                        d.rotatable && d.graphicData.Graphic is Graphic_Multi &&
                        new[]{n,e,s,w}.All(r=>d.graphicData.Graphic.MatAt(r).mainTexture==
                            ContentFinder<Texture2D>.Get(d.graphicData.texPath+"_"+new[]{"north","east","south","west"}[r.AsInt])),
                        d.defName+" cost, menu, four materials");
                }
                foreach(var retired in new[]{"Band","Bend","Knot","Tip","Fork"})
                    Check(BuildCopyCommandUtility.FindAllowedDesignator(Piece(retired),false)==null,"no build or copy for "+retired);
                var seat=Def("YJZ_Building_MeditationCushion");
                Check(seat.rotatable && seat.costStuffCount==45 && new[]{s,e,n,w}.Select(r=>seat.graphicData.Graphic.MatAt(r).mainTexture).Distinct().Count()==4,"fabric and cushion directions");
                var wood=DefDatabase<TerrainDef>.GetNamed("WoodPlankFloor");
                var tile=DefDatabase<TerrainDef>.GetNamed("TileSandstone");
                for(int x=-32;x<=32;x++)for(int z=-11;z<=10;z++)
                    map.terrainGrid.SetTerrain(Cell(x,z),tile);
                void Study(int left,int right,int bottom,int top)
                {
                    for(int x=left;x<=right;x++)for(int z=bottom;z<=top;z++)
                    {
                        if(x>left&&x<right&&z>bottom&&z<top){map.terrainGrid.SetTerrain(Cell(x,z),wood);continue;}
                        Put(Def(z==bottom&&Math.Abs(2*x-left-right)<=1?"Door":"Wall"),x,z,n,ThingDefOf.WoodLog);
                    }
                }
                Study(-7,7,-5,5);
                Check(!Can("Lamp",0,0,n)&&!Can("Pendant",0,0,n)&&!Can("Coral",0,0,s)&&!Can("Peak",0,0,e),"wall required");
                Decor("Ink",-2,4,s);Decor("Tea",-1,4,s);Decor("Incense",0,4,s);Decor("Chess",1,4,s);Decor("Plum",2,4,s);
                Decor("Pendant",0,4,n);Decor("Lamp",-2,4,n);Decor("Lamp",2,4,n);
                Decor("Peak",-1,4,n);Decor("Coral",1,4,n);
                Check(!Can("Lamp",0,4,n),"one hanging per wall face above table");
                Decor("Lamp",-6,1,w);Decor("Lamp",6,1,e);
                Decor("Coral",-6,-2,w);Decor("Peak",6,-2,e);
                Decor("Lamp",-2,-4,s);Decor("Lamp",2,-4,s);
                Decor("Pendant",-4,-4,s);Decor("Pendant",4,-4,s);
                IdeoBuildingPresenceDemand Demand(string defName)
                {
                    var precept=new Precept_Building { ideo=Faction.OfPlayer.ideos.PrimaryIdeo };
                    AccessTools.Field(typeof(Precept_ThingDef),"thingDef").SetValue(precept,Def(defName));
                    return new IdeoBuildingPresenceDemand(precept);
                }
                if(ModsConfig.IdeologyActive) Check(!Demand("Altar_Small").BuildingPresent(map),"absence before floor installed");
                var host=PawnGenerator.GeneratePawn(PawnKindDef.Named("YJZ_Yunjianzi"),Faction.OfPlayer);
                GenSpawn.Spawn(host,Cell(-35,0),map);
                var hostRealm=host.TryGetComp<CompYunjianziCultivation>().RealmHediff ??
                    host.health.AddHediff(YJZDefOf.YJZ_CultivationRealm);
                hostRealm.Severity=3;
                var crane=Decor("Crane",1,0,s);
                Check(!Can("Crane",1,0,n),"no double overlay");
                Check(Cell(0,-1).GetTerrain(map)==wood&&Cell(0,-1).Standable(map),"floor and walkability preserved");
                if(ModsConfig.IdeologyActive)
                {
                    var demand=Demand("Altar_Small");
                    Check(demand.BuildingPresent(map)&&demand.BestBuilding(map)==crane&&demand.RequirementsSatisfied(map),"shrine presence with no room constraints");
                    Check(!Demand("Ideogram").BuildingPresent(map)&&!Demand("Wall").BuildingPresent(map),"other precepts unaffected");
                    demand.parent.ideo=new Ideo();
                    Check(!demand.BuildingPresent(map)&&demand.BestBuilding(map)==null,"does not satisfy other ideoligions");
                    demand.parent.ideo=Faction.OfPlayer.ideos.PrimaryIdeo;
                    crane.SetFaction(null);
                    Check(!demand.BuildingPresent(map),"unowned floor ignored");
                    crane.SetFaction(Faction.OfPlayer);
                    demand.roomRequirements=new List<RoomRequirement> {new RoomRequirement_ThingAnyOf { things=new List<ThingDef>{ Piece("Tea") } }};
                    crane.DeSpawn();
                    GenSpawn.Spawn(crane,Cell(13,17),map,s);
                    Check(demand.GetEffectiveRoom(crane)==null&&!demand.RequirementsSatisfied(map),"outdoors cannot bypass room requirements");
                    crane.DeSpawn();
                    GenSpawn.Spawn(crane,Cell(1,0),map,s);
                    for(int x=-7;x<=7;x++)for(int z=-5;z<=5;z++)map.roofGrid.SetRoof(Cell(x,z),RoofDefOf.RoofConstructed);
                    Check(demand.RequirementsSatisfied(map)&&demand.BestBuilding(map,true)==null,"indoor shrine passes, fully met rooms skipped on request");
                    demand.roomRequirements.Add(new RoomRequirement_ThingAnyOf { things=new List<ThingDef>{Def("Bed")} });
                    Check(!demand.RequirementsSatisfied(map)&&demand.BestBuilding(map,true)==crane,"unmet requirements, alert target");
                    var shrine=Demand("Altar_Small");
                    var buildingDef=DefDatabase<PreceptDef>.GetNamed("IdeoBuilding");
                    shrine.parent.def=buildingDef;
                    shrine.parent.presenceDemand=shrine;
                    AccessTools.Field(typeof(Precept),"name").SetValue(shrine.parent,"开放神龛");
                    shrine.minExpectation=ExpectationDefOf.ExtremelyLow;
                    var columns=new RoomRequirement_ThingCount {thingDef=ThingDefOf.Column,count=4};
                    shrine.roomRequirements=new List<RoomRequirement>{columns};
                    shrine.roomRequirements.AddRange(buildingDef.buildingRoomRequirementsFixed);
                    var room=shrine.GetEffectiveRoom(crane);
                    var alert=shrine.AlertCachedMissingDisrespected;
                    Check(shrine.AppliesTo(map)&&columns.Count(room)==0&&!columns.Met(room),"no physical columns, vanilla demand active");
                    Check(shrine.RequirementsSatisfied(map)&&shrine.BestBuilding(map,true)==null&&
                        shrine.RoomRequirementsInfo.Count==0&&!alert.GetReport().active,"crane waives columns and clears the alert");
                    var extra=new RoomRequirement_ThingCount {thingDef=Def("Bed"),count=1};
                    shrine.roomRequirements.Add(extra);
                    Check(!shrine.RequirementsSatisfied(map)&&alert.GetReport().active&&
                        shrine.RoomRequirementsInfo.SequenceEqual(new[]{extra.LabelCap(room)}),"other missing items remain, no column in explanation");
                    shrine.roomRequirements.Remove(extra);
                    var altar=Put(Def("Altar_Small"),-3,0,s,Def("BlocksGranite"));
                    altar.StyleSourcePrecept=shrine.parent;
                    Check(shrine.BestBuilding(map)==crane&&!alert.GetReport().active,"crane succeeds alongside unmet vanilla altar");
                    crane.DeSpawn();
                    Check(shrine.BestBuilding(map)==altar&&!shrine.RequirementsSatisfied(map)&&alert.GetReport().active&&
                        shrine.RoomRequirementsInfo.Contains(columns.LabelCap(room)),"vanilla altar still requires columns after removing crane");
                    GenSpawn.Spawn(crane,Cell(1,0),map,s);
                    Check(shrine.RoomRequirementsInfo.Count==0&&!alert.GetReport().active&&shrine.roomRequirements.Contains(columns),
                        "reinstalling crane clears alert without editing saved demand");
                    // A modded save can retain the multi-type form with a single vanilla column.
                    var alternatives=new RoomRequirement_ThingAnyOfCount { things=new List<ThingDef>{ThingDefOf.Column},count=4 };
                    shrine.roomRequirements[0]=alternatives;
                    Check(!alternatives.Met(room)&&shrine.RequirementsSatisfied(map)&&!alert.GetReport().active&&
                        shrine.RoomRequirementsInfo.Count==0,"saved column alternatives with only Column left");
                    alternatives.things.Insert(0,Def("Bed"));
                    Check(!alternatives.Met(room)&&shrine.RequirementsSatisfied(map)&&shrine.RoomRequirementsInfo.Count==0,
                        "column may occur anywhere in an acceptable pillar list");
                    alternatives.things.Remove(ThingDefOf.Column);
                    Check(!shrine.RequirementsSatisfied(map)&&alert.GetReport().active,
                        "non-column alternative counts remain mandatory");
                    alternatives.things[0]=ThingDefOf.Column;
                    crane.DeSpawn();
                    Check(!shrine.RequirementsSatisfied(map)&&alert.GetReport().active,
                        "vanilla altar with saved pillar alternatives still needs columns");
                    GenSpawn.Spawn(crane,Cell(1,0),map,s);
                    Check(!alert.GetReport().active&&shrine.RoomRequirementsInfo.Count==0,
                        "saved pillar alternatives clear when the crane returns");
                    altar.DeSpawn();
                    for(int x=-7;x<=7;x++)for(int z=-5;z<=5;z++)map.roofGrid.SetRoof(Cell(x,z),null);
                    crane.DeSpawn();
                    Check(!demand.BuildingPresent(map),"shrine requirement restored after removal");
                    GenSpawn.Spawn(crane,Cell(1,0),map,s);
                }
                else Check(crane.Spawned,"purely decorative without Ideology");
                foreach(int x in new[]{-1,1})Put(seat,x,3,s,ThingDefOf.Cloth);
                Put(Def("YJZ_Building_Guzheng"),-5,1,n);
                Put(seat,-6,1,n,ThingDefOf.Cloth);
                Decor("Chess",5,1,w);Put(seat,4,1,e,ThingDefOf.Cloth);Put(seat,6,1,w,ThingDefOf.Cloth);
                Decor("Pine",5,4,s);Decor("Pine",-5,4,s);
                Decor("Tea",-5,-3,e);Decor("Plum",-5,-2,e);
                Decor("Plum",5,-2,w);Decor("Ink",5,-3,w);
                var under=Decor("Crane",12,12,s);
                var desk=Decor("Tea",12,12,s);
                Check(under.Spawned&&desk.Spawned&&Can("Crane",0,4,s),"floor and furniture in both placement orders");
                int idx=0;
                foreach(var rot in new[]{s,e,n,w})
                {
                    int x=16+idx++*3;
                    int z=8;
                    foreach(string name in new[]{"Lamp","Pendant","Peak","Coral"})
                    {
                        Put(Def("Wall"),x+rot.FacingCell.x,z+rot.FacingCell.z,n,ThingDefOf.WoodLog);
                        Decor(name,x,z,rot);
                        z-=3;
                    }
                    z=-4;
                    foreach(string name in new[]{"Tea","Ink","Plum","Chess","Pine","Incense"})Decor(name,x,z--,rot);
                    Put(seat,x,z,rot,ThingDefOf.Cloth);
                }
                Check(true,"wall shelves, hangings, cushions and desks in all four directions");
                Study(-27,-16,-5,4);
                Decor("Crane",-21,0,s);
                Decor("Lamp",-24,3,n);Decor("Lamp",-19,3,n);
                Decor("Pendant",-22,3,n);Decor("Pendant",-21,3,n);
                Decor("Pine",-23,3,s);Decor("Tea",-22,3,s);Decor("Ink",-21,3,s);Decor("Plum",-20,3,s);
                foreach(int x in new[]{-22,-21})Put(seat,x,2,s,ThingDefOf.Cloth);
                Put(Def("YJZ_Building_Guzheng"),-25,0,n);
                Put(seat,-26,0,e,ThingDefOf.Cloth);
                Decor("Lamp",-26,1,w);Decor("Lamp",-17,1,e);
                Decor("Incense",-17,0,w);Decor("Tea",-17,-1,w);
                Decor("Peak",-26,-2,w);Decor("Coral",-17,-2,e);
                Decor("Peak",-26,3,n);Decor("Coral",-17,3,n);
                Decor("Plum",-25,-3,s);Decor("Chess",-18,-3,s);Put(seat,-19,-3,w,ThingDefOf.Cloth);
                Decor("Lamp",-24,-4,s);Decor("Lamp",-19,-4,s);
                // Four continuous walls, identical mounts viewed from each side.
                const int cx=12,cz=-19;
                for(int x=cx-11;x<=cx+11;x++)for(int z=cz-7;z<=cz+7;z++)map.terrainGrid.SetTerrain(Cell(x,z),tile);
                Study(cx-5,cx+5,cz-4,cz+4);
                var names=new[]{"Peak","Lamp","Pendant","Coral"};
                for(int i=0;i<4;i++)
                {
                    int off=i*2-3;
                    Decor(names[i],cx+off,cz+3,n);
                    Decor(names[i],cx+off,cz-3,s);
                    Decor(names[i],cx-4,cz+off,w);
                    Decor(names[i],cx+4,cz+off,e);
                }
                Decor("Tea",cx-1,cz+3,s);
                Decor("Ink",cx+1,cz+3,s);
                Decor("Tea",cx-4,cz-1,e);
                Decor("Tea",cx+4,cz-1,w);
                Decor("Crane",cx,cz,s);
                for(int x=-25;x<=0;x++)for(int z=cz-6;z<=cz+6;z++)map.terrainGrid.SetTerrain(Cell(x,z),wood);
                for(int x=-25;x<=0;x++)Put(Def("Wall"),x,cz,n,ThingDefOf.WoodLog);
                string[] both={"Jingwei","Peak","Lamp","Pendant","Coral","Hare"};
                for(int i=0;i<both.Length;i++)
                {
                    int x=-17+i*2;
                    var lower=Decor(both[i],x,cz-1,n);
                    var upper=Decor(both[both.Length-1-i],x,cz+1,s);
                    Check(lower.TryGetComp<CompListeningRoomWall>().DontDrawParent() && upper.TryGetComp<CompListeningRoomWall>().DontDrawParent(),"paired mounts "+i);
                }
                Decor("Lamp",-19,cz-1,n);Decor("Lamp",-5,cz+1,s);
                for(int x=-27;x<=0;x++)for(int z=13;z<=30;z++)map.terrainGrid.SetTerrain(Cell(x,z),tile);
                Study(-21,-8,14,23);
                Decor("Lamp",-19,22,n);Decor("Lamp",-10,22,n);
                Decor("Peak",-17,22,n);Decor("Hare",-16,22,n);
                Decor("Jingwei",-13,22,n);Decor("Coral",-12,22,n);
                Decor("Pendant",-15,22,n);Decor("Pendant",-14,22,n);
                string[] cases={"Mending","Incense","Tea","Plum","Chess","Mulberry"};
                for(int i=0;i<cases.Length;i++)Decor(cases[i],-17+i,22,s);
                foreach(int x in new[]{-16,-13})Put(seat,x,21,s,ThingDefOf.Cloth);
                Decor("Crane",-14,19,s);
                Decor("Jingwei",-20,18,w);Decor("Hare",-9,18,e);
                for(int i=0;i<4;i++)
                {
                    int x=1+3*i;
                    var rot=new[]{s,e,n,w}[i];
                    foreach(int z in new[]{18,21})
                    {
                        Put(Def("Wall"),x+rot.FacingCell.x,z+rot.FacingCell.z,n,ThingDefOf.WoodLog);
                        Decor(z==18?"Hare":"Jingwei",x,z,rot);
                    }
                    Decor("Mending",x,14,rot);Decor("Mulberry",x,16,rot);
                }
                Decor("Hare",cx-2,cz+3,n);Decor("Jingwei",cx+2,cz+3,n);
                Decor("Hare",cx-2,cz-3,s);Decor("Jingwei",cx+2,cz-3,s);
                Decor("Hare",cx-4,cz+2,w);Decor("Jingwei",cx-4,cz-2,w);
                Decor("Hare",cx+4,cz+2,e);Decor("Jingwei",cx+4,cz-2,e);
                Check(true,"four myth variants and six wall designs in every orientation");
                for(int x=12;x<=32;x++)for(int z=12;z<=30;z++)map.terrainGrid.SetTerrain(Cell(x,z),tile);
                Study(16,28,14,23);
                Decor("Lamp",18,22,n);Decor("Lamp",26,22,n);
                Decor("Slips",22,22,n);Decor("Gourd",17,19,w);Decor("Slips",27,19,e);
                Decor("Gourd",20,15,s);Decor("Slips",24,15,s);
                Decor("Gourd",19,22,n);Decor("Gourd",27,16,e);Decor("Slips",17,16,w);
                Decor("Cloak",18,21,s);Decor("SwordRest",19,21,s);
                Decor("Star",21,21,s);Decor("Censer",22,21,s);Decor("Herb",23,21,s);
                Decor("Basin",25,21,s);Decor("Pack",26,21,s);
                Decor("Lamp",17,18,w);Decor("Lamp",27,18,e);
                Decor("Crane",22,19,s);
                Decor("Plum",18,16,e);Decor("Tea",18,17,e);Decor("Ink",18,18,e);
                Put(seat,19,17,w,ThingDefOf.Cloth);
                Put(seat,22,20,s,ThingDefOf.Cloth);
                Decor("Censer",26,17,w);Decor("Pine",26,18,w);
                Check(!Can("Slips",22,17,n)&&!Can("Gourd",22,17,e),"daily wall pieces require a wall");
                Check(Piece("Censer").tickerType==TickerType.Never && Piece("Censer").GetCompProperties<CompProperties_Glower>()==null &&
                      map.listerThings.ThingsOfDef(Piece("Censer")).All(a=>a.TryGetComp<CompBoshanIncense>()!=null),"burner has smoke only, no light or ticker");
                for(int x=18;x<=32;x++)for(int z=-32;z<=-10;z++)map.terrainGrid.SetTerrain(Cell(x,z),wood);
                for(int i=0;i<4;i++)
                {
                    var rot=new[]{s,e,n,w}[i];
                    int x=20+3*i,z=-14;
                    foreach(var name in new[]{"Cloak","SwordRest","Censer","Star","Herb","Basin","Pack"})
                    {
                        Decor(name,x,z,rot); z-=2;
                    }
                    foreach(int face in new[]{-29,-32}){
                        Put(Def("Wall"),x+rot.FacingCell.x,face+rot.FacingCell.z,n,ThingDefOf.WoodLog);
                        Decor(face==-29?"Slips":"Gourd",x,face,rot);
                    }
                }
                Check(true,"nine daily life pieces installed in all four directions");
                Focus(cx,cz,4.95f);Next();return false;
            }
            if(phase==1){Shot("mounts");Next();return false;}
            if(phase==2){Focus(0,4,2.55f);Next();return false;}
            if(phase==3){Shot("tea");Next();return false;}
            if(phase==4){Focus(21,-7,4.25f);Next();return false;}
            if(phase==5){Shot("tables");Next();return false;}
            if(phase==6){Focus(21,4,6f);Next();return false;}
            if(phase==7){Shot("hangings");Next();return false;}
            if(phase==8){Find.CameraDriver.SetRootPosAndSize(Cell(-22,-1).ToVector3Shifted()+new Vector3(.5f,0,.5f),2.66f);Next();return false;}
            if(phase==9){Shot("inlay");Next();return false;}
            if(phase==10){Find.CameraDriver.SetRootPosAndSize(Cell(-22,-1).ToVector3Shifted()+new Vector3(.5f,0,.5f),5.27f);Next();return false;}
            if(phase==11){Shot("study");Next();return false;}
            if(phase==12){
                for(int x=-7;x<=7;x++)for(int z=-5;z<=5;z++)map.roofGrid.SetRoof(Cell(x,z),RoofDefOf.RoofConstructed);
                At(Now+((20-GenLocalDate.HourOfDay(map)+24)%24)*GenDate.TicksPerHour);
                Focus(0,0,6.3f);Next();return false;
            }
            if(phase==13){Shot("lit");Next();return false;}
            if(phase==14){Find.CameraDriver.SetRootPosAndSize(Cell(-22,-1).ToVector3Shifted()+new Vector3(.5f,0,.5f),5.27f);Next();return false;}
            if(phase==15){Shot("evening");Next();return false;}
            if(phase==16||phase==19||phase==44)
            {
                bool tables=phase==16;
                var d=Piece(tables?"Tea":phase==44?"Censer":"Pendant");
                var dropdown=d.designationCategory.ResolvedAllowedDesignators.OfType<Designator_Dropdown>()
                    .Single(g=>g.Elements.OfType<Designator_Place>().Any(p=>p.PlacingDef==d));
                int count=phase==44?7:8;
                Check(dropdown.Elements.Count==count && !dropdown.RightClickFloatMenuOptions.Any()
                    && d.designatorDropdown.iconSource==DesignatorDropdownGroupDef.IconSource.Placed,
                    "single right-click dropdown "+d.designatorDropdown.defName);
                Find.ScreenshotModeHandler.Active=false;
                dropdown.ProcessInput(new Event{type=EventType.MouseDown,button=1});
                var menu=Find.WindowStack.Windows.OfType<FloatMenu>().Last();
                menu.vanishIfMouseDistant=false;
                menu.windowRect.x=64;menu.windowRect.y=136;
                var options=(List<FloatMenuOption>)AccessTools.Field(typeof(FloatMenu),"options").GetValue(menu);
                var icons=options.Select(o=>AccessTools.Field(typeof(FloatMenuOption),"iconTex").GetValue(o)).ToList();
                Check(options.Count==count && !icons.Contains(null)&&icons.Distinct().Count()==count,"distinct placed icons "+count);
                Next();return false;
            }
            if(phase==17||phase==20||phase==45){Shot(phase==17?"desk-menu":phase==45?"daily-menu":"wall-menu");Next();return false;}
            if(phase==18||phase==21||phase==46)
            {
                var menu=Find.WindowStack.Windows.OfType<FloatMenu>().Last();
                var options=(List<FloatMenuOption>)AccessTools.Field(typeof(FloatMenu),"options").GetValue(menu);
                var d=Piece(phase==18?"Mulberry":phase==46?"SwordRest":"Slips");
                options.Single(o=>o.Label.Contains(d.label)).action();
                Check((Find.DesignatorManager.SelectedDesignator as Designator_Place)?.PlacingDef==d,"right-click variant selected "+d.label);
                Find.DesignatorManager.Deselect();
                Find.WindowStack.TryRemove(menu,false);
                Next();return false;
            }
            if(phase==22)
            {
                At(Now+((12-GenLocalDate.HourOfDay(map)+24)%24)*GenDate.TicksPerHour);
                Find.ScreenshotModeHandler.Active=true;
                Focus(-12,-19,5f);Next();return false;
            }
            if(phase==23){Shot("shared");Next();return false;}
            if(phase==24)
            {
                for(int i=0;i<6;i++)
                {
                    int x=-17+i*2;
                    Cell(x,-18).GetThingList(map).Single(t=>t.TryGetComp<CompListeningRoomWall>()!=null).DeSpawn();
                    var lower=Cell(x,-20).GetThingList(map).Single(t=>t.TryGetComp<CompListeningRoomWall>()!=null);
                    Check(!lower.TryGetComp<CompListeningRoomWall>().DontDrawParent(),"single wall size restored "+i);
                }
                Next();return false;
            }
            if(phase==25){Shot("restored");Next();return false;}
            if(phase==26){Find.CameraDriver.SetRootPosAndSize(Cell(-15,22).ToVector3Shifted()+new Vector3(.5f,0,0),3.28f);Next();return false;}
            if(phase==27){Shot("myths");Next();return false;}
            if(phase==28){Focus(6,18,5.45f);Next();return false;}
            if(phase==29){Shot("directions");Next();return false;}
            if(phase==30){Find.CameraDriver.SetRootPosAndSize(Cell(-15,19).ToVector3Shifted()+new Vector3(.5f,0,-.5f),5.65f);Next();return false;}
            if(phase==31){Shot("gallery");Next();return false;}
            if(phase==32){Find.CameraDriver.SetRootPosAndSize(Cell(22,18).ToVector3Shifted()+new Vector3(0,0,.5f),5.28f);Next();return false;}
            if(phase==33){Shot("living");Next();return false;}
            if(phase==34){Focus(22,21,3.18f);Next();return false;}
            if(phase==35){Shot("daily");Next();return false;}
            if(phase==36){Focus(22,21,2.5f);Next();return false;}
            if(phase==37){Shot("mist-a");Next();return false;}
            if(phase==38){At(Now+109);Next();return false;}
            if(phase==39){Shot("mist-b");Next();return false;}
            if(phase==40){Find.CameraDriver.SetRootPosAndSize(Cell(24,-18).ToVector3Shifted()+new Vector3(.5f,0,0),5.4f);Next();return false;}
            if(phase==41){Shot("daily-rot");Next();return false;}
            if(phase==42){Find.CameraDriver.SetRootPosAndSize(Cell(24,-28).ToVector3Shifted()+new Vector3(.5f,0,0),5.85f);Next();return false;}
            if(phase==43){Shot("slip-rot");Next();return false;}
            if(phase==47){
                Find.ScreenshotModeHandler.Active=true;
                At(Now+((20-GenLocalDate.HourOfDay(map)+24)%24)*GenDate.TicksPerHour);
                Focus(22,21,3.18f);Next();return false;
            }
            if(phase==48){Shot("daily-night");Next();return false;}
            if(phase==49)
            {
                At(Now+((12-GenLocalDate.HourOfDay(map)+24)%24)*GenDate.TicksPerHour);
                Find.CameraDriver.SetRootPosAndSize(Cell(24,-22).ToVector3Shifted()+new Vector3(.5f,0,0),3.82f);
                Next();return false;
            }
            if(phase==50){Shot("herb-rot");Next();return false;}
            if(phase==51)
            {
                // Reuse the exhibit hall for a furnished study with an antechamber.
                for(int x=17;x<=27;x++)for(int z=15;z<=22;z++)
                    foreach(var item in Cell(x,z).GetThingList(map).Where(a=>a is Building).ToList())
                        if(item.Spawned)item.DeSpawn();
                for(int z=17;z<=22;z++)Put(Def("Wall"),24,z,n,ThingDefOf.WoodLog);
                Decor("Lamp",18,22,n);Decor("Lamp",22,22,n);
                Decor("Pendant",20,22,n);Decor("Slips",17,19,w);
                Decor("Lamp",17,17,w);Decor("Lamp",23,17,e);
                Decor("Plum",19,22,s);Decor("Tea",20,22,s);Decor("Ink",21,22,s);
                Decor("Censer",18,19,s);Decor("Censer",22,19,s);
                Put(Def("YJZ_Building_WhiteJadePlatform"),20,19,n);
                Decor("Star",20,21,s);
                Decor("Pine",18,16,s);Decor("SwordRest",19,16,s);
                Decor("Lamp",19,15,s);Decor("Lamp",23,15,s);
                Decor("Lamp",25,22,n);Decor("Lamp",27,22,n);Decor("Gourd",26,22,n);
                Decor("Cloak",25,21,s);Decor("Basin",27,21,s);
                Decor("Lamp",27,18,e);Decor("Hare",25,19,w);
                Decor("Herb",25,18,s);Decor("Pack",27,16,s);
                Decor("Gourd",26,15,s);
                Find.CameraDriver.SetRootPosAndSize(Cell(22,18).ToVector3Shifted()+new Vector3(0,0,.5f),5.28f);
                Next();return false;
            }
            if(phase==52){Shot("retreat");Next();return false;}
            if(phase==53){Shot("retreat-paused");Next();return false;}
            if(phase==54){
                At(Now+((20-GenLocalDate.HourOfDay(map)+24)%24)*GenDate.TicksPerHour);
                Next();return false;
            }
            if(phase==55){Shot("retreat-night");Next();return false;}
            return true;
        }
    }
}
