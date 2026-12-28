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
        public bool CanBreakthrough => AtRetreatCap && RetreatBlock==null;
        internal string RetreatBlock => Realm is 3 or 4 ? CloudFaith.Instance?.HallBlock(Pawn) : null;
        internal bool AtRetreatCap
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
        public float CultivationGainPerHour { get { return (Realm >= 3 ? 4f : 2f) * YunjianziStrength.Practice; } }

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
                RememberMoment("我在白玉碑前承了云间子的道号。师尊授我诛邪剑，嘱我行侠仗义，扫除奸邪。");
                Find.LetterStack.ReceiveLetter("YJZ_InheritanceTitle".Translate(), "YJZ_InheritanceBody".Translate(),
                    LetterDefOf.PositiveEvent, Pawn);
            }
            else
                Messages.Message("《问道录》已开卷。云间子可开始修行，参悟卷中功法。", Pawn,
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
                    return "练气圆满。我收功已久，丹田中那一缕清气仍循百脉流转，生生不息。\n【修行】可闭关筑基。";
                case 2:
                    return "「闭目而天光自见，是为筑基圆满。」\n前代记下的那一线天光，我今日也见到了。\n【修行】可闭关开辟紫府。";
                case 3:
                    return "紫府圆满。百脉真元尽向丹田汇去，越聚越小，也越聚越亮。\n【修行】须在白玉修行台上闭关结丹。";
                case 4:
                    return "金丹圆满。神识收归紫府，万千星辰随之而入，环绕金丹徐徐运转。\n【修行】须在白玉修行台上闭关突破化神。";
                case 5:
                    return "化神圆满。我在识海中，又演了一遍当年那一剑。\n剑锋偏了半寸，青山一分为二。\n石缝里那株小草，叶尖的露珠还在。";
                default:
                    return "这一境已经修到圆满了。";
            }
        }

        private static string BreakthroughImpression(int realm) => realm switch
        {
            2 => "我已筑基。纵然敛去双翼，也能御气凌空。",
            3 => "我已开辟紫府，自此可以辟谷。",
            4 => "我结成了金丹。收功以后，灵气还在自己运转。",
            5 => "我已踏入化神境，一念之间，神识便可远游星海。",
            _ => ""
        };

        private static string BreakthroughMessage(int newRealm)
        {
            switch (newRealm)
            {
                case 2:
                    return "筑基已成。百脉真气归于丹田，我敛起双翼，长风卷尽足下流云，身形未坠半寸。";
                case 3:
                    return "紫府已开。入定之中，我看见日月同悬于识海，自此可餐霞饮露，辟谷修行。\n【开宗】在「青灵之玉」铺设云鹤团花，选中团花即可创立文化、收取香火。";
                case 4:
                    return "金丹已成。万缕真元凝作一粒金丹。丹转一周，千里之外的山川地脉，尽在我神识之中。";
                case 5:
                    return "我已踏入化神境。神游太虚，万里星河尽在足下。\n当年师尊赐我道号，唯有诛邪一剑长鸣。今日我自报道号，九天雷霆齐声相应。";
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
            // Passive recovery is paid separately each second. Subtract it after scaling the full rate.
            float meditationRecovery = .004f * YunjianziStrength.Recovery * (extraRecovery * RobeEnergyRecoveryFactor + PassiveFactor) - PassivePerSecond;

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
                var faith=CloudFaith.Instance;
                int prayed=Math.Min(ticks,faith?.PrayerFor(Pawn) ?? 0);
                float blessing=(InsightPerHour*inspired + CloudFaith.PrayerRate*prayed)/GenDate.TicksPerHour;
                if (AddCultivation(gain + extra + blessing, true))
                {
                    zuowangTicks -= empowered;
                    insightTicks -= inspired;
                    if (prayed>0) faith.prayerTicks-=prayed;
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
            if (AtRetreatCap)
            {
                if(RetreatBlock is string reason)
                {
                    Messages.Message(reason,Pawn,MessageTypeDefOf.RejectInput,false);
                    return;
                }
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
            retreat.IsInRetreat(Realm) && AtRetreatCap;

        private Command_Action LeaveRetreatCommand(JobDriver_YunjianziBreakthrough retreat)
        {
            string cost=(retreat.Guarded ? "万家护法可保留九成修为，香火不退。\n" : "")+
                $"本次突破失败，闭关进度清空。修为从 {EnergyMax:0.##} 降至 {EnergyMax*retreat.RetainedFraction:0.##}，境界仍为{RealmLabel}。"+
                "现有灵力超出新上限的部分会消散。";
            return new Command_Action
            {
                defaultLabel="强行出关",
                defaultDesc=cost+"\n立即结束闭关并征召云间子。",
                icon=YunjianziAbilityTextures.LeaveRetreat,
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
            float remaining=EnergyMax*retreat.RetainedFraction;
            Pawn.jobs.EndCurrentJob(JobCondition.InterruptForced,startNewJob:false);
            cultivatedEnergyMax=remaining;
            Energy=Mathf.Min(energy,remaining);
            autoCultivationResumeTick=Find.TickManager.TicksGame+GenDate.TicksPerHour;
            Pawn.drafter.Drafted=true;
            Messages.Message($"散去的修为，来日再练。诛邪，随我出关！\n【强行出关】突破失败，仍为{RealmLabel}，修为剩余 {remaining:0.##}。已征召。",Pawn,
                MessageTypeDefOf.CautionInput,false);
        }

        public bool CompleteBreakthrough(int expectedRealm)
        {
            // Already-started retreats (including legacy saves) keep their original contract.
            if(RetreatBlock!=null && !(Pawn.jobs?.curDriver is JobDriver_YunjianziBreakthrough d &&
                d.Entered(expectedRealm)))return false;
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
        private bool guarded;
        // Persist the quoted realm, fee applicability and both independent options
        // on the queued job. The old -1/1/2/3/4 codes never confirmed a base fee.
        internal int paidIncense;
        internal static int OrderCode(int realm,bool rest,bool guard) => 100+realm*10+
            (rest?1:0)+(guard?2:0)+(ModsConfig.IdeologyActive && realm is 3 or 4 && CloudFaith.Instance?.Founded==true?4:0);
        internal static bool Entry(Pawn p,int code,int stage,out int paid,out bool guard,out bool rest)
        {
            var f=CloudFaith.Instance;
            var story=GameComponent_YunjianziPursuit.Instance;
            bool charge=f?.Charges(p)==true;
            bool modern=code>=100;
            int bits=modern?code%10:0;
            guard=(bits&2)!=0;
            rest=(bits&1)!=0 || code==1;
            paid=0;
            if ((modern && (code/10!=10+stage || bits>7 || charge!=((bits&4)!=0))) ||
                (!modern && (charge || code is 2 or 3 or 4)) || guard && !charge ||
                rest && (stage!=4 || story?.CanRest!=true || !story.Home(p)))
            {
                Messages.Message("闭关条件或香火报价已变，请重新确认。",p,MessageTypeDefOf.RejectInput,false);
                return false;
            }
            if (charge && (stage!=f.Realm || !f.CanPay(p,guard)))
            {
                Messages.Message(f.HallBlock(p)??"入定前护法香火不足，本次未扣香火，也未启用休整。",p,MessageTypeDefOf.RejectInput,false);
                return false;
            }
            if (rest && !story.BeginRespite(p,notify:false)) return false;
            if (charge)
            {
                paid=f.Price(p,guard);
                f.faith-=paid;
                if(guard)f.Record("入定 · 万家护法",-paid);
            }
            return true;
        }
        internal bool Entered(int realm)=>startingRealm==realm && initialWork>0f;
        internal bool Guarded => guarded;
        internal float RetainedFraction => guarded ? CloudFaith.GuardRetention : .5f;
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

        private void AnnounceRetreat(bool respiteStarted)
        {
            string protection=guarded ? "\n【万家护法】闭关时间缩短三分之一。强行出关仍保留九成修为，香火不退。" : "";
            if (startingRealm == 3)
            {
                // The full entry is long enough to warrant a letter the player can reopen.
                Find.LetterStack.ReceiveLetter("云间子闭关结丹",
                    "紫府圆满，我已登上白玉修行台，闭关凝结金丹。\n\n真元自百脉汇入丹田，隐约有雷声自腹中起。诛邪在膝前轻鸣，与那雷声一呼一应。\n\n师尊说，以气养剑。今日我才知，剑亦能护人破境。\n\n【闭关】结丹尚未完成。若强行出关，本次突破失败。"+
                    (guarded ? protection : "修为减半。"),
                    LetterDefOf.NeutralEvent, pawn);
                return;
            }
            string entry = startingRealm switch
            {
                1 => "云间子已闭关筑基。气贯百脉，周流不息，正是铸就道基之时。",
                2 => "云间子已闭关开辟紫府。我合目内观，循眉心一线天光，向内寻一方洞天。",
                4 => "云间子已闭关冲击化神境。金丹映彻紫府，神识初越天门。",
                _ => "闭关入定。"
            };
            if (respiteStarted) entry += "\n【休整】" + GameComponent_YunjianziPursuit.RespiteNotice;
            Messages.Message(entry+protection, pawn, MessageTypeDefOf.PositiveEvent, false);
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
                if (cultivation == null || !cultivation.AtRetreatCap)
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }
                if (workLeft < 0f)
                {
                    startingRealm = cultivation.Realm;
                    if (Seat?.Spawned!=true || Seat.Map!=pawn.Map || Seat.Faction!=pawn.Faction || pawn.Position!=Seat.Position || Seat.TryGetComp<CompYunjianziMeditationSeat>()==null ||
                        (startingRealm>=3 && Seat.def!=YunjianziOptionalBuildingDefs.WhiteJadePlatform))
                    {
                        EndJobWith(JobCondition.Incompletable);return;
                    }
                    if (!Entry(pawn,job.count,startingRealm,out paidIncense,out guarded,out bool respiteStarted))
                    {
                        EndJobWith(JobCondition.Incompletable);
                        return;
                    }
                    initialWork = CompYunjianziCultivation.RetreatWork(startingRealm)*(guarded ? CloudFaith.GuardWork : 1f);
                    workLeft = initialWork;
                    AnnounceRetreat(respiteStarted);
                }
            };
            retreat.tickAction = delegate
            {
                Building seat = Seat;
                CompYunjianziMeditationSeat seatComp = seat == null ? null : seat.TryGetComp<CompYunjianziMeditationSeat>();
                CompYunjianziCultivation cultivation = pawn.TryGetComp<CompYunjianziCultivation>();
                if (seatComp == null || cultivation == null || !cultivation.AtRetreatCap ||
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
                        if (completed && (paidIncense>0 || startingRealm is 3 or 4 && CloudFaith.Instance?.founder==pawn))
                        {
                            CloudFaith.Instance.OpenSky();
                            Find.LetterStack.ReceiveLetter(startingRealm==3?"一炷香":"万家灯火",
                                startingRealm==3?CloudText.Golden:CloudText.Spirit,LetterDefOf.PositiveEvent,pawn);
                        }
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
            Scribe_Values.Look(ref guarded,"yjz_incenseGuard");
            Scribe_Values.Look(ref paidIncense,"yjz_paidIncense");
            if (Scribe.mode==LoadSaveMode.PostLoadInit && guarded && paidIncense==0 && workLeft>=0)
                paidIncense=startingRealm==3 ? 24 : 60;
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
