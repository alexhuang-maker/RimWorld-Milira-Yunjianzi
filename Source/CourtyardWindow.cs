using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using static Yunjianzi.BookInk;

namespace Yunjianzi
{
    [StaticConstructorOnStartup]
    internal sealed class CourtyardWindow : Window
    {
        private readonly CompJadeSpring origin;
        private CompJadeSpring selected;
        private Vector2 stationsScroll, itemsScroll;
        private readonly List<Thing> items = new List<Thing>();
        private static readonly Texture2D Stationery = ContentFinder<Texture2D>.Get("Yunjianzi/Garden/CourtyardPaper");
        private static readonly Texture2D StarPath = ContentFinder<Texture2D>.Get("Yunjianzi/Garden/JadeVoyage");
        private static readonly Color Ink = new Color(.215f,.145f,.095f);
        private static readonly Color Walnut = new Color(.36f,.237f,.135f);
        private static readonly Color Umber = new Color(.48f,.26f,.10f);
        private static readonly Color Jade = new Color(.10f,.32f,.255f);
        private static readonly Color Cinnabar = new Color(.65f,.19f,.11f);
        private static readonly Color Cream = new Color(1f,.959f,.843f);
        private static readonly Color Wash = new Color(.78f,.505f,.24f,.17f);
        private static readonly Color Chosen = new Color(.83f,.45f,.19f,.26f);
        protected override float Margin => 0;
        private Vector2 pageScroll;
        private Map Map => origin.parent.Map;

        public CourtyardWindow(CompJadeSpring origin)
        {
            selected = this.origin = origin;
            doCloseX = false;
            doWindowBackground = false;
            absorbInputAroundWindow = true;
            forcePause = true;
        }

        public override Vector2 InitialSize => new Vector2(Mathf.Min(902,UI.screenWidth-16),Mathf.Min(668,UI.screenHeight-16));

        private static void Label(Rect r,string text,Color color,bool centered=false,GameFont font=GameFont.Small)
        {
            var saved = GUI.color; var anchor = Text.Anchor; var size = Text.Font;
            GUI.color = color; Text.Font = font;
            Text.Anchor = centered ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            Widgets.Label(r,text);
            GUI.color = saved; Text.Anchor = anchor; Text.Font = size;
        }

        private static bool Button(Rect r,string text,bool active=false)
        {
            bool over = Mouse.IsOver(r);
            var color = active ? Jade : over ? Cinnabar : Walnut;
            Widgets.DrawBoxSolid(r,active ? Jade : over ? Chosen : Wash);
            Widgets.DrawBoxSolid(new Rect(r.x,r.yMax-2,r.width,2),Fade(color,.48f));
            Label(r,text,active ? Cream : color,true);
            return Widgets.ButtonInvisible(r);
        }

        private bool CanAccess(CompJadeSpring node) => node.parent.Map == Map && node.parent.Faction == Faction.OfPlayer &&
            (node == origin || origin.IsGate && origin.Online && !node.IsGate && node.Service.gate == origin);

        private static bool Available(Building_JadeHerbBasin b)
        {
            var map = b.Map;
            return b.CanAcceptSowNow() && !b.IsForbidden(Faction.OfPlayer) && b.Position.GetPlant(map) == null &&
                !map.reservationManager.IsReserved(b.Position) && !map.reservationManager.IsReserved(b);
        }

        internal int SetEmptyBasins(ThingDef crop)
        {
            if (!origin.parent.Spawned || !CanAccess(selected) || !selected.Online) return 0;
            int count = 0;
            foreach (var t in Map.listerThings.ThingsOfDef(JadeGardenDefs.YJZ_Building_JadeHerbBasin))
            {
                if (t is not Building_JadeHerbBasin b || SpringLink.At(t).Source != selected || !Available(b) ||
                    b.GetPlantDefToGrow() == crop || !PlantUtility.CanSowOnGrower(crop,b)) continue;
                b.SetPlantDefToGrow(crop);
                count++;
            }
            return count;
        }

