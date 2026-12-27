using System;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using static Yunjianzi.CompCloudWardrobe;

namespace Yunjianzi
{
    internal sealed partial class RobeWindow
    {
        internal bool swordPage;
        internal int sealPage=-1;
        private bool fullSword;
        private Vector2 swordScroll;
        private static void DrawResonance(Rect area,RobePath path,int limit)
        {
            void Pair(int i, Stitch a, Stitch b, string effect)
            {
                float w=(area.width-12)/3;
                var tile=new Rect(area.x+i*(w+6),area.y,w,area.height);
                bool first=path.Power(a,limit)>0, second=path.Power(b,limit)>0;
                var tone=first&&second?rust:first||second?jade:mist;
                BookInk.Rule(tile,Dim(tone,first&&second?.105f:.04f));
                if(i>0)Widgets.DrawBoxSolid(new Rect(tile.x-3,tile.y+7,1,tile.height-14),Dim(mist,.22f));
                var row=new Rect(tile.x+1,tile.y+4,w-2,24);
                Label(row,Titles[(int)a]+"  ·  "+Titles[(int)b],tone,true);
                Label(new Rect(row.x,row.y+23,row.width,22),effect,first&&second?rust:mist,true,GameFont.Tiny);
                TooltipHandler.TipRegion(tile,"剑法联动  ·  "+(first&&second?"已生效":"尚未集齐")+"\n"+
                    Titles[(int)a]+(first?"  已悟":"  未悟")+"    "+Titles[(int)b]+(second?"  已悟":"  未悟")+"\n"+effect);
            }
            Pair(0,Stitch.Twin,Stitch.Stars,"满星多发一道星剑");
            Pair(1,Stitch.Brand,Stitch.Ricochet,"弹射可转移剑痕");
            Pair(2,Stitch.Rift,Stitch.Downpour,"闪身落地追加一剑");
        }

