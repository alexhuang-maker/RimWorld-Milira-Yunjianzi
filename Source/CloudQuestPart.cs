using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    public sealed class QuestPart_CloudStory : QuestPart_RequirementsToAccept
    {
        internal string key,route,townName,camp,commander,animal,factionName,enemy;
        internal int prize,home,net;
        internal EnvoyReport author;
        internal ThingDef order;
        internal bool invitation,objectiveMet,paid,partial;
        internal string objective,reward;
        private string StoryId=>key.Substring(0,3);
        private Map Home=>Find.Maps.FirstOrDefault(m=>m.uniqueID==home && m.IsPlayerHome);
        internal string Fill(string s)=>s.Replace("{聚落}",townName??"当地人").Replace("{营地}",camp??"那座营地")
            .Replace("{求援派系}",factionName??"当地人").Replace("{敌对派系}",enemy??"当地匪帮")
            .Replace("{兽名}",animal??"野兽").Replace("{指挥官}",commander??"指挥官");

        internal void Bind(Quest q,string branch)
        {
            reward=branch;
            string Prefix(string local)=>$"Quest{q.id}."+local;
            // For F/G/I use the root's own all-signals gate, which includes
            // the actual final lord, rather than counting unrelated combat events.
            string Gate(string name)=>q.PartsListForReading.OfType<QuestPart_PassAll>()
                .FirstOrDefault(p=>p.inSignals.Contains(Prefix(name)))?.outSignal;
            objective=route switch {
                "A"=>Prefix("settlement.TradeRequestFulfilled"),
                "B"=>Prefix("site.AllEnemiesDefeated"),
                "C"=>Prefix("monumentMarker.MonumentCompleted"),
                "D"=>q.GetFirstPartOfType<QuestPart_BegForItems>()?.outSignalItemsReceived,
                "E"=>Prefix("pickupShipThing.SentSatisfied"),
                "F"=>Gate("ManhuntersArrived"), "G"=>Gate("AllRaidsSent"),
                "H"=>Prefix("site.NoActiveThreats"), "I"=>Gate("cluster.AllEnemiesDefeated"),
                "K"=>Prefix("QuestSuccess"), _=>null
            };
        }

        private CloudOffer Recheck()
        {
            if (Home==null) return null;
            var job=CloudJob.All.Single(j=>j.Id==StoryId);
            var offer=new CloudOffer(job,author,Home){route=route[0],item=order};
            return offer.Available() && (route!="D" || offer.count==net) ? offer : null;
        }
        public override bool ShowInRequirementBox=>false;
        public override AcceptanceReport CanAccept()
        {
            // The UI calls this on repaint. Never roll a new quest or search the world here.
            if (invitation && (Home==null || route=="H" && !CloudFaith.CanDepart(Home)))
                return "当前家园或委托条件不再满足。";
            return true;
        }

        public override void Notify_QuestSignalReceived(Signal signal)
        {
            if (quest.State!=QuestState.Ongoing || paid) return;
            if (invitation && signal.tag==quest.InitiateSignal)
            {
                var native=Recheck()?.Generate();
                quest.hiddenInUI=true;
                quest.End(QuestEndOutcome.Unknown,false);
                if (native==null)
                {
                    Messages.Message("委托条件已改变，本次未成行。",MessageTypeDefOf.RejectInput,false);
                    return;
                }
                CloudFaith.Instance.request=native;
                Find.QuestManager.Add(native);
                Messages.Message(native.name, null, MessageTypeDefOf.NeutralEvent,native);
            }
        }

        internal void Observe(string tag)
        {
            if (paid || invitation || tag==null) return;
            if (route=="K" && tag==$"Quest{quest.id}.rescueShuttle.SentUnsatisfied") partial=true;
            if (tag==objective) objectiveMet=true;
            if (!objectiveMet) return;
            if (route=="D" || (route is "G" or "I" && tag==reward)) Award();
        }

        internal void Award()
        {
            var f=CloudFaith.Instance;
            if (paid || invitation || !quest.EverAccepted || !objectiveMet || f==null ||
                f.rewarded.Contains(quest.id) || f.completed.Contains(StoryId)) return;
            f.completed.Add(StoryId);
            f.rewarded.Add(quest.id);
            f.faith+=prize;
            f.Record("门人来信",prize);
            paid=true;
        }

        internal void Finished(QuestEndOutcome result)
        {
            if (invitation || !quest.EverAccepted) return;
            if (result==QuestEndOutcome.Success && route is not ("G" or "I" or "D")) Award();
            var story=CloudStory.Read(key);
            string line=paid ? Fill(partial && !story.Partial.NullOrEmpty()?story.Partial:story.Success)+$"\n\n香火 +{prize}"
                : result==QuestEndOutcome.Fail && !story.Failure.NullOrEmpty() ? Fill(story.Failure) : null;
            if (line.NullOrEmpty()) return;
            var letter=Find.LetterStack.LettersListForReading.OfType<ChoiceLetter>()
                .LastOrDefault(l=>l.quest==quest && l.arrivalTick==CloudFaith.Now &&
                    l.def!=IncidentDefOf.GiveQuest_Random.letterDef && l is not ChoiceLetter_ChoosePawn);
            if (letter!=null) letter.Text=letter.Text+"\n\n"+line;
            else if (paid) Find.LetterStack.ReceiveLetter(quest.name,line,LetterDefOf.PositiveEvent,null,null,quest);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref key,"story");
            Scribe_Values.Look(ref route,"template");
            Scribe_Values.Look(ref townName,"town");
            Scribe_Values.Look(ref camp,"camp");
            Scribe_Values.Look(ref factionName,"senderFaction");
            Scribe_Values.Look(ref enemy,"enemy");
            Scribe_Values.Look(ref commander,"commander");
            Scribe_Values.Look(ref animal,"animal");
            Scribe_Values.Look(ref prize,"offering");
            Scribe_Values.Look(ref net,"net");
            Scribe_Values.Look(ref home,"home");
            Scribe_Values.Look(ref invitation,"invitation");
            Scribe_Values.Look(ref paid,"paid");
            Scribe_Values.Look(ref objectiveMet,"objectiveMet");
            Scribe_Values.Look(ref partial,"casualties");
            Scribe_Values.Look(ref objective,"objectiveSignal");
            Scribe_Values.Look(ref reward,"rewardSignal");
            Scribe_Defs.Look(ref order,"order");
            Scribe_Deep.Look(ref author,"author");
        }
    }

    // End can run synchronously inside an earlier vanilla part. Record the
    // triggering event first without changing any part indices or signal names.
    [HarmonyPatch(typeof(Quest),nameof(Quest.Notify_SignalReceived))]
    internal static class CloudStorySignal
    {
        private static void Prefix(Quest __instance,Signal signal)
        {
            if (__instance.State!=QuestState.Ongoing || signal.tag==null || !signal.tag.StartsWith("Quest",System.StringComparison.Ordinal)) return;
            __instance.GetFirstPartOfType<QuestPart_CloudStory>()?.Observe(signal.tag);
        }
    }

    [HarmonyPatch(typeof(Quest),nameof(Quest.End))]
    internal static class CloudQuestEnd
    {
        private static void Prefix(Quest __instance,out QuestPart_CloudStory __state) =>
            __state=__instance.Historical?null:__instance.GetFirstPartOfType<QuestPart_CloudStory>();
        private static void Postfix(QuestPart_CloudStory __state,QuestEndOutcome outcome)=>__state?.Finished(outcome);
    }

    [HarmonyPatch(typeof(IdeoUtility),nameof(IdeoUtility.Notify_QuestCleanedUp))]
    internal static class CloudOfferCharity
    {
        private static bool Prefix(Quest quest)=>quest.EverAccepted || quest.GetFirstPartOfType<QuestPart_CloudStory>()==null;
    }
}
