using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    public sealed class CompProperties_YunjianziBoundScroll : CompProperties
    {
        public CompProperties_YunjianziBoundScroll()
        {
            compClass = typeof(CompYunjianziBoundScroll);
        }
    }

    public sealed class CompYunjianziBoundScroll : ThingComp
    {
        private string boundPawnId;
        private Pawn boundPawn;

        public void BindTo(Pawn pawn)
        {
            boundPawnId = pawn == null ? null : pawn.GetUniqueLoadID();
            boundPawn = pawn;
        }

        public bool IsBoundTo(Pawn pawn)
        {
            bool matches = pawn != null && !boundPawnId.NullOrEmpty() && boundPawnId == pawn.GetUniqueLoadID();
            if (matches) boundPawn = pawn; // Resolve older saves that stored only the ID.
            return matches;
        }

        public override void PostDestroy(DestroyMode mode, Map previousMap)
        {
            base.PostDestroy(mode, previousMap);
            Pawn owner = boundPawn ?? PawnsFinder.AllMapsWorldAndTemporary_Alive.FirstOrDefault(IsBoundTo);
            owner?.TryGetComp<CompYunjianziCultivation>()?.NotifyUnstudiedScrollLost();
        }

        public override string CompInspectStringExtra()
        {
            return "选中西娅，右键研读《问道录》。承名后可修炼、唤剑，书中所学会留在心里。";
        }

        public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
        {
            return ReadingOptions(new[] { selPawn });
        }

        public override IEnumerable<FloatMenuOption> CompMultiSelectFloatMenuOptions(IEnumerable<Pawn> selPawns)
        {
            return ReadingOptions(selPawns);
        }

        private IEnumerable<FloatMenuOption> ReadingOptions(IEnumerable<Pawn> pawns)
        {
            Pawn reader = pawns.FirstOrDefault(p => IsBoundTo(p) && p.Faction == Faction.OfPlayer &&
                p.TryGetComp<CompYunjianziCultivation>()?.HasOpenedBoundScroll == false);
            if (reader == null) yield break;
            bool reachable = !reader.Downed && reader.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation) &&
                ((!parent.Spawned && reader.inventory?.innerContainer.Contains(parent) == true) ||
                reader.CanReserveAndReach(parent, PathEndMode.Touch, Danger.Deadly));
            yield return new FloatMenuOption(reachable ? "研读传承宝卷" : "无法研读：无法抵达或操作", reachable ?
                () => reader.TryGetComp<CompYunjianziCultivation>().StartBoundScrollStudy(parent) : (Action)null);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref boundPawnId, "yjz_boundPawnId");
            Scribe_References.Look(ref boundPawn, "yjz_boundPawn");
        }
    }

    [StaticConstructorOnStartup]
    internal static class YunjianziBreakthroughTextures
    {
        public static readonly Texture2D BoundScroll =
            ContentFinder<Texture2D>.Get("Yunjianzi/Items/BoundImmortalScroll", true);
    }

    public sealed partial class CompYunjianziCultivation
    {
        private float cultivatedEnergyMax = -1f;
        private bool boundScrollCreated;
        private bool boundScrollConsumed;
        private bool boundScrollReplacementPending;
        private int autoCultivationResumeTick;

        public bool HasOpenedBoundScroll { get { return boundScrollConsumed; } }
        internal bool AutoCultivationCoolingDown
        {
            get { return Find.TickManager != null && Find.TickManager.TicksGame < autoCultivationResumeTick; }
        }
        public bool CanBreakthrough
        {
            get
            {
                return boundScrollConsumed && Realm >= 1 && Realm < 5 &&
                    EnergyMax >= RealmEnergyCap - 0.001f;
            }
        }

        // Cultivation is intended to occupy meaningful stretches of colony
        // time. The previous 10/20 points per hour made even late realms pass
        // in a handful of work sessions.
        public float CultivationGainPerHour { get { return Realm >= 3 ? 4f : 2f; } }

        private void InitializeCultivationProgress()
        {
            if (cultivatedEnergyMax < 0f || (!boundScrollConsumed && cultivatedEnergyMax < 10f))
                cultivatedEnergyMax = 10f;
        }

        private void TryCreateBoundScroll()
        {
            if (boundScrollCreated || boundScrollConsumed || Pawn == null || !Pawn.Spawned || Pawn.Map == null)
                return;

            ThingWithComps scroll = ThingMaker.MakeThing(YJZDefOf.YJZ_Item_BoundImmortalScroll) as ThingWithComps;
            if (scroll == null) return;
            CompYunjianziBoundScroll binding = scroll.TryGetComp<CompYunjianziBoundScroll>();
            if (binding != null) binding.BindTo(Pawn);
            IntVec3 altar = Pawn.Map.GetComponent<MapComponent_YunjianziMemorial>().altar;
            bool atMemorial = altar.IsValid && altar.InBounds(Pawn.Map) &&
                altar.GetThingList(Pawn.Map).Any(t => t.def.defName == "YJZ_MemorialOffering");
            GenSpawn.Spawn(scroll, atMemorial ? altar : Pawn.Position, Pawn.Map);
            if (scroll.def.CanHaveFaction) scroll.SetFaction(null);
            scroll.SetForbidden(true, false);
            boundScrollCreated = true;
            bool replacement = boundScrollReplacementPending;
            boundScrollReplacementPending = false;
            bool memorialStart = atMemorial || (altar.IsValid && MapGenerator.mapBeingGenerated == Pawn.Map);
            Messages.Message(replacement ? "失散的《问道录》又回来了。仍可右键研读。" : memorialStart ? "白玉碑前，书翻开在星图那一页。选中西娅，右键《问道录》研读。" : "《问道录》就在手边。选中西娅，右键研读即可开启修炼。", scroll,
                MessageTypeDefOf.PositiveEvent, false);
        }

        internal void NotifyUnstudiedScrollLost()
        {
            if (!IsYunjianzi || boundScrollConsumed) return;
            // Only actual destruction triggers recovery. Hauling, inventory,
            // unloading maps and ordinary despawning cannot produce copies.
            boundScrollCreated = false;
            boundScrollReplacementPending = true;
        }

        private Thing FindBoundScroll()
        {
            if (Pawn == null || !Pawn.Spawned || Pawn.Map == null) return null;
            Thing carried = Pawn.inventory?.innerContainer.FirstOrDefault(t =>
                t.TryGetComp<CompYunjianziBoundScroll>()?.IsBoundTo(Pawn) == true);
            if (carried != null) return carried;
            foreach (Thing thing in Pawn.Map.listerThings.ThingsOfDef(YJZDefOf.YJZ_Item_BoundImmortalScroll))
            {
                CompYunjianziBoundScroll binding = thing.TryGetComp<CompYunjianziBoundScroll>();
                if (binding != null && binding.IsBoundTo(Pawn)) return thing;
            }
            return null;
        }

        internal void StartBoundScrollStudy(Thing scroll)
        {
            if (boundScrollConsumed || Pawn == null || !Pawn.Spawned || scroll == null || scroll.Destroyed ||
                scroll.TryGetComp<CompYunjianziBoundScroll>()?.IsBoundTo(Pawn) != true) return;
            if (!scroll.Spawned && Pawn.inventory?.innerContainer.Contains(scroll) == true)
            {
                if (!Pawn.inventory.innerContainer.TryDrop(scroll, Pawn.Position, Pawn.Map,
                    ThingPlaceMode.Near, out Thing dropped)) return;
                scroll = dropped;
            }
            if (!scroll.Spawned) return;
            // The explicit order can read the forbidden relic in place. It
            // remains forbidden to autonomous hauling if reading is cancelled.
            Job job = JobMaker.MakeJob(YJZDefOf.YJZ_ReadBoundScroll, scroll);
            Pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        }

        public void CompleteBoundScrollStudy(Thing scroll)
        {
            if (boundScrollConsumed || scroll == null) return;
            CompYunjianziBoundScroll binding = scroll.TryGetComp<CompYunjianziBoundScroll>();
            if (binding == null || !binding.IsBoundTo(Pawn)) return;

            bool firstInheritance = AwaitingInheritance;
            boundScrollConsumed = true;
            boundScrollReplacementPending = false;
            AcceptInheritance();
            if (Realm == 1)
            {
                cultivatedEnergyMax = firstInheritance ? 10f : Mathf.Max(cultivatedEnergyMax, RealmEnergyCap);
                Energy = EnergyMax;
            }
            scroll.Destroy(DestroyMode.Vanish);
            if (firstInheritance)
            {
                RememberMoment("我念了一声「云间子」，诛邪应了。羽梢也变青了。");
                Find.LetterStack.ReceiveLetter("YJZ_InheritanceTitle".Translate(), "YJZ_InheritanceBody".Translate(),
                    LetterDefOf.PositiveEvent, Pawn);
            }
            else
                Messages.Message("这回重读《问道录》，总算看懂了那几笔。", Pawn,
                    MessageTypeDefOf.PositiveEvent, false);
        }

        public bool AddCultivation(float amount, bool announceCap)
        {
            if (!boundScrollConsumed || amount <= 0f || RealmEnergyCap <= 0f) return false;
            float before = EnergyMax;
            cultivatedEnergyMax = Mathf.Clamp(cultivatedEnergyMax + amount, 0f, RealmEnergyCap);
            bool reached = before < RealmEnergyCap - 0.001f && EnergyMax >= RealmEnergyCap - 0.001f;
            if (reached && announceCap)
            {
                Messages.Message(CultivationCapMessage(), Pawn, MessageTypeDefOf.PositiveEvent, false);
            }
            return EnergyMax > before + 0.0001f;
        }

        private string CultivationCapMessage()
        {
            switch (Realm)
            {
                case 1:
                    return "练气圆满。气息已稳，可以闭关筑基了。";
                case 2:
                    return "筑基圆满。闭上眼也能觉出身边的动静了，可以闭关开辟紫府。";
                case 3:
                    return "紫府圆满。要结金丹，请在白玉修行台上闭关。";
                case 4:
                    return "金丹圆满。可在白玉修行台上闭关，突破化神。";
                default:
                    return "这一境已经修到圆满了。";
            }
        }

        private static string BreakthroughImpression(int realm) => realm switch
        {
            2 => "我收起双翼走了几步，脚下还是轻的。",
            3 => "我入定时忘了时辰，醒来却一点也不饿。",
            4 => "我结成了金丹。收功以后，灵气还在自己运转。",
            5 => "我试着放开神识，一转眼就过了群山。",
            _ => ""
        };

        private static string BreakthroughMessage(int newRealm)
        {
            switch (newRealm)
            {
                case 2:
                    return "筑基成了。我收了翼，脚下还是这么轻。";
                case 3:
                    return "紫府开了。我入定这么久，竟一点也不饿。";
                case 4:
                    return "金丹已成。我收了功，灵气还在经脉里流转。";
                case 5:
                    return "化神了。我连眼睛都没睁，就看见了山那边。";
                default:
                    return "云间子破境成功。";
            }
        }

        public void NotifyEnemyDestroyed(Pawn victim, float marketValue)
        {
            if (victim == null || marketValue <= 0f || !boundScrollConsumed) return;
            CompYunjianziEntity entity = victim.TryGetComp<CompYunjianziEntity>();
            if (entity != null && entity.rewardClaimed) return;
            if (entity != null) entity.rewardClaimed = true;
            float gain = marketValue / 500f * CultivationGainPerHour * (entity != null ? 5f : 1f);
            if (entity?.residenceRaider==true)
                gain = ResidenceReward(gain);
            float before = EnergyMax;
            if (!AddCultivation(gain, true)) return;
            if (entity != null) return;
            Messages.Message(string.Format("击败{0}，灵力上限 +{1:0.##}。",
                victim.LabelShortCap, EnergyMax - before), Pawn, MessageTypeDefOf.PositiveEvent, false);
        }

        public void MeditateForTicks(int ticks, CompYunjianziMeditationSeat seat)
        {
            if (seat == null) return;
            float factor = seat.TotalRecoveryFactor;
            PracticeForTicks(ticks, factor - 1f, factor);
        }

        // Without a seat the instrument grants a quarter of a plain cushion's
        // extra recovery and cultivation. A seated performance replaces this.
        internal void PlayZitherForTicks(int ticks, CompYunjianziMeditationSeat seat=null)
        {
            float bonus=1f+.12f*ThreadPower(Stitch.Song);
            float factor=seat?.TotalRecoveryFactor ?? .5f;
            PracticeForTicks(ticks,(seat == null ? .25f : factor-1f)*bonus,factor,bonus);
        }

        private void PracticeForTicks(int ticks, float extraRecovery, float cultivationFactor, float song=1f)
        {
            if (!boundScrollConsumed || ticks <= 0) return;
            RobePractice(ticks,cultivationFactor*song);
            // The slower idle rate does not reduce a deliberate sitting or performance.
            float meditationRecovery = .004f * (extraRecovery * RobeEnergyRecoveryFactor + PassiveFactor) - PassivePerSecond;

            if (Energy < EnergyMax - 0.001f)
                Energy += EnergyMax * meditationRecovery * (ticks / 60f);

            if (Energy >= EnergyMax - 0.001f && EnergyMax < RealmEnergyCap - 0.001f)
            {
                float rate = PracticeRate(cultivationFactor,song);
                float gain = rate * ticks / GenDate.TicksPerHour;
                // Only time spent actually raising cultivation draws on the pill.
                int empowered = Mathf.Min(ticks, zuowangTicks);
                // The realm-based part is per effective hour, independent of facility and robe multipliers.
                float extra = BoostRate(rate) * empowered / GenDate.TicksPerHour;
                int inspired=Realm==4 ? Math.Min(ticks,insightTicks) : 0;
                if (AddCultivation(gain + extra + InsightPerHour*inspired/GenDate.TicksPerHour, true))
                {
                    zuowangTicks -= empowered;
                    insightTicks -= inspired;
                }
                Energy = EnergyMax;
            }
        }

        public void BeginMeditationOrBreakthrough(Building seat)
        {
            if (seat == null || Pawn == null || !Pawn.Spawned || seat.Map != Pawn.Map) return;
            CompYunjianziMeditationSeat seatComp = seat.TryGetComp<CompYunjianziMeditationSeat>();
            if (seatComp == null) return;
            if (!boundScrollConsumed)
            {
                Messages.Message("必须先研读《问道录》，才能开始修行。", Pawn, MessageTypeDefOf.RejectInput, false);
                return;
            }

            JobDef jobDef = YJZDefOf.YJZ_Meditate;
            if (CanBreakthrough)
            {
                if (Realm >= 3 && seat.def != YunjianziOptionalBuildingDefs.WhiteJadePlatform)
                {
                    Messages.Message("突破金丹及之后的境界必须使用白玉修行台。", Pawn,
                        MessageTypeDefOf.RejectInput, false);
                    return;
                }
                AskRetreat(seat,seatComp);
                return;
            }

            Job job = JobMaker.MakeJob(jobDef, seat.Position, seat);
            Pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        }

        private bool CanLeaveRetreat(JobDriver_YunjianziBreakthrough retreat) =>
            Pawn.Spawned && Pawn.Faction==Faction.OfPlayer && !Pawn.Dead && !Pawn.Downed &&
            !Pawn.InMentalState && Pawn.drafter!=null && Pawn.jobs?.curDriver==retreat &&
            retreat.IsInRetreat(Realm) && CanBreakthrough;

        private Command_Action LeaveRetreatCommand(JobDriver_YunjianziBreakthrough retreat)
        {
            string cost=$"本次突破失败，闭关进度清空。修为从 {EnergyMax:0.##} 降至 {EnergyMax*.5f:0.##}，境界仍为{RealmLabel}。"+
                "现有灵力超出新上限的部分会消散。";
            return new Command_Action
            {
                defaultLabel="强行出关",
                defaultDesc=cost+"\n立即结束闭关并征召云间子。",
                icon=YunjianziAbilityTextures.Meditate,
                action=()=>
                {
                    if(!CanLeaveRetreat(retreat))return;
                    var dialog=Dialog_MessageBox.CreateConfirmation(cost+"\n\n现在出关迎敌？",
                        ()=>LeaveRetreat(retreat),destructive:true,title:"强行出关");
                    dialog.buttonAText="出关迎敌";
                    dialog.buttonBText="继续闭关";
                    Find.WindowStack.Add(dialog);
                }
            };
        }

        private void LeaveRetreat(JobDriver_YunjianziBreakthrough retreat)
        {
            // Bind the cost to this specific attempt. A stale confirmation cannot
            // cancel a later retreat, nor can a failed or completed job charge twice.
            if(!CanLeaveRetreat(retreat))return;
            float remaining=EnergyMax*.5f;
            Pawn.jobs.EndCurrentJob(JobCondition.InterruptForced,startNewJob:false);
            cultivatedEnergyMax=remaining;
            Energy=Mathf.Min(energy,remaining);
            autoCultivationResumeTick=Find.TickManager.TicksGame+GenDate.TicksPerHour;
            Pawn.drafter.Drafted=true;
            Messages.Message($"云间子强行出关，突破失败。仍为{RealmLabel}，修为剩余 {remaining:0.##}。已征召。",Pawn,
                MessageTypeDefOf.CautionInput,false);
        }

        public bool CompleteBreakthrough(int expectedRealm)
        {
            // Revalidate only the identity of the breakthrough being completed.
            // The job already checked the cultivation cap before it began; using
            // CanBreakthrough again at the finish can strand a completed,
            // non-interruptible job if another mod temporarily changes a cached
            // stat while the pawn is on the platform.
            Hediff realmHediff = RealmHediff;
            if (Realm != expectedRealm || expectedRealm < 1 || expectedRealm >= 5 || realmHediff == null)
                return false;

            // Commit the actual realm first. Everything below is presentation or
            // cache maintenance and must not be able to roll back the promotion.
            realmHediff.Severity = expectedRealm + 1f;
            bool advanced = Realm >= expectedRealm + 1;
            if (!advanced) return false;

            // Hediff.Severity already updates its stage. This explicit cache
            // invalidation is retained for modded stats, but isolated so a
            // third-party postfix cannot trap the pawn in the breakthrough job.
            try { Pawn.health.Notify_HediffChanged(realmHediff); }
            catch (Exception exception)
            {
                Log.Error("[云间子] 破境已完成，但刷新境界缓存时发生异常：" + exception);
            }
            // The next realm has a larger cultivation cap. Without a grace
            // period the normal work giver immediately starts another meditate
            // job on the same seat, making the completed breakthrough appear
            // stuck until the pawn is drafted.
            autoCultivationResumeTick = Find.TickManager.TicksGame + 2500;
            try { MaintainFastingNeeds(); }
            catch (Exception exception)
            {
                Log.Error("[云间子] 破境已完成，但刷新辟谷需求时发生异常：" + exception);
            }
            insightTicks=nextInsight=0;
            Shield = ShieldMax;
            try
            {
                RememberMoment(BreakthroughImpression(expectedRealm + 1));
                Messages.Message(BreakthroughMessage(expectedRealm + 1), Pawn,
                    MessageTypeDefOf.PositiveEvent, false);
            }
            catch (Exception exception)
            {
                Log.Error("[云间子] 破境已完成，但显示破境消息时发生异常：" + exception);
            }
            return true;
        }

        private void ExposeBreakthroughData()
        {
            Scribe_Values.Look(ref inheritanceJourney, "yjz_inheritanceJourney", false);
            Scribe_Values.Look(ref inheritanceBenefitsApplied, "yjz_inheritanceBenefitsApplied", false);
            Scribe_Values.Look(ref raidRewardUntil,"yjz_raidRewardUntil");
            Scribe_Values.Look(ref raidRewardTaken,"yjz_raidRewardTaken");
            Scribe_Values.Look(ref insightTicks,"yjz_insightTicks");
            Scribe_Values.Look(ref nextInsight,"yjz_nextInsight");
            Scribe_Values.Look(ref zuowangTicks, "yjz_zuowangTicks", 0);
            Scribe_Values.Look(ref cultivatedEnergyMax, "yjz_cultivatedEnergyMax", -1f);
            Scribe_Values.Look(ref boundScrollCreated, "yjz_boundScrollCreated", false);
            Scribe_Values.Look(ref boundScrollConsumed, "yjz_boundScrollConsumed", false);
            Scribe_Values.Look(ref boundScrollReplacementPending, "yjz_boundScrollReplacementPending", false);
            Scribe_Values.Look(ref autoCultivationResumeTick, "yjz_autoCultivationResumeTick", 0);
        }
    }

    public sealed class JobDriver_YunjianziReadBoundScroll : JobDriver
    {
        private Thing Scroll { get { return job.GetTarget(TargetIndex.A).Thing; } }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(Scroll, job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedOrNull(TargetIndex.A);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);

            Toil read = Toils_General.Wait(600, TargetIndex.A);
            read.WithProgressBarToilDelay(TargetIndex.A);
            yield return read;

            Toil finish = ToilMaker.MakeToil("YunjianziFinishReadingBoundScroll");
            finish.initAction = delegate
            {
                CompYunjianziCultivation cultivation = pawn.TryGetComp<CompYunjianziCultivation>();
                if (cultivation != null) cultivation.CompleteBoundScrollStudy(Scroll);
            };
            finish.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return finish;
        }
    }

    public sealed class JobDriver_YunjianziBreakthrough : JobDriver
    {
        private float workLeft = -1f;
        private float initialWork;
        private int startingRealm;
        private int elapsedTicks;
        private bool stormCalled;

        private Building Seat { get { return job.GetTarget(TargetIndex.B).Thing as Building; } }

        internal bool IsInRetreat(int realm) => startingRealm==realm && workLeft>0f &&
            Seat?.Spawned==true && pawn.Position==Seat.Position;

        // The walk to a reserved platform is not yet a retreat.
        internal int GuardBanners => elapsedTicks > 0 && workLeft > 0 && Seat?.Spawned == true &&
            Seat.Position == pawn.Position && Seat.def == YunjianziOptionalBuildingDefs.WhiteJadePlatform
            ? Seat.TryGetComp<CompYunjianziMeditationSeat>()?.LinkedBannerCount ?? 0 : 0;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(Seat, job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedOrNull(TargetIndex.B);
            yield return Toils_Goto.GotoCell(TargetIndex.A, PathEndMode.OnCell);

            Toil retreat = ToilMaker.MakeToil("YunjianziClosedDoorBreakthrough");
            retreat.defaultCompleteMode = ToilCompleteMode.Never;
            retreat.handlingFacing = true;
            retreat.initAction = delegate
            {
                CompYunjianziCultivation cultivation = pawn.TryGetComp<CompYunjianziCultivation>();
                if (cultivation == null || !cultivation.CanBreakthrough)
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }
                if (workLeft < 0f)
                {
                    startingRealm = cultivation.Realm;
                    if (startingRealm>=3 && Seat.def!=YunjianziOptionalBuildingDefs.WhiteJadePlatform)
                    {
                        EndJobWith(JobCondition.Incompletable);return;
                    }
                    if (job.count==1) GameComponent_YunjianziPursuit.Instance?.BeginRespite(pawn);
                    initialWork = CompYunjianziCultivation.RetreatWork(startingRealm);
                    workLeft = initialWork;
                }
                Messages.Message("闭关了。先松松肩，慢慢吐气。", pawn,
                    MessageTypeDefOf.PositiveEvent, false);
            };
            retreat.tickAction = delegate
            {
                Building seat = Seat;
                CompYunjianziMeditationSeat seatComp = seat == null ? null : seat.TryGetComp<CompYunjianziMeditationSeat>();
                CompYunjianziCultivation cultivation = pawn.TryGetComp<CompYunjianziCultivation>();
                if (seatComp == null || cultivation == null || !cultivation.CanBreakthrough ||
                    cultivation.Realm != startingRealm)
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }

                pawn.pather.StopDead();
                pawn.Rotation = Rot4.South;
                elapsedTicks++;
                workLeft -= seatComp.RetreatSpeed;

                if (!stormCalled && elapsedTicks >= 2500 && pawn.Map != null)
                {
                    WeatherDef thunderstorm = DefDatabase<WeatherDef>.GetNamedSilentFail("RainyThunderstorm");
                    if (thunderstorm != null) pawn.Map.weatherManager.TransitionTo(thunderstorm);
                    stormCalled = true;
                    Messages.Message("我一吐纳，雷声就近一分。雷雨来了。", pawn,
                        MessageTypeDefOf.PositiveEvent, false);
                }

                if (pawn.IsHashIntervalTick(30) && pawn.Spawned)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        IntVec3 cell = CellFinder.RandomClosewalkCellNear(pawn.Position, pawn.Map, 4);
                        FleckMaker.Static(cell, pawn.Map, FleckDefOf.PsycastAreaEffect, Rand.Range(0.3f, 0.65f));
                    }
                    YunjianziPurpleLightning.Glow(pawn.DrawPos, pawn.Map, 0.55f, realm: LightningRealm.Of(pawn));
                }

                if (workLeft <= 0f)
                {
                    workLeft = 0f;
                    bool completed = false;
                    try
                    {
                        completed = cultivation.CompleteBreakthrough(startingRealm);
                    }
                    catch (Exception exception)
                    {
                        Log.Error("[云间子] 闭关收束时发生异常：" + exception);
                    }
                    finally
                    {
                        // EndJobWith delegates to Pawn_JobTracker.EndCurrentJob.
                        // Always release a full progress, non-interruptible job;
                        // a successfully committed realm counts as success even
                        // if a later third-party notification threw an exception.
                        completed = completed || cultivation.Realm > startingRealm;
                        EndJobWith(completed ? JobCondition.Succeeded : JobCondition.Incompletable);
                    }
                }
            };
            retreat.WithProgressBar(TargetIndex.B, delegate
            {
                return initialWork <= 0f ? 0f : Mathf.Clamp01(1f - workLeft / initialWork);
            });
            yield return retreat;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref workLeft, "yjz_breakthroughWorkLeft", -1f);
            Scribe_Values.Look(ref initialWork, "yjz_breakthroughInitialWork", 0f);
            Scribe_Values.Look(ref startingRealm, "yjz_breakthroughStartingRealm", 0);
            Scribe_Values.Look(ref elapsedTicks, "yjz_breakthroughElapsedTicks", 0);
            Scribe_Values.Look(ref stormCalled, "yjz_breakthroughStormCalled", false);
        }
    }

    [HarmonyPatch(typeof(Pawn), "Kill", new Type[] { typeof(DamageInfo?), typeof(Hediff) })]
    internal static class Patch_Pawn_Kill_YunjianziCultivationReward
    {
        internal struct KillState
        {
            public CompYunjianziCultivation cultivation, bladeOwner;
            public float marketValue;
            public bool evil, direct, insight;
            public Map deathMap;
            public IntVec3 deathCell;
            public int role;
        }

        private static void Prefix(Pawn __instance, DamageInfo? dinfo, out KillState __state)
        {
            __state = new KillState();
            if (__instance == null || __instance.Dead) return;
            Pawn killer = dinfo?.Instigator as Pawn;
            var entity = __instance.TryGetComp<CompYunjianziEntity>();
            var source = killer?.TryGetComp<CompYunjianziCultivation>();
            var unit = killer?.TryGetComp<CompYunjianziShenji>();
            if (entity == null && source == null && unit == null) return;

            // Preserve the existing same-map story credit for entities. Ordinary
            // Shenji kills grant blade progress without adding cultivation or kill procs.
            Pawn attacker = killer;
            if (entity != null && source == null)
            {
                Pawn target = GameComponent_YunjianziPursuit.Instance?.target;
                if (target != null && !target.Dead && target.MapHeld == __instance.MapHeld)
                {
                    attacker = target;
                    source = target.TryGetComp<CompYunjianziCultivation>();
                }
            }
            if (source?.IsYunjianzi == true && __instance.HostileTo(attacker))
            {
                __state.cultivation = source;
                __state.direct = killer == attacker;
                __state.insight = entity != null && !entity.rewardClaimed && source.HasOpenedBoundScroll &&
                    (__state.direct || unit?.IsBoundTo(attacker) == true);
            }
            __state.role = entity?.Role ?? -1;
            // Pick one recipient even if a bound unit also finishes a guardian.
            var wielder = __state.direct || YunjianziEntityRules.IsBoss(__state.role) ? __state.cultivation : null;
            var owner = unit?.Owner;
            if (owner != null && !owner.Dead && owner.MapHeld != null && owner.MapHeld == __instance.MapHeld &&
                killer.Faction == owner.Faction && __instance.HostileTo(owner))
                wielder = owner.TryGetComp<CompYunjianziCultivation>();
            if (wielder?.IsYunjianzi == true && wielder.HasOpenedBoundScroll && wielder.HoldingZhuxie &&
                entity?.rewardClaimed != true)
                __state.bladeOwner = wielder;
            if (__state.cultivation == null && __state.bladeOwner == null) return;
            __state.evil = CompZhuxie.Evil(__instance);
            __state.deathMap = __instance.MapHeld;
            __state.deathCell = __instance.PositionHeld;
            // Pawn market value includes the injuries that just killed it. Use the
            // authored value for our entities only, regardless of the finishing blow.
            float? baseValue=entity?.parent.def.statBases?.Find(x=>x.stat==StatDefOf.MarketValue)?.value;
            __state.marketValue = Mathf.Max(0f,baseValue ?? __instance.GetStatValue(StatDefOf.MarketValue));
        }

        private static void Postfix(Pawn __instance, KillState __state)
        {
            if (__instance == null || !__instance.Dead) return;
            var wielder = __state.bladeOwner;
            if (wielder != null && __instance.TryGetComp<CompYunjianziEntity>()?.rewardClaimed != true)
                wielder.Blade?.Credit(wielder,__instance,__state.marketValue,__state.evil,__state.role);
            var cultivation = __state.cultivation;
            if (cultivation == null) return;
            if(__state.direct) cultivation.OnSwordKill(__state.deathMap,__state.deathCell,__state.evil);
            cultivation.NotifyEnemyDestroyed(__instance, __state.marketValue);
            if(__state.insight && __state.marketValue>0) cultivation.EarnInsight();
        }
    }
}
