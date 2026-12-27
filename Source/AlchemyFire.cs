using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    public sealed partial class Building_AlchemyFurnace
    {
        internal const int FireCapacity = GenDate.TicksPerDay;
        internal int fireTicks;
        private int springProgress;
        internal bool stoke = true;
        internal bool autoFeed=true;
        internal bool takeForbiddenEnemies;
        private ThingFilter fuelFilter;
        internal ThingFilter FuelFilter
        {
            get
            {
                if (fuelFilter == null)
                {
                    fuelFilter=new ThingFilter();
                    fuelFilter.CopyAllowancesFrom(def.building.defaultStorageSettings.filter);
                }
                return fuelFilter;
            }
        }
        private Corpse offering;
        internal Corpse Offering => offering is { Destroyed:false } ? offering : null;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref fireTicks,"yjzFireTicks");
            Scribe_Values.Look(ref springProgress,"yjzSpringProgress");
            Scribe_Values.Look(ref stoke,"yjzStoke",true);
            ExposeFeedOptions();
            if (Scribe.mode==LoadSaveMode.Saving && Offering==null) Cancel();
            Scribe_References.Look(ref offering,"yjzFireOffering");
        }

        internal void ExposeFeedOptions()
        {
            Scribe_Deep.Look(ref fuelFilter,"yjzFuelFilter");
            // Old saves omitted false. Enable untouched furnaces but keep a configured
            // filter's previous opt-out. Persist both new choices explicitly.
            Scribe_Values.Look(ref autoFeed,"yjzAutoFeed",fuelFilter==null,forceSave:true);
            Scribe_Values.Look(ref takeForbiddenEnemies,"yjzTakeForbiddenEnemies");
        }

        private bool Accelerating => stoke && fireTicks > 0 && ActiveBill?.State == FormingState.Forming &&
            !ActiveBill.suspended && CanWork();

        protected override void Tick()
        {
            // The autonomous worktable still owns completion, ejection and bill repeats.
            base.Tick();
            if (offering!=null && (offering.Destroyed || this.IsHashIntervalTick(120) &&
                (offering.MapHeld!=Map || Fuel(offering)==0 || offering.Spawned && offering.IsForbidden(Faction.OfPlayer)))) Cancel();
            var bill = ActiveBill;
            if (bill?.State != FormingState.Forming || bill.suspended || !CanWork()) return;
            if (stoke && fireTicks > 0)
            {
                fireTicks--;
                bill.BillTick();
                if (ActiveBill != bill || bill.State != FormingState.Forming) return;
            }
            springProgress += SpringLink.At(this).FurnacePercent;
            if (springProgress >= 100)
            {
                springProgress -= 100;
                bill.BillTick();
            }
        }

        internal int EstimatedTicks(int remaining)
        {
            int rate=100+SpringLink.At(this).FurnacePercent;
            int work=remaining*100;
            int hot=stoke ? fireTicks : 0;
            return work<=hot*(rate+100) ? (work+rate+99)/(rate+100) : (work-hot*100+rate-1)/rate;
        }

        internal int TimeLeft
        {
            get
            {
                int remaining = Mathf.CeilToInt(ActiveBill?.formingTicks ?? 0f);
                if (remaining <= 0) return 0;
                int rate = 100 + SpringLink.At(this).FurnacePercent;
                int work = remaining * 100 - springProgress;
                int hot = Accelerating ? fireTicks : 0;
                if (work <= hot * (rate + 100)) return (work + rate + 99) / (rate + 100);
                return (work - hot * 100 + rate - 1) / rate;
            }
        }

        public override string GetInspectString()
        {
            string info=base.GetInspectString();
            int assist = SpringLink.At(this).FurnacePercent;
            if (Accelerating || assist > 0 && ActiveBill?.State == FormingState.Forming && !ActiveBill.suspended)
                info=info.Replace(((int)ActiveBill.formingTicks).ToStringTicksToPeriod(),TimeLeft.ToStringTicksToPeriod());
            string status = !stoke ? "封火" : Accelerating ? "双倍炼制" : fireTicks>0 ? "待用" : "常火";
            info+=$"\n丹火 {fireTicks/(float)GenDate.TicksPerHour:0.##} / 24 小时  ·  {status}";
            if (assist > 0) info+=$"\n{SpringLink.At(this).Name}  ·  炼丹另加 {assist}%";
            info+="\n"+FeedStatus();
            return info.TrimStart();
        }

        internal static int Fuel(Corpse body) => FuelValue(body,out _);

        // The target picker and automatic status must explain the same limits
        // as the job. Check decay before the forbidden flag on a dry skeleton.
        private const string DryRemains = "已干枯成白骨，无法添火";
        private static int FuelValue(Corpse body,out string reason)
        {
            reason="这具遗体已不可用";
            if (body == null || body.Destroyed || body.Bugged) return 0;
            var p=body.InnerPawn;
            if (p==null || !p.Dead) return 0;
            if (p.Faction==Faction.OfPlayer) { reason="己方遗体不能添火"; return 0; }
            if (p.RaceProps.IsMechanoid || !p.RaceProps.IsFlesh) { reason="只能用血肉尸体添火"; return 0; }
            if (!body.questTags.NullOrEmpty() || !p.questTags.NullOrEmpty() || p.IsQuestLodger())
                { reason="任务相关遗体不能添火"; return 0; }
            var rot=body.GetRotStage();
            if (rot==RotStage.Dessicated) { reason=DryRemains; return 0; }
            float intact=p.health.hediffSet.GetCoverageOfNotMissingNaturalParts(p.RaceProps.body.corePart);
            float hours=3f*p.BodySize*intact*(rot==RotStage.Rotting ? .5f : 1f);
            int ticks=Mathf.Clamp(Mathf.RoundToInt(hours*GenDate.TicksPerHour),0,FireCapacity);
            reason=ticks>0 ? null : "剩余血肉不足，无法添火";
            return ticks;
        }

        internal string ManualFuelProblem(Corpse body)
        {
            if (!Spawned || Faction!=Faction.OfPlayer) return "丹炉不可用";
            if (fireTicks>=FireCapacity) return "炉中丹火已满";
            if (body==null || !body.Spawned || body.Map!=Map || body.Position.Fogged(Map)) return "请选择同地图上可见的尸体";
            if (body.IsBurning()) return "这具尸体正在燃烧";
            if (FuelValue(body,out var reason)==0) return reason;
            return body.IsForbidden(Faction.OfPlayer) ? "请先解除这具尸体的禁用标记" : null;
        }

        internal bool CanAdd(Corpse body) => ManualFuelProblem(body)==null;

        internal bool Queue(Corpse body)
        {
            if (Offering!=null || !CanAdd(body) || Map.reservationManager.IsReserved(body)) return false;
            offering=body;
            return true;
        }
        internal void Cancel() => offering=null;

        // A work scan is read-only. Only an explicit player order can create an Offering.
        internal bool NeedsFuel => Spawned && Faction==Faction.OfPlayer && fireTicks<FireCapacity &&
            !this.IsBurning() && Map.designationManager.DesignationOn(this,DesignationDefOf.Deconstruct)==null &&
            (Offering!=null || (autoFeed && stoke));

        internal bool Accepts(Corpse body,bool automatic)
        {
            if (!NeedsFuel || body==null || body.Destroyed) return false;
            if (!automatic) return Offering==body;
            if (Offering!=null || !IsAutoFuel(body) ||
                (body.IsForbidden(Faction.OfPlayer) && !MayCollectMarked(body))) return false;
            // Never sacrifice an extra corpse just to top up the last few minutes.
            int value=Fuel(body);
            return value>0 && value<=FireCapacity-fireTicks;
        }

        internal bool FinishFeed(Pawn carrier,Corpse body,bool automatic)
        {
            // A busy hearth may have no free adjacent tile. Strip at the carrier's held
            // position and consume from the carry tracker, without a temporary floor drop.
            if (!Accepts(body,automatic) || !carrier.Spawned || carrier.Map!=Map ||
                carrier.Position!=InteractionCell || carrier.carryTracker.CarriedThing!=body ||
                (body.IsForbidden(Faction.OfPlayer) && !(automatic && MayCollectMarked(body)))) return false;
            var p=body.InnerPawn;
            int added=Mathf.Min(FireCapacity-fireTicks,Fuel(body));
            if (added<=0) return false;
            // Corpse destruction also destroys equipment, apparel and inventory.
            body.Strip(false);
            if (p.apparel?.WornApparel.Count>0 || p.inventory?.innerContainer.Count>0 ||
                p.equipment?.AllEquipmentListForReading.Count>0)
            {
                Cancel();
                if (automatic) autoFeed=false;
                Messages.Message(automatic ? "遗物未能全部卸下，已暂停自动添火。" : "遗物未能全部卸下，已取消添火。",this,MessageTypeDefOf.RejectInput,false);
                return false;
            }
            Cancel();
            body.Destroy();
            fireTicks+=added;
            FleckMaker.Static(Position,Map,FleckDefOf.PsycastAreaEffect,.55f);
            return true;
        }

        private void ChooseFuel(LocalTargetInfo target)
        {
            var body=target.Thing as Corpse;
            var problem=ManualFuelProblem(body);
            if (problem==null && Offering!=null) problem="已有指定尸体，请先取消指定";
            if (problem==null && Map.reservationManager.IsReserved(body)) problem="这具尸体正被占用";
            if (problem!=null)
            {
                Messages.Message(problem+"。",body?.Spawned==true ? (Thing)body : this,MessageTypeDefOf.RejectInput,false);
                return;
            }
            int value=Fuel(body), received=Mathf.Min(FireCapacity-fireTicks,value);
            string excess=value>received ? "炉中余量有限，多出的丹火将散失。" : "";
            string message=$"将「{body.LabelShortCap}」交给搬运者，送到炉前化作 {received.ToStringTicksToPeriod()} 丹火。\n\n随身物品卸在炉边，尸体将被销毁，无法再用来复活。{excess}";
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(message,()=>{
                if(!Queue(body))Messages.Message("炉火或目标已变，请重新指定。",MessageTypeDefOf.RejectInput,false);
            },destructive:true,title:"化尸添火"));
        }

        internal void PickOne()
        {
            if (Offering!=null) { Cancel(); return; }
            if (fireTicks>=FireCapacity) return;
            Find.Targeter.BeginTargeting(new TargetingParameters {
                canTargetCorpses=true,onlyTargetCorpses=true,canTargetAnimals=true,canTargetHumans=true,
                canTargetSubhumans=true,canTargetMechs=false,validator=t=>t.Thing is Corpse
            },ChooseFuel);
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (var g in base.GetGizmos()) yield return g;
            if (!Spawned || Faction!=Faction.OfPlayer) yield break;
            yield return new Command_Toggle{
                defaultLabel="化尸添火",icon=YunjianziUtilityTextures.AutoFuel,
                defaultDesc="自动就近收取符合「添火」页筛选的尸体，空炉也会备火。炼制中余火不足六小时，搬运者优先补火。\n\n默认收取敌方人形、虫族与实体。每单位体型可蓄三小时，按完整度折算。腐烂减半，白骨无法添火。遗物卸在炉边，化火后无法复活。",
                isActive=()=>autoFeed,toggleAction=()=>autoFeed=!autoFeed
            };
            if (Offering!=null)
                yield return new Command_Action{
                    defaultLabel="取消指定",defaultDesc="取消指定「"+Offering.LabelShortCap+"」。自动添火开关不变。",
                    icon=TexCommand.ClearPrioritizedWork,action=Cancel
                };
            var send=new Command_Action{
                defaultLabel="立即添火",icon=YunjianziUtilityTextures.HaulFuel,
                defaultDesc="直接派一名可搬运的殖民者或工作中的机械体送一具尸体。优先空闲人手，再考虑可中断的日常工作。无需另选搬运者或尸体。",
                action=()=>DispatchNow()
            };
            if (!NeedsFuel || Carrier!=null) send.Disable(FeedStatus());
            yield return send;
            yield return new Command_Toggle{
                defaultLabel="催动丹火",icon=YunjianziUtilityTextures.BoostFire,
                defaultDesc="有丹火时，温养一小时可抵两小时。封火会暂停自动搬运，停单或空炉时保留余火。",
                isActive=()=>stoke,toggleAction=()=>stoke=!stoke
            };
        }
    }

    public sealed class ITab_AlchemyFuel : ITab
    {
        private readonly ThingFilterUI.UIState filterState=new ThingFilterUI.UIState();
        public ITab_AlchemyFuel()
        {
            size=new Vector2(378f,506f);
            labelKey="YJZ_FireTab";
        }
        public override bool IsVisible => SelThing is Building_AlchemyFurnace stove && stove.Faction==Faction.OfPlayer;
        protected override void UpdateSize() => size.y=Mathf.Min(506f,PaneTopY-34f);
        protected override void FillTab()
        {
            var stove=(Building_AlchemyFurnace)SelThing;
            float w=size.x-24;
            // Leave room for the inspect tab's close button and the native filter below.
            Widgets.DrawBoxSolid(new Rect(6,5,w-20,66),BookInk.Walnut);
            var saved=GUI.color;
            GUI.color=BookInk.Cream;
            Widgets.CheckboxLabeled(new Rect(12,9,w-32,27),"自动添火",ref stove.autoFeed);
            Widgets.CheckboxLabeled(new Rect(12,40,w-32,27),"也收取已禁用的敌尸",ref stove.takeForbiddenEnemies);
            TooltipHandler.TipRegion(new Rect(12,40,w-32,27),"仅对本炉筛选内的敌对尸体生效。仍遵守工作区域和占用限制，禁用的野生动物不会被取用。");
            BookInk.Strip(new Rect(6,69,w+12,127));
            GUI.color=BookInk.Umber;
            Widgets.Label(new Rect(15,77,w-6,26),stove.FeedStatus().Truncate(w-6));
            GUI.color=BookInk.Ink;
            Widgets.Label(new Rect(15,104,w-6,49),"自动收取敌尸和野生动物。腐烂减半，白骨不可用。非敌对人形遗体需手动指定。");
            GUI.color=saved;
            string action=stove.Offering==null?"手动指定一具…":"取消指定 · "+stove.Offering.LabelShortCap;
            if (BookInk.ActionButton(new Rect(15,156,w-6,30),action.Truncate(w-16),
                    stove.Offering==null ? BookInk.Jade : BookInk.Cinnabar,
                    stove.Offering!=null || stove.fireTicks<Building_AlchemyFurnace.FireCapacity,solid:true))
                stove.PickOne();
            ThingFilterUI.DoThingFilterConfigWindow(new Rect(10,198,size.x-20,size.y-208),filterState,
                stove.FuelFilter,stove.def.building.fixedStorageSettings.filter,
                forceHideHitPointsConfig:true,forceHideQualityConfig:true,map:stove.Map);
        }
    }

    public class WorkGiver_FuelAlchemy : WorkGiver_Scanner
    {
        public override bool ShouldSkip(Pawn pawn,bool forced=false)
        {
            var map=pawn.Map;
            if (map==null || map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse).Count==0) return true;
            foreach (var t in PotentialWorkThingsGlobal(pawn))
                if (t is Building_AlchemyFurnace stove && stove.NeedsFuel &&
                    (forced || stove.Urgent==(this is WorkGiver_PriorityAlchemy)) &&
                    (stove.Offering!=null || stove.HasCandidate())) return false;
            return true;
        }
        public override PathEndMode PathEndMode => PathEndMode.InteractionCell;
        public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn) =>
            pawn.Map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamed("YJZ_AlchemyFurnace"));

        public override Job JobOnThing(Pawn pawn,Thing t,bool forced=false)
        {
            if (t is not Building_AlchemyFurnace stove || !stove.NeedsFuel || stove.IsForbidden(pawn) ||
                (this is WorkGiver_PriorityAlchemy && !stove.Urgent) ||
                !pawn.CanReserveAndReach(t,PathEndMode.InteractionCell,Danger.Some)) return null;
            var body=stove.Offering;
            bool automatic=body==null;
            if (automatic)
            {
                body=GenClosest.ClosestThingReachable(pawn.Position,pawn.Map,ThingRequest.ForGroup(ThingRequestGroup.Corpse),
                    PathEndMode.ClosestTouch,TraverseParms.For(pawn,Danger.Some),
                    validator:x=>x is Corpse corpse && corpse.Spawned && stove.CanFetch(corpse,pawn,true) &&
                        stove.Accepts(corpse,true) &&
                        HaulAIUtility.PawnCanAutomaticallyHaulFast_NewTemp(pawn,corpse,false,checkReachability:false)) as Corpse;
                if (body==null) return null;
            }
            else if (!stove.CanAdd(body) || body.IsForbidden(pawn) ||
                     !pawn.CanReserveAndReach(body,PathEndMode.ClosestTouch,Danger.Some)) return null;
            var job=JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed(automatic?"YJZ_AutoFuelAlchemy":"YJZ_FuelAlchemy"),body,t);
            job.count=1;
            return job;
        }
    }

    public sealed class JobDriver_FuelAlchemy : JobDriver
    {
        private Building_AlchemyFurnace Stove => job.targetB.Thing as Building_AlchemyFurnace;
        public override bool TryMakePreToilReservations(bool errorOnFailed) =>
            pawn.Reserve(job.targetA,job,1,-1,null,errorOnFailed) && pawn.Reserve(job.targetB,job,1,-1,null,errorOnFailed);

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedOrNull(TargetIndex.A);
            this.FailOnDespawnedNullOrForbidden(TargetIndex.B);
            bool automatic=job.def.defName=="YJZ_AutoFuelAlchemy";
            this.FailOn(()=>Stove==null || !Stove.Accepts(job.targetA.Thing as Corpse,automatic));
            yield return Toils_Goto.GotoThing(TargetIndex.A,PathEndMode.ClosestTouch)
                .FailOn(()=>!Stove.CanFetch(job.targetA.Thing as Corpse,pawn,automatic));
            yield return Toils_Haul.StartCarryThing(TargetIndex.A);
            yield return Toils_Goto.GotoThing(TargetIndex.B,PathEndMode.InteractionCell);
            yield return Toils_General.Wait(90,TargetIndex.B).WithProgressBarToilDelay(TargetIndex.B);
            yield return Toils_General.Do(()=>{
                var body=job.targetA.Thing as Corpse;
                if (!Stove.FinishFeed(pawn,body,automatic)) EndJobWith(JobCondition.Incompletable);
            });
        }
    }
}