        private void DrawSword(Rect b)
        {
            var z=c.Blade;
            if(z==null){if(robe!=null)swordPage=false;else Close();return;}
            var p=z.path;
            bool held=counts.CanStudy;
            float w=b.width,h=b.height,left=Math.Min(322,w*.32f);
            int limit=c.Realm*10,level=p.Level,points=counts.Techniques;
            float size=Math.Min(191f,h*.28f);
            var portrait=new Rect(10,66,left-10,h-76);
            Widgets.DrawBoxSolid(portrait,panel);
            BookInk.Rule(new Rect(portrait.x,portrait.y,portrait.width,1),Dim(rust,.5f));
            float imageHeight=Mathf.Min(size-33f,portrait.width/CloudBookFrame.SwordAspect);
            var painting=new Rect(portrait.x,73+size-imageHeight,portrait.width,imageHeight);
            Label(new Rect(portrait.x,70,portrait.width,painting.y-70),"诛 邪",BookInk.Ink,true,GameFont.Medium);
            CloudBookFrame.Scene(painting,0,.79f);
            BookInk.Shade(new Rect(painting.x,painting.y,painting.width,16),panel);
            BookInk.Shade(new Rect(painting.x,painting.yMax-17,painting.width,17),panel,true);
            float y=83+size;
            Label(new Rect(15,y,left-26,28),$"剑心  ·  {level} / {limit} 重",rust,true);
            int need=CompZhuxie.Cost(level+1)-CompZhuxie.Cost(level),have=z.merit-CompZhuxie.Cost(level);
            Label(new Rect(15,y+29,left-26,25),level>=limit?"已达本境上限":$"剑意   {have} / {need}",BookInk.Ink,true);
            CloudBookFrame.Progress(new Rect(22,y+59,left-39,5),level>=limit?1f:have/(float)need,rust);
            if(level<limit)TooltipHandler.TipRegion(new Rect(15,y+29,left-26,35),$"再积 {need-have} 点剑意，可参悟一次剑法。\n十重之后，剑心愈深，每重所需剑意也愈多。");
            y+=75;
            Label(new Rect(17,y,left-121,30),fullSword?"剑谱":"已悟剑法    "+p.picks.Count,rust);
            if(Button(new Rect(left-105,y,94,30),fullSword?"已悟剑法":"查看剑谱",fullSword)){fullSword=!fullSword;swordScroll=Vector2.zero;}
            y+=35;
            var ids=fullSword?RobePath.Pools[4]:p.picks.Select(v=>v/4).Distinct().ToArray();
            Rect area=new Rect(14,y,left-24,Math.Max(36,h-y-13));
            DrawTraits(area,ref swordScroll,p,ids,limit,fullSword,4);
            var main=new Rect(left+8,66,w-left-18,h-76);
            Widgets.DrawBoxSolid(main,panel);
            if(!z.Revealed(sealPage))sealPage=-1;
            int revealed=z.slots.Count(slot=>slot!=-1);
            float x=main.x+13,u=main.width-26;
            if(revealed==0 || (points==0 && sealPage<0))
            {
                float depth=main.width*2/3;
                var scene=new Rect(main.x,main.yMax-depth,main.width,depth);
                CloudBookFrame.Landscape(scene,points==0?.24f:.15f);
                BookInk.Shade(new Rect(scene.x,scene.y,scene.width,depth*.56f),panel);
            }
            BookInk.Rule(new Rect(main.x,main.y,main.width,1),Dim(rust,.35f));
            DrawResonance(new Rect(x,main.y+13,u,56),p,limit);
            y=main.y+81;
            string availability=p.Returned>0 && held ? "重悟 "+p.Returned : (held?"可选 ":"待选 ")+points;
            var techniqueTab=new Rect(x,y,u,33);
            if(revealed>0)
            {
                BookInk.SelectLine(techniqueTab,rust,sealPage<0,Mouse.IsOver(techniqueTab));
                Label(techniqueTab,"参悟剑法    ·    "+availability,sealPage<0?rust:mist,true);
                if(Widgets.ButtonInvisible(techniqueTab))sealPage=-1;
                y+=43;
                Label(new Rect(x,y,u,27),$"神品剑印    ·    待选 {counts.Seals} 枚",rust);
                y+=32;
                // Collapse undiscovered slots entirely, including their hit areas.
                float step=Math.Min(185f,(u+5)/revealed);
                float inset=(u+5-step*revealed)/2;
                if(inset>16){
                    BookInk.Rule(new Rect(x,y+42,inset-12,1),Dim(rust,.25f));
                    BookInk.Rule(new Rect(x+u-inset+12,y+42,inset-12,1),Dim(rust,.25f));
                }
                int column=0;
                for(int i=0;i<z.slots.Count;i++)
                {
                    if(!z.Revealed(i))continue;
                    var rect=new Rect(x+inset+column++*step,y,step-5,86);
                    if(SealTile(rect,i,z.slots[i],sealPage==i))sealPage=i;
                }
                y+=Math.Min(117f,98+(h-625f)*.32f);
            }
            bool normal=sealPage<0;
            int chosen=normal?-1:z.slots[sealPage];
            float room=main.yMax-y;
            if(normal && points==0)
            {
                var center=new Vector2(main.center.x,y+room*.46f);
                BookInk.Light(new Rect(center.x-69,center.y-88,138,138),Dim(rust,.13f));
                Widgets.DrawTextureFitted(new Rect(center.x-37,center.y-56,74,74),BookInk.Sword,1f,.90f);
                Label(new Rect(x,center.y+30,u,34),level>=50?"剑 心 圆 满":level>=limit?"本 境 已 满":"剑 意 未 满",BookInk.Ink,true,GameFont.Medium);
                return;
            }
            float height=Math.Min(revealed==0?180f:155f,room-60);
            y+=Math.Max(0,(room-height-52)*(revealed==0?.38f:.25f));
            if(!normal || revealed==0)
            {
                string heading=normal?(p.Returned>0?"重 悟 剑 法":"参 悟 剑 法"):CompZhuxie.Lords[sealPage]+(chosen>=0?"    ·    已铭刻":"    ·    三式择一");
                float span=(u-(normal?152:240))/2;
                BookInk.Rule(new Rect(x,y+17,span,1),Dim(rust,.32f));
                BookInk.Rule(new Rect(x+u-span,y+17,span,1),Dim(rust,.32f));
                Label(new Rect(x,y,u,34),heading,rust,true,normal?GameFont.Medium:GameFont.Small);
                y+=47;
            }
            int[] cards=normal?z.Cards:z.Hand(sealPage);
            for(int i=0;i<3;i++){
                int card=cards[i],id=normal?card/4:card,q=normal?card%4:3;
                Rect tile=new Rect(x+i*(u+6)/3,y,(u-12)/3,height);

                var seal=normal?null:CompZhuxie.SealFor(id);
                string title=normal?Titles[id]:seal.Name;
                string tag=normal?Insight.Label(id,grades[q]+"品  ·  "+(id>=70 && id<=79?"剑影":"剑法")):(chosen==id?"已铭刻":"神品")+"  ·  "+seal.Style;
                int before=normal?p.Power((Stitch)id,limit):0,total=before+q*RobePath.Scale(Math.Min(limit,level));
                string detail=normal?Explain(id,total):seal.Description;
                bool enabled=held && chosen<0;
                Choice(tile,title,tag,detail,normal?Accent(id,colors[q]):chosen>=0 && chosen!=id?mist:colors[q],enabled,BookInk.TraitIcon(id,!normal),normal?id:-1);
                if(!normal || !InlineDodge(id))TooltipHandler.TipRegion(tile,normal?Detail(p,id,total):detail);
                if(enabled && Widgets.ButtonInvisible(tile)){
                    if(normal) z.Learn(card,limit);
                    else {
                        int slot=sealPage;
                        Confirm("铭刻 · "+title,detail+"\n铭刻后不可更改，确认铭刻？",()=>{if(c.Blade==z)z.Choose(slot,id);});
                    }
                }
            }
        }
    }
}
