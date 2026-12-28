using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    // The regular shipment never waits on a reply. The optional gift belongs
    // to the letter, so even a recall before opening it leaves a valid choice.
    public sealed class CloudDispatchLetter : ChoiceLetter
    {
        internal int envoyId;
        private int home, count, incense;
        private ThingDef gift;
        private string share, keep;

        // Only unresolved pre-migration letters use Choices and Resolve.
        internal static readonly string[] Anecdotes =
        {
            "{门人}帮一处前哨站修好了停摆半月的风力发电机。站长没留客套话，临走往行囊里塞了两罐封口完好的化合燃料。",
            "{门人}在荒原驿站替一名伤口感染的商队护卫清创换药。烧退后，对方把身上仅剩的半盒工业医药硬留在了桌角。",
            "{门人}帮附近聚落重新校了水井滤芯。走时没人相送，只见井台边的石柱上被人拿漆歪歪扭扭涂了个白鹤记号。",
            "{门人}在旧废墟边捡回几块未锈透的组件，顺手给路过的一支拾荒队指了条绕开虫巢的近道。",
        };

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref envoyId,"envoy");
            Scribe_Values.Look(ref home,"home");
            Scribe_Values.Look(ref count,"count");
            Scribe_Values.Look(ref incense,"incense");
            Scribe_Defs.Look(ref gift,"gift");
            Scribe_Values.Look(ref share,"share");
            Scribe_Values.Look(ref keep,"keep");
        }

        public override IEnumerable<DiaOption> Choices
        {
            get
            {
                if (ArchivedOnly) { yield return Option_Close; yield break; }
                yield return new DiaOption($"{share}　香火 +{incense}") { action=() => Resolve(true),resolveTree=true };
                if (gift != null)
                    yield return new DiaOption($"{keep}　空投 {gift.label} ×{count}") { action=() => Resolve(false),resolveTree=true };
                if (lookTargets.IsValid()) yield return Option_JumpToLocationAndPostpone;
                yield return Option_Postpone;
            }
        }

        internal void Resolve(bool giveAway)
        {
            if (ArchivedOnly) return;
            if (giveAway)
            {
                CloudFaith.Instance.faith += incense;
                CloudFaith.Instance.Record("旧信谢礼",incense);
                Messages.Message($"{share}，香火 +{incense}。",MessageTypeDefOf.PositiveEvent,false);
            }
            else
            {
                if (gift == null || !CloudHarvest.Landing(home,out var map,out var cell))
                {
                    Messages.Message("暂无安全落点。来信已保留，可稍后再答。",MessageTypeDefOf.RejectInput,false);
                    return;
                }
                var pod = new ActiveTransporterInfo();
                CloudHarvest.Pack(pod,gift,count);
                DropPodUtility.MakeDropPodAt(cell,map,pod);
                Messages.Message($"谢礼已抵达，{gift.label} ×{count}。",new TargetInfo(cell,map),MessageTypeDefOf.PositiveEvent,false);
            }
            Find.LetterStack.RemoveLetter(this);
        }
    }
}
