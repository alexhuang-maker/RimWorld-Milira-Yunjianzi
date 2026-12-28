using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI.Group;

namespace Yunjianzi
{
    public sealed partial class CloudFaith
    {
        internal Quest rescue;
        internal bool rescueOffered, rescuePaid;
        int nextRescue;
        internal const int FoundingGift=60;
        private void ExposeRescue()
        {
            Scribe_References.Look(ref rescue,"cloudShelter");
            Scribe_Values.Look(ref rescueOffered,"cloudShelterOffered");
            Scribe_Values.Look(ref rescuePaid,"cloudShelterPaid");
            Scribe_Values.Look(ref nextRescue,"cloudShelterCheck");
        }
        internal static bool Maid(Pawn p)=>p is {Dead:false,gender:Gender.Female} &&
            p.kindDef.defName=="Kiiro_Maid" && p.ageTracker.AgeBiologicalYears is >=22 and <=30 &&
            p.story?.Adulthood?.defName is "Kiiro_BackstoryAdult_37" or "Kiiro_BackstoryAdult_38" &&
            p.ideo!=null && p.skills?.GetSkill(SkillDefOf.Social) is
                {TotallyDisabled:false,Level:<=SkillRecord.MaxLevel-7,levelInt:<=SkillRecord.MaxLevel-7};

