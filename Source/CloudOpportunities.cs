using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;

namespace Yunjianzi
{
    // A report is a snapshot of a completed trip, never the worker's new assignment.
    internal sealed record CloudJob(string Id, int Stage, char Template, int Offering, string Primary)
    {
        internal static readonly CloudJob[] All = {
            new("Z01",3,'A',6,"Mining"), new("Z02",3,'A',6,"Plants"),
            new("Z03",3,'B',15,"Mining"), new("Z04",3,'C',10,"Construction"),
            new("J01",4,'D',10,"Medicine"), new("J02",4,'E',18,"Animals"),
            new("J03",4,'F',15,"Animals"), new("J04",4,'B',20,"Social"),
            new("J05",4,'G',24,"Social"), new("H01",5,'H',35,"Intellectual"),
            new("H02",5,'I',45,"Crafting"), new("H03",5,'K',40,"Medicine")
        };

        internal int Weight(EnvoyReport r)
        {
            int L(string s)=>r.Level(s);
            bool gather=r.duty==CloudDuty.Gather, preach=r.duty==CloudDuty.Preach, explore=r.duty==CloudDuty.Explore;
            bool ore=gather && CloudHarvest.Minerals.Contains(r.product);
            bool crop=gather && !ore && CloudHarvest.Crops.Contains(r.product);
            (bool valid,bool preferred)=Id switch {
                "Z01" => (ore,L("Construction")>=6 || r.product==ThingDefOf.Steel),
                "Z02" => (crop,L("Cooking")>=6 || r.product?.defName=="RawRice"),
                "Z03" => (ore && (L("Mining")>=6 || L("Shooting")>=6),r.product==ThingDefOf.Gold || r.product==ThingDefOf.Jade),
                "Z04" => (gather && (L("Construction")>=5 || L("Artistic")>=5),L("Construction")>=10),
                "J01" => (preach && L("Medicine")>=6,L("Medicine")>=10),
                "J02" => (crop && L("Animals")>=6,L("Plants")>=8),
                "J03" => (gather && (L("Animals")>=5 || L("Shooting")>=7),L("Animals")>=5 && L("Shooting")>=7),
                "J04" => (preach && L("Social")>=8,L("Intellectual")>=6),
                "J05" => (preach && (L("Social")>=6 || L("Shooting")>=8),L("Shooting")>=10),
                "H01" => (explore && (L("Intellectual")>=8 || L("Construction")>=10),L("Intellectual")>=12),
                "H02" => (explore && (L("Crafting")>=8 || L("Intellectual")>=10),L("Crafting")>=12),
                "H03" => (preach && (L("Medicine")>=8 || L("Social")>=10),L("Medicine")>=8 && L("Social")>=8),
                _ => (false,false)
            };
            return valid ? 1+(preferred?2:0)+(L(Primary)>=0?r.Passion(Primary):0) : 0;
        }

        internal char Route(bool royal,bool empire) => Template switch {
            'C' or 'E' when !royal => 'A', 'F' or 'G' when !royal => 'B',
            'I' when !royal => 'H', 'K' when !royal || !empire => 'A', _=>Template
        };
        internal (ThingDef item,int gross,int net) Order(EnvoyReport r)
        {
            int units=r.Level(Primary) switch { >=12=>2,>=6=>3,_=>4 };
            return Id switch {
                "Z01"=>(ThingDefOf.Steel,120,30*units),
                "Z02"=>(ThingDef.Named("RawRice"),300,75*units),
                "Z04"=>(ThingDefOf.WoodLog,120,120),
                "J01"=>(ThingDefOf.MedicineHerbal,15,15),
                "J02"=>(ThingDef.Named("Hay"),300,300),
                "H03"=>(ThingDefOf.MedicineIndustrial,12,12),
                _=>(null,0,0)
            };
        }
    }

    public sealed partial class CloudFaith
    {
        internal int nextRequest,lastTown;
        internal Quest request;
        internal List<string> completed=new();
        internal List<int> rewarded=new();
        private void ExposeRequests()
        {
            Scribe_Values.Look(ref nextRequest,"nextCloudRequest");
            Scribe_Values.Look(ref lastTown,"cloudLastSettlement");
            Scribe_References.Look(ref request,"cloudRequest");
            Scribe_Collections.Look(ref completed,"cloudStories",LookMode.Value);
            Scribe_Collections.Look(ref rewarded,"cloudRewards",LookMode.Value);
            if (Scribe.mode==LoadSaveMode.PostLoadInit)
            {
                completed ??=new();
                rewarded ??=new();
            }
        }
        internal bool HasRequest=>request!=null && !request.Historical;
        internal static bool CanDepart(Map map) => map?.IsPlayerHome==true && map.Tile.LayerDef.SurfaceTiles && map.Tile.LayerDef.canFormCaravans &&
            map.mapPawns.FreeColonistsSpawned.Any(p=>Colonist(p) && !p.Downed && !p.InMentalState && !p.Drafted && p.Awake());
        internal void CheckRequests()
        {
            if (HasRequest) request.GetFirstPartOfType<QuestPart_CloudPetition>()?.Check();
            if (Now<nextRequest) return;
            if (HasRequest) { nextRequest=Now+GenDate.TicksPerDay; return; }
            var home=Find.Maps.Where(m=>m.IsPlayerHome && !m.IsPocketMap)
                .OrderByDescending(m=>CanDepart(m)).ThenByDescending(m=>m==founder.Map).FirstOrDefault();
            bool sent=home!=null && (RequestEnvoy(home) || RequestTown(home));
            foreach(var m in missions) m.opportunity=null;
            nextRequest=Now+(sent ? (missions.Any(m=>m.duty==CloudDuty.Preach)?6:8) : 1)*GenDate.TicksPerDay;
        }

        internal bool RequestEnvoy(Map map)
        {
            var candidates=missions.Where(m=>m.opportunity!=null && m.opportunity.id==m.Member?.thingIDNumber)
                .OrderBy(m=>m.lastLetter).ThenBy(m=>Rand.Value).ToArray();
            foreach (var m in candidates)
            {
                var r=m.opportunity;
                var jobs=CloudJob.All.Where(j=>Realm>=j.Stage && !completed.Contains(j.Id) && j.Weight(r)>0).ToList();
                while(jobs.Count>0)
                {
                    var job=jobs.RandomElementByWeight(j=>j.Weight(r));
                    jobs.Remove(job);
                    var offer=new CloudOffer(job,r,map);
                    if (!offer.TryCreate(out var quest)) continue;
                    m.lastLetter=Now;
                    Publish(quest);
                    return true;
                }
            }
            return false;
        }
        internal void Publish(Quest quest)
        {
            request=quest;
            Find.QuestManager.Add(quest);
            QuestUtility.SendLetterQuestAvailable(quest);
        }
        internal Quest Invitation(Map map,string title,string description,QuestPart part)
        {
            var q=Quest.MakeRaw();
            q.root=DefDatabase<QuestScriptDef>.GetNamed("YJZ_CloudInvitation");
            q.name=title;
            q.description=description;
            q.points=StorytellerUtility.DefaultThreatPointsNow(map);
            q.acceptanceExpireTick=Now+5*GenDate.TicksPerDay;
            q.AddPart(part);
            return q;
        }
    }
}
