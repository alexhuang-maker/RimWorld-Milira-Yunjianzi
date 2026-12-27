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
            Vow(x,CloudFaith.Mercy,"行医济困，广种良田");
            Vow(x+(w+12)/2,CloudFaith.Sword,"执剑御敌，护人归家");
            Rule(new Rect(x,242,w,1),Fade(Umber,.55f));
            Line(new Rect(x,257,w,34),"门规    仁善必须，漠视尸体。禁蓄奴、食人、摘取器官。",Ink);
            Line(new Rect(x,294,w,34),"圣兽    云中灵麟、负霆瑞兽、九天麟主",Walnut);
            Line(new Rect(x,331,w,34),"圣物    济世愿书、照心鉴、归云铃",Walnut);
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
            Line(new Rect(173,19,w-558,37),faith.ideo.name+"   /   "+(faith.Active ? faith.founder.TryGetComp<CompYunjianziCultivation>().RealmLabel : "暂歇"),Umber);
            Line(new Rect(w-401,16,210,42),$"香火  {faith.faith}    每日 +{faith.Daily}",Jade,true);
            TooltipHandler.TipRegion(new Rect(w-401,16,210,42),$"每位未外派的虔信者每日贡献 1 点，虔信的传道者贡献 3 点。外派门人在寄回物资时另计。\n\n本教成为主流文化后，有机会接到寻访圣物的任务。每件寻回并持有的圣物每日另加 2 点（当前 +{faith.RelicIncome}）。");
            if (Button(new Rect(w-200,18,131,38),"香火祈愿","回灵、静修、疗伤与破境护法。"))
                Find.WindowStack.Add(new Prayers(shrine));
            Widgets.DrawTextureFitted(new Rect(26,73,70,70),faith.ideo.Icon,1f);
            Line(new Rect(105,74,w-453,32),"现世神明  ·  "+(faith.founder?.LabelShort ?? "失联")+"    /    传道者  ·  "+(faith.Teacher?.LabelShort ?? "未册立"),Ink);
            var teacher = faith.Teacher;
            string state = !faith.Active ? "道统暂歇，仍可在家园召回门人。" :
                faith.teachReady > CloudFaith.Now ? "距下次讲道  "+(faith.teachReady-CloudFaith.Now).ToStringTicksToPeriod() :
                teacher != null ? "今日可讲道，传道者可代为主持。" : "今日可由云间子讲道一次。";
            Line(new Rect(105,105,w-453,32),state,Walnut);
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
                if (Widgets.ButtonInvisible(rect) && field != away) { away=field; rosterScroll=Vector2.zero; }
            }
            Tab(28,false,$"本地名册  {locals.Count}");
            Tab(188,true,$"在外门人  {faith.missions.Count}");
            Line(new Rect(364,149,w-400,37),away ? "改派将重新计时，召回后本期收成作废。" : "讲道或借池术改信，确信度达到 100% 后可外派。",Umber);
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
                if (away) AwayRow(row,faith.missions[i]); else LocalRow(row,locals[i]);
                Rule(new Rect(5,row.yMax,list.width-10,1),Fade(Umber,.28f));
            }
            Widgets.EndScrollView();
            Line(new Rect(30,r.height-60,w-60,40),away ?
                "紫府每五日寄回物资。金丹每四日，可布道。化神每三日，可探遗迹。外派者只应召而归。" :
                "本教信众满三人后可册立一名传道者。神明与在任者留守。青灵聚元池可为囚犯洗去死忠。",Walnut,true);
        }

        private void LocalRow(Rect r,Pawn p)
        {
            float w = r.width,y = r.y;
            bool own = p.Ideo == faith.ideo;
            string role = p == faith.founder ? "现世神明" : p == faith.Teacher ? "传道者" : faith.Devout(p) ? "虔信" : own ? "入门" : "未入教";
            Line(new Rect(16,y+4,175,30),p.LabelShort,Ink);
            Line(new Rect(16,y+31,175,27),role,own ? Jade : Umber);
            if (Widgets.ButtonInvisible(new Rect(10,y,175,60))) { Close(); CameraJumper.TryJumpAndSelect(p); }
            float bar = w-546;
            Line(new Rect(198,y+5,bar-79,30),p.Ideo?.name ?? "无文化",Walnut);
            Line(new Rect(198+bar-79,y+5,79,30),Mathf.FloorToInt(p.ideo.Certainty*100)+"%",own ? Jade : Umber,true);
            Meter(new Rect(198,y+40,bar,9),p.ideo.Certainty,own ? Jade : Umber);
            if (Button(new Rect(w-326,y+14,96,36),own ? "坚定" : "讲道","每昼夜一次。削弱旧信仰或坚定本教信仰。传道者在场时效果更强。",faith.TeachBlock(p))) faith.Teach(p);
            if (Button(new Rect(w-222,y+14,98,36),"册立","成为唯一的传道者，获得原版道德向导能力。",faith.GuideBlock(p)))
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation($"册立{p.LabelShort}为传道者？原传道者将卸任。",() => faith.Appoint(p)));
            if (Button(new Rect(w-116,y+14,108,36),"外派","选择采集物和行动。外派者不会自行返回。",faith.AwayBlock(p,shrine),true)) ChooseProduct(p,null);
        }

        private void AwayRow(Rect r,CloudMission m)
        {
            float w=r.width,y=r.y;
            Line(new Rect(16,y+3,164,30),m.Member.LabelShort,Ink);
            Line(new Rect(16,y+31,164,27),$"已寄回 {m.trips} 次",Walnut);
            if (m.target != null) Widgets.DrawTextureFitted(new Rect(181,y+10,42,42),m.target.uiIcon,1f);
            Line(new Rect(232,y+4,w-575,30),CloudHarvest.Name(m.duty)+" · "+(m.target?.label ?? "请改派"),Ink);
            int left = m.due-CloudFaith.Now;
            Line(new Rect(232,y+31,w-575,27),!faith.Active ? "暂歇" : left > 0 ? "下次  "+left.ToStringTicksToPeriod() : "等候空投落点",Jade);
            var letter = Find.LetterStack.LettersListForReading.OfType<CloudDispatchLetter>().FirstOrDefault(l => l.envoyId == m.Member.thingIDNumber);
            if (Button(new Rect(w-326,y+14,96,36),"回信","处理门人在外的见闻。",letter == null ? "暂无来信" : null)) letter.OpenLetter();
            if (Button(new Rect(w-222,y+14,98,36),"改派","更改目标或行动时重新计时。",!faith.Active ? "道统暂歇" : null)) ChooseProduct(m.Member,m);
            if (Button(new Rect(w-116,y+14,108,36),"召回","门人回到此处团花旁，未寄出的收成作废。",!shrine.Map.IsPlayerHome ? "请在殖民地召回" : null,true))
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation($"召回{m.Member.LabelShort}？本期尚未寄出的收成将作废。",() => {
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
                int count = CloudHarvest.Yield(p,target,faith.Realm,duty);
                string label = CloudHarvest.Name(duty)+"  ｜  "+CloudHarvest.Details(duty)+(can ? $"  ·  {target.label} ×{count}" : "");
                options.Add(new FloatMenuOption(label,can ? () => {
                    string terms = m == null ? "门人将携原装备离开地图，暂停日常活动。只有在殖民地的云鹤团花召回时才会返回。" : "更换行动或资源将从今天起重新计算收成。";
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                        $"{p.LabelShort}  ·  {CloudHarvest.Name(duty)}\n\n当前境界下，每 {CloudHarvest.Days(faith.Realm)} 天由空投舱送回{target.label} ×{count}。\n{CloudHarvest.Details(duty)}。\n\n{terms}",() => {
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
                Line(new Rect(31,18,215,41),"香火祈愿",Ink,false,true);
                Line(new Rect(219,18,335,41),f.Active ? $"香火  {f.faith}    每日 +{f.Daily}（含圣物 +{f.RelicIncome}）" : $"香火  {f.faith}    道统暂歇",Jade,true);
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
                    if (Button(new Rect(465,y+9,142,39),$"祈愿  ·  {cost}",text,disabled)) act();
                }
                Wish(80,"百川归元",10,"为云间子回复灵力上限的四分之一。",f.CanRestore ? null : "灵力已满",f.Restore);
                string remaining = f.prayerTicks > 0 ? $"    余 {f.prayerTicks/2500f:0.##} 小时" : "";
                Wish(149,"众愿明心"+remaining,CloudFaith.PrayerCost,$"满灵静坐或抚筝，每小时多得 {CloudFaith.PrayerRate} 修为，共六小时。",
                    f.PrayerBlock, f.Pray);
                Wish(218,"甘霖济伤",CloudFaith.RainCost,"本图殖民者与囚犯各愈合至多 12 点伤势，先止血。",
                    f.Wounded(altar).Any() ? null : "本图无人需要疗伤",()=>f.Heal(altar));
                Rule(new Rect(25,294,r.width-50,1),Fade(Umber,.55f));
                Widgets.DrawBoxSolid(new Rect(110,300,502,105),Fade(Cream,.63f));
                Widgets.DrawTextureFitted(new Rect(32,318,70,70),CloudFaith.Sword.Icon,1f);
                Line(new Rect(118,302,498,35),$"万家护法    /    结丹 {CloudFaith.GoldCost} 香火    ·    化神 {CloudFaith.SpiritCost} 香火",Jade);
                Line(new Rect(118,338,498,30),"在白玉修行台选择闭关时启用，入定才扣香火。",Ink);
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
