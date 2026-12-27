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

        internal static void Send(CloudMission m,Map map,IntVec3 spot,string title,string report,int realm,CloudDuty duty)
        {
            var stories = new List<(string name,string story,string share,string keep,ThingDef item)>();
            if (CloudHarvest.Minerals.Contains(m.target))
            {
                stories.Add(("井底回声","废井里有人敲了三下。我也敲了三下。等了半天，爬出来个抱着工具箱的老矿工。他说自己在井下待了两天，把箱里最好的零件挑出来给了我。","替他修好绞盘","收下零件",ThingDefOf.ComponentIndustrial));
                stories.Add(("石中鹤","切开一块顽石，石心竟有一只展翅的白鹤。矿工们围着看了整整一夜，想把它刻成路碑，给晚归的人认路。","立碑指路","送回原玉",ThingDefOf.Jade));
            }
            else
            {
                stories.Add(("借一碗春天","入冬前借给山下一碗种子，今天他们还了整整一车。赶车的小姑娘说，邻村也想借一个春天。","把种子送去邻村","收下新粮",ThingDef.Named("RawRice")));
                stories.Add(("草药师的账","游医留下半箱药，说是还十年前欠云间子的诊金。可我细问才知道，那年救他的是只白鹤。他坚持说这笔账算在咱们头上。","请他沿途义诊","收下草药",ThingDefOf.MedicineHerbal));
            }
            if (duty == CloudDuty.Preach)
                stories.Add(("一席空位","渡口搭了座小讲堂，每次都给云间子留着头一排。今天一只湿漉漉的白鹤坐了上去。散席后，船家坚持把三日的渡资都交给我。","替过路人付渡资","收下渡资",ThingDefOf.Silver));
            if (duty == CloudDuty.Explore)
                stories.Add(("未寄出的信","遗迹的信箱亮了一下。里面躺着一枚仍在运转的核心，寄件人那一栏刻着「等星星回来的人」。装上它，灯塔也许还能再亮一百年。","重燃灯塔","带走核心",ThingDefOf.ComponentSpacer));
            var story = duty != CloudDuty.Gather && Rand.Bool ? stories[stories.Count-1] : stories.RandomElement();
            var def = DefDatabase<LetterDef>.GetNamed("YJZ_CloudDispatch");
            var letter = (CloudDispatchLetter)LetterMaker.MakeLetter(title+" · "+story.name,
                "「"+story.story+"」\n\n"+report+"\n\n门人另有一事请示，如何处置这份谢礼？",
                def,new LookTargets(new TargetInfo(spot,map)));
            letter.envoyId = m.Member.thingIDNumber;
            letter.home = map.uniqueID;
            letter.gift = story.item;
            letter.share = story.share;
            letter.keep = story.keep;
            letter.incense = 3*realm;
            letter.count = Math.Max(1,(int)(25*realm/story.item.BaseMarketValue));
            Find.LetterStack.ReceiveLetter(letter);
        }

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
