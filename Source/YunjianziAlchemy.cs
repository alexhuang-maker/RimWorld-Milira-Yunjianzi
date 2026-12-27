using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    public sealed class FilterNonVegetarianMeal : SpecialThingFilterWorker
    {
        public override bool Matches(Thing t) => FoodUtility.GetFoodKind(t) != FoodKind.NonMeat;
    }

    public sealed class PlaceWorker_AlchemyFurnace : PlaceWorker
    {
        private static bool Unlocked => Current.Game?.GetComponent<YunjianziArtifactKnowledge>()?.Contains(YunjianziSkills.Alchemy) == true;
        public override bool IsBuildDesignatorVisible(BuildableDef def) => Unlocked;

        public override AcceptanceReport AllowsPlacing(BuildableDef def, IntVec3 loc, Rot4 rot, Map map,
            Thing thingToIgnore = null, Thing thing = null)
        {
            if (!Unlocked) return "须待云间子筑基，方悟炉法。";
            foreach (var colony in Find.Maps)
                foreach (var kind in new[] { (ThingDef)def, def.blueprintDef, def.frameDef })
                    if (kind != null && colony.listerThings.ThingsOfDef(kind).Any(t => t != thingToIgnore && t != thing && t.Faction == Faction.OfPlayer))
                        return "已有丹炉或待建的炉址。天下炉火，只系一处。";
            return true;
        }
    }

    public sealed partial class Building_AlchemyFurnace : Building_WorkTableAutonomous
    {
        public override void Notify_FormingCompleted()
        {
            var bill = ActiveBill;
            var pill = ThingMaker.MakeThing(bill.recipe.ProducedThingDef);
            var ingredients = innerContainer.ToList();
            innerContainer.ClearAndDestroyContents();
            if (!GenPlace.TryPlaceThing(pill, InteractionCell, Map, ThingPlaceMode.Near))
                GenSpawn.Spawn(pill, Position, Map);
            bill.Notify_IterationCompleted(null, ingredients);
        }
    }

    public sealed class AlchemyPillEffect : CompUseEffect
    {
        internal const string Lingqi="YJZ_LingqiPill", Daoyuan="YJZ_DaoyuanPill",
            Guiyuan="YJZ_GuiyuanPill", Xumai="YJZ_XumaiPill",
            Ningshen="YJZ_NingshenPill", Zuowang="YJZ_ZuowangPill";

        internal static bool HasTreatableInjury(Pawn pawn) =>
            pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Any(h => h.Severity > 0 && !h.IsPermanent());

        public override AcceptanceReport CanBeUsedBy(Pawn pawn)
        {
            var c = pawn?.TryGetComp<CompYunjianziCultivation>();
            if (c?.IsYunjianzi != true || !c.HasOpenedBoundScroll) return "须由承续手记的云间子服用。";
            switch (parent.def.defName)
            {
                case Daoyuan:
                    if (!c.HasDaoChoice) return "尚未择途。";
                    break;
                case Guiyuan:
                    if (c.Energy >= c.EnergyMax - .001f) return "灵力已满。";
                    break;
                case Xumai:
                    if (!HasTreatableInjury(pawn))
                        return "没有可疗愈的普通伤势。";
                    break;
                case Ningshen:
                    var robe=c.WornRobe;
                    if (robe == null || !robe.CanUse(pawn)) return "须穿着自己的云间道袍。";
                    if (!robe.CanAddFocus && !robe.CanAddWash) return "洗纹已满，凝神也不足以再存一次重抽。";
                    break;
                case Zuowang:
                    if (c.zuowangTicks > 0) return "坐忘丹药力尚存。" + c.ZuowangTip;
                    goto case Lingqi;
                case Lingqi:
                    if (c.EnergyMax >= c.RealmEnergyCap - .001f) return "本境修为已圆满。";
                    break;
                default: return false;
            }
            return true;
        }

        public override TaggedString ConfirmMessage(Pawn p)
        {
            var c=p.TryGetComp<CompYunjianziCultivation>();
            if (parent.def.defName == Daoyuan)
                return $"服下道源丹，将洗去{c.ChosenDaoNames}及其已悟节点。对应法宝将自动卸下，暂时无法炼制和佩戴。专属词条退回参悟次数，可免费重选。境界、修为、主线、丹器与研究保留，当前灵力回满。可愿重问道途？";
            if (parent.def.defName == Ningshen && c?.WornRobe is CompCloudWardrobe robe)
            {
                if (!robe.CanAddFocus) return "凝神余量不足以再存一次重抽。这枚丹药只能增加一次洗纹，仍要服下吗？";
                if (!robe.CanAddWash) return "洗纹已存满三次。这枚丹药只能增加一次普通重抽，仍要服下吗？";
            }
            return (TaggedString)null;
        }

        public override void DoEffect(Pawn usedBy)
        {
            // Recheck after the use job's 90 ticks. A recovered pawn keeps the pill.
            if (parent.Destroyed || !CanBeUsedBy(usedBy)) return;
            var c=usedBy.TryGetComp<CompYunjianziCultivation>();
            switch (parent.def.defName)
            {
                case Daoyuan: c.ClearDaoChoices(); c.Energy=c.EnergyMax; break;
                case Lingqi:
                    float gain=c.PillGain;
                    if (!c.AddCultivation(gain,true)) return;
                    break;
                case Guiyuan: c.Energy+=.4f*c.EnergyMax; break;
                case Xumai: HolyLight.Restore(usedBy,12f); break;
                case Ningshen:
                    var robe=c.WornRobe;
                    if (robe.CanAddFocus) robe.focus+=CompCloudWardrobe.FocusCost;
                    if (robe.CanAddWash) robe.washes++;
                    Messages.Message($"凝神丹入衣  ·  重抽 {robe.focus/CompCloudWardrobe.FocusCost}/3　洗纹 {robe.washes}/3。可在灵宝鉴选择衣纹。",usedBy,MessageTypeDefOf.PositiveEvent,false);
                    break;
                case Zuowang: c.zuowangTicks=6*GenDate.TicksPerHour; break;
                default: return;
            }
            string pill=parent.def.defName;
            parent.SplitOff(1).Destroy();
            var worn=c.WornRobe;
            if (worn!=null && worn.CanUse(usedBy))
                c.TakeMedicine(worn,pill);
        }
    }

    public sealed partial class CompYunjianziCultivation
    {
        internal int zuowangTicks;
        internal string ZuowangTip => zuowangTicks > 0
            ? $"\n坐忘丹  ·  修为增长 +50%，每小时再得本境上限的 0.6%　剩余 {zuowangTicks.ToStringTicksToPeriod()} 有效修行时间。" : "";

        internal bool HasDaoChoice => selectedDaoPaths?.Count > 0;
        internal string ChosenDaoNames => string.Join("、", selectedDaoPaths.Select(p => "「" + YunjianziSkills.DaoName(p) + "」"));
        internal void ClearDaoChoices()
        {
            var garment=WornRobe;
            var sword=Blade?.path;
            int oldRobe=garment?.PendingReturns??0,oldSword=sword?.Returned??0;
            learnedSkills.RemoveAll(id => YunjianziSkills.DaoPathFor(YunjianziSkills.Get(id)) != null);
            selectedDaoPaths.Clear();
            SyncInsights(true);
            CloseThunderDomain();
            autoFireVolley = autoWaterWave = fireCombat = waterCombat = false;
            ClearFollowUps();
            orbitStars = mantleLayers = mantleUntil = wishUntil = orderUntil = windUntil = 0;
            windTarget = previousWindSword = null;
            vortex = null;
            legacyWindCall = WindCall.None;
            chorusWaiting.Clear();
            borrowedWind.Clear();
            lastRipple = mantleCell = IntVec3.Invalid;
            prayerStart = -1;
            ClearMandates();
            if (Pawn.CurJobDef == HolyDefs.YJZ_HolyPrayer) Pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
            int cloth=(garment?.PendingReturns??0)-oldRobe, arts=(sword?.Returned??0)-oldSword;
            string notice="丹华散尽，旧途已释。";
            if(cloth>0)notice+=$" 衣纹重悟 ×{cloth}";
            if(arts>0)notice+=$" 剑法重悟 ×{arts}";
            Messages.Message(notice, Pawn, MessageTypeDefOf.PositiveEvent, false);
        }
    }
}
