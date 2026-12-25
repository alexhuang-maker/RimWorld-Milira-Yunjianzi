using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed partial class JadeCourtyards
    {
        internal const int StarCost=600;
        internal int starReady,starPattern=-1;
        internal static readonly string[] StarOres={
            "MineableSteel","Milira_MineableSunPlateStell","MineableJade","MineableGold","MineableSilver","MineablePlasteel"
        };
        // Preserve the small square, then extend one edge at a time. All 24 layouts are connected.
        static readonly IntVec3[] veinOffsets={
            new(0,0,0),new(1,0,0),new(0,0,1),new(1,0,1),new(-1,0,0),
            new(-1,0,1),new(0,0,-1),new(1,0,-1),new(-1,0,-1)
        };
        internal static List<IntVec3> Vein(IntVec3 center,int pattern)
        {
            var result=new List<IntVec3>(9);
            var facing=new Rot4(pattern/6);
            for(int i=0;i<4+pattern%6;i++)result.Add(center+veinOffsets[i].RotatedBy(facing));
            return result;
        }
        internal static ThingDef StarOre(int roll)
        {
            // One draw per deposit. Keep the two precious metals from dominating the economy.
            int index=roll switch { <30=>0,<50=>1,<65=>2,<70=>3,<85=>4,_=>5 };
            return DefDatabase<ThingDef>.GetNamed(StarOres[index]);
        }
        internal string StarBlock()
        {
            if(map.Biome.inVacuum || map.IsPocketMap)return "需要地表地图";
            int left=starReady-GenTicks.TicksGame;
            return left>0?"还需"+left.ToStringTicksToPeriod():null;
        }
        internal bool SafeVein(List<IntVec3> cells, SpringMeteor incoming=null)
        {
            foreach(IntVec3 c in cells)
            {
                if(!c.InBounds(map) || c.CloseToEdge(map,3) || c.Fogged(map) || c.Roofed(map) ||
                    map.zoneManager.ZoneAt(c)!=null || map.terrainGrid.FoundationAt(c)!=null) return false;
                var terrain=c.GetTerrain(map);
                if(terrain.IsWater || terrain.IsFloor || terrain.layerable || !terrain.affordances.Contains(TerrainAffordanceDefOf.Heavy))return false;
                foreach(var t in c.GetThingList(map))
                {
                    if(t==incoming || t is Mote || t is Filth)continue;
                    if(t is Plant p && !p.sown && !p.def.plant.IsTree && p.def.plant.harvestedThingDef==null &&
                        p.questTags.NullOrEmpty() && p.Faction==null)continue;
                    return false;
                }
            }
            return true;
        }
        private void TargetStar(CompJadeSpring pool)
        {
            if(!pool.CanDraw(StarCost) || pool.parent.Map!=map || map!=Find.CurrentMap || StarBlock()!=null)return;
            if(starPattern<0)starPattern=Rand.Range(0,24);
            int pattern=starPattern;
            Find.Targeter.BeginTargeting(new TargetingParameters{
                canTargetLocations=true,canTargetPawns=false,canTargetBuildings=false,canTargetItems=false
            }, aim=>{
                var at=aim.Cell;
                var cells=Vein(at,pattern);
                if(map!=Find.CurrentMap || !SafeVein(cells))
                {
                    Messages.Message("请选择露天、可承重的天然空地。避开人物、物品、建筑、船体、树木和各类区域。",MessageTypeDefOf.RejectInput,false);
                    return;
                }
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    $"消耗 {StarCost} 点池灵，在标记处引落 {cells.Count} 格同种矿石。落地后需要采矿。\n\n钢铁 30%　日盘钢 20%　翡翠 15%\n黄金 5%　白银 15%　塑钢 15%\n\n同图间隔 3 天。若落区被占用，将取消落矿并退回池灵。",()=>{
                        if(Find.CurrentMap!=map || CallStar(pool,at,pattern)==null)
                            Messages.Message("落点或聚元池状态有变，本次未消耗。",MessageTypeDefOf.RejectInput,false);
                    }));
            },aim=>{
                if(!aim.IsValid || map!=Find.CurrentMap)return;
                var cells=Vein(aim.Cell,pattern);
                bool ok=SafeVein(cells);
                cells.RemoveAll(c=>!c.InBounds(map));
                if(cells.Count>0)GenDraw.DrawFieldEdges(cells,ok?new Color(.95f,.78f,.36f):Color.red);
            },null,null,null,pool.parent.def.uiIcon,true);
        }

        internal SpringMeteor CallStar(CompJadeSpring pool,IntVec3 center,int pattern)
        {
            if(pattern is <0 or >=24 || pattern!=starPattern || !pool.CanDraw(StarCost) ||
                pool.parent.Map!=map || StarBlock()!=null || !SafeVein(Vein(center,pattern)))return null;
            var ore=StarOre(Rand.Range(0,100));
            var star=(SpringMeteor)SkyfallerMaker.MakeSkyfaller(DefDatabase<ThingDef>.GetNamed("YJZ_SpringMeteor"));
            star.rock=ore;
            star.pattern=pattern;
            star.source=pool.parent;
            GenSpawn.Spawn(star,center,map);
            if(!star.Spawned)return null;
            pool.reserve-=StarCost;
            pool.fallingStar=star;
            starReady=GenTicks.TicksGame+3*GenDate.TicksPerDay;
            starPattern=-1;
            ShowRite(SpringArt.Summon,center,Vein(center,pattern));
            return star;
        }
    }

    public sealed class SpringMeteor : Skyfaller
    {
        internal ThingDef rock;
        internal int pattern;
        internal Thing source;
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref rock,"yjzStarOre");
            Scribe_Values.Look(ref pattern,"yjzVeinShape");
            Scribe_References.Look(ref source,"yjzSummoningPool");
        }
        protected override void DrawAt(Vector3 drawLoc,bool flip=false)
        {
            if(ticksToImpact>0)BossVfx.StarTrail(drawLoc,Position.ToVector3Shifted(),ticksToImpact);
            base.DrawAt(drawLoc,flip);
        }
        protected override void Impact()
        {
            if(hasImpacted || !Spawned)return;
            hasImpacted=true;
            var map=Map;
            var site=Position;
            var courts=map.GetComponent<JadeCourtyards>();
            var cells=JadeCourtyards.Vein(site,pattern);
            bool safe=rock?.building?.isResourceRock==true && courts.SafeVein(cells,this);
            var pool=source?.TryGetComp<CompJadeSpring>();
            if(pool?.fallingStar==this)pool.fallingStar=null;
            Destroy();
            if(!safe)
            {
                courts.starReady=0;
                courts.starPattern=pattern;
                bool refundable=pool!=null && !source.Destroyed;
                if(refundable)
                    pool.reserve=Mathf.Min(CompJadeSpring.ReserveMax,pool.reserve+JadeCourtyards.StarCost);
                Messages.Message(refundable ? "落区被占，矿星消散。冷却解除，池灵已退回。" : "落区被占，矿星消散。原池已失，冷却解除。",new TargetInfo(site,map),MessageTypeDefOf.NeutralEvent,false);
                return;
            }
            foreach(var cell in cells)
            {
                GenSpawn.Spawn(rock,cell,map);
                FleckMaker.ThrowDustPuff(cell.ToVector3Shifted(),map,1.3f);
            }
            courts.ShowRite(SpringArt.Star,site,cells);
            Messages.Message($"天外来矿 · {rock.building.mineableThing.label}矿脉 {cells.Count} 格，可标记开采。",new TargetInfo(site,map),MessageTypeDefOf.PositiveEvent,false);
        }
    }
}
