using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using static Yunjianzi.YunjianziSkills;

namespace Yunjianzi
{
    public sealed partial class Window_YunjianziCultivationTree
    {
        internal bool CheckBadges()
        {
            UpdateAvailableSkills();
            return All.All(n => availableSkills[n.Branch].Contains(n.Label) == (comp.SkillLockReason(n)==null));
        }

        internal bool CheckIndex()
        {
            OpenIndex();
            if (matches.Count != All.Count) return false;
            search.filter.Text = "麒麟";
            RefreshIndex();
            if (!matches.Contains(Get(ShenjiWyvern))) return false;
            search.filter.Text = "神分四象";
            RefreshIndex();
            if (matches.Single() != Get(ShenjiDualControl)) return false;
            search.Reset();
            filter = Filter.Learned;
            RefreshIndex();
            if (matches.Count != All.Count(n => comp.HasLearned(n.Id))) return false;
            filter = Filter.Available;
            RefreshIndex();
            return matches.Count > 0 && matches.Count == All.Count(n => comp.SkillLockReason(n)==null) &&
                matches.All(n => comp.SkillLockReason(n)==null);
        }
    }

    internal static partial class PracticeRuntime
    {
        static Window_YunjianziCultivationTree comfortBook;
        static bool ComfortAudit()
        {
            void Capture(string name) => ScreenCapture.CaptureScreenshot(Path.Combine(Folder,name+".png"));
            void Next() { phase++; frame=0; }
            if (phase==0)
            {
                Setup();
                foreach(var w in Find.WindowStack.Windows.Where(w=>w.forcePause).ToList()) Find.WindowStack.TryRemove(w,false);
                Find.Selector.ClearSelection(); Find.Selector.Select(pawn);
                Find.CameraDriver.SetRootPosAndSize(pawn.DrawPos,8);
                Messages.Clear();
                comfortBook = new Window_YunjianziCultivationTree(c);
                Find.WindowStack.Add(comfortBook);
                phase=20;frame=0;return false;
            }
            if(phase==20) { Capture("first"); Next();return false; }
            if(phase==21)
            {
                Check(comfortBook.CheckBadges(),"initial tab counts");
                comfortBook.Close();
                var book = comfortBook = new Window_YunjianziCultivationTree(c);
                Check(book.CheckBadges(),"tab counts before practice");
                Check(book.PracticeAction().seat==platform,"book selects fastest reachable seat");
                platform.SetForbidden(true,false);
                Check(book.PracticeAction().seat==cushion,"skip forbidden seat");
                cushion.SetForbidden(true,false);
                Check(book.PracticeAction().label=="蒲团和修行台不可用","unavailable meditation buildings named");
                cushion.SetForbidden(false,false);
                platform.SetForbidden(false,false);
                pawn.drafter.Drafted=true;
                Check(book.PracticeAction().seat==null,"no orders when drafted");
                pawn.drafter.Drafted=false;
                Check(c.DescribeSkillLock(Get(ShenjiDualControl),out var realm,out _)!=null && realm=="需紫府","realm hint");
                var seat=book.PracticeAction().seat;
                c.BeginMeditationOrBreakthrough(seat);
                Check(pawn.CurJobDef==YJZDefOf.YJZ_Meditate && pawn.CurJob.targetB.Thing==seat &&
                    book.PracticeAction().seat==null,"normal meditation job, no duplicate");
                pawn.jobs.EndCurrentJob(JobCondition.InterruptForced,startNewJob:false);
                WardRealm(3); c.AddCultivation(c.Missing,false); c.Energy=c.EnergyMax;
                platform.SetForbidden(true,false);
                Check(book.PracticeAction().seat==null,"cannot break through on cushion at Zifu");
                Check(book.PracticeAction().label=="白玉修行台不可用","late retreat names the required building");
                platform.SetForbidden(false,false);
                Check(book.PracticeAction().seat==platform && c.CanBreakthrough,"retreat seat");
                c.BeginMeditationOrBreakthrough(book.PracticeAction().seat);
                var confirmation=Find.WindowStack.WindowOfType<Dialog_MessageBox>();
                Check(confirmation!=null && pawn.CurJobDef!=YJZDefOf.YJZ_Breakthrough,"retreat confirmation retained");
                confirmation.Close();
                Perk(ShenjiSummon);
                Check(book.CheckBadges(),"tab counts after free lesson");
                Check(c.DescribeSkillLock(Get(ShenjiDualControl),out var label,out var need)!=null &&
                    need==Get(ShenjiPairControl) && label=="先悟神分两仪","missing prerequisite");
                float before=c.Energy;
                Check(book.Locate(need) && !c.HasLearned(need.Id) && c.Energy==before && !c.HasDaoChoice,"locate only");
                Perk(ShenjiShield);
                c.Energy=1;
                Check(book.CheckBadges(),"tab counts with low energy");
                Check(c.DescribeSkillLock(need,out var low,out _ )!=null && low.StartsWith("缺 "),"energy shortfall "+low);
                Messages.Clear();
                Find.WindowStack.Add(book);
                phase=1;frame=0;return false;
            }
            if(phase==1) { Capture("tree"); Next(); return false; }
            if(phase==2)
            {
                c.Energy=c.EnergyMax;
                Check(comfortBook.CheckBadges(),"tab counts after refill");
                Check(comfortBook.CheckIndex(),"name, description, known and available filters");
                Next();return false;
            }
            if(phase==3) { Capture("index"); Next();return false; }
            if(phase==4)
            {
                comfortBook.Close();
                Perk(WindSign);
                var book=comfortBook=new Window_YunjianziCultivationTree(c);
                Check(book.CheckBadges(),"tab counts after choosing a path");
                Check(!book.Locate(Get(Tread)) && book.ArrangeTabs()==4,"locked path cannot be entered through index");
                WardRealm(4);c.AddCultivation(c.Missing,false);c.Energy=c.EnergyMax;
                Check(c.DescribeSkillLock(Get(Jade),out _,out var need)!=null && need==Get(Tread) &&
                    book.Locate(need) && c.GatePath(1)==null,"cross-branch prerequisite does not choose second path");
                Prefs.DisableTinyText=true;
                Messages.Clear();Find.WindowStack.Add(book);
                book.windowRect=new Rect(32,32,974,598);
                Next();return false;
            }
            if(phase==5) { Capture("compact"); Next();return false; }
            if(phase==6)
            {
                comfortBook.Close();
                Check(PillCaseWindow.RestockLabel(0,2,0)=="停补" && PillCaseWindow.RestockLabel(2,2,0)=="已备齐" &&
                    PillCaseWindow.RestockLabel(4,1,3)=="待补 3" && PillCaseWindow.RestockLabel(4,1,1)=="缺 2 枚","stock labels");
                var supply=Place<Thing>(AlchemyPillEffect.Guiyuan,2,1);supply.stackCount=6;supply.SetForbidden(false,false);
                var t=ThingMaker.MakeThing(Def(AlchemyPillEffect.Zuowang));
                pawn.inventory.innerContainer.TryAdd(t);
                PillCase.SetTarget(pawn,AlchemyPillEffect.Zuowang,1);
                c.Energy=10;
                var pills=new PillCaseWindow(c);
                Traverse.Create(pills).Field<int>("editing").Value=1;
                Find.WindowStack.Add(pills);
                Next();return false;
            }
            if(phase==7) { Capture("stock"); Next();return false; }
            if(phase==8)
            {
                Find.WindowStack.WindowOfType<PillCaseWindow>().Close();
                Prefs.DisableTinyText=false;
                pawn.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(YJZDefOf.YJZ_Weapon_Zhuxie));
                var blade=c.Blade;
                blade.slots[2]=-2;
                var book=RobeWindow.OpenBook(c);
                Check(book.swordPage && book.sealPage==2 && blade.slots[2]==-2,"direct pending seal, no selection");
                Find.WindowStack.Add(book);
                Next();return false;
            }
            if(phase==9) { Capture("seal"); Next();return false; }
            if(phase==10)
            {
                Find.WindowStack.WindowOfType<RobeWindow>().Close();
                var blade=c.Blade;
                blade.path.xp=RobePath.Cost(2);blade.merit=CompZhuxie.Cost(2);blade.grades.AddRange(new[]{65,60});
                var priority=RobeWindow.OpenBook(c);
                Check(priority.swordPage && priority.sealPage==-1,"sword techniques before seals");
                c.WornRobe.Active.xp=RobePath.Cost(2);
                var robeBook=RobeWindow.OpenBook(c);
                Check(!robeBook.swordPage,"retain robe priority when both have options");
                robeBook.SetBookFixture(quote:true);
                Find.WindowStack.Add(robeBook);
                Next();return false;
            }
            if(phase==11) { Capture("robe"); Next();return false; }
            if(phase==12)
            {
                Find.WindowStack.WindowOfType<RobeWindow>().Close();
                var robe=c.WornRobe;
                robe.Active.picks.AddRange(new[]{(int)Stitch.Spring*4+1,(int)Stitch.Salve*4+1});
                robe.washes=1;
                var wash=new RobeWindow(c,robe);
                wash.SetBookFixture(wash:true);
                Find.WindowStack.Add(wash);
                Next();return false;
            }
            if(phase==13) { Capture("wash"); Next();return false; }
            if(phase==14)
            {
                Find.WindowStack.WindowOfType<RobeWindow>().Close();
                Find.Selector.ClearSelection();Find.Selector.Select(mech);
                Next();return false;
            }
            if(phase==15)
            {
                Check(!GenText.ContainsEmptyLines(mech.GetInspectString()),"companion inspection has no empty lines");
                Capture("shield"); Next();return false;
            }
            if(phase==16)
            {
                var pool=SetNode(WardPoolId,3,5);
                Find.Selector.ClearSelection();Find.Selector.Select(pool.parent);
                Find.WindowStack.Add(new CourtyardWindow(pool));
                Next();return false;
            }
            if(phase==17) { Capture("court"); Next();return false; }
            if(phase==18)
            {
                Find.WindowStack.WindowOfType<CourtyardWindow>().Close();
                var furnace=Place<Building_AlchemyFurnace>("YJZ_AlchemyFurnace",-7,-4);
                Find.Selector.ClearSelection(); Find.Selector.Select(furnace);
                phase=22;frame=0;return false;
            }
            if(phase==22)
            {
                Check(InspectPaneUtility.OpenTab(typeof(ITab_AlchemyFuel))!=null,"alchemy fuel tab");
                Next();return false;
            }
            if(phase==23) { Capture("fuel"); Next();return false; }
            if(phase==24)
            {
                var chest=Place<Building_TreasureCasket>("YJZ_TreasureCasket",-6,5);
                Place<Thing>(AlchemyPillEffect.Guiyuan,-6,5).stackCount=5;
                Find.Selector.ClearSelection();Find.Selector.Select(chest);
                Next();return false;
            }
            if(phase==25)
            {
                Check(InspectPaneUtility.OpenTab(typeof(ITab_YunjianziCasketContents))!=null,"casket contents tab");
                Next();return false;
            }
            if(phase==26) { Capture("chest"); Next();return false; }
            if(phase==27)
            {
                var chest=Place<Building_YunjianziInheritanceChest>("YJZ_InheritanceChest",-3,-5);
                Check(chest.GetInspectString()==Building_YunjianziInheritanceChest.LockedHint,"sealed chest keeps lock hint");
                chest.BindTo(pawn);
                chest.Open();
                Check(chest.StorageReady,"inheritance rewards cleared");
                void VerifyStacks(int expected)
                {
                    string text=chest.GetInspectString();
                    Check(ITab_YunjianziCasketContents.Contents(chest).Count==expected &&
                        text.Contains($"已存 {expected} / 200 组") && !text.Contains("空的"), "actual cargo "+text);
                }
                VerifyStacks(0);
                var steel=Place<Thing>("Steel",-3,-5);
                steel.stackCount=35;
                Place<Thing>("Plasteel",-3,-5).stackCount=50;
                VerifyStacks(2);
                Check(ITab_YunjianziCasketContents.TryWithdraw(chest,steel,5)==null,"partial withdrawal");
                VerifyStacks(2);
                Check(ITab_YunjianziCasketContents.TryWithdraw(chest,steel,30)==null,"full withdrawal");
                VerifyStacks(1);
                Place<Thing>("Jade",-3,-5).stackCount=30;
                Place<Thing>("Gold",-3,-5).stackCount=25;
                VerifyStacks(3);
                Messages.Clear();
                Find.Selector.ClearSelection(); Find.Selector.Select(chest);
                Next();return false;
            }
            if(phase==28)
            {
                Check(InspectPaneUtility.OpenTab(typeof(ITab_YunjianziCasketContents))!=null,"inheritance cargo tab");
                Next();return false;
            }
            if(phase==29) { ScreenshotTaker.TakeNonSteamShot("cloud-cargo");Next();return false; }
            return true;
        }
    }
}
