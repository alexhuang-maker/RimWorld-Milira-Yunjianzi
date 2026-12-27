using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        // Wind orders can acquire their first target. Other follow-ups need a manual cast.
        private bool linkEcho, renewGuard, repeatOrder;
        private int echoAfterRain, guardContactUntil;
        private Pawn repeatTarget;

        private void ExposeBattleChoices()
        {
            Scribe_Values.Look(ref linkEcho,"yjzLinkEcho");
            Scribe_Values.Look(ref renewGuard,"yjzRenewGuard");
            Scribe_Values.Look(ref repeatOrder,"yjzRepeatOrder");
            Scribe_Values.Look(ref echoAfterRain,"yjzEchoAfterRain");
            Scribe_Values.Look(ref guardContactUntil,"yjzGuardContactUntil");
            Scribe_References.Look(ref repeatTarget,"yjzRepeatTarget");
        }

        private void ClearFollowUps()
        {
            echoAfterRain=guardContactUntil=0;
            repeatTarget=null;
        }

        private bool CanFollowUp => CanCastElement && Pawn.Faction==Faction.OfPlayer && !Pawn.InMentalState;
        private bool CanFollowAttack => !Praying && CanFollowUp && (!Pawn.Drafted || Pawn.drafter?.FireAtWill!=false);
        private float FollowUpReserve => Mathf.Max(SpiritPrice(10), CanUseThunderStep ? BlinkCost : 0f);
        private string FollowUpReserveTip => $"自动接续至少保留一成灵力，已悟雷遁时还会留足一次雷遁所需的灵力（当前共预留{FollowUpReserve:0}点）。";
        private bool CanAffordFollowUp(string skill) => Energy+.001f >= ElementCost(skill) + FollowUpReserve;
        private bool BattleEnemy(Pawn p) => SuimingFire.Enemy(p,Pawn) && GenHostility.IsActiveThreatToPlayer(p);

        private void TickFollowUps()
        {
            if(echoAfterRain>0 && HolyLight.Now>=echoAfterRain)
            {
                echoAfterRain=0;
                if(linkEcho && CanFollowAttack && HasSkill(YunjianziSkills.FlameEcho) &&
                    HolyLight.Now>=echoReady && CanAffordFollowUp(YunjianziSkills.FlameEcho))
                    CastFireEchoes(true);
            }
            if((guardContactUntil==0 && !repeatOrder && repeatTarget==null) || !Pawn.IsHashIntervalTick(30))return;
            if(!CanFollowUp){ClearFollowUps();return;}
            if(guardContactUntil>0) CheckGuardRenewal();
            if(repeatOrder || repeatTarget!=null) CheckRepeatOrder();
        }

        private void CheckGuardRenewal()
        {
            int now=HolyLight.Now;
            if(!renewGuard || !HasSkill(YunjianziSkills.Guard) || now>guardContactUntil)
            {guardContactUntil=0;return;}
            var map=Pawn.Map;
            var hostile=map.attackTargetsCache.TargetsHostileToColony;
            bool Threatened(Pawn mech)
            {
                foreach(var attackTarget in hostile)
                    if(attackTarget.Thing is Pawn e && BattleEnemy(e) && (e.mindState?.enemyTarget==mech ||
                        e.Position.InHorDistOf(mech.Position,15) && GenSight.LineOfSight(mech.Position,e.Position,map,true)))
                        return true;
                return false;
            }
            bool need=false;
            foreach(var mech in map.mapPawns.AllPawnsSpawned)
            {
                if(mech.Faction!=Pawn.Faction || mech.Dead || mech.Downed || mech.TryGetComp<CompYunjianziShenji>()==null ||
                    !Threatened(mech))continue;
                guardContactUntil=now+360;
                if(now<guardReady || !CanAffordFollowUp(YunjianziSkills.Guard))return;
                if(!map.mapPawns.AllPawnsSpawned.OfType<MingshengGuardian>().Any(g=>g.Ward==mech && g.PrayerMaster==null))
                { need=true; break; }
            }
            if(need) CallGuard(true);
        }

        private void ToggleRepeatOrder()
        {
            repeatOrder=!repeatOrder;
            if(!repeatOrder){repeatTarget=null;return;}
            if(orderUntil>HolyLight.Now)repeatTarget=WindTarget;
            CheckRepeatOrder();
        }

        private bool WindThreat(Pawn target) => BattleEnemy(target) &&
            target.Position.InHorDistOf(Pawn.Position,30) &&
            GenSight.LineOfSight(Pawn.Position,target.Position,Pawn.Map,true);

        private Pawn FindWindOrderTarget()
        {
            // Respect an existing attack before looking for a new focus.
            var job=Pawn.CurJob;
            if((job?.def==JobDefOf.AttackMelee || job?.def==JobDefOf.AttackStatic) &&
                job.targetA.Thing is Pawn forced && WindThreat(forced))return forced;
            if(Pawn.mindState?.enemyTarget is Pawn current && WindThreat(current))return current;
            if(WindTarget is Pawn marked && WindThreat(marked))return marked;

            Pawn closest=null;
            int best=30*30;
            foreach(var entry in Pawn.Map.attackTargetsCache.TargetsHostileToColony)
            {
                if(entry.Thing is not Pawn enemy)continue;
                int distance=Pawn.Position.DistanceToSquared(enemy.Position);
                if(distance>best || (distance==best && closest!=null && enemy.thingIDNumber>=closest.thingIDNumber))continue;
                if(!WindThreat(enemy))continue;
                closest=enemy;
                best=distance;
            }
            return closest;
        }

        private void CheckRepeatOrder()
        {
            if(!repeatOrder || !CanFollowAttack || !WindActive || !HasSkill(YunjianziSkills.WindOrder))
            {repeatTarget=null;return;}
            if(repeatTarget!=null && !WindThreat(repeatTarget))repeatTarget=null;
            if(HolyLight.Now<orderReady || HolyLight.Now<orderUntil)return;
            var target=repeatTarget??FindWindOrderTarget();
            if(target!=null)GiveWindOrder(target);
        }
    }
}
