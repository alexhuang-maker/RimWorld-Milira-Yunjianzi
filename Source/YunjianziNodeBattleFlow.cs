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

        private static int GuardianRealm(int index) =>
            YunjianziEntityRules.BossRealm(YunjianziEntityRules.GuardianForNode(index));

        internal static bool CanStrikeGuardian(int index) => YunjianziEntities.Realm >= GuardianRealm(index);

        internal static string RealmHint(int index) => GuardianRealm(index) == 5
            ? "需达到化神才能继续攻击。可以先撤，进度会保留。"
            : "需达到金丹才能继续攻击。可以先撤，进度会保留。";

        private void BeginNodeDefense(YunjianziNodeState n,bool boss)
        {
            n.battleStage=boss?YunjianziNodeBattleStage.BossDefense:YunjianziNodeBattleStage.FirstDefense;
            n.defending=true;n.defenseUntil=0;n.nextWave=Now;n.blocked=null;
            n.barsBroken=boss?1:0;n.waves.Clear();n.waves.Add(NewBattleWave(n,boss?2:1));
            var notice=DefenseNotice(n.index,boss,Witnessing(n));
            Letter(notice.title,notice.body,new LookTargets(n.site));
        }

        internal static (string title,string body) DefenseNotice(int index,bool boss,bool present)
        {
            string site=Names[index];
            if(!boss) return (site+"守军来袭",
                $"{site}受到攻击，护阵符文已封住节点。第一波守军正在赶来。\n\n【破阵】先击退守军。封锁解除前，攻击节点无效。");
            string scene=present ? Text("Guardian"+index)
                : $"{site}的节点已被攻至半毁，守护者即将率第二波守军出战。";
            return (site+"半毁，守护者将临",
                scene+"\n\n【破阵】节点已再次封锁。击败守护者和第二波守军，方可摧毁节点。");
        }

        internal void DamageNode(YunjianziNodeState n,Building_YunjianziNode building,float damage)
        {
            EnsureBattleFlow(n,building.MaxHitPoints);
            if(n.complete||n.defending||damage<=0||float.IsNaN(damage))return;
            if(n.battleStage==YunjianziNodeBattleStage.Dormant)
                BeginNodeDefense(n,false);
            else if(n.battleStage==YunjianziNodeBattleStage.Exposed)
            {
                if(!CanStrikeGuardian(n.index)){Messages.Message(RealmHint(n.index),building,MessageTypeDefOf.RejectInput,false);return;}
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
                else {n.nextWave=Now+Settings.retryInterval;n.blocked="这波守军还没到齐，节点仍被封住。";}
            }
            bool bossPhase=n.battleStage==YunjianziNodeBattleStage.BossDefense;
            if(bossPhase&&(!n.entityBossSpawned||!n.entityBossDefeated))return;
            bool threat=n.waves.SelectMany(w=>w.enemies).Any(p=>p!=null&&p.Spawned&&p.Map==map&&GenHostility.IsActiveThreatToPlayer(p,true));
            if(!YunjianziPursuitRules.DefenseComplete(true,n.waves.Count>0&&n.waves.All(w=>w.success),threat))return;
            n.defending=false;n.blocked=null;
            n.battleStage=bossPhase?YunjianziNodeBattleStage.FinalExposed:YunjianziNodeBattleStage.Exposed;
            Messages.Message(bossPhase ? Names[n.index]+"的守护者与第二波守军已被击败。封锁已解，可摧毁节点。"
                : Names[n.index]+"的第一波守军已被击退。"+(CanStrikeGuardian(n.index)
                    ? "继续攻击节点，打至半毁可引出守护者。" : RealmHint(n.index)),
                new LookTargets(n.site),MessageTypeDefOf.NeutralEvent);
        }
    }
}
