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
    // Use the actual book and its card draws in the disposable test profile.
    internal static partial class PracticeRuntime
    {
        static readonly HashSet<string> dodgeLabels=new();
        static readonly HashSet<string> dodgeOverflows=new();
        static readonly List<string> dodgeCards=new();
        static bool measuringChoice, oldTiny;
        static int bookStage;
        static RobeWindow dodgeWindow;

        static int[] pendingWash;
        static int pendingFocus;

        static void PrepareWashCheck()
        {
            var robe=c.WornRobe;
            var path=robe.Active;
            path.xp=RobePath.Cost(5);
            robe.washes=robe.focus=0;
            var original=path.picks.Single();
            var normal=robe.Cards;
            var dose=Place<Thing>(AlchemyPillEffect.Ningshen,3,-7);
            dose.stackCount=5;
            var usable=dose.TryGetComp<CompUsable>();
            for(int n=1;n<=3;n++)
            {
                usable.UsedBy(pawn);
                Check(dose.stackCount==5-n && robe.washes==n && robe.focus==n*CompCloudWardrobe.FocusCost &&
                    normal.SequenceEqual(robe.Cards),"凝神丹 adds one wash and one reroll, unchanged offer "+n+"/3");
            }
            usable.UsedBy(pawn);
            Check(dose.stackCount==2 && robe.washes==3 && robe.focus==3*CompCloudWardrobe.FocusCost,"both full, pill retained");
            Check(robe.Refresh() && robe.washes==3,"reroll leaves wash count alone");
            Check(robe.BeginWash(pawn,robe.Cut,0,original) && robe.washes==2 &&
                robe.FinishWash(pawn,robe.Cut,path.washRoll,0) && robe.washes==2 && path.picks.Single()==original,"keep original after one paid wash");
            path.picks.Add(AffixCard(Stitch.Lingering));
            path.picks.Add(AffixCard(Stitch.Blend));
            var recovery=Place<Thing>(AlchemyPillEffect.Guiyuan,4,-7);
            c.Energy=0;
            int before=robe.focus;
            recovery.TryGetComp<CompUsable>().UsedBy(pawn);
            Check(recovery.Destroyed && robe.focus>before && robe.washes==2 && path.tasted==PillFlavor.Grain,
                "归元丹 first dose triggers 余馥 and 合香, no extra wash");
            usable.UsedBy(pawn);
            Check(robe.washes==3 && robe.focus<3*CompCloudWardrobe.FocusCost && dose.stackCount==1,
                "insufficient reroll space still admits one wash");
            Check(robe.BeginWash(pawn,robe.Cut,0,original) && robe.washes==2 && !robe.Refresh(),"pending wash charged once");
            pendingWash=path.washCards.ToArray();
            pendingFocus=robe.focus;
            Check(pendingWash.Length==3 && pendingWash.Distinct().Count()==3 && pendingWash.All(v=>v%4>=original%4 && v/4!=original/4),
                "three distinct replacements with grade floor");
        }

        static void AddLegacyRobeField()
        {
            // Only the isolated fixture is modified. Simulate a robe saved by an earlier version.
            var save=Path.Combine(Folder,"Saves","QilinLinkChecks.rws");
            string data=File.ReadAllText(save), marker="<yjzRobeWashes>2</yjzRobeWashes>";
            Check(data.Contains(marker) && !data.Contains("yjzRobeInfusions"),"new save writes only regular wash balance");
            File.WriteAllText(save,data.Replace(marker,marker+"<yjzRobeInfusions>Grain, Bloom, Fungus</yjzRobeInfusions>"));
        }

        static void VerifyWashLoad()
        {
            var robe=c.WornRobe;
            var path=robe.Active;
            Check(robe.washes==2 && robe.focus==pendingFocus && path.Washing && pendingWash.SequenceEqual(path.washCards) &&
                path.tasted==(PillFlavor.Grain|PillFlavor.Bloom),"legacy save: focus, washes, pending options and 合香 intact");
            int unoffered=RobePath.Pools[0].Select(i=>i*4+Insight.Grade(i)).First(v=>v%4==3 && path.Eligible(v) && !pendingWash.Contains(v));
            Check(!robe.FinishWash(pawn,robe.Cut,path.washRoll,unoffered) && path.Washing && robe.washes==2,"reject unoffered replacement");
            Check(robe.FinishWash(pawn,robe.Cut,path.washRoll,pendingWash[1]) && path.picks[0]==pendingWash[1] &&
                !robe.FinishWash(pawn,robe.Cut,path.washRoll,pendingWash[2]) && robe.washes==2,"one saved replacement, no second charge or replay");
            int[] offer=robe.Cards;
            int other=RobePath.Pools[0].Select(i=>i*4+Insight.Grade(i)).First(v=>path.Eligible(v) && !offer.Contains(v));
            Check(!robe.Pick(other) && robe.Pick(offer[0]) && robe.washes==2,"normal pick restricted to the displayed cards");
            path.tasted=PillFlavor.None;
        }

        static void StartDodgeCard(string title)
        {
            measuringChoice=dodgeCards.Contains(title);
        }

        static void EndDodgeCard()=>measuringChoice=false;

        static void MeasureDodgeLabel(Rect r,string title,GameFont font)
        {
            if(dodgeWindow==null || Event.current.type!=EventType.Repaint)return;
            if(title.Contains("丹引") || title.Contains("云粳 ·") || title.Contains("望舒 ·") || title.Contains("灵芝 ·"))
                dodgeOverflows.Add("removed row visible "+title);
            if(!title.StartsWith("洗纹") && !title.StartsWith("重抽") && !measuringChoice && !dodgeCards.Contains(title) && !title.Contains("闪避") &&
                !title.Contains("间隔 "))return;
            var saved=Text.Font;
            try
            {
                Text.Font=font;
                string key=bookStage+" "+font+"/"+Text.Font+" "+title;
                if(!dodgeLabels.Add(key))return;
                float height=Text.CalcHeight(title,r.width);
                string entry=key.Replace("\n"," / ")+" ["+r.width+" x "+r.height+"] text="+height;
                Note("DRAW "+entry);
                if(height>r.height+.5f)dodgeOverflows.Add(entry);
            }
            finally{Text.Font=saved;}
        }

        static void NoDodgeTip(TipSignal tip)
        {
            if(dodgeWindow!=null && tip.text?.Contains("闪避")==true)
                dodgeOverflows.Add("unexpected floating tip: "+tip.text);
        }

        static void OpenDodgeBook()
        {
            bool compact=bookStage%8>=4 || bookStage>=16;
            int school=bookStage%4+1;
            bool sword=school==4;
            Prefs.DisableTinyText=bookStage>=8;
            int style=sword?1:school*3-2;
            var robe=c.WornRobe;
            AccessTools.Field(typeof(CompCloudWardrobe),"cut").SetValue(robe,style);
            var blade=c.Blade;
            var path=sword?blade.path:robe.Active;
            path.picks.Clear();
            path.washSlot=-1;
            path.washCards=null;
            path.xp=RobePath.Cost(3);
            if(!sword && bookStage<16)
            {
                robe.washes=bookStage/4;
                robe.focus=bookStage<8?0:2*CompCloudWardrobe.FocusCost+12345;
                if(robe.washes>0)path.picks.Add(AffixCard(Stitch.Lingering));
            }
            if(sword){blade.merit=CompZhuxie.Cost(3)+29;blade.grades.Clear();blade.grades.AddRange(new[]{70,70,70});}
            var pair=Insight.All.Where(t=>t.at==Omen.Dodge && t.school==school).ToList();
            // Exercise genuine eligibility and the same seed used by DoWindowContents.
            int seed=Enumerable.Range(1,120000).First(s=>
            {
                var hand=path.Hand(school,s,sword?blade.NextGrade:-1,limit:robe.Limit);
                return pair.All(x=>hand.Contains(AffixCard(x.id)));
            });
            if(sword)blade.seed=seed;
            else robe.seed=seed;
            var cards=sword?blade.Cards:robe.Cards;
            Check(pair.All(x=>cards.Contains(AffixCard(x.id))),"real hand "+school+" seed="+seed);
            if(bookStage>=20)
            {
                // Use the regular wash UI, fixing just the displayed offer to
                // include both target inscriptions.
                int original=RobePath.Pools[school].First(id=>Insight.Grade(id)==1 && !cards.Any(v=>v/4==id))*4+1;
                path.picks.Add(original);
                robe.washes=2;
                Check(robe.BeginWash(pawn,style,0,original),"wash opens "+school);
                path.washCards=cards.ToList();
            }
            else if(bookStage>=16)
            {
                foreach(var x in pair)path.picks.Add(AffixCard(x.id));
                robe.washes=2;
            }
            dodgeCards.Clear();
            dodgeCards.AddRange(pair.Select(x=>x.name));
            dodgeLabels.Clear();
            Messages.Clear();
            dodgeWindow=new RobeWindow(c,robe){swordPage=sword,sealPage=-1};
            dodgeWindow.SetBookFixture(wash:bookStage>=16 && bookStage<20 && !sword);
            Find.WindowStack.Add(dodgeWindow);
            float w=compact?952:1050, height=compact?637:700;
            dodgeWindow.windowRect=new Rect((UI.screenWidth-w)/2,(UI.screenHeight-height)/2,w,height);
            Note($"BOOK {bookStage} {UI.screenWidth}x{UI.screenHeight} tiny={Text.TinyFontSupported}");
            frame=0;
        }

        static bool TestDodgeBook()
        {
            if(phase==4760)
            {
                oldTiny=Prefs.DisableTinyText;
                var test=new Harmony("local.yjz.dodge.typography");
                HarmonyMethod Hook(string name)=>new HarmonyMethod(typeof(PracticeRuntime),name);
                test.Patch(AccessTools.Method(typeof(RobeWindow),"Choice"),prefix:Hook(nameof(StartDodgeCard)),postfix:Hook(nameof(EndDodgeCard)));
                test.Patch(AccessTools.Method(typeof(RobeWindow),"Label"),prefix:Hook(nameof(MeasureDodgeLabel)));
                test.Patch(AccessTools.Method(typeof(TooltipHandler),"TipRegion",new[]{typeof(Rect),typeof(TipSignal)}),
                    prefix:Hook(nameof(NoDodgeTip)));
                foreach(var w in Find.WindowStack.Windows.Where(w=>w.forcePause).ToList())Find.WindowStack.TryRemove(w,false);
                bookStage=0;
                phase=4761;
                OpenDodgeBook();
                return false;
            }
            if(frame<12)return false;
            if(phase==4761)
            {
                Check(dodgeCards.All(name=>dodgeLabels.Any(l=>l.EndsWith(" "+name))) &&
                    dodgeLabels.Count(l=>l.Contains("间隔 "))>=2 && dodgeLabels.Count(l=>l.Contains("闪避"))>=2,
                    "live names, inline interval and effect "+string.Join(" / ",dodgeCards));
                if(bookStage<16 && bookStage%4!=3)
                    Check(dodgeLabels.Any(l=>l.EndsWith("洗纹   "+c.WornRobe.washes+"/3")) && dodgeLabels.Any(l=>l.Contains("重抽  ")),
                        "visible wash and reroll counters "+c.WornRobe.washes+"/3");
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"dodge-"+bookStage+".png"));
                phase=4762;frame=0;return false;
            }
            dodgeWindow.Close();
            dodgeWindow=null;
            if(++bookStage<23)
            {
                phase=4761;
                OpenDodgeBook();
                return false;
            }
            Prefs.DisableTinyText=oldTiny;
            foreach(string line in dodgeOverflows)Note("OVERFLOW "+line);
            Check(dodgeOverflows.Count==0,"all eight cards fit with Tiny, Small and Medium, no dodge tooltip registered");
            return true;
        }
    }
}
