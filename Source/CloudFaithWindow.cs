using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using static Yunjianzi.BookInk;

namespace Yunjianzi
{
    internal sealed class CloudFaithWindow : Window
    {
        private readonly Thing shrine;
        private readonly CloudFaith faith;
        private readonly Pawn candidate;
        private Ideo draft;
        private string name = "云中道";
        private Vector2 pageScroll, rosterScroll;
        internal bool away;
        private readonly HashSet<int> chosen=new();
        protected override float Margin => 0;
        public override Vector2 InitialSize => new(Mathf.Min(876,UI.screenWidth-16),Mathf.Min(578,UI.screenHeight-16));

        internal CloudFaithWindow(Thing altar)
        {
            shrine = altar;
            faith = CloudFaith.Instance;
            doWindowBackground = false;
            absorbInputAroundWindow = true;
            forcePause = true;
            if (!faith.Founded)
            {
                candidate = CloudFaith.Candidate(altar.Map);
                draft = CloudFaith.Draft(candidate);
            }
        }

        private static void Line(Rect rect,string s,Color color,bool center=false,bool large=false)
        {
            var old = GUI.color;
            var anchor = Text.Anchor;
            var font = Text.Font;
            GUI.color = color;
            Text.Font = large ? GameFont.Medium : GameFont.Small;
            Text.Anchor = center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            Widgets.Label(rect,s.Truncate(rect.width));
            GUI.color = old;
            Text.Anchor = anchor;
            Text.Font = font;
        }

        private static bool Button(Rect r,string label,string tip,string block=null,bool primary=false)
        {
            TooltipHandler.TipRegion(r,block == null ? tip : block+"\n"+tip);
            return ActionButton(r,label,Jade,block == null,primary);
        }
        private static void Reject(string reason) => Messages.Message(reason,MessageTypeDefOf.RejectInput,false);
        public override void DoWindowContents(Rect r)
        {
            if (!CloudFaith.Shrine(shrine) || shrine.Map != Find.CurrentMap) { Close(); return; }
            if (r.width >= 825 && r.height >= 512) { Draw(r); return; }
            var content = new Rect(0,0,Mathf.Max(825,r.width-18),Mathf.Max(512,r.height-18));
            BeginList(r,ref pageScroll,content);
            try { Draw(content); } finally { Widgets.EndScrollView(); }
        }

        private void Draw(Rect r)
        {
            Page(r);
            var close = new Rect(r.width-55,21,31,31);
            Disc(close,Mouse.IsOver(close) ? Walnut : Cinnabar);
            Line(close,"×",Cream,true,true);
            if (Widgets.ButtonInvisible(close)) { Close(); return; }
            Line(new Rect(32,15,161,42),"云中道统",Ink,false,true);
            Rule(new Rect(20,66,r.width-40,1.5f),Fade(Umber,.65f));
            if (!faith.Founded) Founding(r);
            else Register(r);
        }

