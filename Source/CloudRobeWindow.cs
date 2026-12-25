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
        private int preview, filter, quantity=1;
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
        private static readonly Color ink=BookInk.Dark, panel=new Color(.035f,.085f,.112f,.96f),
            on=new Color(.095f,.216f,.235f), jade=BookInk.Green,
            mist=BookInk.Mist, gold=BookInk.Brass;
        private static readonly string[] styles={"兼修三系","神机强化","护体御伤","回灵施术"};
        private static readonly string[] grades={"","凡","珍","绝"};
        private static readonly Color[] colors={mist,mist,jade,gold};
        private int Tab => GroupOf(preview);
        private bool Active => preview==robe.Cut;

        private void PreviewCut(int style)
        {
            preview=style;
            washList=false; previewHerb=Infusion.None;
            filter=0; selected=null; quantity=1;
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
            if(chosen&&r.height>=31&&enabled)
            {
                var fill=hover?new Color(.12f,.26f,.26f):new Color(.075f,.16f,.18f);
                if(r.width>250){
                    Widgets.DrawBoxSolid(r,fill);
                    BookInk.Rule(new Rect(r.x,r.y,r.width,1),Dim(gold,.66f));
                    BookInk.Rule(new Rect(r.x,r.yMax-1,r.width,1),Dim(gold,.66f));
                }
                else BookInk.Tablet(r,fill,Dim(gold,hover?.96f:.54f));
            }
            else BookInk.SelectLine(r,chosen?gold:jade,chosen,hover);
            Label(r,name,!enabled?Dim(mist,.72f):chosen?gold:hover?BookInk.Paper:mist,true);
            if(tip!=null) TooltipHandler.TipRegion(r,tip);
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
            var cards=previewHerb==Infusion.None ? next : GuideCards(path,next,previewHerb);
            string names=string.Join("\n",cards.Select(id=>Titles[id/4]+"　"+Insight.Label(id/4,grades[id%4]+"品")));
            Confirm("未竟公理 · 预见衣纹",names+"\n\n消耗一次重抽，换成这三条衣纹？",()=>
            {
                if (robe.Active==path && next.SequenceEqual(robe.NextCards)) robe.Refresh();
            });
        }

        private void Reload()
        {
            stock=RobeLot.Inventory(c.Pawn);
            materials=visibleStock=null;
            selected=selected!=null && !selected.Gear ? stock.FirstOrDefault(row=>row.Def==selected.Def) : null;
            quantity=1;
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
            Widgets.BeginScrollView(r,ref bookScroll,canvas);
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
                BookInk.SelectLine(lane,gold,selectedLane,Mouse.IsOver(lane));
                BookInk.Glyph(new Rect(lane.center.x-84,lane.y+3,25,25),BookInk.SchoolGlyph(i),selectedLane?1f:.73f);
                Label(new Rect(lane.center.x-54,lane.y,52,31),Schools[i],selectedLane?gold:BookInk.Paper,true);
                Label(new Rect(lane.center.x+2,lane.y,68,31),styles[i],selectedLane?jade:mist,true,GameFont.Tiny);
                if(i==robe.Group)CloudBookFrame.Gem(new Vector2(lane.center.x+77,lane.center.y),4,gold);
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
            BookInk.Rule(new Rect(b.x,b.y,b.width,1),Dim(gold,.5f));
            float x=b.x+10,w=b.width-20,y=b.y+6;
            Label(new Rect(x,y,w,30),Names[preview]+(preview==robe.Cut?"":"  ·  预览"),BookInk.Paper,true,GameFont.Medium);
            float size=Math.Min(w-12,Math.Max(98,b.height*.36f));
            Portrait(new Rect(b.x,y+32,b.width,size),Icon(preview),hues[Tab]);
            y+=size+40;
            if(Tab!=0)for(int i=0;i<3;i++)
            {
                int k=Tab*3-2+i;
                var slot=new Rect(x+w*i/3,y,w/3-3,30);
                if(Button(slot,Names[k]+"  "+robe.PathAt(k).Level+"重",preview==k,true,
                          CutSummary(k))) PreviewCut(k);
                if(k==robe.Cut) CloudBookFrame.Gem(new Vector2(slot.center.x,slot.yMax-1),3,gold);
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
            Label(new Rect(x,y,w-94,26),showAll?"衣纹谱":"已悟衣纹    "+path.picks.Count,gold);
            if(Button(new Rect(x+w-90,y,90,26),showAll?"已悟衣纹":"查看全谱",showAll))
            {showAll=!showAll;traitScroll=Vector2.zero;}
            y+=30;
            var ids=showAll ? RobePath.Pools[0].OrderBy(i=>RobePath.School(i)==Tab?0:RobePath.School(i)).ToList() : path.picks.Select(v=>v/4).Distinct().OrderBy(i=>i).ToList();
            DrawTraits(new Rect(x,y,w,Math.Max(36,b.yMax-y-8)),ref traitScroll,path,ids,robe.Limit,showAll,Tab);
        }

        private Infusion previewHerb;
        private static readonly (Infusion kind,string item,string label,string source,string effect)[] herbs =
        {
            (Infusion.Grain,"YJZ_CloudGrain","云粳 · 生息","灵气丹、归元丹","神机维修与回盾，护体回春，施术返灵。"),
            (Infusion.Bloom,"YJZ_MoonBloom","望舒 · 固本","续脉丹、凝神丹","神机护盾，护体减伤，凝神与静修。"),
            (Infusion.Fungus,"YJZ_Lingzhi","灵芝 · 乘势","坐忘丹、道源丹","神机攻势，受击反制，招式回转。")
        };

        private void DrawInfusions(Rect row,bool usable)
        {
            Label(new Rect(row.x,row.y,46,30),"丹引",gold);
            TooltipHandler.TipRegion(new Rect(row.x,row.y,46,30),
                "云粳 · 金缕、分香、回甘\n望舒 · 借火、化瘀、余馥\n灵芝 · 传炬、伏雷、合香"+
                (robe.Active.Power(Stitch.Blend,robe.Limit)>0?"\n"+Remedy.Flavors(robe.Active.tasted):""));
            float width=(row.width-46f)/3f;
            for(int i=0;i<herbs.Length;i++)
            {
                var h=herbs[i];
                var slot=new Rect(row.x+46+i*width,row.y,width-5,30);
                bool held=robe.HasInfusion(h.kind);
                bool selected=previewHerb==h.kind;
                bool hover=Mouse.IsOver(slot);
                BookInk.SelectLine(slot,selected?gold:jade,selected,hover && held);
                Color old=GUI.color;
                if(!held) GUI.color=Dim(Color.white,.39f);
                Widgets.DefIcon(new Rect(slot.center.x-55,slot.y+2,26,26),DefDatabase<ThingDef>.GetNamed(h.item));
                GUI.color=old;
                Label(new Rect(slot.center.x-28,slot.y,88,30),h.label,selected?gold:held?jade:Dim(mist,.61f),true);
                TooltipHandler.TipRegion(slot,h.label+(held?"　已存一份":"　未持有")+"\n"+h.effect+
                    "\n服用"+h.source+"可得。"+
                    "\n点击预览，再点取消。定纹时消耗。");
                if(held && usable && Widgets.ButtonInvisible(slot))
                    previewHerb=selected?Infusion.None:h.kind;
            }
        }

        private void DrawGrowth(Rect b)
        {
            float x=b.x,y=b.y,w=b.width;
            RobePath path=robe.PathAt(preview);
            int level=path.Level, limit=robe.Limit, n=BookChoices.Left(path,limit);
            bool usable=Active && counts.CanWeave,full=level>=limit;
            if (!Active || !robe.HasInfusion(previewHerb)) previewHerb=Infusion.None;
            if (Active && (path.Washing || washList)) { DrawWash(b,path,usable);return; }
            Label(new Rect(x,y,w*.55f,25),$"淬炼    ·    {level} / {limit} 重",gold);
            Label(new Rect(x+w*.55f,y,w*.45f,25),full?"本境已满":$"{path.xp-RobePath.Cost(level)} / {RobePath.Cost(level+1)-RobePath.Cost(level)}",mist,true);
            CloudBookFrame.Progress(new Rect(x,y+30,w,5),full?1f:(path.xp-RobePath.Cost(level))/(200f*level+100),jade);
            y+=42;
            var picksRect=new Rect(x,y,w-173,30);
            string pending=n==0?"衣纹预览":usable?"参悟衣纹":$"衣纹预览   ·   待选 {n} 次";
            if (previewHerb!=Infusion.None) pending=n>0?$"丹引定纹   ·   待选 {n} 次":"丹引预览";
            if(path.Returned>0 && usable && n>0)pending=$"重悟衣纹   ·   {path.Returned} 次";
            bool blend=path.Returned==0 && path.finePicks<=0 && path.BlendCount(limit)>0;
            bool upgrade=blend && Active && robe.UsesBlend;
            if (blend) pending+=upgrade?"   ·   合香升珍":"   ·   合香待用";
            Label(picksRect,pending+(path.finePicks>0 && path.Returned==0?$"    绝品 ×{path.finePicks}":""),path.finePicks>0?gold:Color.white);
            if(path.Returned>0)TooltipHandler.TipRegion(picksRect,"重悟不消耗已存的绝品次数。");
            else if(path.finePicks>0)TooltipHandler.TipRegion(picksRect,"下次参悟必出三张绝品。");
            else if (blend) TooltipHandler.TipRegion(picksRect,upgrade?"本次凡品已升珍。":"没有凡品时合香留到下一手。");
            string focusTip="打坐或抚琴积攒凝神，每六小时可重抽一次。";
            if(GameComponent_YunjianziPursuit.Instance?.MayForesee(c.Pawn)==true)
                focusTip+="\n未竟公理 · 重抽前可预览。";
            if(Button(new Rect(x+w-168,y,168,30),$"重抽  {robe.focus/FocusCost}/3"+(robe.focus%FocusCost>0?$"  ·  {robe.focus%FocusCost*100/FocusCost}%":""),false,usable && n>0 && robe.focus>=FocusCost,focusTip)) AskRefresh();
            y+=37;
            int[] cards=robe.CardsFor(preview);
            if (previewHerb!=Infusion.None) cards=GuideCards(path,cards,previewHerb);
            float height=Mathf.Clamp(b.height*.24f,124f,136f);
            for(int i=0;i<3;i++)
            {
                int card=cards[i],id=card/4,q=card%4;
                int before=path.Power((Stitch)id,limit),after=before+q*RobePath.Scale(Math.Min(level,limit));
                Rect tile=new Rect(x+i*(w+6)/3,y,(w-12)/3,height);
                bool pick=usable && n>0;
                int school=RobePath.School(id);
                string result=Explain(id,after);
                Choice(tile,Titles[id],Insight.Label(id,grades[q]+"品 · "+schools[school]),result,Accent(id,colors[q]),pick,BookInk.TraitIcon(id,false));
                TooltipHandler.TipRegion(tile,ChoiceTip(path,id,before,after));
                if(pick && Widgets.ButtonInvisible(tile) && robe.Pick(card,previewHerb)) previewHerb=Infusion.None;
            }
            y+=height+7;
            if (Active) DrawInfusions(new Rect(x,y,w-124,30),usable);
            else Label(new Rect(x,y,w-124,28),path.Washing?"洗纹待定":"未穿戴",mist);
            WashLink(new Rect(x,y,w,30),path,usable);
            y+=35;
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
            var oldBg=GUI.backgroundColor;GUI.backgroundColor=new Color(.23f,.42f,.43f,.55f);
            string query=Widgets.TextField(field,search);
            GUI.backgroundColor=oldBg;
            if(query!=search){search=query;inventoryScroll=Vector2.zero;selected=null;}
            var list=StockRows();
            if(search.Length==0) Label(field.ContractedBy(4),filter==GearFilter?"搜装备或品质":catalog?"搜图鉴 · "+list.Count+" 项":"搜索库存",Color.gray);
            y+=36;
            float footer=selected==null?0:selected.Count==0?36:68;
            var area=new Rect(x,y,w,Math.Max(32,b.yMax-y-footer));
            Widgets.DrawBoxSolid(area,ink);
            if(list.Count==0) Label(area,catalog?"未找到符合条件的物品。":"暂无可用库存",mist,true);
            var view=new Rect(0,0,w-18,list.Count*34);
            Widgets.BeginScrollView(area,ref inventoryScroll,view);
            for(int i=0;i<list.Count;i++)
            {
                if(i*34+34 < inventoryScroll.y || i*34>inventoryScroll.y+area.height) continue;
                var item=list[i];var d=item.Def;int school=item.School;
                var row=new Rect(0,34*i,view.width,33);
                if(item==selected||Mouse.IsOver(row)){
                    Widgets.DrawBoxSolid(row,item==selected?on:Dim(on,.47f));
                    Widgets.DrawBoxSolid(new Rect(0,row.y+4,2,row.height-8),item==selected?gold:jade);
                }else if(i%2==0)Widgets.DrawBoxSolid(row,Dim(mist,.042f));
                var icon=new Rect(7,row.y+2,29,29);
                bool actual=item.Gear && item.Count>0;
                if (actual) Widgets.ThingIcon(icon,item.Items[0]); else Widgets.DefIcon(icon,d);
                string title=actual ? item.Items[0].LabelNoParenthesis : item.Label;
                if (actual && d.useHitPoints && item.Items[0].HitPoints<item.Items[0].MaxHitPoints)
                    title+=$"  ·  耐久 {item.Items[0].HitPoints}/{item.Items[0].MaxHitPoints}";
                int unit=item.Unit(Tab,robe.Limit);
                Label(new Rect(46,row.y,view.width-311,33),title.Truncate(view.width-313),Color.white);
                Label(new Rect(view.width-261,row.y,65,33),"× "+item.Count,mist);
                string kind=actual ? item.Grade+" "+item.Rate+"%" : item.Gear?"装备":Sources[school];
                Label(new Rect(view.width-192,row.y,94,33),kind,item.Gear || Tab==0 || Tab==school?jade:mist);
                Label(new Rect(view.width-98,row.y,98,33),item.Gear && !actual?"按实物计":"+"+unit+" / 件",gold);
                TooltipHandler.TipRegion(row,item.Label+" · "+d.modContentPack?.Name+
                    (actual?$"\n{item.Grade}  ·  每件淬炼 +{unit}":"")+
                    (item.Gear?"\n"+GearTip:"")+
                    (RobeOffering.Refined(d)?"\n紫府起，用于均衡或"+Schools[school]+"时，每件保底一次绝品三选一。":""));
                if(Widgets.ButtonInvisible(row)){selected=item;quantity=1;}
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
            int max=Math.Min(quote.Count,RobeOffering.Capacity(robe.PathAt(preview),robe.Limit,value));
            quantity=Math.Min(max,Math.Max(1,quantity));
            int count=quantity,gain=Math.Min(room,value*count),waste=value*count-gain,cut=preview;
            int next=(int)Math.Sqrt((robe.PathAt(preview).xp+gain)/100d);
            int fine=RobeOffering.Guarantee(def,Tab,robe.Limit,robe.PathAt(preview),count);
            string reward=!RobeOffering.Refined(def)?"":fine>0?"    绝品 ×"+fine:robe.Limit<30?"    紫府前无保底":Tab!=0 && Tab!=RobeOffering.School(def)?"    异类无保底":"    保底已满";
            string guarantee=!RobeOffering.Refined(def)?"":fine>0
                ? $"新增 {fine} 次绝品三选一，未升重可留用。"+(fine<count?"已达本境可选上限，超出的保底不累计。":"")
                : reward.Trim()+"。";
            string total=" × "+count+"    淬炼 +"+gain+"    → "+next+" 重"+reward+(waste>0?"    溢出 "+waste:"");
            Label(new Rect(x,y,w,24),quote.Label.Truncate(Mathf.Max(48,w-Text.CalcSize(total).x-4))+total,gold);
            y+=28;
            Widgets.DrawBoxSolid(new Rect(x,y,282,32),Dim(ink,.88f));
            for(int i=1;i<=4;i++)Widgets.DrawBoxSolid(new Rect(x+i*53-2,y+7,1,18),Dim(mist,.23f));
            int[] steps={-10,-1,1,10};
            for(int i=0;i<4;i++)
                if(Button(new Rect(x+i*53,y,50,32),steps[i].ToString("+0;-0"),false,use))quantity=Mathf.Clamp(quantity+steps[i],1,max);
            if(Button(new Rect(x+212,y,73,32),"最大",false,use))quantity=max;
            if(Button(new Rect(x+288,y,w-288,32),"吸收 × "+count,true,use && count>0))
                Confirm("纳物 · "+Names[preview],$"将从储存区消耗 {quote.Label} × {count}，增加 {gain} 淬炼值。"+
                    (quote.Gear?$"\n{quote.Grade}  ·  每件 {value} 点。\n":"")+guarantee+(waste>0?$"超额 {waste} 点将损失。":"")+(def.defName==AlchemyPillEffect.Lingqi ? "\n"+c.PillChoice(count)+"\n":"")+"物品无法取回，确认吸收？",
                ()=>{
                    if(!RobeOffering.Consume(c.Pawn,robe,cut,def,count,quote))
                        Messages.Message("库存或道袍状态已变化，未吸收。",MessageTypeDefOf.RejectInput,false);
                    Reload();
                });
        }
    }
}
