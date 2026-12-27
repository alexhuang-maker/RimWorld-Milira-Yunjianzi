using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using static Yunjianzi.CompCloudWardrobe;

namespace Yunjianzi
{
    internal sealed partial class RobeWindow : Window
    {
        private readonly CompYunjianziCultivation c;
        private readonly CompCloudWardrobe robe;
        private int preview, filter, quantity;
        private string search="";
        private Vector2 inventoryScroll, traitScroll;
        private List<RobeLot> stock, materials, visibleStock;
        private RobeLot selected;
        private bool catalog, showAll;
        private (int style,int filter,bool all,string search) stockQuery;
        private const int GearFilter=4;
        private static readonly string GearRates=string.Join("　",Enum.GetValues(typeof(QualityCategory))
            .Cast<QualityCategory>().Select(q=>q.GetLabel()+" "+RobeOffering.ReturnPercent(q)+"%"));
        private static string GearTip => "装备折算率\n"+
            GearRates+"\n无品质按一般折算。";
        private static readonly Color paper=BookInk.Cream, panel=BookInk.Fade(BookInk.Cream,.64f),
            on=BookInk.Honey, jade=BookInk.Jade,
            mist=BookInk.Walnut, rust=BookInk.Cinnabar;
        private static readonly string[] styles={"兼修三系","神机强化","护体御伤","回灵施术"};
        private static readonly string[] grades={"","凡","珍","绝"};
        private static readonly Color[] colors={mist,mist,jade,rust};
        private int Tab => GroupOf(preview);
        private bool Active => preview==robe.Cut;

        private void PreviewCut(int style)
        {
            preview=style;
            washList=false;
            filter=0; selected=null; quantity=0;
            washScroll=traitScroll=inventoryScroll=Vector2.zero;
        }

        private string CutSummary(int style)
        {
            var path=robe.PathAt(style);
            return $"{Names[style]}  ·  {path.Level} 重    已悟 {path.picks.Count} 条    待选 {BookChoices.Left(path,robe.Limit)} 条"+
                (path.Washing?"    洗纹待定":"")+(path.finePicks>0?$"    绝品 ×{path.finePicks}":"");
        }

        public RobeWindow(CompYunjianziCultivation c,CompCloudWardrobe robe)
        {
            this.c=c;this.robe=robe;preview=robe?.Cut??0;swordPage=robe==null;
            forcePause=true;doCloseX=false;doWindowBackground=false;absorbInputAroundWindow=true;
        }
        public override Vector2 InitialSize=>new Vector2(Mathf.Min(1050f,UI.screenWidth-16f),Mathf.Min(700f,UI.screenHeight-16f));
        private Vector2 bookScroll;

        private static void Label(Rect r,string title,Color color,bool center=false,GameFont font=GameFont.Small)
        {
            var anchor=Text.Anchor;var old=GUI.color;var saved=Text.Font;
            Text.Font=font;Text.Anchor=center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
            GUI.color=color;Widgets.Label(r,title);GUI.color=old;
            Text.Anchor=anchor;Text.Font=saved;
        }
        private static bool Button(Rect r,string name,bool chosen=false,bool enabled=true,string tip=null)
        {
            bool hover=enabled && Mouse.IsOver(r);
            if(tip!=null) TooltipHandler.TipRegion(r,tip);
            if(chosen && r.height>=31) return BookInk.ActionButton(r,name,jade,enabled,solid:true);
            BookInk.SelectLine(r,chosen?rust:jade,chosen,hover);
            Label(r,name,!enabled?BookInk.FadedInk:chosen?rust:hover?BookInk.Ink:mist,true);
            return enabled && Widgets.ButtonInvisible(r);
        }
        private static void Confirm(string title,string question,Action yes)
        {
            var box=Dialog_MessageBox.CreateConfirmation(question,yes,title:title);
            box.buttonAText="确认";box.buttonBText="再想想";
            Find.WindowStack.Add(box);
        }
        private void AskRefresh()
        {
            if (GameComponent_YunjianziPursuit.Instance?.MayForesee(c.Pawn)!=true)
            {
                robe.Refresh();
                return;
            }
            var path=robe.Active;
            int[] next=robe.NextCards;
            string names=string.Join("\n",next.Select(id=>Titles[id/4]+"　"+Insight.Label(id/4,grades[id%4]+"品")));
            Confirm("未竟公理 · 预见衣纹",names+"\n\n消耗一次重抽，换成这三条衣纹？",()=>
            {
                if (robe.Active==path && next.SequenceEqual(robe.NextCards)) robe.Refresh();
            });
        }

