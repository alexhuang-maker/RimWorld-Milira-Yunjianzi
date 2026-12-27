using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CompJadeSpring
    {
        internal const int ReserveMax=1200;
        internal float reserve;
        internal SpringMeteor fallingStar;
        // Hold room for the full refund until the meteor lands.
        internal int FillLimit=>fallingStar?.Spawned==true ? ReserveMax-JadeCourtyards.StarCost : ReserveMax;
        internal string SpiritReadout=>$"池灵 {reserve:0.#} / {ReserveMax}  ·  "+(fallingStar?.Spawned==true ? JadeCourtyards.StarRite+" · 预留返还容量" : Online?$"每小时积蓄 {YunjianziStrength.PoolPerHour:0.##}":"暂停积蓄");
        private void ExposePoolSpirit()
        {
            Scribe_Values.Look(ref reserve,"yjzPoolSpirit");
            Scribe_References.Look(ref fallingStar,"yjzInboundStar");
            if(Scribe.mode==LoadSaveMode.PostLoadInit)reserve=Mathf.Clamp(reserve,0,ReserveMax);
        }
        internal void GatherSpirit()
        {
            if(!IsGate && Online)reserve=Mathf.Min(FillLimit,reserve+YunjianziStrength.PoolPerHour/10f);
        }
        internal bool CanDraw(int cost)=>!IsGate && Online && cost>0 && reserve>=cost;
        internal string SpiritTip => SpiritReadout + "。\n" +
            (Online ? "点击施术。可息焰润田、拨云布雨、引星落地，亦可洗去死忠、引人入道。" : "聚元池已停转，恢复运转后可施术。") +
            "\n云间子在池畔可用「灵力调度」存取灵力。各池分别储存，停转保留余量。";
        internal void OpenRites() => parent.Map?.GetComponent<JadeCourtyards>().ChooseRite(this);
    }

    // Use the vanilla Aurora def so outdoor mood, skygazing and the existing
    // "already active" check all recognize the pool's aurora.
    public sealed class GameCondition_SpringAurora : GameCondition_Aurora
    {
        public override string Label => "天河流彩";
        public override string Description => base.Description+"\n\n天河流彩映照全图，入夜愈明。剩余 "+Mathf.Max(0,TicksLeft).ToStringTicksToPeriod();

        internal static void Summon(Thing source)
        {
            var sky=new GameCondition_SpringAurora {
                def=GameConditionDefOf.Aurora, startTick=GenTicks.TicksGame, Duration=GenDate.TicksPerDay
            };
            sky.PostMake();
            source.Map.gameConditionManager.RegisterCondition(sky);
        }

        public override void GameConditionTick()
        {
            // Keep vanilla color changes, but undo its automatic early fade in
            // daylight. Only restore time removed during this particular tick.
            int scheduled=Duration;
            base.GameConditionTick();
            if(Duration<scheduled && TicksLeft==TransitionTicks)Duration=scheduled;
        }

        public override void GameConditionDraw(Map map)
        {
            if(map!=SingleMap || map!=Find.CurrentMap || Find.Camera==null ||
                map.GameConditionManager.IsAlwaysDarkOutside || HiddenByOtherCondition(map))return;
            SpringAuroraSky.Draw(Find.Camera,TicksPassed,TicksLeft,GenCelestial.CurCelestialSunGlow(map),CurrentColor);
        }
    }

    public sealed partial class JadeCourtyards
    {
        internal int skyReady;
        internal enum Sky { Rain, Clear, Fog, Aurora }
        private const string HarvestRite="一念秋成", StoneRite="移山辟野";
        static readonly string[] skyNames={"云行雨施 · 降雨","拨云见日 · 放晴","雾锁千山 · 起雾","天河流彩 · 极光 24 小时"};
        internal static int SkyCost(Sky kind)=>kind switch {Sky.Clear=>160,Sky.Fog=>180,Sky.Rain=>240,_=>300};
        static readonly Func<WeatherDecider,WeatherDef,float> Chance=
            AccessTools.MethodDelegate<Func<WeatherDecider,WeatherDef,float>>(AccessTools.Method(typeof(WeatherDecider),"CurrentWeatherCommonality"));
        static readonly AccessTools.FieldRef<WeatherDecider,int> Duration=
            AccessTools.FieldRefAccess<WeatherDecider,int>("curWeatherDuration");

        private string SkyBlock(Sky kind,out WeatherDef weather)
        {
            weather=null;
            if(map.Biome.inVacuum || map.IsPocketMap)return "此地没有可调的天象";
            int wait=skyReady-Find.TickManager.TicksGame;
            if(wait>0)return "还需"+wait.ToStringTicksToPeriod();
            if(map.weatherDecider.ForcedWeather!=null || map.gameConditionManager.BrightnessChanging)return "天象受其他力量影响";
            if(kind==Sky.Aurora)return map.gameConditionManager.ConditionIsActive(GameConditionDefOf.Aurora)?"已有极光":null;
            weather=kind switch { Sky.Clear=>WeatherDefOf.Clear,Sky.Fog=>WeatherDefOf.Fog,_=>DefDatabase<WeatherDef>.GetNamed("Rain") };
            if(map.weatherManager.curWeather==weather)return "已是这种天气";
            if(Chance(map.weatherDecider,weather)<=0)return "当前气候、温度或事件不允许";
            return null;
        }

        internal bool ChangeSky(CompJadeSpring pool,Sky kind)
        {
            int cost=SkyCost(kind);
            if(!pool.CanDraw(cost) || pool.parent.Map!=map || SkyBlock(kind,out var weather)!=null)return false;
            if(kind==Sky.Aurora)
                GameCondition_SpringAurora.Summon(pool.parent);
            else
            {
                map.weatherManager.TransitionTo(weather);
                Duration(map.weatherDecider)=weather.durationRange.RandomInRange;
            }
            skyReady=Find.TickManager.TicksGame+6*GenDate.TicksPerHour;
            pool.reserve-=cost;
            ShowRite(kind switch { Sky.Rain=>SpringArt.Rain,Sky.Fog=>SpringArt.Fog,Sky.Clear=>SpringArt.Sun,_=>SpringArt.Aurora },pool.parent.Position);
            return true;
        }

        internal int Surge(CompJadeSpring pool)
        {
            if(!pool.CanDraw(80) || pool.parent.Map!=map)return 0;
            int total=0;
            foreach(var thing in map.listerThings.ThingsOfDef(ThingDefOf.Fire).ToList())
            {
                if(!FireCell(thing,out var cell) || !pool.Covers(cell))continue;
                PutOut((Fire)thing);
                if(total++<16)Splash(cell,true);
            }
            if(total>0) { pool.reserve-=80;ShowRite(SpringArt.Surge,pool.parent.Position); }
            return total;
        }

        internal void ChooseRite(CompJadeSpring pool)
        {
            if(!pool.Online || pool.parent.Map!=map || map!=Find.CurrentMap)return;
            var opts=new List<FloatMenuOption>();
            void Offer(string label,int price,string reason,Action cast,bool variable=false)
            {
                if(pool.reserve<price)reason=$"差 {Mathf.CeilToInt(price-pool.reserve)} 点";
                opts.Add(new FloatMenuOption(label+"  ·  "+price+(variable?" 起":"")+(reason==null?"":"  ｜  "+reason),reason==null?cast:null));
            }
            Offer("沧浪息焰 · 灭火 8 格",80,
                map.listerThings.ThingsOfDef(ThingDefOf.Fire).Any(f=>FireCell(f,out var c)&&pool.Covers(c))?null:"家园区暂无火情",
                ()=>Surge(pool));
            foreach(Sky s in Enum.GetValues(typeof(Sky)))
                Offer(skyNames[(int)s],SkyCost(s),SkyBlock(s,out _),()=>ChangeSky(pool,s));
            Offer(HarvestRite+" · 催熟作物",58,null,()=>TargetField(pool,true),true);
            Offer(StoneRite+" · 清障 5×5 格",44,null,()=>TargetField(pool,false),true);
            Offer(StarRite+" · 引落陨石",StarCost,StarBlock(),()=>TargetStar(pool));
            SpringBelief.AddRites(pool,opts);
            Find.WindowStack.Add(new FloatMenu(opts));
        }

        // No yields on clearing. Never cut planted crops or remove a roof support.
        private bool Debris(Thing thing)
        {
            if(thing.Faction!=null || !thing.questTags.NullOrEmpty() || !thing.def.destroyable)return false;
            if(thing is Plant wild)
                return !wild.sown && !wild.def.plant.IsTree && wild.def.plant.harvestedThingDef==null &&
                    (!wild.def.selectable || wild.def.plant.wildBiomes?.Count>0);
            if(thing is not Mineable || !thing.def.building.isNaturalRock || thing.def.building.isResourceRock)return false;
            foreach(var c in GenAdj.CellsAdjacent8Way(thing))
                if(c.InBounds(map) && (c.Roofed(map)||c.Fogged(map)))return false;
            return true;
        }

        internal List<Thing> FieldTargets(IntVec3 center,bool grow)
        {
            var result=new List<Thing>();
            if(!center.InBounds(map)||center.Fogged(map))return result;
            var zone=map.zoneManager.ZoneAt(center) as Zone_Growing;
            IEnumerable<IntVec3> cells=grow && zone!=null ? zone.Cells : CellRect.CenteredOn(center,2).ClipInsideMap(map).Cells;
            foreach(var cell in cells)
            {
                if(cell.Fogged(map) || (!grow && (cell.Roofed(map)||cell.GetFirstPawn(map)!=null || map.zoneManager.ZoneAt(cell)!=null)))continue;
                foreach(var t in cell.GetThingList(map))
                {
                    if(grow)
                    {
                        if(t is Plant p && p.sown && !p.Blighted && p.Growth<1f && p.def.plant.harvestedThingDef!=null &&
                            !p.def.plant.IsTree && p.questTags.NullOrEmpty())result.Add(p);
                    }
                    else if(Debris(t))result.Add(t);
                }
            }
            return result;
        }
        internal static int FieldCost(bool grow,List<Thing> list)=>grow ? 50+8*list.Count : 40+list.Sum(t=>t is Mineable?16:4);

        internal bool ApplyField(CompJadeSpring pool,IntVec3 center,bool grow,List<Thing> approved)
        {
            if(!pool.Online || pool.parent.Map!=map || approved.Count==0)return false;
            var targets=FieldTargets(center,grow);
            if(targets.Count==0 || !targets.ToHashSet().SetEquals(approved))return false;
            int cost=FieldCost(grow,targets);
            if(!pool.CanDraw(cost))return false;
            pool.reserve-=cost;
            var cells=targets.Select(t=>t.Position).ToList();
            foreach(var t in targets)
            {
                if(grow)
                {
                    ((Plant)t).Growth=1f;
                    t.DirtyMapMesh(map);
                }
                else t.Destroy(DestroyMode.Vanish);
            }
            ShowRite(grow ? SpringArt.Harvest : SpringArt.Stone,center,cells);
            return true;
        }

        private void TargetField(CompJadeSpring pool,bool grow)
        {
            if(!pool.Online || pool.parent.Map!=map || Find.CurrentMap!=map)return;
            Find.Targeter.BeginTargeting(new TargetingParameters{canTargetLocations=true,canTargetPawns=false,canTargetBuildings=false,canTargetItems=false},
                aim=>{
                    var center=aim.Cell;
                    if(map!=Find.CurrentMap || !pool.Online || pool.parent.Map!=map)return;
                    var targets=FieldTargets(center,grow);
                    int price=FieldCost(grow,targets);
                    if(targets.Count==0 || !pool.CanDraw(price))
                    {
                        Messages.Message(targets.Count==0?(grow?"没有可催熟的已播种作物。":"没有可安全清除的野草或裸岩。"):$"需要 {price} 点池灵，本池有 {pool.reserve:0.#} 点。",pool.parent,MessageTypeDefOf.RejectInput,false);
                        return;
                    }
                    string detail=grow?$"催熟 {targets.Count} 株作物，仍须自行收获。":
                        $"清除 {targets.Count(t=>t is Plant)} 株野草和 {targets.Count(t=>t is Mineable)} 格裸岩，不产出资源。树木、矿脉、种植区、建筑与屋顶支撑均保留。";
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation((grow?HarvestRite:StoneRite)+"\n\n"+detail+$"\n消耗 {price} 点池灵，剩余 {pool.reserve-price:0.#} 点。",()=>{
                        if(Find.CurrentMap!=map || !ApplyField(pool,center,grow,targets))
                            Messages.Message("选区或池灵有变，本次未消耗。",MessageTypeDefOf.RejectInput,false);
                    }));
                },
                aim=>{
                    if(!aim.Cell.InBounds(map))return;
                    var zone=map.zoneManager.ZoneAt(aim.Cell) as Zone_Growing;
                    GenDraw.DrawFieldEdges(grow && zone!=null ? zone.Cells.ToList() : CellRect.CenteredOn(aim.Cell,2).ClipInsideMap(map).Cells.ToList(),
                        grow ? Color.cyan : new Color(1,.55f,.2f));
                },null,null,null,pool.parent.def.uiIcon,true);
        }
    }
}
