using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    public sealed class CompCloudFaith : ThingComp
    {
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (!ModsConfig.IdeologyActive || !parent.Spawned || parent.Faction != Faction.OfPlayer) yield break;
            var faith = CloudFaith.Instance;
            var command = new Command_Action {
                defaultLabel = "云中道统",
                defaultDesc = "奉云间子为现世神明。开宗立教、册立传道者、收取香火，遣门人出山行道。各地云鹤团花共用一册。",
                icon = faith.ideo?.Icon ?? DefDatabase<IdeoIconDef>.GetNamed("YJZ_CloudSeal").Icon,
                action = () => Find.WindowStack.Add(new CloudFaithWindow(parent))
            };
            if (!faith.Founded && CloudFaith.FoundingBlock(parent) is string reason) command.Disable(reason);
            yield return command;
            if(faith.Active) yield return new Command_Action {
                defaultLabel = "内景星图", icon = CloudStarWindow.Crest,
                defaultDesc = "进入云间子的内景，点亮星宫、施展神通、供奉法宝或照看山下信众。",
                action = () => Find.WindowStack.Add(new CloudStarWindow(parent))
            };
        }

        public override string CompInspectStringExtra()
        {
            var faith = CloudFaith.Instance;
            if (!ModsConfig.IdeologyActive || parent.Faction != Faction.OfPlayer || faith == null) return null;
            return faith.Founded ? $"{faith.ideo.name}　香火 {faith.faith}　外派 {faith.missions.Count} 人"
                : CloudFaith.FoundingBlock(parent) ?? "可在此开宗立教";
        }
    }

    // The register belongs to the save. Moving or rebuilding a shrine cannot reset it.
    public sealed partial class CloudFaith : GameComponent
    {
        internal static CloudFaith Instance => Current.Game?.GetComponent<CloudFaith>();
        internal static int Now => Find.TickManager.TicksGame;
        internal Ideo ideo;
        internal Pawn founder;
        internal int faith, nextDaily, teachReady;
        internal List<CloudMission> missions = new();
        internal bool Founded => ideo != null;
        internal int Realm => founder is { Dead:false, Destroyed:false } && founder.Faction == Faction.OfPlayer
            ? founder.TryGetComp<CompYunjianziCultivation>()?.Realm ?? 0 : 0;
        internal bool Active => Founded && Realm >= 3 && founder.Ideo == ideo && founder.IsFreeNonSlaveColonist;
        internal Precept_RoleSingle Guide => Role(ideo,false);
        internal Pawn Teacher => Guide?.ChosenPawnValue;
        internal static Precept_RoleSingle Role(Ideo culture,bool leader) =>
            culture?.PreceptsListForReading.OfType<Precept_RoleSingle>()
                .FirstOrDefault(r => leader ? r.def.leaderRole : r.def.defName == "IdeoRole_Moralist");

        public CloudFaith(Game game) { }

        public override void ExposeData()
        {
            Scribe_References.Look(ref ideo,"cloudIdeo");
            Scribe_References.Look(ref founder,"cloudFounder");
            Scribe_Values.Look(ref faith,"incense");
            Scribe_Values.Look(ref prayerTicks,"cloudPrayerTicks");
            Scribe_Values.Look(ref swordId, "cloudZhuxieId");
            Scribe_Values.Look(ref doctrineVersion,"cloudDoctrineVersion");
            Scribe_Values.Look(ref nextDaily,"nextDaily");
            Scribe_Values.Look(ref teachReady,"teachReady");
            ExposeReports();
            ExposeRequests();
            ExposeStars();
            Scribe_Collections.Look(ref missions,"missions",LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                missions ??= new();
                missions.RemoveAll(m => m?.Member == null);
            }
        }

        internal static bool Shrine(Thing altar) => altar?.Spawned == true &&
            altar.def == ListeningRoomDefs.YJZ_Decor_Crane && altar.Faction == Faction.OfPlayer;
        internal static bool Colonist(Pawn p) => p is { Spawned:true, Dead:false } && p.IsFreeNonSlaveColonist &&
            p.HomeFaction == Faction.OfPlayer && !p.IsQuestLodger() && p.RaceProps.Humanlike &&
            p.DevelopmentalStage.Adult() && p.ideo != null;
        internal static Pawn Candidate(Map map) => map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p =>
            Colonist(p) && p.TryGetComp<CompYunjianziCultivation>() is { IsYunjianzi:true, Realm:>=3 });
        internal static string FoundingBlock(Thing altar)
        {
            if (!ModsConfig.IdeologyActive || Find.IdeoManager.classicMode) return "需在启用文化系统的存档中开宗。";
            if (!Shrine(altar) || Candidate(altar.Map) == null) return "须有紫府及以上的云间子在本图主持开宗。";
            return null;
        }

        internal static Ideo Draft(Pawn god)
        {
            var memes = new List<MemeDef>{ DefDatabase<MemeDef>.GetNamed("Structure_TheistEmbodied"), Mercy, Sword };
            var culture = IdeoGenerator.GenerateIdeo(new IdeoGenerationParms(Faction.OfPlayer.def,
                disallowedPrecepts:new List<PreceptDef>{ DefDatabase<PreceptDef>.GetNamed("IdeoRelic") },
                forcedMemes:memes, forceNoWeaponPreference:true));
            culture.name = "云中道";
            culture.adjective = "云中";
            culture.memberName = "门人";
            culture.leaderTitleFemale = culture.leaderTitleMale = "云间子";
            SetDoctrine(culture);
            if (culture.foundation is IdeoFoundation_Deity deities)
                deities.SetDeities(new List<IdeoFoundation_Deity.Deity> {
                    new() { name="云间子", type="现世神明", gender=god.gender,
                        iconPath="Yunjianzi/Buildings/ListeningRoom/Crane_south" }
                });
            culture.RegenerateAllPreceptNames();
            foreach (bool leader in new[]{true,false})
            {
                var role = Role(culture,leader);
                if (role == null) continue;
                role.SetName(leader ? "云间子" : "传道者");
                role.restrictToSupremeGender = false;
                role.apparelRequirements?.Clear();
            }
            return culture;
        }

        internal bool Found(Thing altar, Pawn god, Ideo draft, string name)
        {
            var leader = Role(draft,true);
            if (Founded || FoundingBlock(altar) != null || god != Candidate(altar.Map) ||
                leader == null || Role(draft,false) == null || draft.foundation is not IdeoFoundation_Deity ||
                string.IsNullOrWhiteSpace(name) || Find.IdeoManager.IdeosListForReading.Any(i => i.name == name.Trim()))
                return false;
            draft.name = name.Trim();
            if (!Find.IdeoManager.Add(draft)) return false;
            ideo = draft;
            doctrineVersion = CurrentDoctrine;
            founder = god;
            LocateSword(god);
            nextRequest=Now+2*GenDate.TicksPerDay;
            nextDaily = Now + GenDate.TicksPerDay;
            founder.ideo.SetIdeo(ideo);
            founder.ideo.Reassure(1f);
            SeatLeader();
            Find.LetterStack.ReceiveLetter("云中开宗", CloudText.Founding.Replace("{道统名}", ideo.name),
                LetterDefOf.PositiveEvent,new TargetInfo(altar.Position,altar.Map));
            return true;
        }

        // Vanilla leader assignment also clears the leader of the previous ideoligion.
        internal void SeatLeader()
        {
            if (!Active) return;
            var leader = Role(ideo,true);
            if (leader == null || !leader.RequirementsMet(founder)) return;
            if (leader.ChosenPawnValue != founder || Faction.OfPlayer.leader != founder)
            {
                ideo.GetRole(founder)?.Unassign(founder,false);
                var previous = Faction.OfPlayer.leader;
                if (previous?.Ideo?.GetRole(previous) is Precept_RoleSingle old && old.def.leaderRole)
                    old.Assign(null,false);
                leader.Assign(founder,false);
            }
        }

        internal bool Devout(Pawn p) => Founded && p?.Ideo == ideo && p.ideo.Certainty >= 1f;
        internal int Daily
        {
            get
            {
                if (!Active) return 0;
                var locals = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists
                    .Where(p => p != founder && !missions.Any(m => m.Member == p) && p.IsFreeNonSlaveColonist && !p.IsQuestLodger() && Devout(p)).ToList();
                return locals.Sum(p => p == Teacher ? 3 : 1) + StarDaily(locals.Count);
            }
        }

        public override void GameComponentTick()
        {
            if (!Founded || Now % 2500 != 0) return;
            CheckRescue();
            if (Active)
            {
                OpenSky();
                ValidateOffering();
            }
            if (Now >= nextDaily)
            {
                nextDaily = Now + GenDate.TicksPerDay;
                int income=Daily;
                faith += income;
                if (income>0) Record("每日供奉",income);
                RetireUnclaimed();
                SeatLeader();
            }
            if (!Active)
            {
                if (HasRequest) request.GetFirstPartOfType<QuestPart_CloudPetition>()?.Check();
                return;
            }
            foreach (var m in missions)
                if (m.due <= Now && m.Member != null && m.target != null) Deliver(m);
            CheckShipments();
            CheckRequests();
        }

        internal string GuideBlock(Pawn p)
        {
            if (!Active || p == founder || !Colonist(p) || p.Ideo != ideo) return "须为本教成年自由殖民者";
            var role = Guide;
            if (role == null || !role.Active) return "本教须先有三名在籍信众";
            if (ideo.GetRole(p) != null || !role.RequirementsMet(p)) return "已有职位或不满足原版任职要求";
            return null;
        }

        internal void Appoint(Pawn p)
        {
            if (p == null || GuideBlock(p) == null) Guide?.Assign(p,false);
        }

        internal string TeachBlock(Pawn p)
        {
            if (!Active || p == founder || !Colonist(p) || Devout(p)) return "无需讲道";
            if (Now < teachReady) return "下次讲道还需 "+(teachReady-Now).ToStringTicksToPeriod();
            if (!CanTeach(Teacher,p.Map) && !CanTeach(founder,p.Map)) return "须有清醒的云间子或传道者在本图";
            return null;
        }
        private static bool CanTeach(Pawn p,Map map) => p?.Spawned == true && p.Map == map &&
            !p.Downed && !p.InMentalState && p.Awake() && !p.Drafted;

        internal void Teach(Pawn p)
        {
            if (TeachBlock(p) != null) return;
            teachReady = Now + GenDate.TicksPerDay;
            Influence(p,CanTeach(Teacher,p.Map) ? .65f : .4f);
        }

        internal void Influence(Pawn p,float power)
        {
            var before = p.ideo.Certainty;
            bool believer = p.Ideo == ideo;
            if (believer)
            {
                p.ideo.Reassure(power);
                int rank=Level(Palace.Harmony);
                if(rank>0) AdjustBelief(p,.05f*(rank+1));
            }
            else p.ideo.IdeoConversionAttempt(power,ideo);
            string result = !believer && p.Ideo == ideo ? $"改信了{ideo.name}。" :
                $"对{p.Ideo?.name}的确信度从 {before:P1} 变为 {p.ideo.Certainty:P1}。";
            Messages.Message($"{p.LabelShort}"+result,p,MessageTypeDefOf.NeutralEvent,false);
        }

        internal int RestorePrice => stored>0 ? 0 : 10;
        internal int RestorePercent => 25+(founder.TryGetComp<CompYunjianziCultivation>() is {} c &&
            c.Energy<=c.EnergyMax*.25f ? 5*Level(Palace.Moon) : 0);
        internal bool CanRestore => Active && faith >= RestorePrice &&
            founder.TryGetComp<CompYunjianziCultivation>() is { } c && c.Energy < c.EnergyMax;
        internal void Restore()
        {
            if (!CanRestore) return;
            var c = founder.TryGetComp<CompYunjianziCultivation>();
            int cost=RestorePrice;
            c.Energy += c.EnergyMax * (RestorePercent/100f);
            if (cost==0) stored--; else faith -= cost;
            Record(cost==0?"百川归元 · 储备":"百川归元",-cost);
        }
    }
}