        internal static Map ShelterHome=>Find.Maps.Where(m=>m.IsPlayerHome && !m.IsPocketMap &&
            m.Tile.LayerDef.SurfaceTiles && PawnsArrivalModeDefOf.EdgeWalkIn.Worker.CanUseOnMap(m))
            .OrderByDescending(m=>m==Instance.founder.Map).FirstOrDefault();
        internal void CheckRescue()
        {
            if(rescue!=null)
            {
                if(!rescue.Historical)rescue.GetFirstPartOfType<QuestPart_CloudShelter>()?.Check();
                return;
            }
            if(rescueOffered||rescuePaid||!Active||Now<nextRescue)return;
            nextRescue=Now+GenDate.TicksPerDay;
            var kind=DefDatabase<PawnKindDef>.GetNamedSilentFail("Kiiro_Maid");
            if(kind==null||Faction.OfAncientsHostile==null||
                DefDatabase<BackstoryDef>.GetNamedSilentFail("Kiiro_BackstoryAdult_37")==null||
                DefDatabase<BackstoryDef>.GetNamedSilentFail("Kiiro_BackstoryAdult_38")==null||
                ShelterHome is not Map home)return;
            var p=PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind,forceGenerateNewPawn:true,
                canGeneratePawnRelations:false,validatorPostGear:Maid,fixedGender:Gender.Female,forbidAnyTitle:true));
            if(!Maid(p))
            {
                if(p!=null&&!p.IsWorldPawn())Find.WorldPawns.PassToWorld(p,PawnDiscardDecideMode.Discard);
                return;
            }
            if(!p.IsWorldPawn())Find.WorldPawns.PassToWorld(p);
            p.relations.everSeenByPlayer=true;
            string job=p.story.Adulthood.defName=="Kiiro_BackstoryAdult_37"?"女仆":"见习女仆";
            string name=p.LabelShort;
            var q=Quest.MakeRaw();
            q.root=DefDatabase<QuestScriptDef>.GetNamed("YJZ_CloudShelter");
            q.name="绮罗来投";
            q.description="{推荐接取！}\n"+$"绮罗{job}{name}不堪原主人的虐待，逃了出来，希望你能收留她。\n\n"+
                "她原先在一名帝国贵族家中做工。趁看守换班，她带着几件衣物离开了府邸。原主人派出的私兵正在沿路搜寻她。\n\n"+
                $"接取任务后，{name}将投奔你的殖民地。保护她并击退追兵，她便会留下，成为{ideo.name}的虔诚信徒。\n\n"+
                $"没有接取时限。两名私兵将在她抵达四小时后追来。此事不影响派系好感。\n救下{name}后，社交 +7，热情为双火。初次供奉可得 {FoundingGift} 点香火。";
            q.acceptanceExpireTick=-1;
            q.points=StorytellerUtility.DefaultThreatPointsNow(home);
            q.AddPart(new QuestPart_PawnsArrive {inSignal=q.InitiateSignal,mapParent=home.Parent,
                pawns=new List<Pawn>{p},arrivalMode=PawnsArrivalModeDefOf.EdgeWalkIn,joinPlayer=true,
                sendStandardLetter=false});
            q.AddPart(new QuestPart_CloudShelter {maid=p});
            rescue=q;
            rescueOffered=true;
            Find.QuestManager.Add(q);
            QuestUtility.SendLetterQuestAvailable(q);
        }
    }

    // An independent quest. Never occupy the register's timed invitation slot.
    public sealed class QuestPart_CloudShelter : QuestPart_RequirementsToAccept
    {
        internal Pawn maid;
        internal List<Pawn> guards=new();
        internal int pursuit=-1;
        MapParent destination;
        internal bool deployed;
        public override bool ShowInRequirementBox=>false;
        public override IEnumerable<Dialog_InfoCard.Hyperlink> Hyperlinks
        {
            get { if(maid is {Destroyed:false})yield return new Dialog_InfoCard.Hyperlink(maid); }
        }
        public override bool QuestPartReserves(Pawn p)=>p==maid||guards.Contains(p);
        public override AcceptanceReport CanAccept()
        {
            if(maid==null||maid.Dead||maid.Spawned||!CloudFaith.Instance.Active)return "道统或求援者暂不可用。";
            if(CloudFaith.ShelterHome==null||Faction.OfAncientsHostile==null)return "需要可供步行抵达的地表家园。";
            return true;
        }
        public override void PreQuestAccept()
        {
            quest.GetFirstPartOfType<QuestPart_PawnsArrive>().mapParent=CloudFaith.ShelterHome?.Parent;
        }
        public override void Notify_QuestSignalReceived(Signal signal)
        {
            if(signal.tag!=quest.InitiateSignal||quest.State!=QuestState.Ongoing||pursuit>=0)return;
            var arrival=quest.GetFirstPartOfType<QuestPart_PawnsArrive>();
            arrival.inSignal=null;
            if(maid?.Spawned!=true||maid.Dead){quest.End(QuestEndOutcome.Fail);return;}
            destination=maid.Map.Parent;
            pursuit=CloudFaith.Now+4*GenDate.TicksPerHour;
            Find.LetterStack.ReceiveLetter("绮罗来投",$"{maid.LabelShort}已抵达。原主人的两名私兵将在四小时后赶到。请保护她。",
                LetterDefOf.NeutralEvent,maid,null,quest);
        }
        public override string DescriptionPart=>quest.State!=QuestState.Ongoing?null:deployed?
            "保护来投者并击退私兵。":$"距私兵抵达约 {Math.Max(0,pursuit-CloudFaith.Now).ToStringTicksToPeriod()}。";
        internal void Decline()
        {
            if(quest.State==QuestState.NotYetAccepted)quest.End(QuestEndOutcome.InvalidPreAcceptance,false);
        }
        internal void Check()
        {
            if(quest.Historical)return;
            if(maid==null||maid.Dead||maid.Destroyed)
            {
                if(quest.EverAccepted)quest.End(QuestEndOutcome.Fail);else Decline();
                return;
            }
            if(quest.State!=QuestState.Ongoing||pursuit<0)return;
            if(!maid.IsFreeNonSlaveColonist||destination?.Map is not Map map)
            {
                quest.End(QuestEndOutcome.Fail);return;
            }
            if(!deployed)
            {
                if(CloudFaith.Now<pursuit||!RCellFinder.TryFindRandomPawnEntryCell(out var entry,map,.5f))return;
                // Never assign a member of the Empire, even for a single tick.
                var faction=Faction.OfAncientsHostile;
                var type=DefDatabase<PawnKindDef>.GetNamedSilentFail("Empire_Fighter_Trooper")??
                    DefDatabase<PawnKindDef>.GetNamed("Mercenary_Gunner");
                if(faction==null)return;
                for(int i=0;i<2;i++)
                {
                    var soldier=PawnGenerator.GeneratePawn(new PawnGenerationRequest(type,faction,
                        forceGenerateNewPawn:true,canGeneratePawnRelations:false,mustBeCapableOfViolence:true,
                        forbidAnyTitle:true));
                    GenSpawn.Spawn(soldier,CellFinder.RandomClosewalkCellNear(entry,map,5),map);
                    guards.Add(soldier);
                }
                deployed=true;
                LordMaker.MakeNewLord(faction,new LordJob_AssaultColony(faction,canKidnap:false,canSteal:false),map,guards);
                Find.LetterStack.ReceiveLetter("私兵追至","两名私兵奉原主人之命追来。帝国并未下令通缉她。",
                    LetterDefOf.ThreatBig,guards[0],null,quest);
                return;
            }
            if(guards.Any(p=>p is {Dead:false,Downed:false} && p.MapHeld==map && p.HostileTo(Faction.OfPlayer)))return;
            var f=CloudFaith.Instance;
            if(f.rescue!=quest||f.rescuePaid||!f.Active||maid.MapHeld!=map)return;
            f.rescuePaid=true;
            f.Embrace(maid,1f);
            f.Admit(maid,true);
            var social=maid.skills.GetSkill(SkillDefOf.Social);
            social.Level=Math.Min(SkillRecord.MaxLevel,social.levelInt+7);
            social.passion=Passion.Major;
            f.faith+=CloudFaith.FoundingGift;
            f.Record("绮罗来投",CloudFaith.FoundingGift);
            quest.End(QuestEndOutcome.Success,false);
            Find.LetterStack.ReceiveLetter("绮罗入道",$"{maid.LabelShort}决定留下，成为{f.ideo.name}的虔诚信徒。社交 +7，双火。香火 +{CloudFaith.FoundingGift}。",
                LetterDefOf.PositiveEvent,maid,null,quest);
        }
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref maid,"applicant");
            Scribe_References.Look(ref destination,"home");
            Scribe_Collections.Look(ref guards,"guards",LookMode.Reference);
            Scribe_Values.Look(ref pursuit,"pursuit",-1);
            Scribe_Values.Look(ref deployed,"deployed");
            if(Scribe.mode==LoadSaveMode.PostLoadInit)guards??=new();
        }
    }
}
