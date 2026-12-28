using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;
using QG=RimWorld.QuestGen.QuestGen;

namespace Yunjianzi
{
    // Use the game's real roots. The scope only exists while checking or building
    // this one proposal. No Def, shared quest node or existing quest is modified.
    internal sealed class CloudOffer
    {
        [ThreadStatic] internal static CloudOffer current;
        internal readonly CloudJob job;
        internal readonly EnvoyReport author;
        internal readonly Map map;
        internal readonly float points;
        internal char route;
        internal ThingDef item;
        internal int count,gross;
        internal Settlement town;
        internal string rewardSignal;
        private Slate result;
        internal string Key=>job.Id+(route==job.Template?"":"Alt");
        internal CloudStory Story=>CloudStory.Read(Key);
        internal int Prize=>Key switch {"H02Alt"=>35,"H03Alt"=>15,_=>job.Offering};
        internal QuestScriptDef Root=>DefDatabase<QuestScriptDef>.GetNamedSilentFail(route switch
        {
            'A'=>"TradeRequest",'B'=>"OpportunitySite_BanditCamp",'C'=>"BuildMonument_Basic",
            'D'=>"Beggars",'E'=>"Hospitality_Animals",'F'=>"ThreatReward_Manhunters_ItemPod",
            'G'=>"ThreatReward_Raid_MiscReward",'H'=>"OpportunitySite_AncientComplex",
            'I'=>"ThreatReward_MechPods_MiscReward",'K'=>"ShuttleCrash_Rescue",_=>""
        });

        internal CloudOffer(CloudJob job,EnvoyReport author,Map map)
        {
            this.job=job;
            this.author=author;
            this.map=map;
            points=StorytellerUtility.DefaultThreatPointsNow(map);
            route=job.Route(ModsConfig.RoyaltyActive,ModsConfig.RoyaltyActive && Faction.OfEmpire!=null);
        }

        private Slate Vars()
        {
            var vars=new Slate();
            vars.Set("map",map);
            vars.Set("points",points);
            return vars;
        }
        internal bool Available()
        {
            var def=Root;
            if (def==null || !map.IsPlayerHome || !map.Tile.LayerDef.SurfaceTiles ||
                points<def.rootMinPoints || GenDate.DaysPassedSinceSettle<def.rootEarliestDay ||
                StorytellerUtility.GetProgressScore(map)<def.rootMinProgressScore ||
                !Find.Storyteller.difficulty.allowViolentQuests && route is 'B' or 'F' or 'G' or 'H' or 'I' or 'K') return false;
            if (route is 'A' or 'B' or 'H' && !CloudFaith.CanDepart(map)) return false;
            if (route=='A')
            {
                (item,gross,count)=job.Order(author);
                town=Find.WorldObjects.SettlementBases.Where(t=>CanTrade(map,t)).RandomElementWithFallback();
                if (town==null || item==null) return false;
            }
            var old=current;
            current=this;
            try
            {
                // CanRun caches by tick and points. Recheck a constrained medicine
                // request even if another quest already populated that cache.
                return def.CanRun(Vars(),map) && (route!='D' || def.root.TestRun(Vars()) && item!=null && count>0);
            }
            finally { current=old; }
        }
        internal static bool CanTrade(Map home, Settlement t) => t!=null && t.Spawned && t.Visitable &&
            t.Faction!=null && !t.Faction.IsPlayer && t.Faction.def.humanlikeFaction && !t.Faction.HostileTo(Faction.OfPlayer) && t.Faction.leader!=null &&
            t.Tile.Layer==home.Tile.Layer && Find.WorldGrid.ApproxDistanceInTiles(home.Tile,t.Tile)<32 &&
            t.GetComponent<TradeRequestComp>() is { ActiveRequest:false } &&
            !Find.QuestManager.QuestsListForReading.Any(q=>!q.Historical &&
                q.PartsListForReading.OfType<QuestPart_InitiateTradeRequest>().Any(p=>p.settlement==t)) &&
            Find.WorldReachability.CanReach(home.Tile,t.Tile);

        internal bool TryCreate(out Quest q)
        {
            q=null;
            if (!Available())
            {
                if (route!='D') return false;
                route='A';
                if (!Available()) return false;
            }
            if (route is 'D' or 'H')
            {
                var ask=Part();
                ask.invitation=true;
                ask.home=map.uniqueID;
                q=CloudFaith.Instance.Invitation(map,Story.Title,TitleText(ask),ask);
            }
            else q=Generate();
            return q!=null;
        }

        internal Quest Generate()
        {
            var old=current;
            current=this;
            Quest q;
            try { q=QG.Generate(Root,Vars()); }
            finally { current=old; }
            if (q==null) return null;
            var part=Part();
            if (route=='F' && result.Get<int>("animalCount")<2 ||
                route is 'G' or 'I' && rewardSignal.NullOrEmpty())
            {
                q.CleanupQuestParts();
                return null;
            }
            part.Bind(q,rewardSignal);
            q.name=Story.Title;
            q.description=TitleText(part)+"\n\n"+q.description;
            // QuestPartActivable signals embed the index. Preserve every native index.
            q.AddPart(part);
            return q;
        }