        private void Reload()
        {
            stock=RobeLot.Inventory(c.Pawn);
            materials=visibleStock=null;
            SelectStock(selected!=null && !selected.Gear ? stock.FirstOrDefault(row=>row.Def==selected.Def) : null);
        }

        private int MaxQuantity(RobeLot lot) => Math.Min(lot.Count,
            RobeOffering.Capacity(robe.PathAt(preview),robe.Limit,lot.Unit(Tab,robe.Limit)));

        private void SelectStock(RobeLot lot)
        {
            selected=lot;
            // Start round lots at zero so five Shift-clicks yield exactly 500.
            quantity=lot!=null && MaxQuantity(lot)==1 ? 1 : 0;
        }

        public override void OnAcceptKeyPressed()
        {
            if(!swordPage && !washList && selected?.Count>0)
            {
                // Enter finishes editing. Absorption still requires an explicit confirmation.
                GUI.FocusControl(null);
                Event.current.Use();
                return;
            }
            base.OnAcceptKeyPressed();
        }

        private List<RobeLot> StockRows()
        {
            var query=(preview,filter,catalog,search);
            if (visibleStock!=null && stockQuery==query) return visibleStock;
            if (catalog && materials==null)
            {
                var held=new HashSet<ThingDef>(stock.Select(item=>item.Def));
                materials=stock.Concat(DefDatabase<ThingDef>.AllDefsListForReading
                    .Where(d=>!held.Contains(d) && RobeOffering.Permitted(d)).Select(d=>new RobeLot(d))).ToList();
            }
            stockQuery=query;
            visibleStock=(catalog ? materials : stock)
                .Where(row=>filter==0 || (row.Gear ? filter==GearFilter : row.School==filter))
                .Where(row=>row.Label.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0 ||
                    (row.Gear && row.Count>0 && row.Grade.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0))
                .OrderByDescending(row=>!row.Gear && row.School==Tab)
                .ThenBy(row=>row.Def.label).ThenBy(row=>row.Quality).ThenBy(row=>row.Price).ToList();
            return visibleStock;
        }
        public override void DoWindowContents(Rect r)
        {
            if(!c.Pawn.Spawned || c.Pawn.Dead){Close();return;}
            if(r.width>=940f && r.height>=625f){DrawBook(r);return;}
            var canvas=new Rect(0,0,Mathf.Max(940f,r.width-18f),Mathf.Max(625f,r.height-18f));
            BookInk.BeginList(r,ref bookScroll,canvas);
            try{DrawBook(canvas);}
            finally{Widgets.EndScrollView();}
        }
        private void DrawBook(Rect r)
        {
            if(robe!=c.WornRobe){Close();return;}
            counts=new BookChoices(c,robe);
            if(!DrawHeading(r))return;
            if(swordPage){DrawSword(r);return;}
            if(robe==null){DrawUnworn(r);return;}
            if(stock==null) Reload();
            float w=r.width,h=r.height,left=Math.Min(322f,w*.32f);
            for(int i=0;i<4;i++)
            {
                Rect lane=new Rect(10+i*(w-15)/4,65,(w-15)/4-5,32);
                bool selectedLane=i==Tab;
                BookInk.SelectLine(lane,rust,selectedLane,Mouse.IsOver(lane));
                BookInk.Glyph(new Rect(lane.center.x-84,lane.y+3,25,25),BookInk.SchoolGlyph(i),selectedLane?1f:.73f);
                Label(new Rect(lane.center.x-54,lane.y,52,31),Schools[i],selectedLane?rust:BookInk.Ink,true);
                Label(new Rect(lane.center.x+2,lane.y,68,31),styles[i],selectedLane?jade:mist,true,GameFont.Tiny);
                if(i==robe.Group)CloudBookFrame.Gem(new Vector2(lane.center.x+77,lane.center.y),4,rust);
                if(Widgets.ButtonInvisible(lane))
                    PreviewCut(i==robe.Group?robe.Cut:i==0?0:i*3-2);
            }
            DrawWardrobe(new Rect(10,104,left-10,h-114));
            var main=new Rect(left+8,104,w-left-18,h-114);
            Widgets.DrawBoxSolid(main,panel);
            BookInk.Rule(new Rect(main.x+4,main.y,main.width-8,1),Dim(jade,.24f));
            DrawGrowth(main.ContractedBy(12));
        }

