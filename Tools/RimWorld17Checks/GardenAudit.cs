using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using HarmonyLib;
using Verse;
using Verse.AI;
using RimWorld;
using UnityEngine;

namespace Yunjianzi
{
    internal static partial class RobeAudit
    {
        static int[] washSaved, beforeWash, normalSaved, guidedWash;
        static void GardenJob(Job order)
        {
            order.playerForced=true;
            pawn.jobs.StartJob(order,JobCondition.InterruptForced);
            for(int i=0;i<220 && pawn.CurJob==order;i++){
                pawn.jobs.curDriver.DriverTick();
                if(pawn.CurJob==order)pawn.jobs.curDriver.DriverTickInterval(15);
            }
        }

        static void PrepareGarden()
        {
            new Harmony("yjz.garden.shot").Patch(AccessTools.Method(typeof(LearningReadout),"LearningReadoutOnGUI"),
                prefix:new HarmonyMethod(typeof(RobeAudit),nameof(HideLessonsForWeaveShot)));
            Find.TickManager.DebugSetTicksGame(75000);
            pawn.drafter.Drafted=false;
            pawn.skills.GetSkill(SkillDefOf.Plants).Level=20;
            string[] keys={"CloudRice","MoonOrchid","Lingzhi"},yields={"CloudGrain","MoonBloom","Lingzhi"};
            var zone=new Zone_Growing(map.zoneManager);
            map.zoneManager.RegisterZone(zone);
            var hydro=Place<Building_PlantGrower>(D("HydroponicsBasin"),91,90);
            for(int i=0;i<keys.Length;i++)
            {
                var d=D("YJZ_Plant_"+keys[i]);
                var item=D("YJZ_"+yields[i]);
                var cell=WorkCell(89+5*i,99);
                zone.AddCell(cell);zone.SetPlantDefToGrow(d);
                var defList=PlantUtility.ValidPlantTypesForGrowers(new List<IPlantToGrowSettable>{zone}).ToList();
                Say("checking "+d+" soil="+defList.Contains(d)+" basin="+PlantUtility.CanSowOnGrower(d,hydro)+" tags="+string.Join(",",d.plant.sowTags));
                Req(defList.Contains(d) && zone.GetPlantDefToGrow()==d && PlantUtility.CanSowOnGrower(d,hydro),"ordinary fields "+d);
                Req(d.plant.harvestedThingDef==item && !d.plant.cavePlant && !d.plant.diesToLight &&
                    d.plant.HarvestDestroys && d.plant.growMinGlow==D("Plant_Rice").plant.growMinGlow,"crop "+d);
                Say($"assets {d.uiIcon?.name}/{d.plant.immatureGraphic?.MatSingle?.mainTexture?.name}/{item.uiIcon?.name} eligible={RobeOffering.Permitted(item)} school={RobeOffering.School(item)} value={item.BaseMarketValue} trade={item.tradeability}");
                Req(d.uiIcon!=BaseContent.BadTex && d.plant.immatureGraphic.MatSingle.mainTexture!=BaseContent.BadTex &&
                    item.uiIcon!=BaseContent.BadTex && RobeOffering.Permitted(item) && RobeOffering.School(item)==2,"graphics/category "+item);
                pawn.Position=cell+IntVec3.South;pawn.Notify_Teleported();
                Req(d.CanNowPlantAt(cell,map),"soil "+d);
                var sow=JobMaker.MakeJob(JobDefOf.Sow,cell);sow.plantDefToSow=d;
                GardenJob(sow);
                Plant planted=cell.GetPlant(map);
                Req(planted!=null && planted.sown && planted.Growth>0,"sow "+d+" "+pawn.CurJob);
                planted.Growth=1f;
                Req(planted.HarvestableNow && planted.CanYieldNow(),"yield "+d);
                GardenJob(JobMaker.MakeJob(JobDefOf.Harvest,planted));
                Req(planted.Destroyed && map.listerThings.ThingsOfDef(item).Any(t=>t.Spawned && t.stackCount>0),"harvest "+d);
                Say("PASS field sow/harvest "+d.label+" "+item.label);
                for(int col=0;col<4;col++)for(int row=0;row<6;row++){
                    var plant=(Plant)GenSpawn.Spawn(d,WorkCell(87+5*i+col,100+row),map);
                    plant.sown=true;plant.Growth=row<2?.35f:row<3?.56f:1f;
                }
            }
            foreach(var cell in new CellRect(86,99,17,8))
                foreach(var a in cell.GetThingList(map).OfType<Apparel>().ToList())a.Destroy();
            pawn.Position=WorkCell(84,92);pawn.Notify_Teleported();
            Find.Selector.ClearSelection();
            Find.CameraDriver.SetRootPosAndSize(new Vector3(94,0,102),7);
            var path=r.Active;
            path.xp=RobePath.Cost(12);
            path.picks=new List<int>{4*(int)Stitch.Wall+1,4*(int)Stitch.Practice+2,4*(int)Stitch.Song+1,
                4*(int)Stitch.Wall+3,4*(int)Stitch.Gun+3,4*(int)Stitch.Focus+1,4*(int)Stitch.Mend+1,4*(int)Stitch.Ash+2};
            r.focus=123;path.finePicks=2;
            var pill=ThingMaker.MakeThing(D(AlchemyPillEffect.Ningshen));pill.stackCount=2;
            GenSpawn.Spawn(pill,WorkCell(85,92),map);pill.SetForbidden(false,false);
            pill.TryGetComp<CompUsable>().UsedBy(pawn);
            Req(r.focus==15123 && r.washes==1 && pill.stackCount==1,"pill gains");
            Req(r.infusions==Infusion.Bloom,"bloom via pill");
            c.Energy=0;
            foreach(string id in new[]{AlchemyPillEffect.Guiyuan,AlchemyPillEffect.Guiyuan,AlchemyPillEffect.Zuowang}){
                var dose=Place<Thing>(D(id),86,92);dose.SetForbidden(false,false);
                dose.TryGetComp<CompUsable>().UsedBy(pawn);
                Req(dose.Destroyed,"use "+id);
            }
            Req(r.infusions==(Infusion.Bloom|Infusion.Grain|Infusion.Fungus),"all guides");
            beforeWash=path.picks.ToArray();normalSaved=r.Cards;
            Req(!r.BeginWash(pawn,4,0,path.picks[0]) && !r.BeginWash(pawn,0,23,0) && r.washes==1,"stale cut/slot");
            for(int group=0;group<4;group++){
                var weights=new int[4];
                for(int z=0;z<1200;z++){
                    int old=path.picks[z%path.picks.Count];
                    var hand=path.Hand(group,z,replacing:old);
                    Req(hand.Select(v=>v/4).Distinct().Count()==3 && hand.All(v=>v%4>=old%4 && v/4!=old/4 && !RobePath.Blade(v/4)),"pool");
                    foreach(var card in hand) weights[RobePath.School(card/4)]++;
                    foreach(var kind in new[]{Infusion.Grain,Infusion.Bloom,Infusion.Fungus}){
                        var offer=CompCloudWardrobe.GuideCards(path,hand,kind,old);
                        Req(offer.Length==3 && offer.Select(v=>v/4).Distinct().Count()==3 &&
                            offer.All(v=>v/4!=old/4 && !RobePath.Blade(v/4)),"guided pool");
                        for(int i=0;i<3;i++)
                            Req(offer[i]%4==hand[i]%4 && RobePath.School(offer[i]/4)==RobePath.School(hand[i]/4) &&
                                offer[i]/4!=hand[i]/4,"guide slot");
                    }
                }
                for(int j=1;j<=3;j++)Req(Math.Abs(weights[j]/3600.0-(group==0?1.0/3:j==group?.8:.1))<.04,"affinity");
                Say("PASS wash group "+group+" "+string.Join(",",weights));
            }
        }

