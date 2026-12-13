using System;
using System.Linq;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    public sealed partial class GameComponent_YunjianziPursuit
    {
        internal void EnsureBattleFlow(YunjianziNodeState n, int maxHealth)
        {
            if(n.battleStage!=YunjianziNodeBattleStage.Uninitialized)return;
            // Preserve live raids and their pawn references when upgrading the old multi-bar encounter.
            if(n.complete)n.battleStage=YunjianziNodeBattleStage.Complete;
            else if(n.entityBossSpawned)
            {
                n.battleStage=YunjianziNodeBattleStage.BossDefense;n.defending=true;
                n.hitPoints=YunjianziPursuitRules.HalfHealth(maxHealth);
                if(n.waves.Count==0)n.waves.Add(new YunjianziWave{
                    id=$"node-{n.index}-legacy-guardian",success=true,
                    enemies=n.entityBoss==null?new System.Collections.Generic.List<Pawn>():new System.Collections.Generic.List<Pawn>{n.entityBoss}});
            }
            else if(n.defending)
            {
                n.battleStage=YunjianziNodeBattleStage.FirstDefense;n.hitPoints=maxHealth;
                if(n.waves.Count==0)n.waves.Add(NewBattleWave(n,1));
            }
            else if(n.barsBroken>0)
            {
                n.battleStage=YunjianziNodeBattleStage.Exposed;
                if(n.hitPoints<=1)n.hitPoints=maxHealth;
            }
            else {n.battleStage=YunjianziNodeBattleStage.Dormant;n.hitPoints=maxHealth;}
            // There is no minimum holding duration in the new encounter.
            n.defenseUntil=0;n.nextWave=Now;
        }

        private static YunjianziWave NewBattleWave(YunjianziNodeState n,int number)
            =>new YunjianziWave{id=$"node-{n.index}-battle-wave-{number}",scheduled=Now};

        private void BeginNodeDefense(YunjianziNodeState n,bool boss)
        {
            n.battleStage=boss?YunjianziNodeBattleStage.BossDefense:YunjianziNodeBattleStage.FirstDefense;
            n.defending=true;n.defenseUntil=0;n.nextWave=Now;n.blocked=null;
            n.barsBroken=boss?1:0;n.waves.Clear();n.waves.Add(NewBattleWave(n,boss?2:1));
            Letter(boss?"节点半毁·守护者将临":"节点惊动·第一波袭击",
                boss?"节点已被击至半损毁。第二波邪物即将抵达，并额外召来一位大首领；首领不占普通袭击的点数预算。击败首领并解除这波袭击后，方可摧毁节点剩余的形体。"
                    :"攻击惊动了节点，第一波邪物即将抵达。节点暂时无法受伤，解除这波袭击后便可继续攻击。",
                new LookTargets(n.site));
        }

        internal void DamageNode(YunjianziNodeState n,Building_YunjianziNode building,float damage)
        {
            EnsureBattleFlow(n,building.MaxHitPoints);
            if(n.complete||n.defending||damage<=0||float.IsNaN(damage))return;
            if(n.battleStage==YunjianziNodeBattleStage.Dormant)
                BeginNodeDefense(n,false);
            else if(n.battleStage==YunjianziNodeBattleStage.Exposed)
            {
                int required=YunjianziEntityRules.BossRealm(YunjianziEntityRules.GuardianForNode(n.index));
                if(YunjianziEntities.Realm<required){Messages.Message(required==5?"此节点守护者为化神级，须由云间子达到化神后挑战。":"此节点守护者为金丹级，须由云间子达到金丹后挑战。",building,MessageTypeDefOf.RejectInput,false);return;}
                int half=YunjianziPursuitRules.HalfHealth(building.MaxHitPoints);
                n.hitPoints=Math.Max(half,YunjianziPursuitRules.RemainingHealth(n.hitPoints,damage,false,false));
                if(n.hitPoints==half)BeginNodeDefense(n,true);
            }
            else if(n.battleStage==YunjianziNodeBattleStage.FinalExposed)
            {
                n.hitPoints=YunjianziPursuitRules.RemainingHealth(n.hitPoints,damage,false,false);
                if(n.hitPoints==0)CompleteNode(n);
            }
            building.HitPoints=Math.Max(1,n.hitPoints);
        }

        internal void TickNode(YunjianziNodeState n)
        {
            if(n.complete||n.site?.Map==null||(!n.defending&&n.battleStage!=YunjianziNodeBattleStage.Uninitialized))return;
            var map=n.site.Map;
            var building=map.listerThings.AllThings.OfType<Building_YunjianziNode>().FirstOrDefault();
            if(building==null)return;
            EnsureBattleFlow(n,building.MaxHitPoints);
            if(!n.defending)return;
            if(!map.mapPawns.AllPawnsSpawned.Any(p=>p.Faction==Faction.OfPlayer&&!p.Dead&&!p.Downed))return;
            var pending=n.waves.FirstOrDefault(w=>!w.success);
            if(pending!=null&&Now>=pending.scheduled&&Now>=n.nextWave)
            {
                if(YunjianziEntities.FireQuestWave(map,pending,n))
                {n.faction=pending.faction;n.blocked=null;n.nextWave=Now;}
                else {n.nextWave=Now+Settings.retryInterval;n.blocked="袭击暂受阻，正在等待合法来源或到达位置；该波尚未完成。";}
            }
            bool bossPhase=n.battleStage==YunjianziNodeBattleStage.BossDefense;
            if(bossPhase&&(!n.entityBossSpawned||!n.entityBossDefeated))return;
            bool threat=n.waves.SelectMany(w=>w.enemies).Any(p=>p!=null&&p.Spawned&&p.Map==map&&GenHostility.IsActiveThreatToPlayer(p,true));
            if(!YunjianziPursuitRules.DefenseComplete(true,n.waves.Count>0&&n.waves.All(w=>w.success),threat))return;
            n.defending=false;n.blocked=null;
            n.battleStage=bossPhase?YunjianziNodeBattleStage.FinalExposed:YunjianziNodeBattleStage.Exposed;
            Messages.Message(bossPhase?"守护者与第二波袭击已被解除，可以摧毁节点剩余的形体。":"第一波袭击已被解除，节点可以继续攻击；打到半损毁时将引来守护者。",
                new LookTargets(n.site),MessageTypeDefOf.NeutralEvent);
        }
    }
}
