using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace Yunjianzi
{
    public static class YunjianziEntities
    {
        public static readonly string[] Ids = {"Blade","Shield","Hunter","Sniper","Mender","Breaker","Mortar","Tomb","Truth","Jellyfish","Crow","Reincarnation","WorldEnd"};
        public static int Realm
        {
            get
            {
                var story = GameComponent_YunjianziPursuit.Instance;
                Pawn p = story?.target;
                if (story == null || !story.enabled || p == null || p.Dead || p.Faction != Faction.OfPlayer || !ModsConfig.AnomalyActive) return 0;
                return p.TryGetComp<CompYunjianziCultivation>()?.Realm ?? 0;
            }
        }
        public static List<Pawn> Generate(float points, bool boss = false, int nodeIndex = -1)
        {
            var pawns = new List<Pawn>();
            int guardian=YunjianziEntityRules.GuardianForNode(nodeIndex);
            if(boss && guardian>=0 && Realm<YunjianziEntityRules.BossRealm(guardian))return pawns;
            foreach (int i in YunjianziEntityRules.Compose(points,Realm,boss,n=>Rand.Range(0,n)))
            {
                var kind=DefDatabase<PawnKindDef>.GetNamed("YJZ_Entity_"+Ids[YunjianziEntityRules.IsBoss(i) && YunjianziEntityRules.GuardianForNode(nodeIndex)>=0 ? YunjianziEntityRules.GuardianForNode(nodeIndex) : i]);
                var pawn=PawnGenerator.GeneratePawn(kind,Faction.OfEntities);pawns.Add(pawn);
                var jelly=pawn.TryGetComp<CompJellyfish>();
                if(jelly!=null){jelly.EnsureCompanions();pawns.AddRange(jelly.companions);}
            }
            return pawns;
        }
        public static bool FireQuestWave(Map map,YunjianziWave wave,YunjianziNodeState node)
        {
            if (Realm < 2 || Faction.OfEntities == null || !Find.Storyteller.difficulty.allowBigThreats) return false;
            bool boss = node != null && node.battleStage==YunjianziNodeBattleStage.BossDefense && !node.entityBossSpawned;
            if (boss && Realm < YunjianziEntityRules.BossRealm(YunjianziEntityRules.GuardianForNode(node?.index??-1))) return false;
            var cells=YunjianziWaveArrival.FindCells(map,node!=null);
            if(cells==null)return false;
            if(wave.points<=0)wave.points=StorytellerUtility.DefaultThreatPointsNow(map);
            wave.points=Math.Max(YunjianziEntityRules.MinimumCost,wave.points);
            wave.attempts++;
            var pawns=Generate(wave.points,boss,node?.index??-1);
            if(pawns.Count==0)return false;
            int arrivalIndex=0;
            foreach(var pawn in pawns)
            {
                if (node==null && pawn.TryGetComp<CompYunjianziEntity>() is { } enemy)
                    enemy.residenceRaider=true;
                IntVec3 cell=cells[arrivalIndex++ % cells.Count];
                if(map.Tile.LayerDef.isSpace) pawn.health.AddHediff(DefDatabase<HediffDef>.GetNamed("YJZ_EntityVoidAdaptation"));
                GenSpawn.Spawn(pawn,cell,map);
                FleckMaker.ThrowDustPuffThick(cell.ToVector3Shifted(),map,1.2f,new Color(.32f,.17f,.19f));
            }
            LordMaker.MakeNewLord(Faction.OfEntities,new LordJob_AssaultColony(Faction.OfEntities,canKidnap:false,canTimeoutOrFlee:false,canSteal:false),map,pawns);
            wave.enemies=pawns;wave.faction=Faction.OfEntities;wave.executed=Find.TickManager.TicksGame;wave.success=true;
            if(boss) {node.entityBossSpawned=true;node.entityBoss=pawns.First(p=>YunjianziEntityRules.IsBoss(p.TryGetComp<CompYunjianziEntity>()?.Role??-1));}
            return true;
        }
    }

    // These assaults do not derive from EntitySwarm (which also handles shamblers).
    // Replace the complete selected encounter so their species-specific Lords never
    // assume our creatures have sightstealer/chimera/gorehulk-only components.
    [HarmonyPatch]
    public static class Patch_YunjianziEntitySwarm
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach(var type in new[]{typeof(IncidentWorker_GorehulkAssault),typeof(IncidentWorker_ChimeraAssault),typeof(IncidentWorker_SightstealerSwarm)})
                yield return AccessTools.Method(type,"TryExecuteWorker");
        }
        static bool Prefix(IncidentWorker __instance,IncidentParms parms,ref bool __result)
        {
            float points=parms.points*(__instance is IncidentWorker_SightstealerSwarm?.5f:1f);
            if(YunjianziEntities.Realm<2 || points<YunjianziEntityRules.MinimumCost || !(parms.target is Map map) || !Rand.Chance(.35f))return true;
            parms.faction=Faction.OfEntities;parms.raidArrivalMode=PawnsArrivalModeDefOf.EdgeWalkIn;
            if(!parms.raidArrivalMode.Worker.TryResolveRaidSpawnCenter(parms))return true;
            var list=YunjianziEntities.Generate(points);
            if(list.Count==0)return true;
            parms.raidArrivalMode.Worker.Arrive(list,parms);
            LordMaker.MakeNewLord(Faction.OfEntities,new LordJob_AssaultColony(Faction.OfEntities,canKidnap:false,canTimeoutOrFlee:false,canSteal:false),map,list);
            string names=string.Join("、",list.Select(p=>p.kindDef.label).Distinct());
            Find.LetterStack.ReceiveLetter("邪物群来袭",$"一群邪物正向殖民地进攻。\n\n来敌共 {list.Count} 只，包括{names}。",
                LetterDefOf.ThreatBig,new LookTargets(list));
            __result=true;return false;
        }
    }
}