        private void DrawWardrobe(Rect b)
        {
            Widgets.DrawBoxSolid(b,panel);
            BookInk.Rule(new Rect(b.x,b.y,b.width,1),Dim(rust,.5f));
            float x=b.x+10,w=b.width-20,y=b.y+6;
            Label(new Rect(x,y,w,30),Names[preview]+(preview==robe.Cut?"":"  ·  预览"),BookInk.Ink,true,GameFont.Medium);
            float size=Math.Min(w-12,Math.Max(98,b.height*.36f));
            Portrait(new Rect(b.x,y+32,b.width,size),Icon(preview),hues[Tab]);
            y+=size+40;
            if(Tab!=0)for(int i=0;i<3;i++)
            {
                int k=Tab*3-2+i;
                var slot=new Rect(x+w*i/3,y,w/3-3,30);
                if(Button(slot,Names[k]+"  "+robe.PathAt(k).Level+"重",preview==k,true,
                          CutSummary(k))) PreviewCut(k);
                if(k==robe.Cut) CloudBookFrame.Gem(new Vector2(slot.center.x,slot.yMax-1),3,rust);
            }
            if(Tab!=0)y+=36;
            if(Button(new Rect(x,y,w,35),preview==robe.Cut?"正在穿戴":robe.Remaining>0?"换形冷却中":"换作「"+Names[preview]+"」",
                      preview!=robe.Cut && robe.Remaining==0,robe.CanUse(c.Pawn) && preview!=robe.Cut && robe.Remaining==0,
                      "换形后仅新衣纹生效，冷却十天。"))
            {
                int style=preview;
                Confirm("换形 · "+Names[style],$"收起　{CutSummary(robe.Cut)}\n换上　{CutSummary(style)}\n\n换形后十天内不能再换，确认换形？",
                    ()=>{if(robe.Shift(c.Pawn,style)){Reload();traitScroll=Vector2.zero;}});
            }
            y+=43;
            var path=robe.PathAt(preview);
            Label(new Rect(x,y,w-94,26),showAll?"衣纹谱":"已悟衣纹    "+path.picks.Count,rust);
            if(Button(new Rect(x+w-90,y,90,26),showAll?"已悟衣纹":"查看全谱",showAll))
            {showAll=!showAll;traitScroll=Vector2.zero;}
            y+=30;
            var ids=showAll ? RobePath.Pools[0].OrderBy(i=>RobePath.School(i)==Tab?0:RobePath.School(i)).ToList() : path.picks.Select(v=>v/4).Distinct().OrderBy(i=>i).ToList();
            DrawTraits(new Rect(x,y,w,Math.Max(36,b.yMax-y-8)),ref traitScroll,path,ids,robe.Limit,showAll,Tab);
        }