        private void SelectCrop()
        {
            var options = new List<FloatMenuOption>();
            foreach (var crop in new[] { JadeGardenDefs.YJZ_Plant_MoonOrchid, JadeGardenDefs.YJZ_Plant_Lingzhi, JadeGardenDefs.YJZ_Plant_CloudRice })
            {
                options.Add(new FloatMenuOption($"{crop.LabelCap}   ·   种植 {crop.plant.sowMinSkill}", () =>
                {
                    int changed = SetEmptyBasins(crop);
                    Messages.Message(changed > 0 ? $"已将 {changed} 个空槽改种{crop.label}。" : "没有需要更改的空槽。",
                        MessageTypeDefOf.NeutralEvent,false);
                },crop.uiIcon,Color.white));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void ListItems(ThingDef def)
        {
            if (def == null) return;
            foreach (var t in Map.listerThings.ThingsOfDef(def))
                if (SpringLink.At(t).Source == selected) items.Add(t);
        }

        private void Jump(Thing t)
        {
            Close();
            CameraJumper.TryJumpAndSelect(t);
        }

        private static void BeginList(Rect area, ref Vector2 scroll, Rect content)
        {
            float travel = Mathf.Max(0, content.height - area.height);
            scroll.y = Mathf.Clamp(scroll.y,0,travel);
            var track = new Rect(area.xMax-15,area.y,15,area.height);
            int id = GUIUtility.GetControlID(FocusType.Passive);
            var e = Event.current;
            if (GUIUtility.hotControl == id && (travel == 0 || e.type == EventType.MouseUp))
                GUIUtility.hotControl = 0;
            if (travel > 0)
            {
                float height = Mathf.Max(28,track.height * track.height / content.height);
                if (e.type == EventType.MouseDown && e.button == 0 && Mouse.IsOver(track)) GUIUtility.hotControl = id;
                if (GUIUtility.hotControl == id && (e.type == EventType.MouseDrag || e.type == EventType.MouseDown))
                {
                    scroll.y = travel * Mathf.Clamp01((e.mousePosition.y - track.y - height*.5f)/(track.height - height));
                    e.Use();
                }
                Widgets.DrawBoxSolid(new Rect(track.x+7,track.y,1,track.height),Fade(Umber,.4f));
                var grip = new Rect(track.x+4,track.y+(track.height-height)*scroll.y/travel,7,height);
                Widgets.DrawBoxSolid(grip,Mouse.IsOver(track) || GUIUtility.hotControl == id ? Jade : Fade(Umber,.67f));
            }
            Widgets.BeginScrollView(area,ref scroll,content,false);
        }

        private void Stations(Rect r)
        {
            Rule(new Rect(r.x+5,r.y+37,r.width-10,1),Fade(Walnut,.46f));
            var nodes = Map.GetComponent<JadeCourtyards>().nodes;
            Label(new Rect(r.x+13,r.y+4,r.width-20,34),origin.IsGate ? "各处庭院" : "我的庭院",Umber);
            var area = new Rect(r.x+5,r.y+41,r.width-10,r.height-47);
            int count = 0;
            foreach (var node in nodes) if (CanAccess(node)) count++;
            var list = new Rect(0,0,area.width-16,Mathf.Max(area.height,68*count));
            BeginList(area,ref stationsScroll,list);
            float y=0;
            foreach (var node in nodes)
            {
                if (!CanAccess(node)) continue;
                var row = new Rect(0,y,list.width,64);
                if (selected == node || Mouse.IsOver(row)) Widgets.DrawBoxSolid(row,selected == node ? Chosen : Wash);
                if (selected == node) Widgets.DrawBoxSolid(new Rect(0,y,3,64),Cinnabar);
                Widgets.DrawTextureFitted(new Rect(7,y+9,44,44),node.parent.def.uiIcon,1f);
                Label(new Rect(55,y+4,row.width-55,27),node.parent.LabelShortCap,Ink);
                Label(new Rect(55,y+30,row.width-55,25),$"{(node.Online ? CompJadeSpring.Caption(node.Focus) : "停转")}  ·  {node.parent.Position.x}, {node.parent.Position.z}",node.Online ? Jade : Cinnabar);
                if (Widgets.ButtonInvisible(row)) { selected=node;itemsScroll=Vector2.zero; }
                y+=68;
            }
            Widgets.EndScrollView();
        }

        private void ItemRow(Thing t,Rect row)
        {
            var link = SpringLink.At(t);
            string state; Color color=Jade; var icon=t.def.uiIcon;
            if (t is Building_JadeHerbBasin b)
            {
                var crop=b.Position.GetPlant(Map);
                var seed=crop?.def ?? b.GetPlantDefToGrow();
                icon=seed.uiIcon;
                if (!b.CanAcceptSowNow()) { state=seed.LabelCap+"  ·  断电"; color=Cinnabar; }
                else
                {
                    string stage=crop == null ? "待播种" : crop.HarvestableNow ? "可收获" : crop.Growth.ToStringPercent();
                    if (b.IsForbidden(Faction.OfPlayer)) stage="禁用";
                    if (crop?.Blighted == true) { stage = link.pool != null ? "正在除疫" : "染疫"; color = Cinnabar; }
                    state=$"{seed.LabelCap}  ·  {stage}  ·  +{(b.Rate-1).ToStringPercent()}";
                }
            }
            else if (t is Pawn unit)
            {
                bool ready=JadeCourtyards.CanMend(unit,unit.TryGetComp<CompYunjianziShenji>(),Find.TickManager.TicksGame);
                state=link.gate==null ? "待接通问道仪" : ready ? "养护中  ·  每十秒修复 0.5 点" : "暂缓养护";
                color=ready && link.gate!=null ? Jade : Cinnabar;
                icon=YunjianziAbilityTextures.SummonShenji;
            }
            else if (t is Building_AlchemyFurnace furnace)
            {
                string bill = furnace.ActiveBill == null ? "空闲" : furnace.ActiveBill.suspended ? "已暂停" :
                    furnace.ActiveBill.State == FormingState.Forming ?
                    $"{furnace.ActiveBill.recipe.ProducedThingDef.label}  余{furnace.TimeLeft/(float)GenDate.TicksPerHour:0.#}时" : "备料中";
                state=$"{bill}  ·  炼丹 +{link.FurnacePercent}%";
            }
            else if (t is Building_MusicalInstrument z)
                state=z.IsBeingPlayed ? "正在传递筝声" : "待抚筝";
            else
            {
                var seat=t.TryGetComp<CompYunjianziMeditationSeat>();
                state=$"修行 ×{seat.TotalRecoveryFactor:0.##}  ·  云间之影 {seat.LinkedBannerCount} 面";
            }
            if (Mouse.IsOver(row)) Widgets.DrawBoxSolid(row,Chosen);
            else Rule(new Rect(2,row.yMax,row.width-4,1),Fade(Umber,.22f));
            if (icon!=null) Widgets.DrawTextureFitted(new Rect(3,row.y+2,34,34),icon,1);
            Label(new Rect(46,row.y,135,38),t.def.LabelCap,Ink);
            Label(new Rect(182,row.y,row.width-236,38),state,color);
            Label(new Rect(row.xMax-50,row.y,48,38),"定位",Walnut,true);
            if (Widgets.ButtonInvisible(row)) Jump(t);
        }

        private static string Remaining(int ticks) =>
            ticks < GenDate.TicksPerHour / 10 ? "不足 0.1 小时" : $"{ticks / (float)GenDate.TicksPerHour:0.#} 小时";

        private void CareBar(float x,float w)
        {
            var courts=Map.GetComponent<JadeCourtyards>();
            int fires=courts.FireCount(selected.IsGate ? null : selected);
            if (selected.IsGate)
            {
                if (!selected.Online) return;
                string rain=courts.RainWait>0 ? "甘霖还需 "+Remaining(courts.RainWait) :
                    fires>0 ? $"甘霖可用  ·  {fires} 处火情" : "各院暂无火情";
                string duty=JadeVoyage.Aboard(selected) ? JadeVoyage.Bonus : "神机脱战十秒后，问道仪会为它疗伤";
                var status=new Rect(x,252,w,36);
                Label(status,duty+"    ·    "+rain+"    ·    全图护院",fires>0 ? Cinnabar : Jade);
                TooltipHandler.TipRegion(status,selected.WardDetails());
                return;
            }
            var wash=new Rect(x,254,128,32);
            var jets=new Rect(x+139,254,145,32);
            if (Button(wash,selected.clean ? "净庭  ·  开" : "净庭  ·  关",selected.clean)) selected.clean=!selected.clean;
            if (Button(jets,selected.douse ? "扑小火  ·  开" : "扑小火  ·  关",selected.douse)) selected.douse=!selected.douse;
            TooltipHandler.TipRegion(wash,"每十秒冲去一层家园区污渍。避开墙后、刚落下、已预留或飞剑正在清扫的污渍。");
            TooltipHandler.TipRegion(jets,"每次耗 5 点池灵，最多每两秒扑灭一处家园区内看得见的小火。火势过大时可在问道仪施放甘霖。");
            var care = new Rect(x+299,252,w-299,36);
            Label(care,fires>0 ? $"本院火情 {fires} 处" : selected.Online ? "清泉抚伤  ·  疼痛 −35%    护苗除疫" : "清泉暂歇",fires>0 ? Cinnabar : Jade);
            TooltipHandler.TipRegion(care,"八格内看得见的己方生灵可减轻疼痛。每十秒为播种的作物消退十个百分点的枯萎病。两项均可由聚元池独立维持。");
        }

        public override void DoWindowContents(Rect r)
        {
            if (Map == null || Map != Find.CurrentMap || !CanAccess(origin)) { Close(); return; }
            if (!CanAccess(selected)) selected=origin;
            if (r.width >= 850 && r.height >= 600) { DrawPage(r); return; }
            var canvas=new Rect(0,0,Mathf.Max(850,r.width-18),Mathf.Max(600,r.height-18));
            Widgets.BeginScrollView(r,ref pageScroll,canvas);
            try { DrawPage(canvas); }
            finally { Widgets.EndScrollView(); }
        }

        private void DrawPage(Rect r)
        {
            Widgets.DrawBoxSolid(r,Walnut);
            GUI.DrawTexture(r.ContractedBy(4),Stationery);
            var page = r.ContractedBy(9);
            var line = Fade(Umber,.47f);
            Widgets.DrawBoxSolid(new Rect(page.x,page.y,page.width,1),line);
            Widgets.DrawBoxSolid(new Rect(page.x,page.yMax-1,page.width,1),line);
            Widgets.DrawBoxSolid(new Rect(page.x,page.y,1,page.height),line);
            Widgets.DrawBoxSolid(new Rect(page.xMax-1,page.y,1,page.height),line);
            var close = new Rect(r.width-51,19,30,30);
            Disc(close,Mouse.IsOver(close) ? Walnut : Cinnabar);
            Label(close,"×",Cream,true,GameFont.Medium);
            if (Widgets.ButtonInvisible(close)) { Close(); return; }

            Label(new Rect(28,11,180,49),"洞府总览",Ink,false,GameFont.Medium);
            int connected=0, solo=0;
            var courts=Map.GetComponent<JadeCourtyards>();
            courts.RefreshRoutes();
            foreach (var node in courts.nodes)
                if (!node.IsGate && node.live)
                {
                    if (node.upstream != null) connected++;
                    else solo++;
                }
            string summary=origin.IsGate ? $"相连的聚元池  {connected} 座     ·     独立庭院  {solo} 处" :
                "池水照拂八格，隔墙可借别院的聚元池传灵。";
            Widgets.DrawTextureFitted(new Rect(122,11,116,50),StarPath,1f);
            var tank=selected.parent.TryGetComp<CompPoolTank>();
            var ship=tank?.CanBeActive==true ? tank.engine : JadeVoyage.Ship(origin.Service.gate);
            if (ship == null) Label(new Rect(246,15,r.width-470,42),summary,Walnut);
            else
            {
                var flight = new Rect(241,12,r.width-460,47);
                int left = ship.cooldownCompleteTick-GenTicks.TicksGame;
                string cooldown = left>0 ? "引擎冷却 "+Remaining(left) : "引擎冷却完毕";
                string name = ship.RenamableLabel.Truncate(108);
                Label(flight,$"{name}    ·    标准航程 {ship.MaxLaunchDistance}    ·    {cooldown}",Mouse.IsOver(flight) ? Cinnabar : Jade);
                string fuel=$"全船化合燃料  {ship.TotalFuel:0.#} / {ship.MaxFuel:0.#}";
                if (tank?.CanBeActive==true)
                {
                    var local=selected.parent.GetComp<CompRefuelable>();
                    fuel+=$"    本池  {local.Fuel:0.#} / {local.Props.fuelCapacity:0.#}";
                }
                TooltipHandler.TipRegion(flight,fuel+(JadeVoyage.Boosted(ship) ? "\n"+JadeVoyage.Bonus : "")+
                    "\n实际航程还受燃料和星层影响。点击定位引擎。");
                if (Widgets.ButtonInvisible(flight)) Jump(ship);
            }
            var story=GameComponent_YunjianziPursuit.Instance;
            if (story?.enabled==true)
            {
                var display=new Rect(r.width-208,19,148,30);
                if (Button(display,"陈列 · "+story.DisplayName,story.display>=0)) story.DisplayMenu(selected);
                TooltipHandler.TipRegion(display,story.DisplayTip);
            }
            Rule(new Rect(17,62,r.width-34,2),Fade(Umber,.7f));
            Stations(new Rect(18,71,210,r.height*.54f-74));
            Widgets.DrawBoxSolid(new Rect(231,78,1,r.height-122),Fade(Umber,.27f));
            float x=251,w=r.width-x-28;
            var link=selected.Service;
            string state=selected.Status;
            if(!selected.IsGate)
            {
                var spirit = new Rect(x+w-265,71,171,30);
                if (Button(spirit,$"池灵 {Mathf.FloorToInt(selected.reserve)} / {CompJadeSpring.ReserveMax}  施术",selected.Online) && selected.Online)
                {
                    Close();
                    selected.OpenRites();
                }
                TooltipHandler.TipRegion(spirit,selected.SpiritTip);
            }
            Label(new Rect(x,70,w-(selected.IsGate ? 90 : 269),34),$"{selected.parent.LabelShortCap}    ·    {state}",selected.Online ? Jade : Cinnabar);
            if (Button(new Rect(x+w-86,71,86,30),"定位")) Jump(selected.parent);
            for (int i=0;i<3;i++)
            {
                var mode=(SpringFocus)(i+1);
                if (Button(new Rect(x+w*i/3,111,w/3-6,36),CompJadeSpring.Caption(mode),selected.Focus==mode))
                    selected.Choose(mode);
            }
            string details=selected.Focus==SpringFocus.Garden ? "照料药圃，灵药生长额外加快 30%，炼丹加快 20%。" :
                selected.Focus==SpringFocus.Practice ? "静心清修，打坐效率额外提高 50%，突破加快 25%。" :
                "安心休养，睡眠每小时多恢复 2% 休息，听筝每小时恢复 5% 娱乐。";
            Label(new Rect(x,153,w,30),details,Umber);
            if (selected.Online)
            {
                Label(new Rect(x,182,w,30),$"本院合计    生长 +{link.Growth.ToStringPercent()}    炼丹 +{link.FurnacePercent}%    修行 +{(link.PracticeSpeed*2).ToStringPercent()}    突破 +{link.PracticeSpeed.ToStringPercent()}",Ink);
                Label(new Rect(x,211,w,29),$"卧床每小时多恢复 {link.RestPerHour}% 休息。院中有人抚筝，醒着的家人也能听见。",Walnut);
            }
            else Label(new Rect(x,182,w,56),"可预设侧重。恢复运转后，附近器物将自动接入。",Walnut);
            CareBar(x,w);
            Rule(new Rect(x,296,w,1),Fade(Umber,.53f));
            items.Clear();
            if (selected.Online)
            {
                ListItems(JadeGardenDefs.YJZ_AlchemyFurnace);
                foreach (var p in Map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer))
                    if (p.RaceProps.IsMechanoid && p.TryGetComp<CompYunjianziShenji>()!=null &&
                        SpringLink.At(p).Source==selected && JadeCourtyards.Repairable(p)!=null) items.Add(p);
                ListItems(YunjianziOptionalBuildingDefs.WhiteJadePlatform);
                ListItems(YunjianziOptionalBuildingDefs.MeditationCushion);
                ListItems(YJZGuzhengDefOf.YJZ_Building_Guzheng);
                ListItems(JadeGardenDefs.YJZ_Building_JadeHerbBasin);
            }
            int empty=0,ready=0,offline=0;
            foreach (var t in items)
                if (t is Building_JadeHerbBasin b)
                {
                    if (Available(b)) empty++;
                    if (b.Position.GetPlant(Map)?.HarvestableNow==true) ready++;
                    if (!b.CanAcceptSowNow()) offline++;
                }
            Label(new Rect(x,305,w-128,35),$"本院器物 {items.Count}    ·    空槽 {empty}    可收获 {ready}    断电 {offline}",Ink);
            if (empty>0 && Button(new Rect(x+w-124,305,124,33),"空槽改种")) SelectCrop();
            var area=new Rect(x,350,w,Mathf.Max(36,r.height-422));
            Widgets.DrawBoxSolid(area,Fade(Cream,.45f));
            var list=new Rect(0,0,w-17,Mathf.Max(area.height,items.Count*40));
            BeginList(area,ref itemsScroll,list);
            if (items.Count==0) Label(new Rect(0,10,list.width,36),"本院尚无接入的器物",Walnut,true);
            for (int i=0;i<items.Count;i++)
                if (40*i+40>=itemsScroll.y && 40*i<=itemsScroll.y+area.height)
                    ItemRow(items[i],new Rect(0,40*i,list.width,39));
            Widgets.EndScrollView();
            Label(new Rect(x+35,r.height-66,w-35,40),selected.IsGate
                ? "问道仪全图护院。日常照拂十六格，聚元池每段传灵最远二十四格。"
                : "池水照拂八格，墙壁会挡住泉气。多池重叠时，听从最近的一座。",Walnut);
        }
    }
}
