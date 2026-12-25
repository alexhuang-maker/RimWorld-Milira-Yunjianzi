using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using HarmonyLib;
using Verse;
using Verse.AI;
using RimWorld;
using UnityEngine;
namespace Yunjianzi {
[StaticConstructorOnStartup]
internal static partial class RobeAudit {
 static bool started,done;
 static int frame,stage,ready,tid;
 static Map map;
 static Pawn pawn;
 static CompYunjianziCultivation c;
 static CompCloudWardrobe r;
 static RobeWindow win;
 static int[] saved;
 static string dir=>GenFilePaths.SaveDataFolderPath;
 static string log=>Path.Combine(dir,"results.txt");
 static void Say(string s)=>File.AppendAllText(log,s+"\n");
 static void Req(bool v,string why){if(!v)throw new Exception(why);}
 static RobeAudit(){
 if(!GenCommandLine.CommandLineArgPassed("YJZRobeAudit") || !File.Exists(Path.Combine(dir,"robe-test-only.flag")))return;
 var h=new Harmony("yjz.robe.audit");
 h.Patch(AccessTools.Method(typeof(UIRoot_Entry),nameof(UIRoot_Entry.UIRootUpdate)),postfix:new HarmonyMethod(typeof(RobeAudit),nameof(Entry)));
 h.Patch(AccessTools.Method(typeof(Root_Play),"Update"),postfix:new HarmonyMethod(typeof(RobeAudit),nameof(Play)));
 }
 static void Entry(){if(started||Find.ScreenshotModeHandler==null)return;started=true;Prefs.RunInBackground=true;Application.runInBackground=true;File.WriteAllText(log,"START\n");Current.Game=null;UnityEngine.SceneManagement.SceneManager.LoadScene("Play");}
 static void RobeShot(string name){
 if(name=="robe-02" || name=="robe-03" || !File.Exists(Path.Combine(dir,"minimal-robe-shots.flag")))
     ScreenshotTaker.TakeNonSteamShot(name);
 }
 static void Play(){
 if(!started||done||Current.ProgramState!=ProgramState.Playing||LongEventHandler.AnyEventNowOrWaiting)return;
 try {
 Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
 if(stage==0 || stage==3) foreach(var w in Find.WindowStack.Windows.Where(w=>w.forcePause && w!=win).ToList()){w.forcePause=false;Find.WindowStack.TryRemove(w,false);}
 if(stage==0){Prepare();stage++;frame=0;return;}
 if(entryCheck){CheckEntries();return;}
 if(stage==81){CueFrames();return;}
 if(stage>=71){MedicineFrames();return;}
 if(stage>=61){GardenFrames();return;}
 if(stage>=51){AlchemyFrames();return;}
 if(stage>=41){WeaveFrames();return;}
 if(stage==31){WorkFrames();return;}
 if(stage>=20){ScriptFrames();return;}
 if(stage>=10){BladeFrames();return;}
 frame++;
 if(frame==10||frame==29) Messages.Clear();
 if(stage==1){
 if(frame==15) RobeShot("robe-01");
 if(frame<27)return;
 win.Close();Logic();stage++;frame=0;return;
 }
 if(stage==2){
 if(frame==14)RobeShot("robe-02");
 if(frame==15){
   AccessTools.Field(typeof(RobeWindow),"filter").SetValue(win,4);
   SelectOffering(D("Gun_AssaultRifle"),QualityCategory.Good);
   var visible=(List<RobeLot>)AccessTools.Method(typeof(RobeWindow),"StockRows").Invoke(win,null);
   Req(visible.Count>5 && visible.All(row=>row.Gear),"equipment filter");
   AccessTools.Field(typeof(RobeWindow),"search").SetValue(win,"突击步枪");
 }
 if(frame==18)Messages.Clear();
 if(frame==21)ScreenshotTaker.TakeNonSteamShot("robe-gear");
 if(frame==23){
 AccessTools.Field(typeof(RobeWindow),"selected").SetValue(win,null);
 AccessTools.Field(typeof(RobeWindow),"showAll").SetValue(win,true);
 AccessTools.Method(typeof(RobeWindow),"PreviewCut").Invoke(win,new object[]{5});
 Req(!(bool)AccessTools.Property(typeof(RobeWindow),"Active").GetValue(win) && r.Cut==4,"same class preview");
 Say("PASS preview 5 while wearing 4 is read-only");
 AccessTools.Field(typeof(RobeWindow),"catalog").SetValue(win,true);
 AccessTools.Field(typeof(RobeWindow),"search").SetValue(win,"");
 }
 if(frame==36)RobeShot("robe-03");
 if(frame<50)return;win.Close();GameDataSaveLoader.SaveGame("RobeAudit");stage++;frame=0;GameDataSaveLoader.LoadGame("RobeAudit");return;
 }
 if(stage==3 && frame>22){
 map=Find.CurrentMap;pawn=map.mapPawns.AllPawnsSpawned.Single(t=>t.thingIDNumber==tid);c=pawn.TryGetComp<CompYunjianziCultivation>();r=c.WornRobe;
 Req(r.Cut==4&&r.ready==ready&&r.Cards.SequenceEqual(saved)&&r.Active.picks.Count==2&&r.PathAt(0).xp>0&&r.focus>0,"persistence");
 Say("PASS round trip incl cards, cooldown, focus, styles");
 Finish();Say("PASS ALL");done=true;Application.Quit();
 }
 }catch(Exception e){Say("FAIL "+e);done=true;Application.Quit();}
 }
 static ThingDef D(string s)=>DefDatabase<ThingDef>.GetNamed(s);
 static void SelectOffering(ThingDef def,QualityCategory? grade=null)
 {
     var type=typeof(RobeWindow);
     AccessTools.Method(type,"Reload").Invoke(win,null);
     var rows=(List<RobeLot>)AccessTools.Field(type,"stock").GetValue(win);
     var row=rows.FirstOrDefault(a=>a.Def==def && a.Quality==grade);
     AccessTools.Field(type,"selected").SetValue(win,row);
 }
 static void CheckGearOffers(Zone_Stockpile zone)
 {
     int col=85;
     Thing Store(string name,QualityCategory quality,string stuff=null)
     {
         var def=D(name);
         var item=ThingMaker.MakeThing(def,stuff==null ? null : D(stuff));
         item.TryGetComp<CompQuality>()?.SetQuality(quality,null);
         var cell=new IntVec3(col++,0,99);
         zone.AddCell(cell);GenSpawn.Spawn(item,cell,map);
         item.SetForbidden(false,false);
         Req(RobeOffering.Usable(pawn,item),"rejected "+item+" base "+def.BaseMarketValue+" trade "+def.tradeability);
         return item;
     }
     var gun=D("Gun_AssaultRifle");
     var armor=D("Apparel_Duster");
     Req(!RobeOffering.Permitted(YJZDefOf.YJZ_Apparel_YunjianRobe) &&
         !RobeOffering.Permitted(YJZDefOf.YJZ_Weapon_Zhuxie) && !RobeOffering.Permitted(YJZDefOf.YJZ_Apparel_CloudSwordArray) &&
         !RobeOffering.Permitted(YJZDefOf.YJZ_Item_FoldedCloudRobe),"protected equipment");
     var grades=Enum.GetValues(typeof(QualityCategory)).Cast<QualityCategory>().ToArray();
     var guns=grades.Select(q=>Store(gun.defName,q)).ToArray();
     var cloth=grades.Select(q=>Store(armor.defName,q,"Cloth")).ToArray();
     var spare=Store(gun.defName,QualityCategory.Poor);
     var special=Store(armor.defName,QualityCategory.Normal,"DevilstrandCloth");
     var torn=Store(armor.defName,QualityCategory.Normal,"Cloth");
     torn.HitPoints/=3;
     var knife=Store("MeleeWeapon_Knife",QualityCategory.Normal,"Steel");
     var horn=Store("ThrumboHorn",QualityCategory.Normal);
     var quest=Store(gun.defName,QualityCategory.Normal);
     quest.questTags=new List<string>{"quest.test"};
     var rows=RobeLot.Inventory(pawn);
     Req(!rows.Any(x=>x.Items.Contains(quest)) && rows.Any(x=>x.Items.Contains(knife)),"quest and melee");
     Req(rows.Count(x=>x.Def==gun)==7 && rows.Count(x=>x.Def==armor)==9,"quality, stuff and durability grouping");
     RobeLot FindLot(Thing item)=>rows.Single(row=>row.Items.Contains(item));
     foreach(var suite in new[]{guns,cloth})
     {
         int previous=0;
         foreach(var item in suite)
         {
             var row=FindLot(item);int unit=row.Unit(0,r.Limit);
             Req(row.Gear && row.School==0 && Enumerable.Range(0,4).All(g=>row.Unit(g,r.Limit)==unit),"gear affinity");
             Req(unit>previous && unit==Mathf.RoundToInt(item.MarketValue*4*row.Rate/100f),"quality "+row.Label+" "+unit+"/"+previous);
             previous=unit;
         }
         Say("PASS "+suite[0].def.label+" all styles "+string.Join(" / ",suite.Select(t=>FindLot(t).Unit(0,r.Limit))));
     }
     var ungraded=FindLot(horn);
     Req(!ungraded.Quality.HasValue && ungraded.Rate==25 && ungraded.Unit(3,r.Limit)==Mathf.RoundToInt(horn.MarketValue),
         "no quality fallback");
     Req(!RobeOffering.Equipment(D("WoodLog")) && !RobeOffering.Equipment(D("Beer")),"improvised weapons in gear");
     var poor=FindLot(guns[1]);
     Req(poor.Count==2 && !RobeOffering.Consume(pawn,r,0,gun,1),"no ungraded spending");
     Req(!RobeOffering.Consume(pawn,r,0,gun,3,poor) && !RobeOffering.Consume(pawn,r,1,gun,2,poor),"group/cut guard");
     spare.SetForbidden(true,false);
     Req(!RobeOffering.Consume(pawn,r,0,gun,2,poor) && !guns[1].Destroyed,"atomic forbidden");
     spare.SetForbidden(false,false);
     var qc=spare.TryGetComp<CompQuality>();qc.SetQuality(QualityCategory.Masterwork,null);
     Req(!RobeOffering.Consume(pawn,r,0,gun,2,poor) && !guns[1].Destroyed && r.Active.xp==0,"changed grade");
     qc.SetQuality(QualityCategory.Poor,null);
     rows=RobeLot.Inventory(pawn);poor=FindLot(guns[1]);
     var xp=poor.Unit(0,r.Limit)*2;
     Req(RobeOffering.Consume(pawn,r,0,gun,2,poor) && r.Active.xp==xp && spare.Destroyed && guns[1].Destroyed &&
         guns.Where((t,i)=>i!=1).All(t=>t.Spawned),"exact rifles");
     Req(!RobeOffering.Consume(pawn,r,0,gun,1,poor),"stale quote");
     var coat=FindLot(torn);
     Req(RobeOffering.Consume(pawn,r,0,armor,1,coat) && torn.Destroyed && cloth.All(t=>t.Spawned) && special.Spawned &&
         r.Active.xp==xp+coat.Unit(0,r.Limit) && r.Active.finePicks==0,"coat identity and XP");
     r.Active.xp=RobePath.Cost(r.Limit)-3;
     Req(RobeOffering.Consume(pawn,r,0,knife.def,1,FindLot(knife)) && r.Active.xp==RobePath.Cost(r.Limit) &&
         !RobeOffering.Consume(pawn,r,0,armor,1,FindLot(special)) && special.Spawned,"gear cap");
     r.Active.xp=0;r.seed=0;
     quest.questTags=null;quest.Destroy();
     Store(gun.defName,QualityCategory.Poor);
     Say("PASS universal gear, exact grade, durability, material, stale/regraded quote, forbidden, cap and protected gear");
 }
 static void Prepare(){
 map=Find.CurrentMap;Find.TickManager.DebugSetTicksGame(60000);
 foreach(var p in map.mapPawns.AllPawnsSpawned.ToList())p.Destroy(DestroyMode.Vanish);
 foreach(var cell in new CellRect(84,86,23,23).ClipInsideMap(map)){
 foreach(var t in cell.GetThingList(map).ToList())if(t.def.destroyable)t.Destroy(DestroyMode.Vanish);
 map.terrainGrid.SetTerrain(cell,TerrainDefOf.Soil);map.roofGrid.SetRoof(cell,null);map.fogGrid.Unfog(cell);}
 pawn=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("YJZ_Yunjianzi"),Faction.OfPlayer);GenSpawn.Spawn(pawn,new IntVec3(90,0,104),map);tid=pawn.thingIDNumber;
 c=pawn.TryGetComp<CompYunjianziCultivation>();if(!c.HasOpenedBoundScroll)c.CompleteBoundScrollStudy((Thing)AccessTools.Method(typeof(CompYunjianziCultivation),"FindBoundScroll").Invoke(c,null));c.RealmHediff.Severity=4;
 var story=GameComponent_YunjianziPursuit.Instance;story.enabled=story.initialized=story.finished=true;story.target=pawn;story.nodes.Clear();
 if(c.WornRobe==null)pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(YJZDefOf.YJZ_Apparel_YunjianRobe),true);
 r=c.WornRobe;
 Req(r!=null&&r.CanUse(pawn),"no robe");Say("PASS wearer "+c.RealmLabel);
 if(File.Exists(Path.Combine(dir,"script.flag"))){ScriptSetup();stage=19;return;}
 if(File.Exists(Path.Combine(dir,"robe-balance.flag"))){
   if(File.ReadAllText(Path.Combine(dir,"robe-balance.flag")).Trim()=="work"){WorkPrepare();stage=30;return;}
   if(File.ReadAllText(Path.Combine(dir,"robe-balance.flag")).Trim()=="cues"){SetUpCues();stage=80;return;}
   if(File.ReadAllText(Path.Combine(dir,"robe-balance.flag")).Trim()=="medicine"){PrepareMedicine();stage=70;return;}
   if(File.ReadAllText(Path.Combine(dir,"robe-balance.flag")).Trim()=="garden"){PrepareGarden();stage=60;return;}
   if(File.ReadAllText(Path.Combine(dir,"robe-balance.flag")).Trim()=="alchemy"){PrepareAlchemy();stage=50;return;}
   if(File.ReadAllText(Path.Combine(dir,"robe-balance.flag")).Trim()=="weave"){PrepareWeave();stage=40;return;}
   c.RunRobeBalance(dir);
   Say("PASS BALANCE");done=true;Application.Quit();return;
 }
 if(File.Exists(Path.Combine(dir,"blade.flag"))){BladePrepare();stage=9;return;}
 var zone=new Zone_Stockpile((StorageSettingsPreset)0,map.zoneManager);map.zoneManager.RegisterZone(zone);zone.settings.filter.SetAllowAll(null);
 int x=85;
 foreach(var name in new[]{"Steel","Steel","Plasteel","RawCorn","DevilstrandCloth","Gold","Silver","Milira_SplendidSteel","Milira_SunPlateSteel","Milira_SolarCrystal","Milira_SunLightFruit","YJZ_TrueJadeSteel","YJZ_DaoyuanPill","YJZ_LingqiPill","YJZ_Item_CloudBrocade"}){
 var d=D(name);
 var cell=new IntVec3(x++,0,100);zone.AddCell(cell);var t=ThingMaker.MakeThing(d);t.stackCount=Math.Min(d.stackLimit,75);GenSpawn.Spawn(t,cell,map);t.SetForbidden(false,false);
 Say(name+" "+RobeOffering.School(d)+" allowed="+RobeOffering.Permitted(d)+" stored="+t.IsInAnyStorage()+" usable="+RobeOffering.Usable(pawn,t)+" rot="+t.GetRotStage());
 }
 CheckGearOffers(zone);
 var defs=DefDatabase<ThingDef>.AllDefsListForReading.Where(d=>d.category==ThingCategory.Item).ToList();
 File.WriteAllLines(Path.Combine(dir,"stock.tsv"),defs.Select(d=>d.defName+"\t"+d.label+"\t"+RobeOffering.School(d)+"\t"+RobeOffering.Permitted(d)+"\t"+d.modContentPack?.Name));
 File.WriteAllLines(Path.Combine(dir,"traits.tsv"),Enumerable.Range(0,RobePath.TraitCount).Select(i=>i+"\t"+RobePath.School(i)+"\t"+CompCloudWardrobe.Titles[i]+"\t"+string.Join("\t",new[]{1,2,3,4,6,8,12,16,24,32,48,64,96}.Select(p=>CompCloudWardrobe.Explain(i,p)))));
 File.WriteAllLines(Path.Combine(dir,"materials.tsv"),defs.Where(RobeOffering.Permitted).Select(d=>d.defName+"\t"+d.label+"\t"+RobeOffering.School(d)+"\t"+RobeOffering.Value(d,0)+"\t"+RobeOffering.Value(d,RobeOffering.School(d)==1?2:1)+"\t"+d.modContentPack?.Name));
 File.WriteAllLines(Path.Combine(dir,"hands.tsv"),Enumerable.Range(0,5).SelectMany(group=>Enumerable.Range(0,256).Select(s=>
     group+"\t"+string.Join("\t",new RobePath().Hand(group,s,group==4?30:-1)))));
 Say("PASS categorized "+defs.Count+" defs");
 Req(RobeOffering.School(D("Gold"))==3 && RobeOffering.School(D("Silver"))==3 && RobeOffering.School(D("RawCorn"))==2 && RobeOffering.School(D("Steel"))==1,"category");
 for(int style=0;style<10;style++){
 int g=CompCloudWardrobe.GroupOf(style);
 var ids=new HashSet<int>();
 for(int i=0;i<1000;i++){var cards=r.PathAt(style).Hand(g,i);Req(cards.Select(v=>v/4).Distinct().Count()==3,"dupes");foreach(int v in cards)ids.Add(v/4);}
 Req(ids.Count==63&&ids.All(id=>!RobePath.Blade(id)),"leak");
 int[] weights=new int[4];
 for(int s=0;s<10000;s++)foreach(int card in r.PathAt(style).Hand(g,s))weights[RobePath.School(card/4)]++;
 for(int k=1;k<=3;k++)Req(Math.Abs(weights[k]/30000.0-(g==0?1.0/3:k==g?.8:.1))<.012,"weight");
 Say("PASS sample "+style+" = "+string.Join(",",weights));
 }
 Req(CompCloudWardrobe.Titles.Distinct().Count()==91 && Enumerable.Range(0,RobePath.TraitCount).All(i=>CompCloudWardrobe.Explain(i,3).Length>0),"descriptions");
 Req(RobeOffering.School(D("Milira_SunLightFruit"))==2 && RobeOffering.School(D("Milira_SolarCrystal"))==3 && RobeOffering.School(D("YJZ_TrueJadeSteel"))==1,"mod defs");
 var maxed=new RobePath{xp=RobePath.Cost(50),picks=Enumerable.Repeat((int)Stitch.Recoil*4+1,10).ToList()};
 for(int j=0;j<500;j++)Req(maxed.Hand(2,j).All(v=>v/4!=(int)Stitch.Recoil),"saturated trait");
 Req(!RobeOffering.Permitted(D("HumanOvum"))&&!RobeOffering.Permitted(D("Skull")),"excluded");
 Say("PASS maxed choice exclusion and protected items");
 for(int g=0;g<4;g++){var test=new RobePath();for(int n=1;n<=50;n++){test.xp=RobePath.Cost(n);var choice=test.Hand(g,77);Req(choice.All(card=>!RobePath.Blade(card/4)),"late hand pool");test.picks.Add(choice[0]);}Req(test.Level==50&&RobePath.Scale(test.Level)==32,"max scaling");}Say("PASS full 50-level progression for all schools");
 Say("PASS 10000 hands of distinct cards across all 63 clothing ids / 4 pools + material rules");
 Find.Selector.ClearSelection();Find.Selector.Select(pawn);Find.CameraDriver.SetRootPosAndSize(new Vector3(90,0,100),15);
 StartEntries();
 }
 static bool entryCheck;
 static int uiFrame, button, press, drawn;
 static Event original;
 static Rect statusBounds;
 static int tabPress, pageAction;
 static int[] checkRobeHand,checkSwordHand;
 static Vector2 pointer;
 // Unity replaces the synthetic position with the system cursor after ending a scroll group.
 static void ResumeTestPointer()
 {
     if(original!=null&&uiFrame>=121)Event.current.mousePosition=pointer;
 }
 static void TabProbe(Window __instance)
 {
     if(!entryCheck || __instance!=win || tabPress==0 || Event.current.type!=EventType.Repaint || original!=null)return;
     var r=new Rect(0,0,win.windowRect.width-12,win.windowRect.height-12);
     var target=RobeWindow.PageTab(r,pageAction==1).center;
     if(pageAction==2)target=new Vector2(450,275); // first robe pick
     if(pageAction==3)target=new Vector2(635,413); // middle ordinary technique
     if(pageAction==4)target=new Vector2(395,299); // first seal slot
     original=new Event(Event.current);
     Event.current=new Event{type=tabPress==2?EventType.MouseDown:EventType.MouseUp,button=0,clickCount=1,mousePosition=target};
     pointer=target;Event.current.mousePosition=target;
     tabPress--;
     // Run the real page controls in the root IMGUI event context. GUI.Window
     // rejects synthetic mouse events after Unity has assigned focus for repaint.
     try{win.DoWindowContents(r);}finally{RestoreEvent();}
 }
 static void Tap(int action){pageAction=action;tabPress=2;}
 static void VerifyCounters(int clothes,int sword)
 {
     var n=new BookChoices(c,c.WornRobe);
     Req(n.Robe==clothes&&n.Sword==sword,$"counts {n.Robe}/{n.Sword} expected {clothes}/{sword}");
     if(win!=null&&Find.WindowStack.Windows.Contains(win)&&tabPress==0)
     {
         var shown=(BookChoices)AccessTools.Field(win.GetType(),"counts").GetValue(win);
         Req(shown.Robe==clothes&&shown.Sword==sword,"window lags");
     }
 }
 static ThingWithComps probeSword;
 static void StartEntries()
 {
     Req(c.CompGetGizmosExtra().OfType<GizmoYunjianziCultivation>().Count()==1,"missing status panel");
     Req(!c.CompGetGizmosExtra().OfType<Command_Action>().Any(x=>x.defaultLabel==RobeWindow.BookTitle),"duplicate command");
     var h=new Harmony("yjz.robe.audit.entry");
     h.Patch(AccessTools.Method(typeof(GizmoYunjianziCultivation),"GizmoOnGUI"),prefix:new HarmonyMethod(typeof(RobeAudit),nameof(InputProbe)));
     h.Patch(AccessTools.Method(typeof(GizmoGridDrawer),"DrawGizmoGrid"),postfix:new HarmonyMethod(typeof(RobeAudit),nameof(RestoreEvent)));
     h.Patch(AccessTools.Method(typeof(Window),"WindowOnGUI"),prefix:new HarmonyMethod(typeof(RobeAudit),nameof(TabProbe)),postfix:new HarmonyMethod(typeof(RobeAudit),nameof(RestoreEvent)));
     h.Patch(AccessTools.Method(typeof(Widgets),"EndScrollView"),postfix:new HarmonyMethod(typeof(RobeAudit),nameof(ResumeTestPointer)));
     entryCheck=true;
     if(!c.HoldingZhuxie)AccessTools.Method(c.GetType(),"SummonZhuxie").Invoke(c,null);
     probeSword=pawn.equipment.Primary;
     r.Active.xp=RobePath.Cost(3);
     c.Blade.path.xp=RobePath.Cost(4);c.Blade.merit=CompZhuxie.Cost(4);
     c.Blade.grades=Enumerable.Repeat(70,4).ToList();
     c.Blade.slots[0]=-2;
     VerifyCounters(3,5);
     c.Energy=c.EnergyMax*.72f;c.Shield=c.ShieldMax*.64f;
 }
 // Inject down and up into the real IMGUI grid. Only the disposable audit
 // build runs this code. No OS cursor or input is touched.
 static void InputProbe(GizmoYunjianziCultivation __instance,Vector2 topLeft,float maxWidth)
 {
     if(!entryCheck||__instance.comp!=c||Event.current.type!=EventType.Repaint)return;
     drawn++;
     statusBounds=new Rect(topLeft.x,topLeft.y,__instance.GetWidth(maxWidth),Gizmo.Height);
     if(press==0||original!=null)return;
     var hit=GizmoYunjianziCultivation.EntryRect(statusBounds,button==2);
     original=new Event(Event.current);
     Event.current=new Event{type=press==2?EventType.MouseDown:EventType.MouseUp,button=0,
          clickCount=1,mousePosition=button==3?new Vector2(statusBounds.xMax-45,statusBounds.center.y):hit.center};
     press--;
 }
 static void RestoreEvent()
 {
     if(original==null)return;
     Event.current=original;original=null;
 }
 static void Click(int index){button=index;press=2;}
 static void CheckEntries()
 {
     uiFrame++;
     bool Open<T>() where T:Window => Find.WindowStack.Windows.OfType<T>().Any();
     bool Closed()=>!Open<Window_YunjianziCultivationTree>()&&!Open<RobeWindow>();
     var key=AccessTools.Field(typeof(CompYunjianziCultivation),"boundScrollConsumed");
     if(uiFrame>=59 && uiFrame<=83)
     {
         var book=Find.WindowStack.Windows.OfType<Window_YunjianziCultivationTree>().Single();
         int branch=(uiFrame-59)/3;
         if(branch==8){Say("PASS all eight branches fit a 1256x696 window, nodes separated");return;}
         if((uiFrame-59)%3==0){
             Messages.Clear();book.windowRect=new Rect(12,12,1256,696);
             AccessTools.Field(book.GetType(),"selectedBranch").SetValue(book,branch);
         }else if((uiFrame-59)%3==2){
             RobeShot("art-"+branch);
             var buttons=(Dictionary<string,Rect>)AccessTools.Field(book.GetType(),"nodeRects").GetValue(book);
             var all=buttons.Values.ToList();
             Req(all.Count>1&&all.All(n=>n.x>=0&&n.y>=0&&n.xMax<1220 && n.yMax<=617),"clipped branch "+branch);
             for(int j=0;j<all.Count;j++)for(int k=j+1;k<all.Count;k++)
                 Req(!all[j].Overlaps(all[k]),"overlap branch "+branch+" "+buttons.Keys.ElementAt(j)+" and "+buttons.Keys.ElementAt(k));
         }
         return;
     }
     switch(uiFrame){
         case 5:Messages.Clear();break;
         case 14:
             Req(drawn>0,"panel not drawn");
             Say($"PASS single panel on map {statusBounds} in {UI.screenWidth}x{UI.screenHeight}");
             RobeShot("entries");break;
         case 19:Click(3);break;
         case 24:
             Req(press==0 && Closed(),"status clickable");
             key.SetValue(c,false);break;
         case 27:Click(1);break;
         case 33:
             Req(press==0 && Closed(),"unread scroll bypass");
             Say("PASS bars do not open windows and unread skill tree locked");
             key.SetValue(c,true);break;
         case 37:Messages.Clear();Click(1);break;
         case 48:
             Req(press==0 && Open<Window_YunjianziCultivationTree>()&&!Open<RobeWindow>(),"left button failed drawn="+drawn+" press="+press);
             Say("PASS left button to skill tree");
             RobeShot("skills-open");break;
         case 51:
             var tree=Find.WindowStack.Windows.OfType<Window_YunjianziCultivationTree>().Single();
             var bounds=tree.windowRect;
             Req(bounds.x>=0 && bounds.y>=0 && bounds.xMax<=UI.screenWidth && bounds.yMax<=UI.screenHeight,"skill window clipped");
             Say("PASS skill window bounds "+bounds);
             AccessTools.Field(tree.GetType(),"selectedBranch").SetValue(tree,2);
             Messages.Clear();break;
         case 57:
             RobeShot("skills-shenji");break;
         case 85:Find.WindowStack.Windows.OfType<Window_YunjianziCultivationTree>().Single().Close();break;
         case 89:
             Messages.Clear();
             pawn.apparel.Remove((Apparel)r.parent);
             Req(c.WornRobe==null,"still wearing");break;
         case 94:Click(2);break;
         case 104:
             win=Find.WindowStack.Windows.OfType<RobeWindow>().Single();
             Req(win.swordPage&&!Open<Window_YunjianziCultivationTree>(),"naked book route");
             VerifyCounters(0,5);Say("PASS right button without robe opens sword page");win.Close();
             pawn.apparel.Wear((Apparel)r.parent,true);
             c.Energy=c.EnergyMax;c.Shield=c.ShieldMax;break;
         case 112:Click(2);break;
         case 121:
             win=Find.WindowStack.Windows.OfType<RobeWindow>().Single();
             Req(!win.swordPage&&!Open<Window_YunjianziCultivationTree>(),"robe route");
             Say("PASS right button with robe opens equipment page");
             VerifyCounters(3,5);
             checkRobeHand=r.Cards;checkSwordHand=c.Blade.Cards;
             Messages.Clear();break;
         case 126: RobeShot("tabs-robe");break;
         case 130: Messages.Clear();Tap(1);break;
         case 137:
             Req(win.swordPage,"switch to sword, remaining events "+tabPress);
             VerifyCounters(3,5);
             RobeShot("tabs-sword");break;
         case 141:Messages.Clear();Tap(0);break;
         case 147:
             Req(!win.swordPage&&r.Cards.SequenceEqual(checkRobeHand)&&c.Blade.Cards.SequenceEqual(checkSwordHand),"tab reroll");
             Say("PASS IMGUI two tabs, stable candidates and counts 3/5");
             Tap(2);break;
         case 154: VerifyCounters(2,5);Tap(1);break;
         case 160: Tap(3);break;
         case 167: VerifyCounters(2,4);Tap(4);break;
         case 173:
             Req(win.sealPage==0&&c.Blade.Choose(0,0),"select seal");
             break;
         case 179:
             VerifyCounters(2,3);
             Say("PASS each pick decrements once (robe, technique, guardian)");
             var actual=pawn.equipment.Primary;pawn.equipment.Remove(actual);
             break;
         case 185:
             VerifyCounters(2,0);
             Req(c.Blade.path.picks.Count==1&&!c.Blade.CanLearn,"sheathed choices");
             Say("PASS sword removed: 0 actionable, upgrades preserved");
             c.Blade.path=new RobePath();c.Blade.merit=0;c.Blade.grades.Clear();
             c.Blade.slots=Enumerable.Repeat(-1,5).ToList();
             r.Active.xp=0;r.Active.picks.Clear();
             pawn.equipment.AddEquipment(probeSword);
             Tap(0);break;
         case 192:
             VerifyCounters(0,0);Req(!win.swordPage,"restore robe");
             entryCheck=false;break;
     }
 }
 static void Logic(){
 var steel=D("Steel");var stacks=RobeOffering.Stored(pawn).Where(t=>t.def==steel).ToList();
 Req(stacks.Count==2,"steel inventory");
 var job=JobMaker.MakeJob(JobDefOf.HaulToCell,stacks[0],pawn.Position);
 Req(pawn.Reserve(stacks[0],job,1,-1,null,false),"reserve");
 Req(!RobeOffering.Usable(pawn,stacks[0]),"reserved offered");map.reservationManager.Release(stacks[0],pawn,job);
 stacks[0].SetForbidden(true,false);Req(!RobeOffering.Consume(pawn,r,0,steel,76)&&stacks.Sum(t=>t.stackCount)==150,"forbidden");stacks[0].SetForbidden(false,false);
 Req(RobeOffering.Consume(pawn,r,0,steel,95)&&RobeOffering.Stored(pawn).Where(t=>t.def==steel).Sum(t=>t.stackCount)==55,"split");
 Req(stacks[0].Destroyed && stacks[1].stackCount==55 && r.Active.xp==95*RobeOffering.Value(steel,0),"nearest stack first");
 Say("PASS Steel x95 -> "+r.Active.xp+" xp, level "+r.Active.Level+"; left "+stacks[1].stackCount);
 Req(r.Active.Level>=2&&r.Pick(r.Cards[1]),"pick");
 Say("PASS forbidden, atomic stock check, split, absorption and pick");
 var seat=ThingMaker.MakeThing(D("YJZ_Building_MeditationCushion"),D("Cloth")).TryGetComp<CompYunjianziMeditationSeat>();
 c.MeditateForTicks(7500,seat);int a=r.focus;var old=r.Cards;Req(r.Refresh()&&!r.Cards.SequenceEqual(old),"focus "+a);
 c.PlayZitherForTicks(2500);Req(r.focus>0,"zither");Say("PASS meditation reroll + zither");
 Req(r.Shift(pawn,4) && !r.Shift(pawn,5) && r.Remaining==600000 && pawn.apparel.WornApparel.Contains((Apparel)r.parent),"cd");
 Req(((Apparel)r.parent).WornGraphicPath.EndsWith("R4"),"graphic");
 ready=r.ready;
 Req(RobeOffering.Consume(pawn,r,4,D("RawCorn"),75),"corn");
 Req(RobeOffering.Consume(pawn,r,4,D("DevilstrandCloth"),55),"cloth");
 Req(r.Pick(r.Cards[0])&&r.Pick(r.Cards[2]),"double pick");
 Say("PASS worn shift, graphic path, cooldown and per-path growth");
 if(!c.HoldingZhuxie)AccessTools.Method(typeof(CompYunjianziCultivation),"SummonZhuxie").Invoke(c,null);
 c.Blade.path.chain=2;c.Blade.path.hone=5000;r.PathAt(7).casts=1;r.PathAt(7).dew=2200;
 // Keep the wearer, hit source and recipient visible in the UI regression capture.
 r.seed=Enumerable.Range(1,5000).First(s=>r.Active.Hand(r.Group,s,limit:r.Limit).Any(card=>card/4==(int)Stitch.Siphon));
 saved=r.Cards;
 win=new RobeWindow(c,r);Find.WindowStack.Add(win);
 SelectOffering(D("DevilstrandCloth"));
 }
 static void Finish(){
 Find.TickManager.DebugSetTicksGame(ready-1);Req(!r.Shift(pawn,2),"early");Find.TickManager.DebugSetTicksGame(ready);Req(r.Shift(pawn,2),"late");
 Req(c.Blade.path.chain==2&&c.Blade.path.hone==5000&&r.PathAt(7).casts==1&&r.PathAt(7).dew==2200,"combo persistence");
 Say("PASS 599999/600000 tick edge + combo save");
 var steel=D("Steel");var stack=RobeOffering.Stored(pawn).First(t=>t.def==steel);
 int oldCount=stack.stackCount;
 r.Active.xp=RobePath.Cost(40)-5;
 Req(RobeOffering.Capacity(r,steel)==1 && !RobeOffering.Consume(pawn,r,2,steel,2) && stack.stackCount==oldCount,"over cap");
 Req(RobeOffering.Consume(pawn,r,2,steel,1) && stack.stackCount==oldCount-1 && r.Active.xp==RobePath.Cost(40),"last item cap");
 Say("PASS final steel x1, credited 5 of "+RobeOffering.Value(steel,r.Group)+", two items rejected");
 var path=c.Blade.path;path.xp=r.Active.xp=RobePath.Cost(40);path.picks=Enumerable.Range(0,6).Select(i=>i*4+1).ToList();
 c.Energy=c.EnergyMax;c.Shield=0;
 Req(c.SwordDamage>100&&c.SwordCooldown<1.25f,"blade");c.OnZhuxieHit(null);Req(c.Shield>0,"sword shield");
 Req(RobeOffering.Capacity(r,D("Steel"))==0&&!RobeOffering.Consume(pawn,r,2,D("Steel"),1),"cap");
 c.RealmHediff.Severity=5;Req(RobeOffering.Capacity(r,D("Steel"))>0,"breakthrough");
 Say("PASS sword, cap, breakthrough");
 path.picks=RobePath.Pools[4].Select(i=>i*4+1).ToList();path.hone=0;path.chain=0;
 var seat=ThingMaker.MakeThing(D("YJZ_Building_MeditationCushion"),D("Cloth")).TryGetComp<CompYunjianziMeditationSeat>();
 c.MeditateForTicks(5000,seat);Req(path.hone==0,"no bonus hone for meditation");
 for(int step=0;step<200;step++)c.RechargeHone();
 Req(path.hone==10000,"four hours of passive hone");
 float first=c.RobeHitFactor(pawn);c.Energy=0;c.OnZhuxieHit(null);c.OnZhuxieHit(null);
 Req(c.RobeHitFactor(pawn)>first && c.Energy>0 && path.chain==2 && path.hone==5000,"third strike");
 c.OnZhuxieHit(null);Req(path.chain==0 && path.hone==2500,"chain");
 Say("PASS passive sword reserve, third hit and energy");
 Find.TickManager.DebugSetTicksGame(r.ready);Req(r.Shift(pawn,6),"armor");
 path=r.Active;path.xp=RobePath.Cost(10);path.picks=Enumerable.Range(6,6).Select(i=>i*4+1).ToList();
 c.Shield=1;c.Energy=0;var info=new DamageInfo(DamageDefOf.Cut,100);c.PostPreApplyDamage(ref info,out bool absorbed);
 Req(absorbed&&c.Shield>1&&c.Energy>0,"rescue");c.Shield=1;info=new DamageInfo(DamageDefOf.Cut,100);c.PostPreApplyDamage(ref info,out absorbed);
 Req(!absorbed&&info.Amount<99&&c.Shield==0,"rescue cap");
 Say("PASS break, recovery, mitigation, rescue lock");
 path.xp=RobePath.Cost(20);path.picks=RobePath.Pools[2].Select(i=>i*4+1).ToList();
 pawn.pather.StopDead();
 c.Shield=1;info=new DamageInfo(DamageDefOf.Burn,100);c.PostPreApplyDamage(ref info,out absorbed);
 Req(r.shatterReady==Find.TickManager.TicksGame+600 && Math.Abs(info.Amount-(100f/1.4f-1f))<.01f,$"shatter ready={r.shatterReady} expected={Find.TickManager.TicksGame+600}, damage={info.Amount}, moving={pawn.pather.Moving}, hp={c.Shield}, guard={c.ThreadPower(Stitch.Guard)}, last={c.ThreadPower(Stitch.Last)}, ash={c.ThreadPower(Stitch.Ash)}");c.MeditateForTicks(1500,seat);Req(path.healing==500&&c.Shield>0,"mend");
 Say("PASS shatter, burn reduction, meditation shield and mend clock");
 Find.TickManager.DebugSetTicksGame(r.ready);Req(r.Shift(pawn,8),"ritual");
 path=r.Active;path.xp=RobePath.Cost(10);path.picks=Enumerable.Range(12,6).Select(i=>i*4+1).ToList();
 c.Energy=c.EnergyMax;float e=c.Energy;
 Req(c.RobeCooldown(1800)<1800&&c.RobeEnergyRecoveryFactor>1.5f,"ritual regen");
 AccessTools.Method(c.GetType(),"CastWithRobe").Invoke(c,new object[]{5f,true});Req(c.Shield>0&&c.Energy>e-5f,"cast refund");
 Say("PASS cooldown, regen, cast refund and shield");
 path.picks=RobePath.Pools[3].Select(i=>i*4+1).ToList();path.xp=RobePath.Cost(20);path.dew=0;path.casts=0;r.focus=0;
 c.PlayZitherForTicks(2500,seat);Req(path.dew>5000&&r.focus>path.dew&&c.ElementDelay(1200)<c.RobeCooldown(1200),"song focus");
 int dew=path.dew;float[] refunds=new float[3];
 for(int i=0;i<3;i++){c.Energy=c.EnergyMax;float before=c.Energy;AccessTools.Method(c.GetType(),"CastWithRobe").Invoke(c,new object[]{5f,true});refunds[i]=5+c.Energy-before;}
 Req(path.dew==dew-5000&&refunds[2]>refunds[0]&&refunds[0]>0&&refunds[2]<5,"three casts "+string.Join(",",refunds));
 Say("PASS zither seat, focus, dew and third spell");
 path.picks=Enumerable.Range(12,6).Select(i=>i*4+1).ToList();
 int lockTick=r.ready;var pos=pawn.Position;
 pawn.apparel.TryDrop((Apparel)r.parent,out Apparel robe,pos,false);var loc=robe.Position;
 r.Shape(1,pawn);Req(r.Cut==8,"ground bypass");r.Shape(-1,pawn);
 var cloth=map.listerThings.ThingsOfDef(YJZDefOf.YJZ_Item_FoldedCloudRobe).Select(t=>t.TryGetComp<CompCloudWardrobe>()).Single(t=>t.Imprinted);
 Req(cloth.ready==lockTick && !RobeOffering.Usable(pawn,cloth.parent),"unweave");cloth.Shape(3,pawn);Req(!cloth.parent.Destroyed,"reweave bypass");cloth.Shape(8,pawn);
 var again=map.listerThings.ThingsOfDef(YJZDefOf.YJZ_Apparel_YunjianRobe).Select(t=>t.TryGetComp<CompCloudWardrobe>()).Single(t=>t.Imprinted);
 Req(again.ready==lockTick&&again.Active.picks.Count==6,"lost state");Say("PASS ground and folded robe state preservation");
 }
}}
