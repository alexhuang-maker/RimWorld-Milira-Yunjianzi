using System;
using System.Linq;
using RimWorld;
using Verse;
using UnityEngine;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziShenji
    {
        private int robeProcTick;
        internal float Weave(Stitch id)=>Cultivation?.ThreadPower(id)??0;
        internal int WeaveDelay(int ticks,Stitch id,float rate)=>Mathf.Max(1,Mathf.RoundToInt(ticks/(1+rate*Weave(id))));
        private bool NearAlly()
        {
            Pawn me=Pawn;
            if(!me.Spawned || Owner==null)return false;
            return me.Map.mapPawns.AllPawnsSpawned.Any(p=>p!=me && !p.Downed &&
                p.Position.InHorDistOf(me.Position,6) && p.TryGetComp<CompYunjianziShenji>()?.IsBoundTo(Owner)==true);
        }
        internal void WeaveArmor(ref DamageInfo info)
        {
            if(!info.Def.harmsHealth || info.Amount<=0 || Owner==null || !Pawn.Spawned)return;
            float defense=.02f*Weave(Stitch.Hull);
            if(Owner.Map==Pawn.Map && Owner.Position.InHorDistOf(Pawn.Position,8))defense+=.03f*Weave(Stitch.Escort);
            float formation=Weave(Stitch.Formation);
            if(formation>0 && NearAlly())defense+=.03f*formation;
            if(defense>0)info.SetAmount(info.Amount/(1+defense));
        }
        internal void WeaveHit(float damage)
        {
            int now=Find.TickManager.TicksGame;
            if(damage<=0 || now<robeProcTick || Cultivation==null)return;
            robeProcTick=now+60;
            Cultivation.MachineInsights(Pawn);
            float gain=2*Weave(Stitch.Siphon);
            if(gain>0 && now>=shieldBrokenUntil)
            {
                float previous=shield;
                shield=Math.Min(ShieldMax,shield+gain);
                if(shield>previous)Cultivation?.TraceWeave(Pawn,Stitch.Siphon);
            }
            float relay=.5f*Weave(Stitch.Relay);
            if(relay>0 && Cultivation.Energy<Cultivation.EnergyMax)
            {
                Cultivation.Energy+=relay;
                Cultivation?.TraceWeave(Owner,Stitch.Relay);
            }
        }
        internal void WeaveRepair()
        {
            if(!Pawn.IsHashIntervalTick(600)||Find.TickManager.TicksGame-sanyuanCombatTick<600||Pawn.mindState?.enemyTarget!=null)return;
            float heal=.35f*Weave(Stitch.Repair);
            if(heal<=0)return;
            var wound=Pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>()
                .Where(h=>!h.IsPermanent() && h.Severity>0).OrderByDescending(h=>h.Severity).FirstOrDefault();
            if(wound==null)return;
            wound.Heal(heal);
            Cultivation?.TraceWeave(Pawn,Stitch.Repair);
        }
    }

    public sealed partial class CompYunjianziCultivation
    {
        private int volleyTarget=-1,volleyShooter=-1,volleyAt;
        internal float WeaveFire(Pawn shooter,Thing target,DamageInfo hit)=>WeaveFire(shooter,target,hit,out _);
        internal float WeaveFire(Pawn shooter,Thing target,DamageInfo hit,out bool salvo)
        {
            salvo=false;
            bool melee=hit.Tool!=null || hit.WeaponBodyPartGroup!=null || hit.WeaponLinkedHediff!=null || hit.Weapon?.IsMeleeWeapon==true;
            float bonus=melee?.04f*ThreadPower(Stitch.Lance):.03f*ThreadPower(Stitch.Gun);
            if(target is Pawn victim)
            {
                if(CompZhuxie.Evil(victim))bonus+=.05f*ThreadPower(Stitch.Hunt);
                float hp=victim.health.summaryHealth.SummaryHealthPercent;
                if(hp<.4f)bonus+=.06f*ThreadPower(Stitch.Cull);
                if(hp>=.9f)bonus+=.05f*ThreadPower(Stitch.Ambush);
            }
            if(target.def.category==ThingCategory.Building)bonus+=.08f*ThreadPower(Stitch.Breach);
            if(shooter.Spawned && Pawn.Map==shooter.Map && shooter.Position.DistanceToSquared(Pawn.Position)>=225)bonus+=.04f*ThreadPower(Stitch.Scout);
            int now=Find.TickManager.TicksGame;
            if(volleyTarget==target.thingIDNumber && volleyShooter!=shooter.thingIDNumber && now-volleyAt<=120)
            {
                float focus=ThreadPower(Stitch.Salvo);
                bonus+=.05f*focus;
                salvo=focus>0;
                var path=WornRobe?.Active;
                if (hit.Amount>0 && path?.Armed(Stitch.Torch)==true && shooter.Spawned && shooter.Map==Pawn.Map &&
                    target.Spawned && target.Map==Pawn.Map && target.HostileTo(Pawn))
                {
                    float power=ThreadPower(Stitch.Torch);
                    if (power>0 && path.Trigger(Stitch.Torch))
                    {
                        bonus+=Remedy.Volley(power)/100f;
                        TraceMedicine(target,Stitch.Torch);
                    }
                }
            }
            volleyTarget=target.thingIDNumber;volleyShooter=shooter.thingIDNumber;volleyAt=now;
            return 1+bonus;
        }
    }
}
