using System;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using static Yunjianzi.BookInk;

namespace Yunjianzi
{
    internal sealed partial class CloudStarWindow
    {
        static Rect Row(Rect r,float top,float height=34)=>new(r.x,r.y+top,r.width,height);
        static void Heading(Rect r,string title,string secondary)
        {
            Word(Row(r,0,41),title,Jade,false,true);
            Word(Row(r,43,48),secondary,Walnut,false,false,true);
            Rule(Row(r,101,1),Umber);
        }
        static bool Act(Rect r,string name,string block=null,bool highlight=false)
        {
            if(block!=null)TooltipHandler.TipRegion(r,block);
            return ActionButton(r,name,Jade,block==null,highlight);
        }
        static void Back(Rect r,Action action)
        {
            if(Act(Row(r,r.height-36,36),"返回星图"))action();
        }
        void Arrange(Rect r)
        {
            Heading(r,"调整星位",swap<0?"拖动星宫，或依次点选两座交换。星位只影响排布。":"再选一座与它交换，或点回原处取消。");
            string[] names={"环星拱月","九宫列阵","雁行斜飞"};
            for(int i=0;i<3;i++)
                if(Act(Row(r,128+i*55,42),names[i])){f.LayoutSky(i);swap=-1;}
            if(Act(Row(r,r.height-95,39),"定下星位",null,true))original=null;
            if(Act(Row(r,r.height-44,39),"恢复原样"))Undo();
        }
        void Construct(StarRule item)
        {
            var seat=Seat;
            if(item.Id==Palace.Heart){if(f.Build(seat,item.Id))Go(Pane.Stars);return;}
            int cost=f.PriceFor(seat,item.Id);
            void Buy()=>f.WarnBefore(cost,()=>{
                if(f.Build(seat,item.Id))Go(Pane.Stars);
            });
            if(seat.id==Palace.Empty)Buy();
            else Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                $"花 5 香火将{seat.Rule.Name}换为一级{item.Name}？原殿等级清除。已付费的神通效果与冷却保留。",Buy));
        }
        void Catalog(Rect r)
        {
            int price=f.PriceFor(Seat,Palace.Home);
            bool ready=f.Level(Palace.Heart)>0;
            Heading(r,"星宫图录",!ready?"请先花 30 点香火点亮紫薇殿。":Seat.id==Palace.Heart?
                "请在星图选择附殿或空星位。主殿须单独升阶。":
                $"选一座{(Seat.id==Palace.Empty?"新建":"替换")}，花 {price} 点。附殿升二级需 20，升三级需 50。");
            var area=Row(r,111,r.height-157);
            var items=StarRule.All.OrderByDescending(x=>x.Id==Palace.Heart&&!ready)
                .ThenBy(x=>x.Id==Palace.Heart).ThenBy(x=>x.Group).ToArray();
            var list=new Rect(0,0,area.width-18,items.Length*96);
            BeginList(area,ref scroll,list);
            try
            {
                for(int i=0;i<items.Length;i++)
                {
                    var item=items[i];var a=new Rect(0,i*96,list.width,92);
                    if(a.yMax<scroll.y||a.y>scroll.y+area.height)continue;
                    string block=f.CanBuild(Seat,item.Id);
                    string limit=item.Limit==2?"限二":"唯一";
                    string status=block==null?$"花 {f.PriceFor(Seat,item.Id)}":block switch {
                        "已达建造上限"=>"已满","请先立紫薇殿"=>"待立殿","不能替换此殿"=>"仅查看","金丹境开放"=>"金丹",_=>block
                    };
                    Widgets.DrawBoxSolid(a,Mouse.IsOver(a)?Chosen:Wash);
                    GUI.DrawTexture(new Rect(5,a.y+5,39,39),Glyph(item.Id));
                    Word(new Rect(49,a.y+5,148,34),item.Name+" · "+item.Group,Jade);
                    Word(new Rect(a.width-71,a.y+5,67,34),status,block==null?Jade:Umber,true);
                    Word(new Rect(7,a.y+40,a.width-14,49),item.Describe(1),Ink,false,false,true);
                    string tip=$"{item.Name} · {limit}\n"+string.Join("\n",Enumerable.Range(1,3).Select(j=>$"{j} 级   {item.Describe(j)}"));
                    if(item.Cost>0)tip+=$"\n神通基础花费 {item.Cost}，七门共用五日间隔。";
                    TooltipHandler.TipRegion(a,tip+(block==null?"":"\n"+block));
                    if(block==null&&Widgets.ButtonInvisible(a)){Construct(item);break;}
                }
            }finally{Widgets.EndScrollView();}
            Back(r,()=>Go(Pane.Stars));
        }
        void Details(Rect r)
        {
            var seat=Seat;
            bool empty=seat.id==Palace.Empty;
            bool main=f.Level(Palace.Heart)==0;
            var rule=empty?StarRule.ById[Palace.Heart]:seat.Rule;
            float h=r.height;
            if(empty&&main)
            {
                Heading(r,"初开内景","香火点亮内景中的星宫。紫府三席、金丹六席、化神九席，包含主殿。");
                Widgets.DrawTextureFitted(Row(r,114,86),Glyph(Palace.Heart),1);
                Word(Row(r,203,38),"紫薇殿",Jade,true,true);
                Word(Row(r,246,75),"初建一级。升二级花 30 香火，方可结丹。金丹后升三级花 150 香火，方可化神。",Ink,false,false,true);
                string block=f.CanBuild(seat,Palace.Heart);
                if(Act(Row(r,332,40),"点亮紫薇殿  ·  30 香火",block,true))Construct(rule);
                if(f.rescue is {Historical:false})
                {
                    if(Act(Row(r,h-48,40),"绮罗来投  ·  查看任务"))Quests();
                }
                else Word(Row(r,h-63,61),"虔信者每日供香，外派门人按趟回报。山下来信也可获得香火。",Walnut,false,false,true);
                return;
            }
            if(empty)
            {
                Heading(r,"空星位",$"花 {f.PriceFor(seat,Palace.Home)} 点香火建一座附殿。可直接拖动星位，布局不影响收益。");
                if(Act(Row(r,124,40),"选择星宫",null,true))Go(Pane.Catalog);
                return;
            }
            GUI.DrawTexture(new Rect(r.xMax-61,r.y,61,61),Glyph(seat.id));
            Word(Row(r,0,38),rule.Name+"  ·  "+seat.level+" 级",Jade,false,true);
            Word(Row(r,42,26),$"{rule.Group}   /   全图限 {rule.Limit} 座",Umber);
            Rule(Row(r,78,1),Umber);
            Word(Row(r,86,62),rule.Describe(seat.level),Ink,false,false,true);
            if(seat.id==Palace.Heart)
            {
                bool upgrade=seat.level<3 && (seat.level==1 || f.Realm>=4);
                if(upgrade)
                {
                    int price=CloudFaith.UpgradeCost(seat);
                    string block=f.UpgradeBlock(seat);
                    if(Act(Row(r,150,42),$"升至 {seat.level+1} 级  ·  {price} 香火",block,true))
                        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                            $"花 {price} 香火升至{seat.level+1}级？升殿后可筹备{(seat.level==1?"结丹":"化神")}，破境成功才会增加星位。",()=>f.Improve(seat)));
                    Word(Row(r,199,70),block??"升殿不直接破境。修为圆满后，前往白玉修行台闭关。",Ink,false,false,true);
                }
                else
                {
                    Word(Row(r,149,40),f.Realm==3?"凝结金丹":f.Realm==4?"冲击化神":"化神已成",Jade,false,true);
                    Word(Row(r,194,74),f.Realm==5?"九个星位全部开放，可派门人探访遗迹。":
                        $"白玉台普通闭关不耗香火。万家护法另需 {f.GuardCost(f.founder)} 点。破境后再开三席。",Ink,false,false,true);
                }
                if(f.Placed>=f.Capacity)
                {
                    var choices=f.sky.Take(f.Capacity).Where(s=>s.Rule.Cost>0).ToList();
                    if(choices.Count==0)
                    {
                        if(Act(Row(r,280,40),"查阅星宫图录",null,true))Go(Pane.Catalog);
                    }
                    else if(Act(Row(r,280,40),$"星宫神通  ·  已得 {choices.Count} 门",null,true))
                    {
                        var menu=choices.Select(s=>new FloatMenuOption($"{s.Rule.Name} · {s.Rule.Action}   {f.SpellPrice(s.id)} 香火",
                            ()=>{selected=f.sky.IndexOf(s);Go(Pane.Stars);})).ToList();
                        Find.WindowStack.Add(new FloatMenu(menu));
                    }
                }
                else if(Act(Row(r,280,40),"点亮下一座星宫",null,true))
                {
                    selected=f.sky.FindIndex(p=>p.id==Palace.Empty);
                    Go(Pane.Catalog);
                }
                if(Act(Row(r,332,40),$"在外门人  ·  {f.missions.Count} 人"))Register(true);
                if(Act(Row(r,h-56,40),f.rescue is {Historical:false}?"绮罗来投  ·  查看任务":"查看收支簿"))
                {if(f.rescue is {Historical:false})Quests();else Go(Pane.Accounts);}
                return;
            }
            if(rule.Cost>0)
            {
                string block=f.SpellBlock(seat.id,altar);
                if(Act(Row(r,159,40),$"{rule.Action}  ·  {f.SpellPrice(seat.id)} 香火",block,true))
                    Invoke(seat.id);
                Word(Row(r,200,49),block??"七门神通共用五日间隔。",Umber,false,false,true);
            }
            else if(seat.id==Palace.Treasure)
            {
                var item=f.Offering;
                Word(Row(r,143,57),item==null?"只可供奉已佩戴的本门道途法宝。":item.def.label+"  ·  "+CloudFaith.OfferingEffect(item,seat.level),Jade,false,false,true);
                if(Act(Row(r,207,38),item==null?"选择法宝":"换供或撤供",f.Realm<4?"金丹后方可供奉":null,true))
                {
                    var options=f.Candidates().Select(a=>new FloatMenuOption(a.LabelCap+" · "+CloudFaith.OfferingEffect(a,seat.level),()=>f.Offer(a))).ToList();
                    if(item!=null)options.Add(new FloatMenuOption("撤下供奉",()=>f.Offer(null)));
                    if(options.Count>0)Find.WindowStack.Add(new FloatMenu(options));
                    else Messages.Message("请先佩戴当前道途认可的法宝。",MessageTypeDefOf.RejectInput,false);
                }
            }
            else
            {
                Word(Row(r,152,45),"星宫常驻生效，无需额外香火。",Jade);
                if(rule.Group=="圣宝阁")
                {if(Act(Row(r,202,38),"香火祈愿"))Find.WindowStack.Add(new CloudFaithWindow.Prayers(altar));}
                else if(Act(Row(r,202,38),"查看信众名册"))Go(Pane.Kindred);
            }
            Rule(Row(r,260,1),Umber);
            if(seat.level<3)
            {
                int cost=CloudFaith.UpgradeCost(seat);
                Word(Row(r,276,69),"下一级  ·  "+rule.Describe(seat.level+1),Walnut,false,false,true);
                if(Act(Row(r,h-100,40),$"升至 {seat.level+1} 级  ·  {cost} 香火",f.faith<cost?"香火不足":null,true))
                    f.WarnBefore(cost,()=>f.Improve(seat));
            }
            else Word(Row(r,287,57),"已臻三级",Jade,true,true);
            if(Act(Row(r,h-48,38),"替换星宫  ·  5 香火"))Go(Pane.Catalog);
        }
        void Invoke(Palace id)
        {
            void Cast(Pawn target=null)=>f.WarnBefore(f.SpellPrice(id),()=>f.Cast(id,altar,target));
            if(id!=Palace.Convert){Cast();return;}
            var choices=f.Listeners(altar,true).Select(p=>new FloatMenuOption(
                p.LabelShort+" · "+(p.Ideo?.name??"无信仰"),()=>Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    $"令{p.LabelShort}改信{f.ideo.name}？不改变囚犯、奴隶或自由身份，也不解除死忠。",()=>Cast(p))))).ToList();
            if(choices.Count>0)Find.WindowStack.Add(new FloatMenu(choices));
        }
        void Followers(Rect r)
        {
            Heading(r,"信众名册",$"留守日供 +{f.Daily}    随行 {f.kin.Count(k=>k.travelling)} / {f.Level(Palace.Companion)}\n传道门人只引入一代信众。");
            if(Act(new Rect(r.x,r.y+116,134,39),"本地 · 讲道"))Register();
            if(Act(new Rect(r.x+144,r.y+116,138,39),$"外派 · {f.missions.Count} 人"))Register(true);
            Word(Row(r,166),$"山下信众  ·  {f.kin.Count} 人",Jade);
            if(f.kin.Count==0)Word(Row(r,210,118),"金丹后建薪传殿，再派门人游方传道。新信众从引路人的下一趟回报起供香。建同游殿可派人随行。",Walnut,false,false,true);
            else
            {
                var area=Row(r,204,r.height-251);
                var list=new Rect(0,0,area.width-19,64*f.kin.Count);
                BeginList(area,ref scroll,list);
                try
                {
                    for(int i=0;i<f.kin.Count;i++)
                    {
                        var k=f.kin[i];bool on=f.Linked(k);
                        var a=new Rect(0,i*64,160,61);
                        Word(a,$"{k.name} · {k.teacher}\n"+(on?k.travelling?"随行 +2 / 趟":"留驻 +1 / 趟":"暂停供奉"),on?Jade:Walnut,false,false,true);
                        if(Act(new Rect(165,a.y+12,91,35),k.travelling?"归里":"随行",!on?"引路人未传道或薪传名额不足":
                            !k.travelling&&f.kin.Count(t=>t.travelling)>=f.Level(Palace.Companion)?"同游名额不足":null))
                            f.ToggleKin(k);
                    }
                }finally{Widgets.EndScrollView();}
            }
            Back(r,()=>Go(Pane.Stars));
        }
        void Ledger(Rect r)
        {
            Heading(r,"收支簿",$"香火 {f.faith}    每日 +{f.Daily}    回灵储备 {f.stored}\n物资每 {f.BatchPeriod/GenDate.TicksPerDay} 日合送，香火按趟入账。");
            int left=f.fullUntil-CloudFaith.Now;
            Word(Row(r,107),left>0?"引路尚余 "+left.ToStringTicksToPeriod():"近 75 笔收支与星宫变动",Jade);
            var area=Row(r,151,r.height-203);
            var list=new Rect(0,0,area.width-19,f.ledger.Count*57);
            BeginList(area,ref scroll,list);
            try
            {
                for(int i=0;i<f.ledger.Count;i++)
                {
                    var line=new Rect(0,i*57,list.width,54);
                    if(i%2==0)Widgets.DrawBoxSolid(line,Wash);
                    Word(line,f.ledger[f.ledger.Count-1-i],Ink,false,false,true);
                }
            }finally{Widgets.EndScrollView();}
            Back(r,()=>Go(Pane.Stars));
        }
    }
}
