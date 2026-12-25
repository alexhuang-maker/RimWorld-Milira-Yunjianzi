using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using static Yunjianzi.CompCloudWardrobe;

namespace Yunjianzi
{
    internal sealed partial class RobeWindow
    {
        internal void SetBookFixture(bool quote=false,bool wash=false)
        {
            stock=new List<RobeLot>();
            foreach(var def in new[]{ThingDefOf.Steel,ThingDefOf.Silver,ThingDefOf.Gold,ThingDefOf.WoodLog,ThingDefOf.Jade,ThingDefOf.Plasteel,ThingDefOf.Cloth})
            {
                var item=ThingMaker.MakeThing(def);
                item.stackCount=52;
                stock.Add(new RobeLot(def,new[]{item}));
            }
            if(quote){selected=stock[0];quantity=9;}
            washList=wash;
        }
    }

    internal static partial class PracticeRuntime
    {
        // -YJZPracticeAudit -YJZBookInkAudit. Only in the disposable audit build.
        static RobeWindow sampleBook;
        static bool BookInkAudit()
        {
            if(phase==0)
            {
                Setup();c.RealmHediff.Severity=5;
                pawn.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(YJZDefOf.YJZ_Weapon_Zhuxie));
                var old=Text.Font;
                Text.Font=GameFont.Tiny;
                int measured=0;
                foreach(int power in new[]{1,3,16,96,4800})
                    for(int i=0;i<RobePath.TraitCount;i++)
                    {
                        Text.Font=GameFont.Small;
                        string text=RobeWindow.EffectLines(Explain(i,power),170);
                        Text.Font=GameFont.Tiny;
                        if(string.IsNullOrEmpty(text) || Text.CalcHeight(text,170)>63)
                            throw new Exception("card fit "+i+" / "+power+" "+text+" "+Text.CalcHeight(text,170));
                        measured++;
                    }
                Text.Font=old;
                Check(measured==5*RobePath.TraitCount,"all "+measured+" book effects fit compact cards");
                Check(!new BookChoices(c,c.WornRobe).HasSeals,"no seals");
                foreach(var w in Find.WindowStack.Windows.Where(w=>w.forcePause).ToList())Find.WindowStack.TryRemove(w,false);
                var z=c.Blade;
                z.path.xp=RobePath.Cost(3);z.grades.AddRange(new[]{65,60,72});
                z.merit=CompZhuxie.Cost(3)+79;z.seed=310;
                c.WornRobe.Active.xp=800;
                c.WornRobe.seed=Enumerable.Range(1,10000).First(seed=>c.WornRobe.Active.Hand(0,seed,limit:50).Any(v=>v/4==(int)Stitch.Siphon));
                ShowBook(1,true);
                return false;
            }
            string[] names={"","sword","robe","known","empty","seal","wash","compact"};
            if(phase<names.Length)
            {
                ScreenshotTaker.TakeNonSteamShot("book-"+names[phase]);
                phase+=10;frame=0;return false;
            }
            sampleBook.Close();
            var robe=c.WornRobe;var blade=c.Blade;
            switch(phase)
            {
                case 11: ShowBook(2,false);break;
                case 12:
                    robe.Active.xp=RobePath.Cost(12);
                    robe.Active.picks.AddRange(new[]{Stitch.Siphon,Stitch.Relay,Stitch.Low,Stitch.Rekindle,Stitch.Salve,Stitch.Recoil}.Select(x=>4*(int)x+3));
                    robe.washes=1;
                    ShowBook(3,false,true);break;
                case 13:
                    blade.path.picks.AddRange(new[]{Stitch.Twin,Stitch.Stars,Stitch.Downpour}.Select(x=>4*(int)x+1));
                    ShowBook(4,true);break;
                case 14:
                    blade.slots[2]=-2;
                    ShowBook(5,true);break;
                case 15: ShowBook(6,false);break;
                case 16: ShowBook(7,false,true);break;
                case 17: return true;
            }
            return false;
        }

        static void ShowBook(int next,bool sword,bool quote=false)
        {
            Messages.Clear();
            sampleBook=new RobeWindow(c,c.WornRobe){swordPage=sword,sealPage=next==5?2:-1};
            sampleBook.SetBookFixture(quote,next==6);
            Find.WindowStack.Add(sampleBook);
            if(next==7)sampleBook.windowRect=new Rect(76,50,952,637);
            phase=next;frame=0;
        }
    }
}
