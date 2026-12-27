using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    internal static partial class RobeAudit
    {
        static readonly string[] FineDefs={"YJZ_Item_HeavenSpring","YJZ_Item_VineScale","YJZ_Item_CloudBrocade"};
        static int[] weaveHand;
        static Window_YunjianziCultivationTree refineTree;
        static bool HideLessonsForWeaveShot()=>false;
        static void PrepareWeave()
        {
            new Harmony("yjz.refining.shot").Patch(AccessTools.Method(typeof(LearningReadout),"LearningReadoutOnGUI"),
                prefix:new HarmonyMethod(typeof(RobeAudit),nameof(HideLessonsForWeaveShot)));
            pawn.drafter.Drafted=false;
            var table=Place<Building_WorkTable>(D("YJZ_Building_TalismanTable"),91,96);
            var civil=Enemy("Colonist",Faction.OfPlayer);
            var mech=Enemy("Mech_Scyther",Faction.OfPlayer);
            var recipes=table.def.AllRecipes.Where(v=>v.workerClass==typeof(RecipeWorker_RobeRefining)).ToArray();
            Req(recipes.Length==3,"missing recipes "+recipes.Length);
            var stock=new Zone_Stockpile((StorageSettingsPreset)0,map.zoneManager);
            map.zoneManager.RegisterZone(stock);
            stock.settings.filter.SetAllowAll(null);
            var giver=(WorkGiver_DoBill)DefDatabase<WorkGiverDef>.GetNamed("YJZ_DoBillsTalismanTable").Worker;
            for(int x=85;x<=99;x++)stock.AddCell(WorkCell(x,99));
            var branch=YunjianziSkills.All.Where(n=>n.Branch==3).ToList();
            Req(branch.GroupBy(n=>(n.Realm,n.Lane)).All(s=>s.Count()==1),"overlap");
            var products=branch.Select(Window_YunjianziCultivationTree.CraftProduct).ToList();
            Req(products.All(d=>d?.uiIcon!=null && d.uiIcon!=BaseContent.BadTex) &&
                products.Select(d=>d.uiIcon).Distinct().Count()==products.Count &&
                products.Select(d=>d.label).SequenceEqual(branch.Select(n=>n.Label)),"craft icon mismatch");
            Say("PASS distinct product icons "+string.Join(", ",products.Select(d=>d.label)));
            foreach(var recipe in recipes)
            {
                var target=recipe.ProducedThingDef;
                int type=Array.IndexOf(FineDefs,target.defName)+1;
                Req(type!=0 && RobeOffering.School(target)==type && RobeOffering.Permitted(target),"category "+target);
                var node=YunjianziSkills.Get(target.defName);
                Req(node!=null && node.Realm==3 && node.Branch==3 && node.Label==target.label,"node "+target.defName);
                c.RealmHediff.Severity=2;
                c.Energy=c.EnergyMax;
                Req(c.SkillLockReason(node)!=null && !recipe.AvailableOnNow(table),"too early");
                c.RealmHediff.Severity=3;
                Req(!recipe.AvailableOnNow(table),"recipe bypassed learning "+recipe);
                var count=c.LearnedSkillCountAtRealm(3);
                c.Energy=0;
                Req(c.SkillLockReason(node)!=null,"no energy");
                c.Energy=c.EnergyMax;
                float start=c.Energy;
                Req(c.SkillCost(node)==1 && c.SkillLockReason(node)==null,"cost or lock "+node.Id+" "+c.SkillLockReason(node));
                c.RequestSkill(node,false);
                Req(c.HasLearned(node.Id) && c.LearnedSkillCountAtRealm(3)==count && Math.Abs(start-c.Energy-1)<.01f,"learn");
                Req(recipes.All(v=>v.AvailableOnNow(table)==c.HasLearned(v.ProducedThingDef.defName)),"cross recipe unlock");
                Req(recipe.AvailableOnNow(table),"locked "+recipe);
                Say("PASS independent learning "+node.Label+" 1 energy");
                var bill=(Bill_Production)recipe.MakeNewBill();
                table.BillStack.AddBill(bill);
                Req(bill.PawnRestriction==pawn && bill.PawnAllowedToStartAnew(pawn),"maker");
                var config=new Dialog_BillConfig(bill,table.Position);
                var menu=(IEnumerable<Widgets.DropdownMenuElement<Pawn>>)AccessTools.Method(typeof(Dialog_BillConfig),"GeneratePawnRestrictionOptions").Invoke(config,null);
                Req(menu.Single().payload==pawn,"unrestricted pawn menu");
                Say("PASS only bound maker in menu "+target.defName);
                var known=(List<string>)AccessTools.Field(c.GetType(),"learnedSkills").GetValue(c);
                known.Remove(node.Id);
                Req(!bill.PawnAllowedToStartAnew(pawn) && !recipe.AvailableOnNow(table),"old bill bypassed learning");
                known.Add(node.Id);
                Req(!bill.PawnAllowedToStartAnew(civil) && !bill.PawnAllowedToStartAnew(mech),"other maker");
                var clone=bill.Clone();
                clone.SetPawnRestriction(civil);
                table.BillStack.AddBill(clone);
                Req(clone.PawnRestriction==pawn && !clone.PawnAllowedToStartAnew(civil),"cloned bill");
                clone.SetAnyPawnRestriction();
                Req(!clone.PawnAllowedToStartAnew(civil) && !clone.PawnAllowedToStartAnew(mech),"unrestricted");
                table.BillStack.Delete(clone);
                c.RealmHediff.Severity=2;
                Req(!bill.PawnAllowedToStartAnew(pawn),"old bill bypassed realm");
                c.RealmHediff.Severity=3;
                var inputs=new List<Thing>();float value=0;
                foreach(var ingredient in recipe.ingredients){
                    var ingredientDef=ingredient.filter.AllowedThingDefs.Single();
                    var part=ThingMaker.MakeThing(ingredientDef);
                    part.stackCount=ingredient.CountRequiredOfFor(ingredientDef,recipe,bill);
                    if(ingredientDef.defName=="Gold")Req(part.stackCount==20 && recipe.IngredientValueGetter.BillRequirementsDescription(recipe,ingredient).StartsWith("20"),"gold bill "+part.stackCount);
                    inputs.Add(part);
                    GenSpawn.Spawn(part,WorkCell(86+inputs.Count,94),map);
                    part.SetForbidden(false,false);
                    value+=part.stackCount*RobeOffering.Value(ingredientDef,0);
                }
                if (target.defName == YunjianziSkills.HeavenSpring)
                {
                    Req(inputs.Single(t => t.def == D("ComponentSpacer")).stackCount == 1 &&
                        bill.IsFixedOrAllowedIngredient(D("ComponentSpacer")) &&
                        node.Description.Contains("高级零部件 ×1"), "spring component requirement");
                }
                if (target.defName == YunjianziSkills.VineScale)
                {
                    var cloth = inputs.Single(t => t.def == YJZDefOf.Milira_FeatherThread);
                    Req(cloth.stackCount == 40 && bill.IsFixedOrAllowedIngredient(cloth) &&
                        !bill.IsFixedOrAllowedIngredient(D("DevilstrandCloth")), "vine scale cloth requirement");
                    Req(node.Description.Contains("羽仿布 ×40") && recipe.description.Contains("羽仿布") &&
                        target.description.Contains("羽仿布"), "vine scale cloth descriptions");
                }
                foreach(var other in table.BillStack.Bills)other.suspended=other!=bill;
                Say("lookup "+recipe.defName+" "+string.Join(", ",inputs.Select(t=>t.def.defName+" x"+t.stackCount+" allowed="+bill.IsFixedOrAllowedIngredient(t)+" reachable="+pawn.CanReserveAndReach(t,PathEndMode.Touch,Danger.Some))));
                var assigned=giver.JobOnThing(pawn,table,true);
                Req(assigned?.bill==bill && assigned.targetQueueB.Count==inputs.Count,"real job "+recipe.defName+" / "+assigned+" / "+JobFailReason.Reason);
                for(int i=0;i<assigned.targetQueueB.Count;i++)Req(assigned.countQueue[i]==assigned.targetQueueB[i].Thing.stackCount,"wrong haul amount "+assigned.targetQueueB[i]);
                Req(giver.JobOnThing(civil,table,true)==null && giver.JobOnThing(mech,table,true)==null,"other maker assigned");
                var output=GenRecipe.MakeRecipeProducts(recipe,pawn,inputs,inputs[0],table).Single();
                foreach(var i in inputs)i.Destroy();
                Req(output.def==target && output.stackCount==1 && value<4800,"product");
                Req(RobeOffering.Value(target,type)==4800 && RobeOffering.Value(target,0)==4800 &&
                    RobeOffering.Value(target,type%3+1)==1200,"price");
                Say("PASS "+target.defName+" recipe, binding & copy, raw="+value+" output=4800");
                var cell=WorkCell(86+type,100);stock.AddCell(cell);
                GenSpawn.Spawn(output,cell,map);output.SetForbidden(false,false);
                Req(RobeOffering.Consume(pawn,r,0,target,1) && output.Destroyed,"consume "+target);
                var spare=ThingMaker.MakeThing(target);
                GenSpawn.Spawn(spare,cell,map);spare.SetForbidden(false,false);
            }
            Req(r.Active.finePicks==3 && r.Active.xp==14400 && r.Active.Level==11 && RobePath.Cost(12)==14420,"fine rewards");
            Req(r.Cards.All(card=>card%4==3),"quality");
            r.focus=CompCloudWardrobe.FocusCost;
            Req(r.Refresh() && r.Active.finePicks==3 && r.Cards.All(card=>card%4==3),"reroll");
            Req(r.Pick(r.Cards[0]) && r.Active.finePicks==2,"spend");
            weaveHand=r.Cards;
            Req(RobeOffering.Guarantee(D(FineDefs[0]),2,30,r.Active,1)==0 &&
                RobeOffering.Guarantee(D(FineDefs[1]),2,30,r.Active,1)==1 &&
                RobeOffering.Guarantee(D(FineDefs[2]),0,20,r.Active,1)==0,"affinity");
            var last=new RobePath{xp=RobePath.Cost(30)-1,picks=Enumerable.Repeat(4*7+1,29).ToList()};
            Req(RobeOffering.Guarantee(D(FineDefs[1]),2,30,last,8)==1,"overflow");
            Say("PASS materials, affinity, cap, reroll and spend");
            civil.Destroy();mech.Destroy();
            TestRoomZither();
            win=new RobeWindow(c,r);Find.WindowStack.Add(win);
            SelectOffering(D(FineDefs[0]));
        }

        static void TestRoomZither()
        {
            foreach(var cell in new CellRect(85,92,21,16)){
                if(cell.x==85 || cell.x==105 || cell.z==92 || cell.z==107 || cell.x==98)
                    Place<Building>(D("Wall"),cell.x,cell.z,ThingDefOf.WoodLog);
                map.roofGrid.SetRoof(cell,RoofDefOf.RoofConstructed);
            }
            var platform=Place<Building>(D("YJZ_Building_WhiteJadePlatform"),90,104);
            var seat=platform.TryGetComp<CompYunjianziMeditationSeat>();
            var zdef=YJZGuzhengDefOf.YJZ_Building_Guzheng;
            var outside=Place<Building_MusicalInstrument>(zdef,101,104);
            var near=Place<Building_MusicalInstrument>(zdef,94,104);
            var far=Place<Building_MusicalInstrument>(zdef,95,98);
            Req(near.GetRoom()==platform.GetRoom() && outside.GetRoom()!=platform.GetRoom(),"rooms");
            var order=JobMaker.MakeJob(YJZDefOf.YJZ_Meditate,platform.Position,platform);
            order.playerForced=true;
            var driver=(JobDriver_YunjianziMeditate)order.MakeDriver(pawn);
            AccessTools.Method(typeof(JobDriver),"SetupToils").Invoke(driver,null);
            Req(driver.Tune(seat) && near.IsBeingPlayed && !far.IsBeingPlayed && !outside.IsBeingPlayed,"nearest free");
            var toggle=seat.CompGetGizmosExtra().OfType<Command_Toggle>().Single();
            toggle.toggleAction();
            Req(!driver.Tune(seat) && !near.IsBeingPlayed && !map.reservationManager.IsReserved(near),"off");
            toggle.toggleAction();
            var busy=JobMaker.MakeJob(JobDefOf.Play_MusicalInstrument,near,near.InteractionCell);
            Req(pawn.Reserve(near,busy,1,-1,null,false),"reserve");
            Req(driver.Tune(seat) && far.IsBeingPlayed && !near.IsBeingPlayed,"fallback");
            far.Destroy();
            Req(!driver.Tune(seat) && !outside.IsBeingPlayed,"outside");
            map.reservationManager.Release(near,pawn,busy);
            var picks=r.Active.picks;r.Active.picks=new List<int>{4*(int)Stitch.Song+1};
            r.focus=0; c.PlayZitherForTicks(60,seat);int expected=r.focus;
            r.focus=0;driver.Practice(c,seat);
            Req(r.focus==expected && expected>180 && near.IsBeingPlayed && pawn.Position==platform.Position,"seat + song "+r.focus+"/"+expected);
            driver.Cleanup(JobCondition.InterruptForced);
            Req(!near.IsBeingPlayed && !map.reservationManager.IsReserved(near),"finish");
            var mat=Place<Building>(D("YJZ_Building_MeditationCushion"),87,104,D("Cloth"));
            Req(!driver.Tune(mat.TryGetComp<CompYunjianziMeditationSeat>()),"basic seat");
            Say("PASS room/closest/occupied/destroyed/toggle/interruption, song+platform focus="+expected);
            r.Active.picks=picks;
            // Check the actual job's initial toil, saved binding, and cleanup too.
            var liveOrder=JobMaker.MakeJob(YJZDefOf.YJZ_Meditate,platform.Position,platform);
            liveOrder.playerForced=true;
            pawn.jobs.StartJob(liveOrder,JobCondition.InterruptForced);
            Req(pawn.CurJob==liveOrder && near.IsBeingPlayed && liveOrder.targetC.Thing==near,"live seat job "+pawn.CurJob+" at "+pawn.Position);
        }

        static void WeaveFrames()
        {
            frame++;
            if(stage==41){
                if(frame==4 || frame==26 || frame==30)Messages.Clear();
                if(frame==12)ScreenshotTaker.TakeNonSteamShot("refining");
                if(frame==19){
                    win.Close();refineTree=new Window_YunjianziCultivationTree(c);
                    AccessTools.Field(refineTree.GetType(),"selectedBranch").SetValue(refineTree,3);
                    Find.WindowStack.Add(refineTree);
                }
                if(frame==32)ScreenshotTaker.TakeNonSteamShot("refiningtree");
                if(frame==39){
                    refineTree.Close();GameDataSaveLoader.SaveGame("WeaveAudit");stage=42;frame=0;
                    GameDataSaveLoader.LoadGame("WeaveAudit");
                }
            }else if(frame>21){
                map=Find.CurrentMap;pawn=map.mapPawns.AllPawnsSpawned.Single(v=>v.thingIDNumber==tid);
                c=pawn.TryGetComp<CompYunjianziCultivation>();r=c.WornRobe;
                var active=pawn.CurJob?.targetC.Thing as Building_MusicalInstrument;
                Req(pawn.jobs.curDriver is JobDriver_YunjianziMeditate && active?.IsBeingPlayed==true,"live performance save");
                pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
                Req(!active.IsBeingPlayed && !map.reservationManager.IsReserved(active),"live cancellation");
                Say("PASS live meditation, save, cancel");
                Req(weaveHand.SequenceEqual(r.Cards) && r.Active.finePicks==2,"persistence");
                var table=(Building_WorkTable)map.listerThings.ThingsOfDef(D("YJZ_Building_TalismanTable")).Single();
                Req(FineDefs.All(id=>c.HasLearned(id)) && table.BillStack.Bills.All(b=>b.PawnAllowedToStartAnew(pawn)),"learning saved");
                Req(table.BillStack.Bills.Count==3 && table.BillStack.Bills.All(b=>b.PawnRestriction==pawn),"bill saved");
                Req(r.Pick(r.Cards[1]) && r.Pick(r.Cards[2]) && r.Active.finePicks==0,"charges");
                Say("PASS WEAVE");done=true;Application.Quit();
            }
        }
    }
}
