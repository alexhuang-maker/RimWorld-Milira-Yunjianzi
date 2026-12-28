using System;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static Command_Action ExitCommand() => pawn.GetGizmos().OfType<Command_Action>()
            .SingleOrDefault(g=>g.defaultLabel=="强行出关");

        static void StartAttempt(Building seat,bool guard=false)
        {
            Move(pawn,seat.Position);
            var job=JobMaker.MakeJob(YJZDefOf.YJZ_Breakthrough,seat.Position,seat);
            job.playerForced=true;
            job.count=JobDriver_YunjianziBreakthrough.OrderCode(c.Realm,false,guard);
            pawn.jobs.StartJob(job,JobCondition.InterruptForced);
            for(int n=0;n<12;n++){At(Now+1);pawn.jobs.curDriver.DriverTick();}
            Check(pawn.CurJob==job && ExitCommand()!=null,"active retreat has an emergency command");
        }

        static Action ConfirmExit()
        {
            ExitCommand().action();
            var box=Find.WindowStack.WindowOfType<Dialog_MessageBox>();
            Check(box!=null && box.buttonAText=="出关迎敌" && box.buttonBText=="继续闭关","confirmation has both choices");
            var action=box.buttonAAction;
            box.Close();
            return action;
        }

        static bool EscapeAudit()
        {
            if(phase==55)
            {
                Check(ExitCommand()==null,"no command outside retreat");
                c.AddCultivation(c.Missing,false);
                c.Energy=13;
                StartAttempt(cushion);
                var first=ConfirmExit();
                Check(!pawn.Drafted && c.CanBreakthrough && c.EnergyMax==100 && ExitCommand()!=null,"cancel leaves progress and price untouched");
                first();
                Check(pawn.Drafted && c.EnergyMax==50 && c.Energy==13 && c.Realm==1 && !c.CanBreakthrough &&
                    c.AutoCultivationCoolingDown && ExitCommand()==null,"early exit halves only cultivation and allows low energy");
                pawn.drafter.Drafted=false;
                c.AddCultivation(c.Missing,false);
                StartAttempt(cushion);
                first();
                Check(c.EnergyMax==100 && ExitCommand()!=null,"stale callback cannot consume another retreat");
                while(c.Realm==1 && pawn.CurJobDef==YJZDefOf.YJZ_Breakthrough)
                {
                    At(Now+1);pawn.jobs.curDriver.DriverTick();
                }
                Check(c.Realm==2 && c.EnergyMax==100 && ExitCommand()==null,"new attempt can complete normally");
                WardRealm(4); c.AddCultivation(c.Missing,false);
                Perk(YunjianziSkills.BlinkStrike);
                c.Energy=c.EnergyMax;
                Flags();
                Check(CloudFaith.Instance.Price(pawn,false)==0 && !CloudFaith.Instance.Founded,"unfounded spirit attempt is free");
                StartAttempt(platform);
                Check(((JobDriver_YunjianziBreakthrough)pawn.jobs.curDriver).paidIncense==0,"free entry pays zero");
                Check(((JobDriver_YunjianziBreakthrough)pawn.jobs.curDriver).GuardBanners==4,"ward active before leaving");
                Save(56,"PracticeEmergency");
                return false;
            }
            if(phase==56)
            {
                if(frame==13)
                {
                    Find.Selector.ClearSelection();Find.Selector.Select(pawn);
                    Find.CameraDriver.SetRootPosAndSize(pawn.DrawPos,8f);
                    Messages.Clear();
                }
                if(frame==25)ExitCommand().action();
                if(frame==37)UnityEngine.ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Folder,"forced-exit.png"));
                if(frame<44)return false;
                Find.WindowStack.WindowOfType<Dialog_MessageBox>()?.Close();
                Check(c.Realm==4 && c.EnergyMax==8000 && ExitCommand()!=null,"mid-retreat save restores command");
                var leave=ConfirmExit();
                leave();leave();
                Check(c.Realm==4 && c.EnergyMax==4000 && c.Energy==4000 && !c.CanBreakthrough &&
                    c.HasSkill(YunjianziSkills.BlinkStrike) && pawn.Drafted && pawn.CurJobDef!=YJZDefOf.YJZ_Breakthrough &&
                    ExitCommand()==null,"single charge, unchanged realm and learned skills, immediate draft");
                Check(pawn.CanReserve(platform),"platform released");
                var target=WardAttacker(13,5);
                Check(pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.AttackMelee,target),JobTag.Misc) &&
                    pawn.CurJobDef==JobDefOf.AttackMelee,"melee order accepted immediately");
                Reload(57);return false;
            }
            AuditFasting();
            AuditHone();
            return true;
        }

        static void AuditFasting()
        {
            var food=pawn.needs.food;
            var rest=pawn.needs.rest;
            var joy=pawn.needs.joy;
            bool Near(float a,float b)=>Math.Abs(a-b)<.0001f;
            WardRealm(2);c.AddCultivation(c.Missing,false);
            Check(!c.RealmTip(false).Contains("辟谷") && !c.RealmTip(true).Contains("辟谷"),"no fasting tip before Zifu");
            food.CurLevelPercentage=rest.CurLevelPercentage=.44f;
            Check(Near(food.CurLevelPercentage,.44f) && Near(rest.CurLevelPercentage,.44f),"early realm unaffected");
            joy.CurLevel=.15f;
            Check(c.CompleteBreakthrough(2) && Near(food.CurLevelPercentage,.70f) && Near(rest.CurLevelPercentage,.70f) &&
                Near(joy.CurLevel,.15f),"promotion sets both floors without joy");
            string panel=c.RealmTip(false),book=c.RealmTip(true);
            var stage=c.RealmHediff.CurStage;
            string health=c.RealmHediff.GetTooltip(pawn,false);
            Check(panel.Contains("【紫府】") && panel.Contains(stage.overrideTooltip) && !panel.Contains(stage.extraTooltip) &&
                book.Contains(stage.overrideTooltip) && book.Contains(stage.extraTooltip) && book.Contains("一饭一梦") &&
                health.Contains(stage.overrideTooltip) && health.Contains(stage.extraTooltip) &&
                panel.Contains("70") && book.Contains("70") &&
                panel.Substring(panel.IndexOf("辟谷"))==book.Substring(book.IndexOf("辟谷")),
                "two reflections share identical fasting rules from Zifu");
            food.CurLevelPercentage=rest.CurLevelPercentage=1f;
            At(Now+150);
            food.NeedInterval();rest.NeedInterval();c.MaintainFastingNeeds();
            Check(food.CurLevelPercentage<1 && rest.CurLevelPercentage<1,"fed and rested pawn can lose both needs");
            for(int i=0;i<240;i++){At(Now+150);food.NeedInterval();rest.NeedInterval();}
            Check(Near(food.CurLevelPercentage,.70f) && Near(rest.CurLevelPercentage,.70f) &&
                !food.Starving && Near(joy.CurLevel,.15f),"natural fall stops at 70% with no free joy");
            food.CurLevel=rest.CurLevel=0;
            Check(Near(food.CurLevelPercentage,.70f) && Near(rest.CurLevelPercentage,.70f),"instant depletion is clamped");
            float start=joy.CurLevel;
            Thing meal=Place<Thing>("MealSimple",1,0);
            float nutrition=meal.Ingested(pawn,food.NutritionWanted);
            food.CurLevel+=nutrition;
            Check(food.CurLevelPercentage>.70f && joy.CurLevel>start && joy.CurLevel<=start+.051f,
                $"meal improves food and recreation {start:F3} -> {joy.CurLevel:F3}");
            start=joy.CurLevel;
            rest.TickResting(1);
            rest.NeedInterval();
            Check(Near(joy.CurLevel,start),"resting while awake is not sleep");
            pawn.jobs.EndCurrentJob(JobCondition.InterruptForced,false);
            Check(RestUtility.CanFallAsleep(pawn),"floor leaves enough room for ordinary sleep");
            var lay=JobMaker.MakeJob(JobDefOf.LayDown,pawn.Position);
            pawn.jobs.StartJob(lay,JobCondition.InterruptForced);
            for(int i=0;i<20 && pawn.Awake() && pawn.CurJob==lay;i++)
            {
                At(Now+1);
                pawn.jobs.curDriver.DriverTick();
            }
            Check(!pawn.Awake() && pawn.CurJob==lay,"vanilla lay-down job actually enters sleep");
            float prior=rest.CurLevelPercentage;
            for(int n=0;n<40;n++){At(Now+150);rest.TickResting(1);rest.NeedInterval();}
            Check(rest.CurLevelPercentage>prior && joy.CurLevel>start && joy.CurLevel<=start+.051f,
                $"sleep restores rest and recreation {start:F3} -> {joy.CurLevel:F3}");
            pawn.jobs.EndCurrentJob(JobCondition.InterruptForced,false);
            var colonist=map.mapPawns.FreeColonistsSpawned.First(p=>p!=pawn && YunjianziRealmUtility.RealmOf(p)==0 && p.needs?.food!=null && p.needs?.rest!=null);
            colonist.needs.food.CurLevelPercentage=colonist.needs.rest.CurLevelPercentage=.22f;
            Check(Near(colonist.needs.food.CurLevelPercentage,.22f) && Near(colonist.needs.rest.CurLevelPercentage,.22f),
                "regular colonists have no floor");
            WardRealm(5);
            food.CurLevelPercentage=rest.CurLevelPercentage=.05f;
            Check(Near(food.CurLevelPercentage,.70f) && Near(rest.CurLevelPercentage,.70f),"Huashen retains the same floor");
        }

        static void AuditHone()
        {
            c.AddCultivation(c.Missing,false);
            c.Energy=c.EnergyMax;
            var path=c.Blade.path;
            var robe=c.WornRobe;
            path.xp=RobePath.Cost(50);
            path.picks.Add((int)Stitch.Hone*4+1);
            path.hone=0;robe.focus=CompCloudWardrobe.FocusCost*3;
            Check(!c.NeedsRobePractice && c.EnergyMax==32000,"empty blade does not force meditation at max cultivation");
            c.MeditateForTicks(5000,platform.GetComp<CompYunjianziMeditationSeat>());
            Check(path.hone==0,"meditation multiplier adds no charges");
            void AdvanceBlade(int hours)
            {
                int end=Now+hours*GenDate.TicksPerHour;
                while(Now<end){At(Now+1);if(pawn.IsHashIntervalTick(50))c.CompTick();}
            }
            float normal=c.RobeHitFactor(pawn);
            AdvanceBlade(1);
            Check(path.hone==2500 && c.RobeHitFactor(pawn)>normal,"one hour of ordinary time charges one empowered hit");
            c.OnZhuxieHit(null);
            Check(path.hone==0,"hit consumes one charge");
            AdvanceBlade(7);
            Check(path.hone==15000,"six charges capped after seven hours");
            path.picks.Clear();path.hone=1130;
            AdvanceBlade(1);
            Check(path.hone==1130,"no charge without the trait");
        }
    }
}