        static void GardenFrames()
        {
            frame++;
            if(stage==61)
            {
                if(frame==4 || frame==19 || frame==33 || frame==45)Messages.Clear();
                if(frame==11)ScreenshotTaker.TakeNonSteamShot("garden");
                if(frame==15){win=new RobeWindow(c,r);Find.WindowStack.Add(win);}
                if(frame==20)AccessTools.Field(win.GetType(),"previewHerb").SetValue(win,Infusion.Fungus);
                if(frame==23)ScreenshotTaker.TakeNonSteamShot("guide-entry");
                if(frame==27)AccessTools.Field(win.GetType(),"previewHerb").SetValue(win,Infusion.None);
                if(frame==29)AccessTools.Field(win.GetType(),"washList").SetValue(win,true);
                if(frame==37)ScreenshotTaker.TakeNonSteamShot("wash-list");
                if(frame==42){
                    Req(r.BeginWash(pawn,0,3,beforeWash[3]) && r.washes==0 && r.Active.Washing,"open");
                    washSaved=r.Active.washCards.ToArray();
                    guidedWash=CompCloudWardrobe.GuideCards(r.Active,washSaved,Infusion.Bloom,r.Active.washOld);
                    Req(!r.FinishWash(pawn,0,r.Active.washRoll,guidedWash[0],Infusion.Bloom|Infusion.Fungus),"mixed");
                    Req(!r.BeginWash(pawn,0,0,beforeWash[0]) && !r.Pick(normalSaved[0]) && !r.Refresh(),"collision");
                    Req(!r.FinishWash(pawn,0,r.Active.washRoll,4*(int)Stitch.Edge+3) && r.Active.Washing,"invalid commit");
                    win.Close();win=new RobeWindow(c,r);Find.WindowStack.Add(win);
                }
                if(frame==48)AccessTools.Field(win.GetType(),"previewHerb").SetValue(win,Infusion.Bloom);
                if(frame==51)ScreenshotTaker.TakeNonSteamShot("guide-wash");
                if(frame==59){
                    win.Close();
                    GameDataSaveLoader.SaveGame("GardenAudit");stage=62;frame=0;
                    GameDataSaveLoader.LoadGame("GardenAudit");
                }
            }else if(frame>16){
                map=Find.CurrentMap;pawn=map.mapPawns.AllPawnsSpawned.Single(p=>p.thingIDNumber==tid);
                c=pawn.TryGetComp<CompYunjianziCultivation>();r=c.WornRobe;
                var path=r.Active;
                Req(path.Washing && path.washCards.SequenceEqual(washSaved) && path.picks.SequenceEqual(beforeWash),"redirect after save");
                Req(r.HasInfusion(Infusion.Bloom) && CompCloudWardrobe.GuideCards(path,path.washCards,Infusion.Bloom,path.washOld).SequenceEqual(guidedWash),"guide reload");
                Req(r.FinishWash(pawn,0,path.washRoll,guidedWash[1],Infusion.Bloom) && !r.HasInfusion(Infusion.Bloom),"finish");
                beforeWash[3]=guidedWash[1];
                Req(path.picks.SequenceEqual(beforeWash) && path.Power(Stitch.Wall,40)==2 && !path.Washing &&
                    r.focus==15123 && path.finePicks==2 && r.Cards.SequenceEqual(normalSaved) && path.xp==RobePath.Cost(12),"duplicate preservation");
                Req(!r.FinishWash(pawn,0,path.washRoll,washSaved[2]),"replay");
                r.washes=2;Req(r.BeginWash(pawn,0,1,beforeWash[1]) && r.FinishWash(pawn,0,path.washRoll,0) &&
                    path.picks.SequenceEqual(beforeWash) && r.washes==1,"decline");
                var g=CompCloudWardrobe.GuideCards(path,r.Cards,Infusion.Grain);
                Req(!r.Pick(g[0],Infusion.Bloom) && !r.Pick(4*(int)Stitch.Edge+3,Infusion.Grain),"unavailable");
                Req(r.Pick(g[0],Infusion.Grain) && path.picks.Last()==g[0] && g[0]%4==3 && path.finePicks==1 &&
                    r.infusions==Infusion.Fungus && !r.Pick(g[0],Infusion.Grain),"one charge for one pick");
                c.RealmHediff.Severity=5;
                path.xp=RobePath.Cost(50);
                while(path.picks.Count<50)path.picks.Add(4*(int)Stitch.Focus+2);
                Req(!r.Pick(r.Cards[0],Infusion.Fungus) && r.HasInfusion(Infusion.Fungus),"no free level");
                Req(r.BeginWash(pawn,0,49,path.picks[49]),"maxed wash");
                var final=CompCloudWardrobe.GuideCards(path,path.washCards,Infusion.Fungus,path.washOld);
                Req(r.FinishWash(pawn,0,path.washRoll,final[0],Infusion.Fungus) && r.infusions==Infusion.None &&
                    path.picks.Count==50 && r.washes==0 && !r.BeginWash(pawn,0,0,path.picks[0]),"maxed and charges");
                r.washes=1;
                Req(r.BeginWash(pawn,0,0,beforeWash[0]),"begin and switch");
                int swap=path.washCards[0];
                Req(r.Shift(pawn,4) && !r.FinishWash(pawn,0,path.washRoll,swap) && !r.FinishWash(pawn,4,path.washRoll,swap),"other cut");
                r.ready=0;
                Req(r.Shift(pawn,0) && path.Washing && r.FinishWash(pawn,0,path.washRoll,swap),"switch back");
                Say("PASS exact slot, quality, save, keep, no free pick, level 50 and form switch");
                Say("PASS 14400 guided hands, grade/school, save/load, infusion on level and wash, max level");
                Say("PASS GARDEN");done=true;Application.Quit();
            }
        }
    }
}
