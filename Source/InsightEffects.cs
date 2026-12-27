using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed class InsightPulse:IExposable
    {
        internal Stitch id;
        internal int ready, misses, charges, until;
        public void ExposeData()
        {
            Scribe_Values.Look(ref id,"trait");
            Scribe_Values.Look(ref ready,"next");
            Scribe_Values.Look(ref misses,"misses");
            Scribe_Values.Look(ref charges,"uses");
            Scribe_Values.Look(ref until,"expiry");
        }
    }

    public sealed partial class RobePath
    {
        private List<InsightPulse> pulses=new List<InsightPulse>();
        internal int quiet, cadence;
        private void ExposePulses()
        {
            Scribe_Values.Look(ref quiet,"quiet");
            Scribe_Values.Look(ref cadence,"cadence");
            Scribe_Collections.Look(ref pulses,"insightPulses",LookMode.Deep);
            pulses??=new List<InsightPulse>();
        }
        internal void ForgetPulse(Stitch id)=>pulses.RemoveAll(p=>p.id==id);
        internal InsightPulse Pulse(Stitch id,bool create=false)
        {
            for(int i=0;i<pulses.Count;i++)if(pulses[i].id==id)return pulses[i];
            if(!create)return null;
            var pending=new InsightPulse{id=id};pulses.Add(pending);return pending;
        }
        internal int Odds(Insight x)=>Math.Min(100,x.chance*(1+(Pulse(x.id)?.misses??0)));
        internal bool Spend(Stitch id,int limit)
        {
            var state=Pulse(id);
            if(state==null || state.charges<=0 || state.until>0 && state.until<=HolyLight.Now || Power(id,limit)<=0)return false;
            state.charges--;return true;
        }
    }

    public sealed partial class CompYunjianziShenji
    {
        internal bool GiveCharge(int percent,int earlier)
        {
            int now=HolyLight.Now;
            if(ShieldMax<=0)return false;
            if(shieldBrokenUntil>now)
            {
                if(earlier<=0)return false;
                shieldBrokenUntil=Math.Max(now,shieldBrokenUntil-earlier);return true;
            }
            if(shield>=ShieldMax || percent<=0)return false;
            shield=Math.Min(ShieldMax,shield+ShieldMax*percent*.01f);return true;
        }
    }

    public sealed partial class CompYunjianziCultivation
    {
        // Each event snapshots its center. Dispatch never runs while inspecting
        // damage, painting UI or ticking a pawn without a qualifying action.
        private struct Moment
        {
            internal Omen at;
            internal Pawn target,shooter;
            internal Thing dodgeSource;
            internal Vector3 center,from;
            internal float value,room;
            internal bool evil;
            internal ICollection<Pawn> wave;
        }
        private float InvokeTraits(Omen at,Pawn target=null,Vector3? point=null,Vector3? from=null,float value=0,float room=0,bool evil=false,ICollection<Pawn> wave=null,Pawn shooter=null,Thing dodgeSource=null)
        {
            if(!Pawn.Spawned || Pawn.Dead)return 1;
            var origin=Pawn.Position.ToVector3Shifted();
            var e=new Moment{at=at,target=target,center=point??(target?.Spawned==true ? target.Position.ToVector3Shifted() : origin),
                from=from??origin,value=value,room=room,evil=evil,wave=wave,shooter=shooter,dodgeSource=dodgeSource??target};
            float taken=1;
            if(at<=Omen.Break || at is Omen.Thunder or Omen.Fire or Omen.Holy or Omen.Water or Omen.Wind or Omen.Dodge)
                Dispatch(Blade?.path,e,ref taken);
            if(at>=Omen.Break)Dispatch(WornRobe?.Active,e,ref taken);
            return taken;
        }

        private void Dispatch(RobePath path,Moment e,ref float taken)
        {
            if(path==null || path.picks.Count==0)return;
            int now=HolyLight.Now,limit=Realm*10;
            bool Spend(Stitch id)=>path.Spend(id,limit);
            if(e.at==Omen.Cast)
            {
                path.cadence=(path.cadence+1)%3;
                float saved=0;
                if(e.room>0 && Spend(Stitch.StillLake)){saved+=2;TraceWeave(Pawn,Stitch.StillLake);}
                if(e.room>saved && Spend(Stitch.EmptyCup)){saved+=6;TraceWeave(Pawn,Stitch.EmptyCup);}
                if(saved>0)Energy+=Math.Min(saved,e.room);
                if(Spend(Stitch.NewLeaf) && RestoreFromRobe(ShieldMax*.03f))TraceWeave(Pawn,Stitch.NewLeaf);
                if(TurnSpell(60,true) && Spend(Stitch.HoldBreath)){TurnSpell(60);TraceWeave(Pawn,Stitch.HoldBreath);}
            }
            if(e.at==Omen.Hurt)
            {
                foreach(var id in StoredDefense)
                {
                    if(taken<=.4f || !Spend(id))continue;
                    taken=Math.Max(.4f,taken*(1f-Insight.For((int)id).amount*.01f));
                    TraceWeave(Pawn,id);
                }
            }
            int n=Math.Min(limit,path.picks.Count);
            for(int i=0;i<n;i++)
            {
                var x=Insight.For(path.picks[i]/4);
                if(x==null || x.at!=e.at || (x.bit!=0 && (path.daoMask&x.bit)==0))continue;
                var state=path.Pulse(x.id,true);
                if(now<state.ready || !Qualifies(e,x,path,taken))continue;
                if(x.chance<100 && !Rand.Chance(path.Odds(x)*.01f)){state.misses++;continue;}
                if(!Manifest(e,x,path,state,ref taken))continue;
                state.ready=now+x.seconds*60;
                state.misses=0;
                TraceWeave(e.at==Omen.Machine ? e.target : Pawn,x.id);
            }
        }
        private static readonly Stitch[] StoredDefense={Stitch.Hide,Stitch.QuietSnow,Stitch.Grace};

        private bool Qualifies(Moment e,Insight x,RobePath path,float taken)
        {
            Pawn p=e.target;
            switch(x.effect)
            {
                case Gift.Daze:if(!ValidSwordEnemy(Pawn,p) || p.stances?.stunner==null)return false;break;
                case Gift.Soften:case Gift.Guard:if(taken<=.4f || x.effect==Gift.Guard && Energy<10)return false;break;
                case Gift.Mend:case Gift.Triage:if(!Injuries(Pawn).Any())return false;break;
                case Gift.Repair:if(p==null || !Injuries(p).Any())return false;break;
                case Gift.Battery:
                    var gear=p?.TryGetComp<CompYunjianziShenji>();
                    if(gear==null || gear.ShieldBrokenTicksRemaining>0 || gear.ShieldEnergy>=gear.ShieldMax)return false;
                    break;
                case Gift.Study:if(WornRobe.focus>=CompCloudWardrobe.FocusCost*3)return false;break;
                case Gift.Clean:if(!TurnSpell(x.amount,true))return false;break;
                case Gift.Ward:if(ShieldMax<=0 || Shield>=ShieldMax)return false;break;
                case Gift.Mana:if(Energy>=EnergyMax)return false;break;
                case Gift.Blink:if(blinkReadyTick<=Math.Max(blinkEarliest,HolyLight.Now))return false;break;
                case Gift.Rain:if(swordRainNextChargeTick<=HolyLight.Now)return false;break;
                case Gift.Refresh:if(path.pillUntil<=HolyLight.Now || path.pillUntil>path.pillReady+1200)return false;break;
            }
            return x.condition switch{
                When.Alone=>ValidSwordEnemy(Pawn,p) && !NearbySwordTargets(e.center.ToIntVec3(),5,p).Any(),
                When.Crowd=>NearbySwordTargets(e.center.ToIntVec3(),5).Take(2).Count()==2,
                When.LowWard=>Shield<ShieldMax*.3f,
                When.FullWard=>ShieldMax>0 && Shield>=ShieldMax*.8f,
                When.Third=>e.at==Omen.Hit ? path.chain==2 : path.cadence==0,
                When.Opening=>p?.health.summaryHealth.SummaryHealthPercent>=.9f,
                When.Finish=>p?.health.summaryHealth.SummaryHealthPercent<.4f,
                When.Evil=>e.evil || p!=null && CompZhuxie.Evil(p),
                When.Stunned=>p?.stances?.stunner?.Stunned==true,
                When.FullMana=>EnergyMax>0 && Energy>=EnergyMax*.8f,
                When.LowMana=>Energy<EnergyMax*.3f,
                When.Far=>p!=null && Pawn.Position.DistanceToSquared(p.Position)>=64,
                When.Near=>p!=null && Pawn.Position.DistanceToSquared(p.Position)<=4,
                When.Mark=>p!=null && p==Blade.mark && Blade.brandUntil>HolyLight.Now,
                When.Wounded=>Injuries(Pawn).Any(),
                When.Broken=>p?.TryGetComp<CompYunjianziShenji>()?.ShieldBrokenTicksRemaining>0,
                When.Big=>e.value>=20, When.Heavy=>e.value>=40,
                When.Still=>Pawn.pather?.Moving!=true, When.Moving=>Pawn.pather?.Moving==true,
                _=>true
            };
        }
        private bool TurnSpell(int ticks,bool preview=false)
        {
            int now=HolyLight.Now;
            int last=Math.Max(Math.Max(rainReady,nextOcean),Math.Max(nextWave,Math.Max(orderReady,arrayBlinkReadyTick)));
            if(last<=now)return false;
            if(preview)return true;
            int change=Math.Max(now,last-ticks);
            if(last==rainReady)rainReady=change;
            else if(last==nextOcean)nextOcean=change;
            else if(last==nextWave)nextWave=change;
            else if(last==orderReady)orderReady=change;
            else arrayBlinkReadyTick=change;
            return true;
        }

        private bool Manifest(Moment e,Insight x,RobePath path,InsightPulse state,ref float taken)
        {
            int n=x.amount,now=HolyLight.Now;
            if(e.at==Omen.Dodge)return DodgeGift(e.dodgeSource,e.center,x);
            Pawn p=e.target;
            bool Fix(Pawn unit)
            {
                var h=Injuries(unit).OrderByDescending(w=>w.Severity).FirstOrDefault();
                if(h==null)return false;
                h.Heal(n);return true;
            }
            IEnumerable<Pawn> Units()=>Neighbors(12).Where(a=>a.Faction==Pawn.Faction &&
                a.TryGetComp<CompYunjianziShenji>()?.IsBoundTo(Pawn)==true);
            IEnumerable<Pawn> Wounded(IEnumerable<Pawn> list)=>list.Where(a=>Injuries(a).Any())
                .OrderByDescending(a=>Injuries(a).Sum(h=>h.Severity)).ThenBy(a=>a.thingIDNumber);
            bool Aid(int count,int percent,int earlier,bool skip=false,bool all=false)
            {
                int hit=0;
                foreach(var gear in (all ? BoundShenji().Where(u=>u.Spawned && u.Map==Pawn.Map && u.Faction==Pawn.Faction) : Units())
                    .Where(u=>!skip || u!=p).Select(u=>u.TryGetComp<CompYunjianziShenji>()).Where(c=>c!=null)
                    .OrderByDescending(c=>c.ShieldMax-c.ShieldEnergy).ThenBy(c=>c.Pawn.thingIDNumber))
                    if(gear.GiveCharge(percent,earlier) && ++hit==count)break;
                return hit>0;
            }
            switch(x.effect)
            {
                case Gift.Ward:return RestoreFromRobe(ShieldMax*n*.01f);
                case Gift.Mana:Energy+=n;return true;
                case Gift.Blink:AdvanceBlink(n);return true;
                case Gift.Rain:return AdvanceRain(n);
                case Gift.Mend:HolyLight.Restore(Pawn,n,sparks:false);return true;
                case Gift.Daze:p.stances.stunner.StunFor(n,Pawn,false,false);return true;
                case Gift.Pulse:
                    int affected=0;
                    var cell=e.at==Omen.Hurt ? Pawn.Position : e.center.ToIntVec3();
                    foreach(var v in NearbySwordTargets(cell,2).Take(3)){v.stances?.stunner?.StunFor(n,Pawn,false,false);affected++;}
                    return affected>0;
                case Gift.Couple:
                    bool helped=e.shooter?.TryGetComp<CompYunjianziShenji>()?.GiveCharge(n,0)==true;
                    var mate=BoundShenji().Find(u=>u.thingIDNumber==tandemShooter && u.Spawned && u.Map==Pawn.Map);
                    if(mate!=null && mate!=e.shooter && mate.TryGetComp<CompYunjianziShenji>().GiveCharge(n,0))helped=true;
                    return helped;
                case Gift.Stride:HolyLight.SetTimed(Pawn,WaterDefs.YJZ_TreadSpeed,1,n);return true;
                case Gift.Convert:state.charges=1;state.until=now+360;return true;
                case Gift.Repair:return Fix(p);
                case Gift.Battery:return p.TryGetComp<CompYunjianziShenji>().GiveCharge(n,0);
                case Gift.Restart:return p.TryGetComp<CompYunjianziShenji>().GiveCharge(0,n);
                case Gift.Peer:return Aid(1,n,0,true);
                case Gift.Rally:return Aid(3,n,0);
                case Gift.WindLink:return Aid(int.MaxValue,n,360,all:true);
                case Gift.GroupFix:case Gift.Worst:return Wounded(Units()).Take(x.effect==Gift.Worst ? 1 : 3).Count(Fix)>0;
                case Gift.Pull:case Gift.GroupBoot:return Aid(3,0,n);
                case Gift.BatteryAid:return Aid(1,n,0);
                case Gift.Guard:Energy-=10;goto case Gift.Soften;
                case Gift.Soften:taken=Math.Max(.40f,taken*(1-n*.01f));return true;
                case Gift.Hide:case Gift.Mist:state.charges=1;state.until=now+360;return true;
                case Gift.HealAlly:case Gift.Bless:
                    var patients=Wounded(Neighbors(8).Where(a=>a.RaceProps.Humanlike && HolyLight.Ally(a,Pawn)))
                        .Take(x.effect==Gift.Bless?3:1).ToArray();
                    foreach(var a in patients)HolyLight.Restore(a,n,sparks:false);
                    return patients.Length>0;
                case Gift.Triage:
                    var injury=Injuries(Pawn).OrderByDescending(h=>h.BleedRate).ThenByDescending(h=>h.Severity).FirstOrDefault();
                    if(injury==null)return false;
                    injury.Heal(n);return true;
                case Gift.Shells:return e.wave!=null && RestoreFromRobe(ShieldMax*n*.01f*Math.Min(3,e.wave.Count));
                case Gift.Store:case Gift.Hold:case Gift.Seal:
                    if(state.charges>=3)return false;
                    state.charges++;return true;
                case Gift.Savor:state.charges=1;return true;
                case Gift.Tea:state.charges=n;return true;
                case Gift.Study:
                    var robe=WornRobe;
                    int max=CompCloudWardrobe.FocusCost*3;
                    if(robe==null || robe.focus>=max)return false;
                    robe.focus=Math.Min(max,robe.focus+n);return true;
                case Gift.Clean:return TurnSpell(n);
                case Gift.Kindle:
                    orbitStars=Math.Min(Realm,orbitStars+n);return true;
                case Gift.ThunderStep:
                    if(domainEndTick<=now)return false;
                    domainEndTick+=600;
                    if(arrayBlinkReadyTick>now)arrayBlinkReadyTick=Math.Max(now,arrayBlinkReadyTick-n);
                    return true;
                case Gift.Refresh:path.pillUntil+=n;return true;
                default:return SwordOmen(e,x);
            }
        }

        private bool SwordOmen(Moment e,Insight x)
        {
            Vector3 a=e.from,b=e.center;
            a.y=b.y=0;
            Vector3 dir=(b-a).normalized;
            if(dir.sqrMagnitude<.01f)dir=Vector3.forward;
            Vector3 side=new Vector3(-dir.z,0,dir.x);
            int count=0;
            void Launch(Stitch art,Vector3 start,Vector3 end,int bend=0,int delay=0)
            {
                FlySword(art,start,end,16,bend,delay,percent:x.amount);count++;
            }
            void Slash(Vector3 axis)=>Launch(Stitch.Pierce,b-axis,b+axis,0,count*3);
            void Spray(IEnumerable<Pawn> foes,bool stun=false)
            {
                foreach(var foe in foes)
                {
                    if(!ValidSwordEnemy(Pawn,foe))continue;
                    if(stun)foe.stances?.stunner?.StunFor(30,Pawn,false,false);
                    Launch(Stitch.Twin,x.effect==Gift.Fan ? b : a,foe.Position.ToVector3Shifted(),count%2==0?1:-1,3*count);
                }
            }
            switch(x.effect)
            {
                case Gift.Cross:Slash(side*3);Slash(dir*3);break;
                case Gift.Gates:Slash(side*6);Slash(dir*6);Slash((dir+side)*4);Slash((dir-side)*4);break;
                case Gift.Spark:Launch(Stitch.RecallEdge,b+dir*2,a);break;
                case Gift.Cage:
                    for(int i=0;i<3;i++)Launch(Stitch.Twin,b+Quaternion.AngleAxis(i*120,Vector3.up)*dir*3,b,1,i*3);
                    break;
                case Gift.Scatter:case Gift.Fan:Spray(NearbySwordTargets(b.ToIntVec3(),5,e.target).Take(3));break;
                case Gift.Burst:Launch(Stitch.Brand,b,b);break;
                case Gift.Wave:case Gift.Origin:Launch(Stitch.LastGift,a,a);break;
                case Gift.Line:Launch(Stitch.Pierce,a,b+dir);break;
                case Gift.Reverse:Launch(Stitch.Rift,b,a);break;
                case Gift.Meteor:
                    for(int i=0;i<Math.Min(5,e.value);i++)Launch(Stitch.Downpour,b,b,0,i*6);
                    break;
                case Gift.Bell:Spray(NearbySwordTargets(Pawn.Position,8).Take(4),true);break;
                case Gift.Surf:if(e.wave!=null)Spray(e.wave.Where(t=>ValidSwordEnemy(Pawn,t)).OrderBy(t=>t.thingIDNumber).Take(3));break;
                case Gift.Pin:Slash(dir*3);Slash((dir+side)*2);Slash((dir-side)*2);break;
            }
            return count>0;
        }

        private int tandemShooter=-1,tandemTarget=-1,tandemTick;
        internal void ConfirmVolley(Pawn unit,Thing enemy)
        {
            if(!Pawn.Spawned || !unit.Spawned || Pawn.Map!=unit.Map || enemy is not Pawn target || !ValidSwordEnemy(Pawn,target))return;
            int now=HolyLight.Now;
            if(tandemTarget==enemy.thingIDNumber && tandemShooter!=unit.thingIDNumber && now-tandemTick<=120)
                InvokeTraits(Omen.Volley,target,shooter:unit);
            tandemTarget=enemy.thingIDNumber;tandemShooter=unit.thingIDNumber;tandemTick=now;
        }
        internal void MachineInsights(Pawn unit)
        {
            if(unit.Spawned && unit.Map==Pawn.Map && unit.Faction==Pawn.Faction)InvokeTraits(Omen.Machine,unit);
        }
    }
}
