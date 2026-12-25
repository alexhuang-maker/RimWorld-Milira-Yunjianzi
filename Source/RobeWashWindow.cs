using System;
using System.Linq;
using UnityEngine;
using Verse;
using static Yunjianzi.CompCloudWardrobe;

namespace Yunjianzi
{
    internal sealed partial class RobeWindow
    {
        private bool washList;
        private Vector2 washScroll;

        private void WashLink(Rect row, RobePath path, bool usable)
        {
            var button = new Rect(row.xMax-120,row.y,120,30);
            string tip = "服用凝神丹可洗纹一次，品级不降。";
            if (Button(button,$"洗纹   {robe.washes}/3",robe.washes>0,usable && path.picks.Count>0,tip))
            {
                washList=true; previewHerb=Infusion.None;
                washScroll=Vector2.zero;
            }
        }

        private void DrawWash(Rect b, RobePath path, bool usable)
        {
            float x=b.x,y=b.y,w=b.width;
            Widgets.DefIcon(new Rect(x,y,39,39),DefDatabase<ThingDef>.GetNamed(AlchemyPillEffect.Ningshen));
            Label(new Rect(x+49,y,w-208,38),Schools[Tab]+"  ·  洗纹",gold,false,GameFont.Medium);
            Label(new Rect(x+w-171,y,171,38),$"洗纹余次    {robe.washes} / 3",jade,true);
            BookInk.Rule(new Rect(x,y+44,w,1),Dim(gold,.45f));
            if(path.Washing){ DrawWashHand(b,path,usable); return; }

            if(robe.washes==0)Label(new Rect(x,y+50,w,28),"服用凝神丹可洗纹。",mist);
            float top=robe.washes>0?54:82;
            var area=new Rect(x,y+top,w,b.height-top-54);
            Widgets.DrawBoxSolid(area,ink);
            var view=new Rect(0,0,w-18,path.picks.Count*45f);
            int limit=robe.Limit, scale=RobePath.Scale(Math.Min(path.Level,limit));
            Widgets.BeginScrollView(area,ref washScroll,view);
            for(int i=0;i<path.picks.Count;i++)
            {
                if(i*45+44<washScroll.y || i*45>washScroll.y+area.height) continue;
                int slot=i, card=path.picks[slot], id=card/4, q=card%4;
                var row=new Rect(0,45*i,view.width,43);
                bool unlocked=i<Math.Min(path.Level,limit);
                bool can=usable && unlocked && robe.washes>0;
                bool hover=Mouse.IsOver(row);
                if(hover || i%2==0) Widgets.DrawBoxSolid(row,hover?on:Dim(mist,.055f));
                Label(new Rect(4,row.y,60,43),$"第{i+1}重",mist,true,GameFont.Tiny);
                BookInk.Glyph(new Rect(72,row.y+8,27,27),BookInk.TraitIcon(id,false));
                Label(new Rect(109,row.y,60,43),Titles[id],BookInk.Paper);
                Label(new Rect(171,row.y,74,43),Insight.For(id)?.dao!=null?"极品":grades[q]+"品",colors[q],false,GameFont.Tiny);
                Label(new Rect(246,row.y,row.width-316,43),Explain(id,q*scale),mist,false,GameFont.Tiny);
                Label(new Rect(row.xMax-70,row.y,68,43),unlocked?"洗纹  ›":"未生效",can?gold:Dim(mist,.66f),true);
                TooltipHandler.TipRegion(row,schools[RobePath.School(id)]+"  ·  "+Titles[id]+"\n"+Detail(path,id,q*scale));
                if(!can || !Widgets.ButtonInvisible(row)) continue;
                int cut=robe.Cut;
                Confirm("洗纹  ·  "+Titles[id],$"消耗一次洗纹，重抽第{slot+1}重「{Titles[id]}」？\n最低为{grades[q]}品，保留原纹不返还次数。",
                    ()=>{if(robe.BeginWash(c.Pawn,cut,slot,card))washList=false;});
            }
            Widgets.EndScrollView();
            if(Button(new Rect(b.xMax-126,b.yMax-42,126,37),"返回道袍",true))washList=false;
        }

        private void DrawWashHand(Rect b,RobePath path,bool usable)
        {
            int cut=robe.Cut,roll=path.washRoll,limit=robe.Limit,old=path.washOld;
            int id=old/4,scale=RobePath.Scale(Math.Min(path.Level,limit));
            int before=path.Power((Stitch)id,limit),after=before-old%4*scale;
            float x=b.x,w=b.width,y=b.y+62;
            bool active=path.washSlot<Math.Min(path.Level,limit);
            var source=new Rect(x,y,w,112);
            BookInk.Tablet(source,new Color(.048f,.126f,.147f),Dim(colors[old%4],.51f));
            BookInk.Glyph(new Rect(x+14,y+24,52,52),BookInk.TraitIcon(id,false));
            Label(new Rect(x+82,y+9,w-96,29),$"第{path.washSlot+1}重    {Titles[id]}   ·   {(Insight.For(id)?.dao!=null?"极品":grades[old%4]+"品")}   ·   {schools[RobePath.School(id)]}",colors[old%4]);
            Label(new Rect(x+82,y+40,w-96,27),"当前效果    "+Explain(id,before),BookInk.Paper);
            Label(new Rect(x+82,y+70,w-96,27),"替换后        "+(!active?"本境无法替换":after<=0?"此衣纹不再生效":Explain(id,after)),mist);
            y+=129;
            Label(new Rect(x,y,w,27),(previewHerb==Infusion.None?"择一替换   ·   ":"丹引定纹   ·   ")+(old%4==3?"三张绝品":grades[old%4]+"品起"),gold);
            y+=36;
            var kind=previewHerb;
            var cards=kind==Infusion.None ? path.washCards.ToArray() : GuideCards(path,path.washCards,kind,old);
            float height=Math.Min(157,b.height-321);
            for(int i=0;i<3;i++)
            {
                int card=cards[i],next=card/4,q=card%4;
                int existing=path.Power((Stitch)next,limit),total=existing+q*scale;
                Rect tile=new Rect(x+i*(w+6)/3,y,(w-12)/3,height);
                Choice(tile,Titles[next],Insight.Label(next,grades[q]+"品 · "+schools[RobePath.School(next)]),Explain(next,total),Accent(next,colors[q]),usable && active,BookInk.TraitIcon(next,false));
                TooltipHandler.TipRegion(tile,(existing>0?"当前　"+Explain(next,existing)+"\n":"")+"替换后　"+Detail(path,next,total));
                if(usable && active && Widgets.ButtonInvisible(tile))
                    Confirm("定纹  ·  "+Titles[next],$"将第{path.washSlot+1}重的「{Titles[id]}」换为「{Titles[next]}」？\n\n替换后合计：{Explain(next,total)}",
                        ()=>{if(robe.FinishWash(c.Pawn,cut,roll,card,kind))previewHerb=Infusion.None;});
            }
            DrawInfusions(new Rect(x,y+height+9,w,30),usable && active);
            if(Button(new Rect(b.xMax-148,b.yMax-48,148,37),"保留原纹",false,usable))
                Confirm("保留原纹",$"保留「{Titles[id]}」并放弃这三张候选？本次洗纹次数不返还。",
                    ()=>{if(robe.FinishWash(c.Pawn,cut,roll,0))previewHerb=Infusion.None;});
        }
    }
}