        private void DrawGrowth(Rect b)
        {
            float x=b.x,y=b.y,w=b.width;
            RobePath path=robe.PathAt(preview);
            int level=path.Level, limit=robe.Limit, n=BookChoices.Left(path,limit);
            bool usable=Active && counts.CanWeave,full=level>=limit;
            if (Active && (path.Washing || washList)) { DrawWash(b,path,usable);return; }
            Label(new Rect(x,y,w*.55f,25),$"淬炼    ·    {level} / {limit} 重",rust);
            int have=path.xp-RobePath.Cost(level),need=RobePath.Cost(level+1)-RobePath.Cost(level);
            Label(new Rect(x+w*.55f,y,w*.45f,25),full?"本境已满":$"{have} / {need}",mist,true);
            CloudBookFrame.Progress(new Rect(x,y+30,w,5),full?1f:have/(float)need,jade);
            if(!full)TooltipHandler.TipRegion(new Rect(x,y,w,35),$"再积 {need-have} 点淬炼值，可参悟一次衣纹。\n十重之后，每重所需淬炼值逐渐增加。");
            y+=42;
            var picksRect=new Rect(x,y,w-267,30);
            string pending=n==0?"衣纹预览":usable?"参悟衣纹":$"衣纹预览   ·   待选 {n} 次";
            if(!Active && path.Washing) pending="洗纹待定";
            if(path.Returned>0 && usable && n>0)pending=$"重悟衣纹   ·   {path.Returned} 次";
            bool blend=path.Returned==0 && path.finePicks<=0 && path.BlendCount(limit)>0;
            bool upgrade=blend && Active && robe.UsesBlend;
            if (blend) pending+=upgrade?"   ·   合香升珍":"   ·   合香待用";
            Label(picksRect,pending+(path.finePicks>0 && path.Returned==0?$"    绝品 ×{path.finePicks}":""),path.finePicks>0?rust:BookInk.Ink);
            if(path.Returned>0)TooltipHandler.TipRegion(picksRect,"重悟不消耗已存的绝品次数。");
            else if(path.finePicks>0)TooltipHandler.TipRegion(picksRect,"下次参悟必出三张绝品。");
            else if (blend) TooltipHandler.TipRegion(picksRect,upgrade?"本次凡品已升珍。":"没有凡品时合香留到下一手。");
            string focusTip="打坐或抚琴积攒凝神，每六小时可重抽一次。";
            if(GameComponent_YunjianziPursuit.Instance?.MayForesee(c.Pawn)==true)
                focusTip+="\n未竟公理 · 重抽前可预览。";
            if(Button(new Rect(x+w-262,y,152,30),$"重抽  {robe.focus/FocusCost}/3"+(robe.focus%FocusCost>0?$"  ·  {robe.focus%FocusCost*100/FocusCost}%":""),false,usable && n>0 && robe.focus>=FocusCost,focusTip)) AskRefresh();
            WashLink(new Rect(x+w-106,y,106,30),path,usable);
            y+=37;
            int[] cards=robe.CardsFor(preview);
            float height=Mathf.Clamp(b.height*.24f,124f,136f);
            if(!Text.TinyFontSupported && cards.Any(card=>InlineDodge(card/4)))
                height=Mathf.Max(height,134f);
            for(int i=0;i<3;i++)
            {
                int card=cards[i],id=card/4,q=card%4;
                int before=path.Power((Stitch)id,limit),after=before+q*RobePath.Scale(Math.Min(level,limit));
                Rect tile=new Rect(x+i*(w+6)/3,y,(w-12)/3,height);
                bool pick=usable && n>0;
                int school=RobePath.School(id);
                string result=Explain(id,after);
                Choice(tile,Titles[id],Insight.Label(id,grades[q]+"品 · "+schools[school]),result,Accent(id,colors[q]),pick,BookInk.TraitIcon(id,false),id);
                if(!InlineDodge(id))TooltipHandler.TipRegion(tile,Detail(path,id,after));
                if(pick && Widgets.ButtonInvisible(tile)) robe.Pick(card);
            }
            y+=height+10;
            DrawStock(new Rect(x,y,w,b.yMax-y),usable && !full);
        }

