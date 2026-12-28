using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    internal sealed class EnvoyReport : IExposable
    {
        internal string name;
        internal int id;
        internal CloudDuty duty;
        internal ThingDef product;
        internal List<int> levels = new(), passions = new();
        internal static readonly string[] Skills = { "Mining","Construction","Plants","Cooking","Shooting","Artistic",
            "Medicine","Animals","Social","Intellectual","Crafting" };
        internal int Level(string skill) => levels[Array.IndexOf(Skills,skill)];
        internal int Passion(string skill) => passions[Array.IndexOf(Skills,skill)];
        public EnvoyReport() { }
        internal EnvoyReport(CloudMission m, CloudDuty performed)
        {
            Pawn p=m.Member;
            id=p.thingIDNumber;
            name=p.LabelShort;
            duty=performed;
            product=m.target;
            foreach (string key in Skills)
            {
                var skill=DefDatabase<SkillDef>.GetNamed(key);
                int level=CloudHarvest.Level(p,skill);
                levels.Add(level);
                passions.Add(level < 0 ? 0 : (int)p.skills.GetSkill(skill).passion);
            }
        }
        public void ExposeData()
        {
            Scribe_Values.Look(ref id,"pawnId");
            Scribe_Values.Look(ref name,"name");
            Scribe_Values.Look(ref duty,"duty");
            Scribe_Defs.Look(ref product,"product");
            Scribe_Collections.Look(ref levels,"levels",LookMode.Value);
            Scribe_Collections.Look(ref passions,"passions",LookMode.Value);
        }
    }

    internal sealed class CloudReport : IExposable
    {
        internal int id,home,incense;
        internal string name,detail;
        public void ExposeData()
        {
            Scribe_Values.Look(ref id,"id");
            Scribe_Values.Look(ref home,"home");
            Scribe_Values.Look(ref incense,"incense");
            Scribe_Values.Look(ref name,"name");
            Scribe_Values.Look(ref detail,"detail");
        }
    }

    internal sealed class CloudCargo : IExposable
    {
        internal int home,count;
        internal bool ready;
        internal ThingDef product;
        public void ExposeData()
        {
            Scribe_Values.Look(ref home,"home");
            Scribe_Values.Look(ref count,"count");
            Scribe_Values.Look(ref ready,"ready");
            Scribe_Defs.Look(ref product,"product");
        }
        public override string ToString() => $"{product?.label} ×{count}";
    }

    public sealed partial class CloudFaith
    {
        internal const int SummaryInterval=5*GenDate.TicksPerDay;
        internal int remainder,nextSummary,nextRetry;
        internal bool donate;
        internal string lastReport;
        internal List<CloudCargo> freight=new();
        internal List<CloudReport> reports=new();
        private void ExposeReports()
        {
            Scribe_Values.Look(ref remainder,"offeringTenths");
            Scribe_Values.Look(ref nextSummary,"nextSummary");
            Scribe_Values.Look(ref nextRetry,"shipmentRetry");
            Scribe_Values.Look(ref donate,"leaveGifts");
            Scribe_Values.Look(ref lastReport,"lastSummary");
            Scribe_Collections.Look(ref freight,"freight",LookMode.Deep);
            Scribe_Collections.Look(ref reports,"reports",LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                reports ??= new();
                freight ??= new();
            }
        }
        void RestartBatch()
        {
            lastBatch=Now;
            nextSummary=Now+BatchPeriod;
        }
        internal void QueueGoods(int home, ThingDef product,int amount)
        {
            if (product==null || amount<=0) return;
            if (nextSummary==0) RestartBatch();
            var pack=freight.FirstOrDefault(p=>!p.ready && p.home==home && p.product==product);
            if (pack==null) freight.Add(pack=new CloudCargo {home=home,product=product});
            pack.count+=amount;
        }

        // Cargo is owned by the register even after recall. A retry never calls Deliver.
        private void Ship()
        {
            foreach (var group in freight.Where(p=>p.ready && p.product!=null).GroupBy(p=>p.home).ToList())
            {
                if (!CloudHarvest.Landing(group.Key,out var map,out var cell)) continue;
                var pod=new ActiveTransporterInfo();
                float capacity=150f;
                foreach (var row in group)
                {
                    float mass=Math.Max(.001f,row.product.GetStatValueAbstract(StatDefOf.Mass));
                    while (row.count>0)
                    {
                        if (capacity<mass && pod.innerContainer.Count>0)
                        {
                            DropPodUtility.MakeDropPodAt(cell,map,pod);
                            pod=new ActiveTransporterInfo();
                            capacity=150;
                        }
                        int n=Math.Min(row.count,Math.Max(1,(int)(capacity/mass)));
                        CloudHarvest.Pack(pod,row.product,n);
                        capacity-=n*mass;
                        row.count-=n;
                    }
                }
                if (pod.innerContainer.Count>0) DropPodUtility.MakeDropPodAt(cell,map,pod);
            }
            freight.RemoveAll(r=>r.count==0);
            nextRetry=freight.Any(r=>r.ready) ? Now+GenDate.TicksPerDay : 0;
        }

        internal void CheckShipments()
        {
            if (nextSummary==0) RestartBatch();
            if (Now<nextSummary)
            {
                if (nextRetry!=0 && Now>=nextRetry) Ship();
                return;
            }
            RestartBatch();
            var report=reports.RandomElementWithFallback();
            int paid=reports.Sum(r=>r.incense);
            string tale="";
            if (report!=null)
            {
                int n=Rand.Range(0,CloudDispatchLetter.Anecdotes.Length);
                tale=CloudDispatchLetter.Anecdotes[n].Replace("{门人}",report.name);
                var item=n switch {0=>ThingDef.Named("Chemfuel"),1=>ThingDefOf.MedicineIndustrial,
                    2=>ThingDefOf.Silver,_=>ThingDefOf.ComponentIndustrial};
                if (donate)
                {
                    int gift=3*Realm;
                    paid+=gift;
                    faith+=gift;
                    Record("谢礼留给当地",gift);
                    tale+=$"\n留给当地 · 香火 +{gift}";
                }
                else QueueGoods(report.home,item,Math.Max(1,(int)(25*Realm/item.BaseMarketValue)));
            }
            var cargo=string.Join("、",freight.Where(r=>!r.ready).Select(p=>p.ToString()));
            foreach (var row in freight) row.ready=true;
            Ship();
            if (report==null) return;
            int people=reports.Select(r=>r.id).Distinct().Count();
            var note=freight.Count==0 ? "物资已发运。" : "暂无安全落点，待运物资将择日再送。";
            string period=BatchPeriod==SummaryInterval?"这五日":$"这 {BatchPeriod/GenDate.TicksPerDay} 日";
            string text=$"{period}共有 {people} 位在外门人回报，合计入账香火 {paid} 点。{cargo}。{note}\n\n{tale}";
            lastReport=text+"\n\n"+string.Join("\n",reports.Select(r=>r.detail));
            reports.Clear();
            Find.LetterStack.ReceiveLetter("门人近况",text,LetterDefOf.NeutralEvent);
        }
    }
}
