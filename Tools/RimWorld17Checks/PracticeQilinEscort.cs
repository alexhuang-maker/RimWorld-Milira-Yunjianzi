using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        // The disposable practice map can exercise the escort branch without
        // changing world objects or travelling through a player's save.
        static bool QilinFieldMap(Map __instance, ref bool __result)
        {
            if (__instance != map) return true;
            __result = false;
            return false;
        }

        static void QilinEscort()
        {
            int travel = CaravanTicksPerMoveUtility.GetTicksPerMove(new List<Pawn>{pawn}, 0f, 50f);
            foreach (var (kind, factor) in new[] { (YJZDefOf.YJZ_SkyWyvern_Spirit,2.5f),
                (YJZDefOf.YJZ_SkyWyvern_Golden,2.25f), (YJZDefOf.YJZ_SkyWyvern_Purple,2f) })
            {
                Pawn mount = PawnGenerator.GeneratePawn(kind, Faction.OfPlayer);
                GenSpawn.Spawn(mount,Cell(-18,-8),map);
                var comp=mount.GetComp<CompYunjianziSkyWyvern>();
                Check(comp.BindTo(pawn) && mount.IsCaravanRideable(),kind.defName+" rideable");
                var party=new List<Pawn>{pawn,mount};
                var info=new System.Text.StringBuilder();
                int ticks=CaravanTicksPerMoveUtility.GetTicksPerMove(party, 0f, 50f, false, info);
                Check(ticks < travel && Math.Abs(ticks*factor-travel)<=factor,$"travel {travel} -> {ticks} at {factor}x");
                Check(info.ToString().Contains("×20") && party.Count==2,"Milira bonus retained without removing mount");
                Check(CaravanTicksPerMoveUtility.GetTicksPerMove(party,0f,50f,true)==0,"shuttles unaffected");
                info.Clear();
                int mixed=CaravanTicksPerMoveUtility.GetTicksPerMove(new List<Pawn>{pawn,mount,mech},0f,50f,false,info);
                Check(!info.ToString().Contains("×20") && mixed>ticks,"mixed party does not inherit bonus");
                float nutrition=Need_Food.BaseHungerRate(mount.ageTracker.CurLifeStage,mount.def)*60000;
                Check(Math.Abs(nutrition-.8f)<.001f,$"daily nutrition {nutrition}");
                if (comp.Stage != 3) { mount.DeSpawn();continue; }
                var h=new Harmony("local.yjz.practice.qilin");
                var home=AccessTools.PropertyGetter(typeof(Map),"IsPlayerHome");
                h.Patch(home,prefix:new HarmonyMethod(typeof(PracticeRuntime),nameof(QilinFieldMap)));
                try
                {
                    Check(!map.IsPlayerHome,"mission map condition");
                    void Scan()
                    {
                        var t=typeof(CompYunjianziSkyWyvern);
                        AccessTools.Method(t,"UpdateRaidReleaseState").Invoke(comp,null);
                        AccessTools.Method(t,"UpdateBattleRoar").Invoke(comp,null);
                    }
                    float Speed()
                    {
                        StatDefOf.MoveSpeed.Worker.ClearCacheForThing(mount);
                        return mount.GetStatValue(StatDefOf.MoveSpeed);
                    }
                    float normal=Speed();
                    Pawn enemy=WardAttacker(26,20);
                    Scan();
                    Check(!comp.RaidReleased && Speed()==normal,"no charge against distant idle enemies");
                    Move(enemy,Cell(12,-8));
                    Check(mount.Position.DistanceTo(enemy.Position)>25 && pawn.Position.DistanceTo(enemy.Position)<25,
                        "only the owner is in guard range");
                    Scan();
                    Check(comp.RaidReleased,"respond to threat near owner");
                    Check(Math.Abs(Speed()-3*normal)<.005f,$"stacked movement {normal} -> {Speed()}");
                    // ThinkNode_SubtreesByTag resolves matching defs lazily at
                    // job issue time. The giver isn't a static child of Animal.
                    var root=mount.thinker.MainThinkNodeRoot;
                    Check(root.ThisAndChildrenRecursive.OfType<ThinkNode_SubtreesByTag>()
                        .Any(t=>t.insertTag=="Animal_PreMain"),"animal AI has the extension hook");
                    var issued=root.TryIssueJobPackage(mount,default);
                    Job job=issued.Job;
                    Check(issued.SourceNode is JobGiver_YunjianziSkyWyvernRaidAssault &&
                        job!=null && job.targetA.Thing==enemy,
                        $"attack job targets the attacker: {issued.SourceNode} {job}");
                    var expiry=mount.health.hediffSet.GetFirstHediffOfDef(YJZDefOf.YJZ_QilinCloudRush)
                        .TryGetComp<HediffComp_Disappears>();
                    expiry.ticksToDisappear=10;
                    Scan();
                    Check(expiry.ticksToDisappear==10,"continuous combat does not extend the rush");
                    enemy.DeSpawn();
                    At(Now+630);
                    Scan();
                    Check(!comp.RaidReleased,"disengages after threat leaves");
                }
                finally { h.Unpatch(home,HarmonyPatchType.Prefix,h.Id); }
            }
        }
    }
}