        private void DrawStock(Rect b,bool use)
        {
            float x=b.x,y=b.y,w=b.width;
            if(Button(new Rect(x,y,80,30),catalog?"看库存":"看图鉴",catalog,true,"查看可吸收的材料和装备。"))
            {
                catalog=!catalog;selected=null;inventoryScroll=Vector2.zero;
            }
            for(int i=0;i<=GearFilter;i++)
                if(Button(new Rect(x+86+i*54,y,51,30),i==0?"全部":i==GearFilter?"装备":Sources[i],filter==i,
                          true,i==GearFilter?GearTip:null))
                {filter=i;inventoryScroll=Vector2.zero;selected=null;}
            var field=new Rect(x+360,y,w-360,30);
            var oldBg=GUI.backgroundColor;
            string query;
            try { GUI.backgroundColor=BookInk.FieldTint; query=Widgets.TextField(field,search); }
            finally { GUI.backgroundColor=oldBg; }
            if(query!=search){search=query;inventoryScroll=Vector2.zero;selected=null;}
            var list=StockRows();
            if(search.Length==0) Label(field.ContractedBy(4),filter==GearFilter?"搜装备或品质":catalog?"搜图鉴 · "+list.Count+" 项":"搜索库存",BookInk.Card);
            y+=36;
            float footer=selected==null?0:selected.Count==0?36:68;
            var area=new Rect(x,y,w,Math.Max(32,b.yMax-y-footer));
            Widgets.DrawBoxSolid(area,paper);
            if(list.Count==0) Label(area,catalog?"未找到符合条件的物品。":"暂无可用库存",mist,true);
            var view=new Rect(0,0,w-18,list.Count*34);
            BookInk.BeginList(area,ref inventoryScroll,view);
            for(int i=0;i<list.Count;i++)
            {
                if(i*34+34 < inventoryScroll.y || i*34>inventoryScroll.y+area.height) continue;
                var item=list[i];var d=item.Def;int school=item.School;
                var row=new Rect(0,34*i,view.width,33);
                if(item==selected||Mouse.IsOver(row)){
                    Widgets.DrawBoxSolid(row,item==selected?on:Dim(on,.47f));
                    Widgets.DrawBoxSolid(new Rect(0,row.y+4,2,row.height-8),item==selected?rust:jade);
                }else if(i%2==0)Widgets.DrawBoxSolid(row,Dim(mist,.042f));
                var icon=new Rect(7,row.y+2,29,29);
                bool actual=item.Gear && item.Count>0;
                if (actual) Widgets.ThingIcon(icon,item.Items[0]); else Widgets.DefIcon(icon,d);
                string title=actual ? item.Items[0].LabelNoParenthesis : item.Label;
                if (actual && d.useHitPoints && item.Items[0].HitPoints<item.Items[0].MaxHitPoints)
                    title+=$"  ·  耐久 {item.Items[0].HitPoints}/{item.Items[0].MaxHitPoints}";
                int unit=item.Unit(Tab,robe.Limit);
                Label(new Rect(46,row.y,view.width-311,33),title.Truncate(view.width-313),BookInk.Ink);
                Label(new Rect(view.width-261,row.y,65,33),"× "+item.Count,mist);
                string kind=actual ? item.Grade+" "+item.Rate+"%" : item.Gear?"装备":Sources[school];
                Label(new Rect(view.width-192,row.y,94,33),kind,item.Gear || Tab==0 || Tab==school?jade:mist);
                Label(new Rect(view.width-98,row.y,98,33),item.Gear && !actual?"按实物计":"+"+unit+" / 件",rust);
                TooltipHandler.TipRegion(row,item.Label+" · "+d.modContentPack?.Name+
                    (actual?$"\n{item.Grade}  ·  每件淬炼 +{unit}":"")+
                    (item.Gear?"\n"+GearTip:"")+
                    (RobeOffering.Refined(d)?"\n紫府起，用于均衡或"+Schools[school]+"时，每件保底一次绝品三选一。":""));
                if(Widgets.ButtonInvisible(row) && selected!=item) SelectStock(item);
            }
            Widgets.EndScrollView();
            y=area.yMax+6;
            if(selected==null)return;
            if(selected.Count==0)
            {
                Label(new Rect(x,y,w,28),selected.Label+"  ·  暂无库存",mist);
                return;
            }
            var quote=selected;
            var def=quote.Def;
            int value=quote.Unit(Tab,robe.Limit),room=Math.Max(0,RobePath.Cost(robe.Limit)-robe.PathAt(preview).xp);
            int max=MaxQuantity(quote);
            DrawQuantity(new Rect(x,y+28,w-144,32),max,use && max>0);
            int count=quantity,gain=Math.Min(room,value*count),waste=value*count-gain,cut=preview;
            int next=InsightGrowth.Robe.LevelAt(robe.PathAt(preview).xp+gain);
            int fine=RobeOffering.Guarantee(def,Tab,robe.Limit,robe.PathAt(preview),count);
            string reward=!RobeOffering.Refined(def)?"":fine>0?"    绝品 ×"+fine:robe.Limit<30?"    紫府前无保底":Tab!=0 && Tab!=RobeOffering.School(def)?"    异类无保底":"    保底已满";
            string guarantee=!RobeOffering.Refined(def)?"":fine>0
                ? $"新增 {fine} 次绝品三选一，未升重可留用。"+(fine<count?"已达本境可选上限，超出的保底不累计。":"")
                : reward.Trim()+"。";
            string total=count==0 ? "    每件淬炼 +"+value :
                " × "+count+"    淬炼 +"+gain+"    → "+next+" 重"+reward+(waste>0?"    溢出 "+waste:"");
            Label(new Rect(x,y,w-116,24),quote.Label.Truncate(Mathf.Max(48,w-Text.CalcSize(total).x-120))+total,rust);
            Label(new Rect(x+w-116,y,116,24),"最多 "+max+" 件",mist,true);
            y+=28;
            if(Button(new Rect(x+w-138,y,138,32),"吸收 × "+count,true,use && count>0))
                Confirm("纳物 · "+Names[preview],$"将从储存区消耗 {quote.Label} × {count}，增加 {gain} 淬炼值。"+
                    (quote.Gear?$"\n{quote.Grade}  ·  每件 {value} 点。\n":"")+guarantee+(waste>0?$"超额 {waste} 点将损失。":"")+(def.defName==AlchemyPillEffect.Lingqi ? "\n"+c.PillChoice(count)+"\n":"")+"物品无法取回，确认吸收？",
                ()=>{
                    if(!RobeOffering.Consume(c.Pawn,robe,cut,def,count,quote))
                        Messages.Message("库存或道袍状态已变化，未吸收。",MessageTypeDefOf.RejectInput,false);
                    Reload();
                });
        }