        private void Founding(Rect r)
        {
            if (candidate == null || draft == null) { Close(); return; }
            Line(new Rect(172,19,410,37),"开宗立教     /     云鹤团花",Umber);
            float x = 307, w = r.width-x-41;
            Light(new Rect(20,88,283,274),Fade(Honey,.85f));
            Widgets.DrawTextureFitted(new Rect(44,106,222,222),draft.Icon,1f);
            Line(new Rect(32,333,246,42),"现世神明  ·  云间子",Jade,true,true);
            Line(new Rect(32,377,246,32),candidate.LabelShort+"   /   派系领袖",Walnut,true);
            Line(new Rect(x,91,100,35),"道统名号",Ink);
            var bg = GUI.backgroundColor;
            try
            {
                GUI.backgroundColor = FieldTint;
                name = Widgets.TextField(new Rect(x+90,91,w-90,35),name,16);
            }
            finally { GUI.backgroundColor = bg; }
            void Vow(float left,MemeDef meme,string motto)
            {
                var box = new Rect(left,147,(w-12)/2,82);
                Widgets.DrawBoxSolid(box,Fade(Cream,.55f));
                Widgets.DrawTextureFitted(new Rect(left+8,156,64,64),meme.Icon,1f);
                Line(new Rect(left+82,150,box.width-86,38),meme.LabelCap,Jade,false,true);
                Line(new Rect(left+82,188,box.width-86,33),motto,Walnut);
                TooltipHandler.TipRegion(box,meme.description);
            }
            Vow(x,CloudFaith.Mercy,"医食同施");
            Vow(x+(w+12)/2,CloudFaith.Sword,"百工传习");
            Rule(new Rect(x,242,w,1),Fade(Umber,.55f));
            Line(new Rect(x,257,w,34),"门规    仁善必须，漠视来犯敌兵的尸体。禁蓄奴、食人、摘取器官。",Ink);
            Line(new Rect(x,294,w,34),"圣兽    云中灵麟、负霆瑞兽、九天麟主",Walnut);
            Line(new Rect(x,331,w,34),"本门圣物    诛邪",Walnut);
            Line(new Rect(x,368,w,34),"香火    可祈愿济伤、助修回灵，亦可在结丹和化神时护法。",Umber);
            float y = r.height-84;
            Rule(new Rect(25,y-18,r.width-50,1),Fade(Umber,.55f));
            if (ActionButton(new Rect(x,y,146,42),"查阅戒律",Walnut))
            {
                draft.name = name.Trim();
                Find.WindowStack.Add(new FaithDetails(draft));
            }
            string reason = string.IsNullOrWhiteSpace(name) || name.IndexOfAny(new[]{'<','>','\n','\r'}) >= 0 ?
                "请填写有效名号" : Find.IdeoManager.IdeosListForReading.Any(t => t.name == name.Trim()) ? "已有同名文化" : null;
            if (Button(new Rect(x+w-212,y,212,42),"开宗立教","创立新文化，沿用本页选定的宗旨与戒律。",reason,true))
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    $"创立「{name.Trim()}」？\n\n{candidate.LabelShort}将改信并接任派系领袖。原领袖会卸任，其他人保留原信仰。原版改信对婚姻、职位和动物羁绊的影响仍然适用。",() => {
                        if (!faith.Found(shrine,candidate,draft,name)) Reject("开宗未成，请检查名号、文化职位与主持人状态。");
                    }));
        }

        private void Register(Rect r)
        {
            float w = r.width;
            Line(new Rect(168,19,w-720,37),faith.ideo.name,Umber);
            Line(new Rect(w-555,16,351,42),faith.LedgerTitle,Jade,true);
            TooltipHandler.TipRegion(new Rect(w-555,16,351,42),"留守虔信徒日供 1 点，虔信的传道者日供 3 点。普通信徒每百人日供 1 点。外派按趟结算。");
            if (Button(new Rect(w-200,18,131,38),"香火祈愿","回灵、静修、疗伤与破境护法。"))
                Find.WindowStack.Add(new Prayers(shrine));
            Widgets.DrawTextureFitted(new Rect(26,73,70,70),faith.ideo.Icon,1f);
            Line(new Rect(105,74,w-453,32),"现世神明  ·  "+(faith.founder?.LabelShort ?? "失联")+"    /    传道者  ·  "+(faith.Teacher?.LabelShort ?? "未册立"),Ink);
            var teacher = faith.Teacher;
            string state = !faith.Active ? "道统暂歇，仍可在家园召回门人。" :
                faith.teachReady > CloudFaith.Now ? "距下次讲道  "+(faith.teachReady-CloudFaith.Now).ToStringTicksToPeriod() :
                teacher != null ? "亲传须云间子在场，传道者可协助。" : "今日可由云间子讲道一次。";
            var sword = new Rect(105,105,w-453,32);
            Line(sword,"本门圣物  ·  "+faith.SwordStatus,Jade);
            TooltipHandler.TipRegion(sword,CloudText.Relic+faith.HistoryText);
            TooltipHandler.TipRegion(new Rect(105,74,w-453,31),state);
            if (ActionButton(new Rect(w-330,88,120,37),"查阅戒律",Walnut)) Find.WindowStack.Add(new FaithDetails(faith.ideo));
            if (Button(new Rect(w-200,88,158,37),"传道者卸任","卸任后，可以另行册立或外派。",teacher == null ? "未册立传道者" : null))
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("让"+teacher.LabelShort+"卸任传道者？",() => faith.Appoint(null)));
            var locals = shrine.Map.mapPawns.FreeColonistsSpawned.Where(CloudFaith.Colonist)
                .OrderByDescending(p => p == faith.founder ? 3 : p == teacher ? 2 : p.Ideo == faith.ideo ? 1 : 0).ToList();
            void Tab(float x,bool field,string label)
            {
                var rect = new Rect(x,148,155,39);
                SelectLine(rect,Jade,field == away,Mouse.IsOver(rect));
                Line(rect,label,field == away ? Jade : Walnut,true);
                if (Widgets.ButtonInvisible(rect) && field != away) { chosen.Clear(); away=field; rosterScroll=Vector2.zero; }
            }
            Tab(28,false,$"本地名册  {locals.Count}");
            Tab(188,true,$"在外门人  {faith.missions.Count}");
            if (Button(new Rect(w-186,148,144,37),"内景星图","以香火点亮星宫。",faith.Active?null:"道统暂歇"))
                Find.WindowStack.Add(new CloudStarWindow(shrine));
            Line(new Rect(364,149,w-560,37),away ? "改派将重新计时，召回后本期收成作废。" :  $"虔信徒 {faith.DevoutCount}/{faith.PersonalLimit}  ·  普通信徒 {faith.ordinary}/{faith.OrdinaryLimit}",Umber);
            var area = new Rect(28,197,w-56,r.height-265);
            Widgets.DrawBoxSolid(area,Fade(Cream,.44f));
            int count = away ? faith.missions.Count : locals.Count;
            var list = new Rect(0,0,area.width-17,Mathf.Max(area.height,count*65));
            BeginList(area,ref rosterScroll,list);
            if (count == 0) Line(list,away ? "尚无门人在外。请从本地名册选人出山。" : "本图暂无成年自由殖民者。",Walnut,true);
            for (int i=0;i<count;i++)
            {
                if (i*65+65<rosterScroll.y || i*65>rosterScroll.y+area.height) continue;
                var row = new Rect(0,i*65,list.width,64);
                if (Mouse.IsOver(row)) Widgets.DrawBoxSolid(row,Wash);
                var member=away ? faith.missions[i].Member : locals[i];
                bool on=chosen.Contains(member.thingIDNumber);
                Widgets.Checkbox(9,row.y+20,ref on,23);
                if (on) chosen.Add(member.thingIDNumber); else chosen.Remove(member.thingIDNumber);
                if (away) AwayRow(row,faith.missions[i]); else LocalRow(row,locals[i]);
                Rule(new Rect(5,row.yMax,list.width-10,1),Fade(Umber,.28f));
            }
            Widgets.EndScrollView();
            var roster=away ? faith.missions.Select(m=>m.Member).ToList() : locals;
            float y=r.height-54;
            if (Button(new Rect(28,y,94,35),chosen.Count==0?"全选":"清空","在当前名册中多选。"))
            {
                if (chosen.Count>0) chosen.Clear();
                else foreach (var p in roster) chosen.Add(p.thingIDNumber);
            }
            var group=roster.Where(p=>chosen.Contains(p.thingIDNumber)).ToList();
            if (Button(new Rect(128,y,147,35),(away?"改派":"遣徒下山")+$"  {group.Count}","只处理合格者。",group.Count==0?"请先选择门人":null))
                ChooseBatch(group);
            if (away && Button(new Rect(281,y,126,35),"召归山门",RecallText,group.Count==0?"请先选择门人":null))
                Confirm(group,null,CloudDuty.Gather);
            if (Button(new Rect(w-394,y,184,35),faith.donate?"谢礼 · 留给当地":"谢礼 · 收下物资","切换定期汇报中普通谢礼的处置方法。留给当地可获得香火。"))
                faith.donate=!faith.donate;
            if (Button(new Rect(w-203,y,171,35),"门人近况  ·  明细","查阅上次定期汇报与当前待运物资。"))
                Find.WindowStack.Add(new Dialog_MessageBox((faith.lastReport??"暂无回报。")+"\n\n待运物资  "+(faith.freight.Count==0?"无":string.Join("、",faith.freight))));
        }
        private const string RecallText="本趟差事尚未结清，此时召归不计本趟收获；此前已发运的物资仍会送达。";

        private void ChooseBatch(List<Pawn> group)
        {
            void Products(List<ThingDef> defs) => Find.WindowStack.Add(new FloatMenu(defs.Select(target=>
                new FloatMenuOption(target.LabelCap,()=>Find.WindowStack.Add(new FloatMenu(Enum.GetValues<CloudDuty>().Select(d=>
                    new FloatMenuOption(CloudHarvest.Name(d)+" · "+faith.DutyDetails(d),
                        faith.Realm>=CloudHarvest.Cost(d) ? ()=>Confirm(group,target,d) : null)).ToList())),target.uiIcon,Color.white)).ToList()));
            Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>{
                new("寻矿",()=>Products(CloudHarvest.Minerals)),new("耕作",()=>Products(CloudHarvest.Crops))}));
        }

        private void Confirm(List<Pawn> group, ThingDef target,CloudDuty duty)
        {
            bool recall=target==null, external=away;
            CloudMission Mission(Pawn p)=>faith.missions.FirstOrDefault(m=>m.Member==p);
            string Block(Pawn p)=>!external ? faith.AwayBlock(p,shrine) : Mission(p)==null ? "已离开名册" :
                !CloudFaith.Shrine(shrine) || !shrine.Map.IsPlayerHome ? "请在家园团花处办理" :
                recall ? null : !faith.Active ? "道统暂歇" : faith.Realm<CloudHarvest.Cost(duty) ? "境界不足" : null;
            var valid=group.Where(p=>Block(p)==null).ToList();
            string body=recall ? RecallText : (CloudHarvest.Name(duty)+" · "+target.label+"\n"+
                (external ? "仅更换差事或物资时重新计时。" : $"每 {faith.TripDays} 天回报一次，非经召归，不会自行返山。"));
            body+=$"\n\n可办理 {valid.Count} / {group.Count} 人\n"+string.Join("\n",group.Select(p=>p.LabelShort+" · "+
                (Block(p)??(recall?"召归山门":target.label+" ×"+CloudHarvest.Yield(p,target,faith.Realm,faith.HarvestDuty(duty))))));
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(body,()=>{
                var failed=new List<string>();
                foreach (var p in valid)
                {
                    bool ok=Block(p)==null && (recall ? faith.Recall(Mission(p),shrine,false) : external ?
                        faith.Change(Mission(p),target,duty) : faith.Dispatch(p,shrine,target,duty));
                    if (!ok) failed.Add(p.LabelShort+" · "+(Block(p)??"暂无安全落点"));
                }
                chosen.Clear();
                if (failed.Count>0) Reject(string.Join("\n",failed));
            }));
        }

        private void LocalRow(Rect r,Pawn p)
        {
            float w = r.width,y = r.y;
            bool own = p.Ideo == faith.ideo;
            string role = p == faith.founder ? "现世神明" : p == faith.Teacher ? "传道者" : faith.Devout(p) ? "虔信" : faith.Registered(p)&&!faith.Seated(p) ? "候补" : own ? "入门" : "未入教";
            Line(new Rect(40,y+4,145,30),p.LabelShort,Ink);
            Line(new Rect(40,y+31,145,27),role,own ? Jade : Umber);
            if (Widgets.ButtonInvisible(new Rect(37,y,148,60))) { Close(); CameraJumper.TryJumpAndSelect(p); }
            float bar = w-546;
            Line(new Rect(198,y+5,bar-79,30),p.Ideo?.name ?? "无文化",Walnut);
            Line(new Rect(198+bar-79,y+5,79,30),Mathf.FloorToInt(p.ideo.Certainty*100)+"%",own ? Jade : Umber,true);
            Meter(new Rect(198,y+40,bar,9),p.ideo.Certainty,own ? Jade : Umber);
            if (Button(new Rect(w-326,y+14,96,36),faith.Certain(p)&&!faith.Registered(p)&&p!=faith.founder ? "收为亲传" : own ? "坚定" : "讲道","每昼夜一次。云间子亲自讲道至本教确信度 100% 后收为虔信徒。已满确信可直接收为亲传。",faith.TeachBlock(p))) faith.Teach(p);
            if (Button(new Rect(w-222,y+14,98,36),"册立","成为唯一的传道者，获得原版道德向导能力。",faith.GuideBlock(p)))
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation($"册立{p.LabelShort}为传道者？原传道者将卸任。",() => faith.Appoint(p)));
            if (Button(new Rect(w-116,y+14,108,36),"外派","选择采集物和行动。外派者不会自行返回。",faith.AwayBlock(p,shrine),true)) ChooseProduct(p,null);
        }

        private void AwayRow(Rect r,CloudMission m)
        {
            float w=r.width,y=r.y;
            Line(new Rect(40,y+3,137,30),m.Member.LabelShort,Ink);
            Line(new Rect(40,y+31,137,27),$"已寄回 {m.trips} 次",Walnut);
            if (m.target != null) Widgets.DrawTextureFitted(new Rect(181,y+10,42,42),m.target.uiIcon,1f);
            Line(new Rect(232,y+4,w-575,30),CloudHarvest.Name(m.duty)+" · "+(m.target?.label ?? "请改派"),Ink);
            int left = m.due-CloudFaith.Now;
            Line(new Rect(232,y+31,w-575,27),!faith.Active ? "暂歇" : left > 0 ? "下次  "+left.ToStringTicksToPeriod() : "等候回报",Jade);
            var letter = Find.LetterStack.LettersListForReading.OfType<CloudDispatchLetter>().FirstOrDefault(l => l.envoyId == m.Member.thingIDNumber);
            if (Button(new Rect(w-326,y+14,96,36),"回信","处理门人在外的见闻。",letter == null ? "暂无来信" : null)) letter.OpenLetter();
            if (Button(new Rect(w-222,y+14,98,36),"改派","更改目标或行动时重新计时。",!faith.Active ? "道统暂歇" : null)) ChooseProduct(m.Member,m);
            if (Button(new Rect(w-116,y+14,108,36),"召回","门人回到此处团花旁，本趟未结收成作废。",!shrine.Map.IsPlayerHome ? "请在殖民地召回" : null,true))
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation($"召回{m.Member.LabelShort}？"+RecallText,() => {
                    if (!faith.Recall(m,shrine)) Reject("团花附近没有安全的空位，门人仍在外。");
                }));
        }

        private void ChooseProduct(Pawn p,CloudMission m)
        {
            void Targets(List<ThingDef> defs)
            {
                var list = defs.Select(d => new FloatMenuOption(d.LabelCap,() => Orders(p,m,d),d.uiIcon,Color.white)).ToList();
                if (list.Count > 0) Find.WindowStack.Add(new FloatMenu(list));
            }
            Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>{
                new("寻矿  ·  远程矿物扫描仪",() => Targets(CloudHarvest.Minerals)),
                new("耕作  ·  可播种作物",() => Targets(CloudHarvest.Crops))
            }));
        }

        private void Orders(Pawn p,CloudMission m,ThingDef target)
        {
            var options = new List<FloatMenuOption>();
            foreach (CloudDuty duty in Enum.GetValues(typeof(CloudDuty)))
            {
                bool can = faith.Realm >= CloudHarvest.Cost(duty);
                int count = CloudHarvest.Yield(p,target,faith.Realm,faith.HarvestDuty(duty));
                string label = CloudHarvest.Name(duty)+"  ｜  "+faith.DutyDetails(duty)+(can ? $"  ·  {target.label} ×{count}" : "");
                options.Add(new FloatMenuOption(label,can ? () => {
                    string terms = m == null ? $"{p.LabelShort}将携随身行装离山，长期在外立足。每 {faith.TripDays} 天回报一次，非经召归，不会自行返山。" : "更换行动或资源将从今天起重新计算收成。";
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                        $"{p.LabelShort}  ·  {CloudHarvest.Name(duty)}\n\n当前境界下，每趟采得{target.label} ×{count}，基础香火 {CloudHarvest.Incense(faith.Realm,duty)} × 1.20。香火和物资同时回报。\n{faith.DutyDetails(duty)}。\n\n{terms}",() => {
                            if (!(m == null ? faith.Dispatch(p,shrine,target,duty) : faith.Change(m,target,duty)))
                            { Reject("人选或目标已变化，未派出。"); return; }
                            away = true;
                            rosterScroll = Vector2.zero;
                        }));
                } : null));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        internal sealed class Prayers : Window
        {
            private readonly Thing altar;
            protected override float Margin => 0;
            public override Vector2 InitialSize => new(640,425);
            public Prayers(Thing shrine)
            {
                altar = shrine;
                doWindowBackground = false;
                absorbInputAroundWindow = forcePause = true;
            }
            public override void DoWindowContents(Rect r)
            {
                if (!CloudFaith.Shrine(altar) || altar.Map != Find.CurrentMap) { Close(); return; }
                var f = CloudFaith.Instance;
                Page(r);
                Line(new Rect(31,18,142,41),"香火祈愿",Ink,false,true);
                Line(new Rect(169,18,74,37),"施术",Jade,true);
                if (Button(new Rect(253,18,130,37),"山下来信","查看山下祈愿与门人任务。"))
                {
                    if (f.HasRequest)
                    {
                        Close();
                        Find.WindowStack.WindowOfType<CloudStarWindow>()?.Close();
                        Find.WindowStack.WindowOfType<CloudFaithWindow>()?.Close();
                        Find.MainTabsRoot.SetCurrentTab(MainButtonDefOf.Quests);
                        ((MainTabWindow_Quests)MainButtonDefOf.Quests.TabWindow).Select(f.request);
                    }
                    else Messages.Message("暂无山下来信。",MessageTypeDefOf.NeutralEvent,false);
                }
                Line(new Rect(390,18,182,41),f.Active ? $"香火  {f.faith}    每日 +{f.Daily}" : $"香火  {f.faith}    道统暂歇",Jade,true);
                var close = new Rect(r.width-55,21,31,31);
                Disc(close,Mouse.IsOver(close) ? Walnut : Cinnabar);
                Line(close,"×",Cream,true,true);
                if (Widgets.ButtonInvisible(close)) { Close(); return; }
                Rule(new Rect(20,67,r.width-40,1),Umber);
                void Wish(float y,string title,int cost,string text,string block,Action act)
                {
                    var disabled = !f.Active ? "道统暂歇" : f.faith < cost ? "香火不足" : block;
                    Line(new Rect(33,y,410,29),title,Jade);
                    Line(new Rect(33,y+28,414,29),text,Walnut);
                    if (Button(new Rect(465,y+9,142,39),$"祈愿  ·  {cost}",text,disabled)) f.WarnBefore(cost,act);
                }
                Line(new Rect(33,80,556,29),"百川归元  ·  自动",Jade);
                Line(new Rect(33,108,556,29),"灵力低于 10% 时自动消耗 10 点香火，回复灵力上限的 50%。",Walnut);
                string remaining = f.prayerTicks > 0 ? $"    余 {f.prayerTicks/2500f:0.##} 小时" : "";
                Wish(149,"众愿明心"+remaining,f.StudyPrice,$"满灵静坐或抚筝，每小时多得 {CloudFaith.PrayerRate} 修为，共六小时。",
                    f.PrayerBlock, f.Pray);
                Wish(218,"甘霖济伤",f.RainPrice,"本图殖民者与囚犯各愈合至多 12 点伤势，先止血。",
                    f.Wounded(altar).Any() ? null : "本图无人需要疗伤",()=>f.Heal(altar));
                Rule(new Rect(25,294,r.width-50,1),Fade(Umber,.55f));
                Widgets.DrawBoxSolid(new Rect(110,300,502,105),Fade(Cream,.63f));
                Widgets.DrawTextureFitted(new Rect(32,318,70,70),CloudFaith.Sword.Icon,1f);
                Line(new Rect(118,302,498,35),$"升殿  ·  二级 {CloudFaith.HallPrice(1)}  /  三级 {CloudFaith.HallPrice(2)}    万家护法另需 {CloudFaith.GoldCost}  /  {CloudFaith.SpiritCost}",Jade);
                Line(new Rect(118,338,498,30),"结丹需二级殿，化神需三级殿。入定只收所选护法费。",Ink);
                Line(new Rect(118,369,498,30),"闭关时间缩短三分之一。强行出关仍可保留九成修为。",Walnut);
            }
        }

        internal sealed class FaithDetails : Window
        {
            private readonly Ideo culture;
            private Vector2 scroll;
            private float height = 1400;
            public override Vector2 InitialSize => new(Mathf.Min(896,UI.screenWidth-20),Mathf.Min(700,UI.screenHeight-20));
            public FaithDetails(Ideo culture) { this.culture=culture; doCloseX=true; forcePause=true; absorbInputAroundWindow=true; }
            public override void DoWindowContents(Rect r) =>
                IdeoUIUtility.DoIdeoDetails(new Rect(0,24,r.width,r.height-24),culture,ref scroll,ref height,allowLoad:false,allowSave:false);
        }
    }
}