        private QuestPart_CloudStory Part()=>new()
        {
            key=Key, route=route.ToString(), prize=Prize, author=author,
            order=item, net=count, townName=town?.Label ?? "当地人",
            factionName=result?.Get<Pawn>("asker")?.Faction?.Name ?? "当地人",
            commander=result?.Get<Pawn>("asker")?.LabelShort ?? "指挥官",
            enemy=result?.Get<Faction>("enemyFaction")?.Name ?? result?.Get<Faction>("siteFaction")?.Name ?? "当地匪帮",
            camp=result?.Get<Site>("site")?.Label ?? "那座营地",
            animal=result?.Get<PawnKindDef>("animalKindDef")?.label ?? "野兽"
        };
        private string TitleText(QuestPart_CloudStory p)
        {
            var tale=Story;
            string objective=tale.Objective;
            if (route=='A')
            {
                objective=objective.Length==0 ? $"商队交付 · {p.townName} · {item.label} ×{count}" :
                    objective+$"\n{author.name}已筹 {gross-count}，还差 {count}（{item.label}）";
            }
            if (route=='B' && objective.Length==0) objective="出征 · 前往{营地}，击败{敌对派系}。";
            if (route=='H') objective="派远征队进入{远古建筑群}，解除当地活跃威胁。";
            string warning=route is 'F' or 'G' or 'I' or 'K' ? "接取后，威胁将抵达你的家园。\n\n" : "";
            var actualMap=result?.Get<Map>("map")??map;
            string card=p.Fill(objective).Replace("{家园}",actualMap.Parent.Label)
                .Replace("{药品}",item?.label??"药品").Replace("{远古建筑群}","远古建筑群")
                .Replace("{数量}",(route=='E'?result.Get<int>("lodgersCount"):route=='F'?result.Get<int>("animalCount"):count).ToString())
                .Replace("{动物}",result?.Get<PawnKindDef>("lodgersPawnKind")?.label??"动物")
                .Replace("{期限}",(result?.Get<int>("shuttleDelayTicks")??0).ToStringTicksToPeriod()).Replace("{延迟}",(result?.Get<int>("manhuntersDelayTicks")??0).ToStringTicksToPeriod());
            if (route=='G') card+=$"\n共 {result.Get<int>("raidCount")} 波，首波约 {result.Get<int>("firstRaidDelayTicks").ToStringTicksToPeriod()} 后抵达。";
            if (route=='A') card+=$"\n距家园约 {Find.WorldGrid.ApproxDistanceInTiles(map.Tile,town.Tile):0} 格。";
            return warning+p.Fill(tale.Body)+"\n\n—— "+author.name+"\n\n"+card+$"\n额外香火 +{Prize}";
        }

        [HarmonyPatch(typeof(QuestScriptDef),nameof(QuestScriptDef.Run))]
        internal static class Capture
        {
            private static void Postfix(QuestScriptDef __instance)
            {
                if (current!=null && __instance==current.Root) current.result=QG.slate.DeepCopy();
            }
        }
        [HarmonyPatch(typeof(QuestNode_TradeRequest_GetRequestedThing),"TryFindRandomRequestedThingDef")]
        internal static class NetOrder
        {
            private static bool Prefix(ref ThingDef thingDef,ref int count,ref bool __result)
            {
                if (current?.route!='A') return true;
                thingDef=current.item;
                count=current.count;
                __result=true;
                return false;
            }
        }
        [HarmonyPatch(typeof(QuestNode_GetNearbySettlement),"RandomNearbyTradeableSettlement")]
        internal static class Destination
        {
            private static bool Prefix(ref Settlement __result)
            {
                if (current?.route!='A') return true;
                __result=current.town;
                return false;
            }
        }
        [HarmonyPatch(typeof(QuestGen_Get),nameof(QuestGen_Get.GetMap))]
        internal static class Arrival
        {
            private static void Postfix(ref Map __result)
            {
                if (__result!=null && current?.route is 'D' or 'H' or 'K') __result=current.map;
            }
        }
        [HarmonyPatch(typeof(QuestNode_Root_Beggars),"TryFindRandomRequestedThing")]
        internal static class Medicine
        {
            private static void Prefix(ref IEnumerable<ThingDef> allowedThings)
            {
                if (current?.route!='D') return;
                var chosen=current.item;
                allowedThings=allowedThings.Where(t=>(t==ThingDefOf.MedicineIndustrial || t==ThingDefOf.MedicineHerbal)
                    && (chosen==null || chosen==t));
            }
            private static void Postfix(bool __result,ThingDef thingDef,int count)
            {
                if (current?.route!='D' || !__result) return;
                current.item=thingDef;
                current.count=count;
            }
        }
        // Basic can leave a goodwill-only protection timer after the reward.
        // Select the worker's immediate completion branch only at this junction.
        [HarmonyPatch(typeof(QuestNode_IsPermanentEnemy),"RunInt")]
        internal static class MonumentCompletion
        {
            private static bool Prefix(QuestNode_IsPermanentEnemy __instance)
            {
                if (current?.route!='C' || !QG.slate.Get<bool>("rewardOnCompletion") ||
                    __instance.elseNode is not QuestNode_Signal later ||
                    later.inSignal.GetValue(QG.slate)!="monumentMarker.MonumentCompleted") return true;
                __instance.node.Run();
                return false;
            }
        }
        [HarmonyPatch(typeof(QuestNode_GiveRewards),"RunInt")]
        internal static class RewardBranch
        {
            private static void Prefix()
            {
                if (current?.route is 'G' or 'I') current.rewardSignal=QG.slate.Get<string>("inSignal");
            }
        }
    }
}
