using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using static Yunjianzi.CompCloudWardrobe;

namespace Yunjianzi
{
    // LearningReadout is a Super-layer window drawn over dialogs. Yield the
    // corner only while a mod panel overlaps it, without changing tutor prefs.
    [HarmonyPatch(typeof(LearningReadout),nameof(LearningReadout.LearningReadoutOnGUI))]
    internal static class BookCorner
    {
        private static bool Prefix()
        {
            var stack=Find.WindowStack;
            for(int i=0; i<stack.Count; i++)
            {
                var window=stack[i];
                if (window is not (RobeWindow or Window_YunjianziCultivationTree or CourtyardWindow or PillCaseWindow)) continue;
                if (window.windowRect.xMax > UI.screenWidth-208 && window.windowRect.yMin < UI.screenHeight*.5f+8)
                    return false;
            }
            return true;
        }
    }

    internal sealed partial class RobeWindow
    {
        protected override float Margin => 6f;
        internal const string BookTitle="灵宝鉴";
        private static readonly string Heading=string.Join(" ",BookTitle.ToCharArray());
        private BookChoices counts;
        private bool visitedSword;

        internal static RobeWindow OpenBook(CompYunjianziCultivation owner)
        {
            var robe = owner.WornRobe;
            var book = new RobeWindow(owner,robe);
            var pending = new BookChoices(owner,robe);
            if (pending.Robe == 0 && pending.Sword > 0)
            {
                book.swordPage = true;
                if (pending.Techniques == 0) book.sealPage = owner.Blade.slots.IndexOf(-2);
            }
            return book;
        }

        internal static Rect PageTab(Rect window,bool sword) =>
            new Rect(window.center.x+(sword?5f:-195f),8,190,46);

        private bool DrawPageTab(Rect r,bool sword)
        {
            bool active=sword==swordPage, hover=Mouse.IsOver(r);
            int value=sword?counts.Sword:counts.Robe;
            Color tint=sword?rust:jade;
            BookInk.SelectLine(r,tint,active,hover);
            var icon=sword?BookInk.Sword:Icon(robe?.Cut??0);
            Widgets.DrawTextureFitted(new Rect(r.x+9,r.y+3,39,39),icon,1f,active||hover?1f:.75f);
            Label(new Rect(r.x+49,r.y-1,62,r.height),sword?"诛 邪":"道 袍",active?tint:BookInk.Ink,true,GameFont.Medium);
            Label(new Rect(r.x+112,r.y,30,r.height),"可选",mist,true,GameFont.Tiny);
            var badge=new Rect(r.x+147,r.y+9,27,27);
            BookInk.Disc(badge,value>0 ? tint : paper);
            BookInk.Rim(badge,Dim(tint,value>0?.73f:.23f));
            Label(badge,value.ToString(),value>0?paper:mist,true);
            TooltipHandler.TipRegion(r,sword?counts.SwordTip:counts.RobeTip(robe));
            return Widgets.ButtonInvisible(r);
        }

        private bool DrawHeading(Rect r)
        {
            float w=r.width;
            BookInk.Page(r,7f);
            BookInk.Rule(new Rect(6,59,w-12,1),Dim(rust,.48f));
            Widgets.DrawTextureFitted(new Rect(16,7,48,48),BookInk.Mirror,1f);
            Label(new Rect(66,4,113,51),Heading,BookInk.Ink,true,GameFont.Medium);
            float right=w*.5f+200;
            string state=swordPage?(counts.CanStudy?"诛邪在手":"未持诛邪"):
                robe==null?"未穿道袍":robe.Remaining>0?"换形尚需 "+robe.Countdown:"可换形";
            Label(new Rect(right,7,w-right-119,46),state,mist,true,GameFont.Tiny);
            if(BookInk.ActionButton(new Rect(w-118,14,68,32),"关闭",mist)){Close();return false;}
            bool toRobe=DrawPageTab(PageTab(r,false),false);
            bool toSword=DrawPageTab(PageTab(r,true),true);
            if(toSword||toRobe)
            {
                // Re-selecting 道袍 while previewing another cut brings the wearer back
                // to the cards counted by the tab. Ordinary navigation keeps previews.
                if(toRobe&&!swordPage&&robe!=null&&preview!=robe.Cut)
                    PreviewCut(robe.Cut);
                swordPage=toSword;
                if(toSword&&!visitedSword&&counts.Techniques==0&&counts.Seals>0)
                    sealPage=c.Blade.slots.IndexOf(-2);
            }
            if(swordPage)visitedSword=true;
            return true;
        }

        private void DrawUnworn(Rect r)
        {
            var bounds=new Rect(11,66,r.width-22,r.height-77);
            Widgets.DrawBoxSolid(bounds,panel);
            CloudBookFrame.Frame(bounds,Dim(jade,.7f),14);
            float x=bounds.center.x, y=bounds.center.y;
            Portrait(new Rect(x-178,y-228,356,232),Icon(0),jade);
            Label(new Rect(x-220,y+16,440,40),"尚未穿戴云间道袍",rust,true,GameFont.Medium);
        }
    }
}
