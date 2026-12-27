using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal sealed class CommandWard : IExposable
    {
        internal int lampFlashEnd; // Visual only, avoids double-drawing the commander's own lantern.
        // Each ship carries its own lamp and its own received-aid lockouts.
        internal int encounterEnd,refill,bell,dispatch,litUntil,barrierEnd,blocks,bellLock,shadowEnd,shadowLock;
        internal bool lit,guard,copy,blade;
        internal Pawn pending;
        internal float damage;
        internal List<int> ticks=new();
        internal List<float> peaks=new();
        internal void LeaveField()
        {
            encounterEnd=litUntil=barrierEnd=shadowEnd=lampFlashEnd=0;
            pending=null;
            lit=guard=copy=false;
            ticks.Clear();peaks.Clear();
        }
        // Only a reduction can erase a peak. Maintain a monotonic window of pre-hit values.
        internal float Record(int now,float value)
        {
            while(ticks.Count>0 && ticks[0]<now-180){ticks.RemoveAt(0);peaks.RemoveAt(0);}
            while(peaks.Count>0 && peaks[peaks.Count-1]<=value){ticks.RemoveAt(ticks.Count-1);peaks.RemoveAt(peaks.Count-1);}
            if(ticks.Count==0 || ticks[ticks.Count-1]!=now){ticks.Add(now);peaks.Add(value);}
            return peaks[0];
        }
        public void ExposeData()
        {
            Scribe_Values.Look(ref encounterEnd,"encounterEnd");
            Scribe_Values.Look(ref refill,"refill");
            Scribe_Values.Look(ref bell,"bell");
            Scribe_Values.Look(ref dispatch,"dispatch");
            Scribe_Values.Look(ref litUntil,"litUntil");
            Scribe_Values.Look(ref barrierEnd,"barrierEnd");
            Scribe_Values.Look(ref blocks,"blocks");
            Scribe_Values.Look(ref bellLock,"bellLock");
            Scribe_Values.Look(ref shadowEnd,"shadowEnd");
            Scribe_Values.Look(ref shadowLock,"shadowLock");
            Scribe_Values.Look(ref lit,"lit");
            Scribe_Values.Look(ref guard,"guard");
            Scribe_Values.Look(ref copy,"copy");
            Scribe_Values.Look(ref blade,"blade");
            Scribe_Values.Look(ref damage,"damage");
            Scribe_References.Look(ref pending,"pending");
            Scribe_Collections.Look(ref ticks,"ticks",LookMode.Value);
            Scribe_Collections.Look(ref peaks,"peaks",LookMode.Value);
        }
    }

    public sealed partial class CompYunjianziShenji
    {
        internal bool CanCommand => Pawn.kindDef==YJZDefOf.YJZ_Shenji_Tianjiang && Pawn.Spawned && !Pawn.Downed &&
            !Pawn.Dead && ownerThingId>=0 && Pawn.health?.hediffSet.HasHediff(YJZDefOf.YJZ_Hediff_CloudCommandChip)==true &&
            !Pawn.stances.stunner.Stunned && Pawn.Awake();
        private CommandWard Ward=>ward??=new CommandWard();
        private void EnterFormation(int now)
        {
            if(Ward.litUntil<=now)ward.lit=true;
            ward.litUntil=now+DisengageTicks;
        }
        internal void CommandTick(int now,JiuxiaoField field)
        {
            bool engaged=false;
            foreach(var unit in field.units)
                if(Comrade(unit) && (unit.contactUntil>now && (unit.rushUntil<=now ||
                    Pawn.Map.attackTargetsCache.TargetsHostileToColony.Any(t=>t.Thing!=null && t.Thing.HostileTo(Pawn))) ||
                    now-unit.sanyuanCombatTick<DisengageTicks))
                {engaged=true;break;}
            if(!engaged)return;
            if(Ward.encounterEnd<=now)
            {
                ward.refill=now+240;
            }
            ward.encounterEnd=now+DisengageTicks;
            if(now<ward.refill && now<ward.dispatch)
            {
                foreach(var unit in field.units)if(Comrade(unit))unit.EnterFormation(now);
                return;
            }
            var allies=field.units.Where(Comrade).OrderBy(u=>u.shield/Mathf.Max(1,u.ShieldMax))
                .ThenBy(u=>u.Pawn.thingIDNumber).ToArray();
            foreach(var unit in allies)unit.EnterFormation(now);
            if(now>=ward.refill)
            {
                ward.refill=now+240;
                var missing=allies.FirstOrDefault(u=>!u.ward.lit);
                if(missing!=null)missing.ward.lit=true;
            }
            if(now<ward.dispatch)return;
            Dictionary<Pawn,List<Pawn>> threats=null;
            foreach(var p in Pawn.Map.mapPawns.AllPawnsSpawned)
            {
                if(LockedTarget(p) is not Pawn target || !Comrade(target.TryGetComp<CompYunjianziShenji>()) ||
                    !HostileUnit(p))continue;
                threats??=new Dictionary<Pawn,List<Pawn>>();
                if(!threats.TryGetValue(target,out var targets))threats[target]=targets=new List<Pawn>();
                targets.Add(p);
            }
            foreach(var ally in allies)
            {
                if(ally.ward.shadowLock>now)continue;
                List<Pawn> attackers=null;
                threats?.TryGetValue(ally.Pawn,out attackers);
                if(!(attackers?.Count>=2) && !(ally.ShieldMax>0 && ally.shield<=ally.ShieldMax*.4f &&
                    now-ally.lastShieldHitTick<DisengageTicks))continue;
                var pos=ally.Pawn.Position;
                var enemy=attackers?.Where(p=>CanReach(p,pos)).OrderByDescending(p=>p.kindDef.combatPower)
                    .ThenBy(p=>p.Position.DistanceToSquared(pos)).FirstOrDefault() ??
                    Enemies(pos,40).FirstOrDefault(p=>CanReach(p,pos));
                ward.dispatch=now+480;
                ally.ward.shadowEnd=now+240;
                ally.ward.shadowLock=now+480;
                ally.ward.guard=ally.ward.copy=true;
                if(enemy!=null)
                {
                    Trace(SkyFx.Blade,ally.Pawn.DrawPos,enemy.DrawPos);
                    RelicHit(enemy,24,true);
                }
                break;
            }
        }
        private bool GuardProjection(DamageInfo hit,int now)
        {
            if(ward==null || !ward.guard || now>=ward.shadowEnd || !Pawn.Spawned || Pawn.Downed ||
                hit.Def==null || !hit.Def.harmsHealth || hit.Def==DamageDefOf.EMP || hit.Amount<=0 ||
                hit.Instigator==null || !hit.Instigator.HostileTo(Pawn))return false;
            ward.guard=false;
            Trace(SkyFx.TwinBlade,Pawn.DrawPos,hit.Instigator.DrawPos);
            return true;
        }
        internal bool ProtectShield(DamageInfo hit,int now,float cost,bool melee)
        {
            if(!Pawn.Spawned || Pawn.Downed || hit.Instigator==null || !hit.Instigator.HostileTo(Pawn)) return false;
            CompYunjianziShenji source=null;
            foreach(var unit in Field.units)
            {
                if(!Comrade(unit) || !unit.CanCommand)continue;
                source=unit;
                if(unit.Ward.bell<=now)break;
            }
            // A lamp and its remaining charges belong to the recipient. Only
            // a live commander can grant a fresh lamp or invoke the bell.
            if(source!=null)EnterFormation(now);
            else if(ward==null || (now>=ward.litUntil && now>=ward.barrierEnd))return false;
            float peak=ward.Record(now,shield);
            // A single hit can spend at most one layer. EMP stays on the original deflection path.
            if(ward.blocks>0 && now<ward.barrierEnd && (melee || (hit.Def.isRanged || hit.Weapon?.IsRangedWeapon==true) && !hit.Def.isExplosive))
            {
                ward.blocks=melee?0:ward.blocks-1;
                ward.lampFlashEnd=now+14;
                Field.Emit(SkyFx.Lamp,Pawn.DrawPos,Pawn.DrawPos,14,carrier:Pawn);
                return true;
            }
            if(ward.lit && now<ward.litUntil && shield-cost<=ShieldMax*.30f)
            {
                ward.lit=false;
                ward.blocks=2;
                ward.barrierEnd=now+120;
                ward.lampFlashEnd=now+38;
                Field.Emit(SkyFx.Lamp,Pawn.DrawPos,Pawn.DrawPos,38,carrier:Pawn);
                return true;
            }
            if(source==null || shield>cost || now<ward.bellLock || now<source.ward.bell)return false;
            source.ward.bell=ward.bellLock=now+720;
            shield=Mathf.Min(ShieldMax,peak);
            Field.Emit(SkyFx.Bell,Pawn.DrawPos,Pawn.DrawPos,54,carrier:Pawn);
            return true;
        }
        internal void MirrorOrdinaryAttack(Pawn enemy,DamageInfo hit)
        {
            if(ward==null || !ward.copy || resolvingBranch || GenTicks.TicksGame>=ward.shadowEnd || !Pawn.Spawned ||
                !HostileUnit(enemy) || hit.Weapon==null || hit.Weapon!=Pawn.equipment?.Primary?.def || hit.Def.isExplosive)return;
            bool blade=hit.Weapon.IsMeleeWeapon;
            if(blade && !Pawn.Position.AdjacentTo8WayOrInside(enemy.Position))return;
            if(!blade && !hit.Weapon.IsRangedWeapon)return;
            ward.pending=enemy;
            ward.blade=blade;
            ward.damage=hit.Amount;
            ward.copy=false;
        }
        private void ResolveProjection(int now)
        {
            Pawn p=ward.pending;
            ward.pending=null;
            if(!CanReach(p,Pawn.Position) || now>ward.shadowEnd)return;
            Trace(SkyFx.Blade,Pawn.DrawPos+Vector3.right*.65f,p.DrawPos);
            JiuxiaoImpact.Apply(p,new DamageInfo(ward.blade?DamageDefOf.Stab:YJZDefOf.YJZ_Projectile_ShenjiChainLaser.projectile.damageDef,
                ward.damage,.85f,-1,Pawn));
        }
        private string CommandStatus()
        {
            if(!CanCommand)return "";
            int now=GenTicks.TicksGame;
            string Time(int tick)=>tick>now?$"{(tick-now)/60f:0.0} 秒":"就绪";
            return $"灵术演算　回天钟 {Time(ward?.bell??0)}　点将台 {Time(ward?.dispatch??0)}\n";
        }
    }
}