        private static string ModifierLabel(KeyBindingDef key) => key.MainKey switch
        {
            KeyCode.LeftControl or KeyCode.RightControl => "Ctrl",
            KeyCode.LeftShift or KeyCode.RightShift => "Shift",
            _ => key.MainKeyLabel
        };

        private void DrawQuantity(Rect bar,int max,bool enabled)
        {
            int step=GenUI.CurrentAdjustmentMultiplier();
            string ten=ModifierLabel(KeyBindingDefOf.ModifierIncrement_10x);
            string hundred=ModifierLabel(KeyBindingDefOf.ModifierIncrement_100x);
            string keys=$"{ten} ×10  {hundred} ×100";
            TooltipHandler.TipRegion(bar,$"直接输入数量，或按住快捷键点击加减。\n{keys}   {ten} + {hundred} ×1000\n最多可吸收 {max} 件，受库存和本境淬炼上限限制。");
            quantity=Mathf.Clamp(quantity,0,max);
            float x=bar.x,y=bar.y;
            Widgets.DrawBoxSolid(new Rect(x,y,312,32),Dim(paper,.88f));
            if(Button(new Rect(x,y,48,32),"清零",false,enabled && quantity>0))quantity=0;
            if(Button(new Rect(x+50,y,60,32),"-"+step,false,enabled && quantity>0))quantity=Math.Max(0,quantity-step);
            var field=new Rect(x+112,y+1,88,30);
            if(enabled)
            {
                string buffer=quantity==0 ? "" : quantity.ToString();
                var style=Text.CurTextFieldStyle;
                var old=style.alignment;
                var oldBg=GUI.backgroundColor;
                style.alignment=TextAnchor.MiddleCenter;
                GUI.backgroundColor=BookInk.FieldTint;
                try { Widgets.TextFieldNumeric(field,ref quantity,ref buffer,0,max); }
                finally { style.alignment=old; GUI.backgroundColor=oldBg; }
                // Vanilla permits an empty edit buffer while retaining the last parsed value.
                if(buffer.Length==0)quantity=0;
                if(quantity==0)Label(field,"输入数量",BookInk.Card,true);
            }
            else Label(field,quantity.ToString(),mist,true);
            if(Button(new Rect(x+202,y,60,32),"+"+step,false,enabled && quantity<max))quantity=Math.Min(max,quantity+step);
            if(Button(new Rect(x+264,y,48,32),"最大",false,enabled && quantity<max))quantity=max;
            var hint=new Rect(x+316,y,bar.width-316,32);
            Label(hint,keys.Truncate(hint.width),mist,true);
        }
    }
}
