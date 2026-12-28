using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CloudFaith
    {
        internal Command_Action RestoreCommand()
        {
            var cmd=new Command_Action {
                defaultLabel="百川归元",icon=CloudStarWindow.Crest,
                defaultDesc=$"回复灵力上限的 {RestorePercent}%。优先使用储备，余 {stored} 次。无储备时消耗 10 香火，现有 {faith}。",
                action=()=>WarnBefore(RestorePrice,Restore)
            };
            if (!CanRestore) cmd.Disable(faith<RestorePrice?"香火不足":"灵力已满");
            return cmd;
        }

        // Reassure scales its argument by pawn stats. Star powers grant fixed percentage points.
        static readonly AccessTools.FieldRef<Pawn_IdeoTracker,float> Certainty =
            AccessTools.FieldRefAccess<Pawn_IdeoTracker,float>("certaintyInt");
        internal void Embrace(Pawn p,float strength)
        {
            if(p.Ideo!=ideo)p.ideo.SetIdeo(ideo);
            Certainty(p.ideo)=Mathf.Clamp01(strength);
        }
        void AdjustBelief(Pawn p,float change)=>Embrace(p,p.ideo.Certainty+change);
        internal IEnumerable<Pawn> Listeners(Thing altar,bool converts)
        {
            if(!Active||!Shrine(altar))yield break;
            foreach(var p in altar.Map.mapPawns.AllPawnsSpawned)
            {
                if(p.Dead||!p.RaceProps.Humanlike||p.DevelopmentalStage.Baby()||p.IsQuestLodger()||
                    p.ideo==null||!p.IsPrisonerOfColony&&!p.IsSlaveOfColony&&
                    !(p.IsFreeNonSlaveColonist&&p.HomeFaction==Faction.OfPlayer))continue;
                if(converts ? p.Ideo!=ideo : p.Ideo==ideo&&!Devout(p))yield return p;
            }
        }

        internal CloudDuty HarvestDuty(CloudDuty duty)=>
            duty==CloudDuty.Preach && fullUntil>Now ? CloudDuty.Gather : duty;
        internal string DutyDetails(CloudDuty duty)=>HarvestDuty(duty)==duty?CloudHarvest.Details(duty):
            $"引路生效中 · { (fullUntil-Now).ToStringTicksToPeriod() }内回报全额物资，香火不变";
        internal int SpellPrice(Palace id)
        {
            int cost=id==Palace.Echo ? 13-3*Level(id) : StarRule.ById[id].Cost;
            int rank=Level(Palace.Balance);
            return Math.Max(1,cost-(rank>0?1+rank:0));
        }
        IEnumerable<CloudMission> SlowTrips=>missions.Where(m=>m.due>Now+GenDate.TicksPerDay && m.Member!=null)
            .OrderByDescending(m=>m.due);
        internal string SpellBlock(Palace id,Thing altar)
        {
            if(!Shrine(altar)||Level(id)==0||StarRule.ById[id].Cost==0)return "尚未得此神通";
            if(starsReady>Now)return "神通尚需 "+(starsReady-Now).ToStringTicksToPeriod();
            if(faith<SpellPrice(id))return "香火不足";
            return id switch {
                Palace.Convert when !Listeners(altar,true).Any()=>"本图没有可改信者",
                Palace.Reservoir when stored>0=>"请先用完储备",
                Palace.Sermon when !Listeners(altar,false).Any()=>"本图无人需要坚信",
                Palace.Voyage when fullUntil>Now=>"引路仍在生效",
                Palace.Aid when !Wounded(altar).Any()=>"本图无人需要疗伤",
                Palace.Hasten when !SlowTrips.Any()=>"没有明日之后回报的门人",
                Palace.Echo when teachReady<=Now=>"请先使用普通讲道",
                _=>null
            };
        }
        internal bool Cast(Palace id,Thing altar,Pawn target=null)
        {
            if(SpellBlock(id,altar)!=null)return false;
            int rank=Level(id),cost=SpellPrice(id);
            switch(id)
            {
                case Palace.Convert:
                    if(!Listeners(altar,true).Contains(target))return false;
                    Embrace(target,.25f*(1+rank));
                    break;
                case Palace.Reservoir:stored=1+rank;break;
                case Palace.Sermon:
                    foreach(var p in Listeners(altar,false).ToList())AdjustBelief(p,.05f*(3+rank));
                    break;
                case Palace.Voyage:fullUntil=Now+(3+2*rank)*GenDate.TicksPerDay;break;
                case Palace.Aid:
                    foreach(var p in Wounded(altar).OrderBy(p=>p.health.summaryHealth.SummaryHealthPercent).Take(rank).ToList())
                        HolyLight.Restore(p,12);
                    break;
                case Palace.Hasten:
                    foreach(var m in SlowTrips.Take(rank).ToList())
                        m.due=Math.Max(Now+GenDate.TicksPerDay,m.due-GenDate.TicksPerDay);
                    break;
                case Palace.Echo:teachReady=Now;break;
                default:return false;
            }
            faith-=cost;
            starsReady=Now+5*GenDate.TicksPerDay;
            string action=StarRule.ById[id].Action+(target==null?"":" · "+target.LabelShort);
            Record(action,-cost);
            Messages.Message(action+"已生效。",altar,MessageTypeDefOf.PositiveEvent,false);
            return true;
        }

        internal IEnumerable<Apparel> Candidates()
        {
            if(Realm<4||Level(Palace.Treasure)==0||founder.apparel==null)yield break;
            var c=founder.TryGetComp<CompYunjianziCultivation>();
            foreach(var a in founder.apparel.WornApparel)
                if(!a.Destroyed && a.def.GetModExtension<YunjianziDaoArtifactExtension>() is { } ext &&
                    ext.Art!=null && ext.Attuned(c))yield return a;
        }
        internal Apparel Offering=>offering<0?null:Candidates().FirstOrDefault(a=>a.thingIDNumber==offering);
        internal void ValidateOffering()
        {
            if(offering>=0 && Offering==null)Offer(null);
        }
        internal void Offer(Apparel item)
        {
            if(item!=null&&!Candidates().Contains(item))return;
            offering=item?.thingIDNumber??-1;
            Record(item==null?"撤下供奉":"供奉 · "+item.def.label);
        }
        internal static int Bless(Pawn owner,string path)
        {
            var f=Instance;
            if(f==null||f.offering<0||owner==null||owner!=f.founder)return 0;
            return f.Offering?.def.GetModExtension<YunjianziDaoArtifactExtension>()?.daoPath==path?
                f.Level(Palace.Treasure):0;
        }
        internal static string OfferingEffect(Apparel a,int rank)=>
            a.def.GetModExtension<YunjianziDaoArtifactExtension>()?.daoPath switch {
                "water"=>$"排浪补盾 {48+4*rank} 点",
                "holy"=>$"应愿疗伤量 {100+5*rank}%",
                "wind"=>$"悬铎 {4+rank*.25f:0.##} 秒",
                "thunder"=>$"雷兽持续 {30+2*rank} 秒",
                "fire"=>$"地火伤害 {100+5*rank}%",
                _=>""
            };
    }

    [HarmonyPatch(typeof(Pawn_ApparelTracker),nameof(Pawn_ApparelTracker.Notify_ApparelRemoved))]
    internal static class EndStarOffering
    {
        static void Postfix(Apparel apparel)
        {
            if(CloudFaith.Instance is {offering:>=0} f && apparel.thingIDNumber==f.offering)f.Offer(null);
        }
    }
}
