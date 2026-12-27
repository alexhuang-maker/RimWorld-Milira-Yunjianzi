using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        // Retain the original names so an in-flight cast from an older save can finish.
        private enum WindCall { None, Sign, Relay, Order, Rise, Chorus }
        private WindCall legacyWindCall;
        private int legacyGatherAt, windSignReady;
        private WindVortex vortex;
        private void ExposeWindGather()
        {
            Scribe_Deep.Look(ref vortex,"windVortex");
            Scribe_Values.Look(ref windSignReady,"windSignReady");
            if(Scribe.mode==LoadSaveMode.LoadingVars && vortex==null)
            {
                Scribe_Values.Look(ref legacyWindCall,"windGatherCall");
                Scribe_Values.Look(ref legacyGatherAt,"windGatherAt");
            }
        }

        private void CallWind(WindCall call)
        {
            int now=HolyLight.Now;
            var focus=WindTarget;
            if(focus==null || !WindActive || focus.Position.Fogged(Pawn.Map))return;
            if(vortex!=null && (!vortex.OnMap(Pawn.Map) || now>=vortex.until+WindVortex.Fade))vortex=null;
            if(call==WindCall.Sign && (now<windSignReady || vortex!=null))return;
            if(vortex==null)
            {
                vortex=new WindVortex { mapId=Pawn.Map.uniqueID, start=now, anchor=focus.Position,
                    position=focus.Position.ToVector3Shifted() };
            }
            else if(now>=vortex.until)
            {
                // Relight a dissipating column in place, matching its remaining opacity.
                vortex.start=now-Mathf.RoundToInt(38f*(1-(now-vortex.until)/(float)WindVortex.Fade));
                vortex.guide=IntVec3.Invalid;
                vortex.lastRadius=0;
                vortex.nextHeavy=vortex.nextGiant=0;
                vortex.caught.Clear();
            }
            vortex.anchor=focus.Position;
            if(call==WindCall.Chorus) vortex.chorusEnd=now+WindVortex.ChorusTicks;
            else if(call==WindCall.Sign) windSignReady=vortex.until=now+240;
            else vortex.orderEnd=orderUntil;
            vortex.until=Mathf.Max(vortex.until,Mathf.Max(vortex.OrderWindEnd,vortex.chorusEnd));
            if(vortex.width<=0f)vortex.width=vortex.Radius(now);
            // Spells strengthen the existing storm. A relay only changes its course.
            vortex.nextPull=now+WindVortex.WindUp;
            SyncBellEye(vortex,now,true);
        }

        // The bell grants a second footprint, never a second cast or a second damage clock.
        private void SyncBellEye(WindVortex storm,int now,bool casting=false)
        {
            var eye=storm.bellEye;
            if(eye!=null && (now>=eye.until+WindVortex.Fade || !eye.position.ToIntVec3().InBounds(Pawn.Map)))
                eye=storm.bellEye=null;
            if(now>=storm.until || Bell==null)
            {
                if(eye!=null)
                {
                    eye.until=Mathf.Min(eye.until,now);
                    eye.caught.Clear();
                    eye.carriedAt=IntVec3.Invalid;
                }
                return;
            }

            bool spawn=eye==null;
            if(spawn)eye=storm.bellEye=new WindEye { start=now, anchor=storm.anchor, position=storm.position };
            else if(now>=eye.until)
            {
                eye.start=now-Mathf.RoundToInt(38f*(1-(now-eye.until)/(float)WindVortex.Fade));
                eye.caught.Clear();
                eye.carriedAt=IntVec3.Invalid;
                casting=true;
            }
            eye.until=storm.until;
            if(spawn || casting || (!storm.guide.IsValid && eye.caught.Count==0 && now>=storm.nextPull))
                AimBellEye(storm,now);
            if(spawn && !storm.guide.IsValid)eye.position=eye.anchor.ToVector3Shifted();
        }

        private void AimBellEye(WindVortex storm,int now)
        {
            var eye=storm.bellEye;
            if(eye==null || now>=eye.until)return;
            var map=Pawn.Map;
            int radius=storm.Radius(now);
            bool guided=storm.guide.IsValid;
            var center=guided ? storm.guide : storm.anchor;
            if(!center.InBounds(map))return;
            bool Clear(IntVec3 cell)=>WindEye.Open(cell,map) && GenSight.LineOfSight(center,cell,map,true) &&
                GenSight.LineOfSight(Pawn.Position,cell,map,true);
            if(!guided)
            {
                eye.guide=IntVec3.Invalid;
                // Seek a second group within one diameter. Keep a captured group in its own eye.
                if(eye.caught.Count>0 && eye.anchor.InHorDistOf(center,2*radius) &&
                    !eye.anchor.InHorDistOf(center,radius) && Clear(eye.anchor))return;
                var flank=GenRadial.RadialDistinctThingsAround(center,map,2*radius,true).OfType<Pawn>()
                    .Where(p=>WindDefs.Enemy(p,Pawn) && !p.Position.InHorDistOf(center,radius) &&
                        !storm.caught.Contains(p) && !PairedMelee.Active(p) && Clear(p.Position))
                    .OrderBy(p=>p.Position.DistanceToSquared(eye.anchor)).ThenBy(p=>p.thingIDNumber).FirstOrDefault();
                if(flank!=null){eye.anchor=flank.Position;return;}
            }
            // With no separate group, form up on an open flank. Try both sides before closing in.
            var delta=center-Pawn.Position;
            var offset=guided ? eye.position.ToIntVec3()-storm.position.ToIntVec3() : eye.anchor-center;
            bool horizontal=guided && offset!=IntVec3.Zero ? Mathf.Abs(offset.x)>=Mathf.Abs(offset.z) :
                Mathf.Abs(delta.x)<Mathf.Abs(delta.z);
            var side=horizontal ? new IntVec3(1,0,0) : new IntVec3(0,0,1);
            if(offset.x*side.x+offset.z*side.z<0)side=-side;
            var forward=new IntVec3(side.z,0,-side.x);
            var destination=center;
            for(int d=radius;d>0;d--)
            {
                if(Clear(center+side*d)){destination=center+side*d;break;}
                if(Clear(center-side*d)){destination=center-side*d;break;}
                if(Clear(center+forward*d)){destination=center+forward*d;break;}
                if(Clear(center-forward*d)){destination=center-forward*d;break;}
            }
            if(guided)eye.guide=destination;
            else eye.anchor=destination;
        }

        private void TickWindGather()
        {
            int now=HolyLight.Now;
            if(legacyWindCall!=WindCall.None)
            {
                var call=legacyWindCall;
                legacyWindCall=WindCall.None;
                if(vortex==null && (call==WindCall.Sign || (call==WindCall.Chorus && HasSkill(YunjianziSkills.WindChorus)) ||
                    UnderOrder(WindTarget)))
                {
                    CallWind(call);
                    if(vortex!=null)vortex.nextPull=Mathf.Max(now,legacyGatherAt);
                }
            }
            var storm=vortex;
            if(storm==null)return;
            var map=Pawn.Map;
            if(!storm.OnMap(map) || now>=storm.until+WindVortex.Fade){vortex=null;return;}
            if(!WindActive)storm.until=Mathf.Min(storm.until,now);
            if(now<storm.until)
            {
                if(storm.orderEnd>now && WindTarget is Pawn target && UnderOrder(target) &&
                    !storm.caught.Contains(target) && storm.bellEye?.caught.Contains(target)!=true && !target.Position.Fogged(map))
                    storm.anchor=target.Position;
                storm.width=Mathf.MoveTowards(storm.width,storm.Radius(now),.048f);
            }
            SyncBellEye(storm,now);
            storm.Advance(map,now,Pawn.thingIDNumber);
            var twin=storm.bellEye;
            twin?.Advance(map,now,Pawn.thingIDNumber+137);
            if(now>=storm.until){storm.caught.Clear();return;}
            if(twin!=null && (now>=twin.until || now<twin.start+WindVortex.WindUp))twin=null;
            int age=now-storm.lastPull;
            bool gather=now>=storm.nextPull;
            if(!gather && (age%WindVortex.Hold!=0 || (storm.caught.Count==0 && (twin==null || twin.caught.Count==0))))return;
            ResolveWind(storm,twin,map,now,age,gather);
        }

        private void ResolveWind(WindVortex storm,WindEye twin,Map map,int now,int age,bool gather)
        {
            // The outgoing tide delays both intakes without releasing captives in either eye.
            int waterUntil=map.GetComponent<WaterMap>().EarliestWindGather(Pawn);
            bool wave=waterUntil>now;
            if(wave)
            {
                storm.nextPull=Mathf.Max(storm.nextPull,waterUntil);
                gather=false;
            }
            var (radius,slots,pull,basePower)=storm.Stage(now,Realm);
            bool Exposed(Pawn p)=>WindDefs.Enemy(p,Pawn) && !PairedMelee.Active(p) && !p.Position.Fogged(map) &&
                GenSight.LineOfSight(Pawn.Position,p.Position,map,true);
            // An obstructed eye cannot see or move targets, but the other may still be clear.
            int DistanceSq(WindEye eye,Pawn p)
            {
                if(eye==null)return int.MaxValue;
                var center=eye.position.ToIntVec3();
                return p.Position.InHorDistOf(center,radius) && GenSight.LineOfSight(center,p.Position,map,true)
                    ? p.Position.DistanceToSquared(center) : int.MaxValue;
            }
            WindEye Prepare(WindEye eye)
            {
                if(eye==null)return null;
                var center=eye.position.ToIntVec3();
                if(!WindEye.Open(center,map) || !GenSight.LineOfSight(Pawn.Position,center,map,true))
                {
                    eye.caught.Clear();
                    eye.carriedAt=IntVec3.Invalid;
                    return null;
                }
                for(int i=eye.caught.Count-1;i>=0;i--)
                {
                    var p=eye.caught[i];
                    if(!Exposed(p) || p.BodySize>WindVortex.LiftLimit || DistanceSq(eye,p)==int.MaxValue)
                        eye.caught.RemoveAt(i);
                }
                return eye;
            }
            var first=Prepare(storm);
            var second=Prepare(twin);
            if(first==null && second==null)
            {
                storm.nextPull=Mathf.Max(storm.nextPull,now+WindVortex.Hold);
                return;
            }

            var fx=map.GetComponent<WindMap>();
            int ridingFirst=first?.caught.Count??0, ridingSecond=second?.caught.Count??0;
            (Pawn pawn,int a,int b)[] targets=null;
            if(gather)
            {
                storm.nextPull=now+WindVortex.Beat;
                storm.lastPull=now;
                storm.lastRadius=radius;
                bool heavy=now>=storm.nextHeavy;
                bool giant=now>=storm.nextGiant;
                if(heavy)storm.nextHeavy=now+WindVortex.Beat*2;
                if(giant)storm.nextGiant=now+WindVortex.Beat*4;
                int slotsA=slots, slotsB=slots;

                // Snapshot the union before moving anyone. Each pawn goes to just one eye,
                // even if the first tug would move it across the other eye's boundary.
                IEnumerable<Pawn> Around(WindEye eye)=>GenRadial.RadialDistinctThingsAround(
                    eye.position.ToIntVec3(),map,radius,true).OfType<Pawn>();
                var nearby=Around(first??second);
                if(first!=null && second!=null)nearby=nearby.Concat(Around(second)).Distinct();
                targets=nearby.Where(Exposed).Select(p=>(pawn:p,a:DistanceSq(first,p),b:DistanceSq(second,p)))
                    .Where(t=>t.a!=int.MaxValue || t.b!=int.MaxValue)
                    .OrderBy(t=>Mathf.Min(t.a,t.b)).ThenBy(t=>t.pawn.thingIDNumber).ToArray();
                foreach(var (p,a,b) in targets)
                {
                    if(first?.caught.Contains(p)==true || second?.caught.Contains(p)==true)continue;
                    // Only outer arrivals use a slot. Existing captives stay with their original eye.
                    bool canA=a!=int.MaxValue && (a<=2 || slotsA>0);
                    bool canB=b!=int.MaxValue && (b<=2 || slotsB>0);
                    if(!canA && !canB)continue;
                    bool useFirst=canA && (!canB || a<=b);
                    int distance=useFirst?a:b;
                    var eye=useFirst?first:second;
                    if(p.BodySize>WindVortex.LiftLimit)
                    {
                        bool tug=p.BodySize>=WindVortex.GiantSize ? giant : heavy;
                        if(distance<=2 || !tug || !PullInward(p,eye.position.ToIntVec3(),1,fx))continue;
                    }
                    else eye.caught.Add(p);
                    if(distance>2){if(useFirst)slotsA--;else slotsB--;}
                }
            }

            bool carry=!wave && (gather || age%(WindVortex.Beat/2)==0);
            if(first!=null)CarryWind(first,ridingFirst,fx,now,age,pull,carry,wave);
            if(second!=null)CarryWind(second,ridingSecond,fx,now,age,pull,carry,wave);

            // Recheck both ranges after displacement. Pick the stronger hit before armour,
            // shields and on-hit effects, including for enemies beyond the intake limits.
            if(targets==null || targets.Length==0)return;
            float power=YunjianziStrength.Damage(basePower);
            foreach(var (p,_,_) in targets)
            {
                if(!Exposed(p))continue;
                int a=DistanceSq(first,p), b=DistanceSq(second,p);
                int best=Mathf.Min(a,b);
                if(best==int.MaxValue)continue;
                float edge=Mathf.InverseLerp(1.5f,radius,Mathf.Sqrt(best));
                WindDamage.Cut(this,p,(a<=b?first:second).position,power*Mathf.Lerp(1f,.45f,edge),vortexHit:true);
            }
        }

        private void CarryWind(WindEye eye,int riding,WindMap fx,int now,int age,int pull,bool carry,bool wave)
        {
            var center=eye.position.ToIntVec3();
            var caught=eye.caught;
            var shift=eye.carriedAt.IsValid ? center-eye.carriedAt : IntVec3.Zero;
            if(carry && riding>1 && shift!=IntVec3.Zero)
            {
                // Translate the front rank first. Each rank vacates the cells the next needs.
                int Projection(Pawn p)=>p.Position.x*shift.x+p.Position.z*shift.z;
                caught.Sort(0,riding,Comparer<Pawn>.Create((a,b)=>{
                    int order=Projection(b).CompareTo(Projection(a));
                    return order!=0 ? order : a.thingIDNumber.CompareTo(b.thingIDNumber);
                }));
            }
            // Keep the hold continuous without leaving a long stun behind on release.
            // Occupants follow the eye twice per beat, so steering cannot outrun a human.
            int remainingTicks=eye.until-now;
            for(int i=0;i<caught.Count;i++)
            {
                var p=caught[i];
                if(p.stances?.stunner is RimWorld.StunHandler stun)
                {
                    // A pawn ticking after the caster will spend one stun tick this very frame.
                    // Cover that tick, including the final fraction of a beat.
                    int hold=Mathf.Min(WindVortex.Hold+2,remainingTicks+(p.stances.lastTickFullBodyBusy==now?0:1));
                    if(stun.StunTicksLeft<hold)stun.StunFor(hold,Pawn,addBattleLog:false,showMote:false);
                }
                if(!carry)
                {
                    if(wave && age%(WindVortex.Beat/2)==0)
                        fx.Suspend(p,Mathf.Min(WindVortex.Beat/2,eye.until-now));
                    continue;
                }
                // Carry the inner group in formation. Pull stragglers and new arrivals inward.
                bool ridingEye=i<riding && shift!=IntVec3.Zero && p.Position.InHorDistOf(eye.carriedAt,2.5f);
                bool moved=ridingEye && PullInward(p,p.Position+shift,3,fx,caught,landOnGoal:true);
                if(!moved && !p.Position.AdjacentTo8WayOrInside(center))
                    PullInward(p,center,pull,fx,caught);
                fx.Suspend(p,Mathf.Min(WindVortex.Beat/2,eye.until-now));
            }
            if(wave)eye.carriedAt=IntVec3.Invalid;
            else if(carry)eye.carriedAt=center;
        }

        private static bool PullInward(Pawn p,IntVec3 center,int steps,WindMap fx,List<Pawn> flying=null,bool landOnGoal=false)
        {
            var map=p.Map;
            var origin=p.Position;
            var last=origin;
            var landing=origin;
            var d=center-origin;
            int span=Mathf.Max(Mathf.Abs(d.x),Mathf.Abs(d.z));
            for(int i=1;i<=steps && i<=(landOnGoal?span:span-1);i++)
            {
                var next=origin+new IntVec3(Mathf.RoundToInt(d.x*i/(float)span),0,Mathf.RoundToInt(d.z*i/(float)span));
                if(!next.InBounds(map) || next.Fogged(map) || !next.Standable(map) || !next.WalkableBy(map,p) ||
                    !GenSight.LineOfSight(last,next,map,true))break;
                if(next.x!=last.x && next.z!=last.z &&
                    (!new IntVec3(next.x,0,last.z).Standable(map) || !new IntVec3(last.x,0,next.z).Standable(map)))break;
                // Captives may pass over one another, never over bystanders or through cover.
                var occupant=next.GetFirstPawn(map);
                if(occupant==null)landing=next;
                else if(flying==null || !flying.Contains(occupant))break;
                last=next;
            }
            if(landing==origin)return false;
            // Reset invalid paths only. The hold also stops a stationary gunner in the eye.
            bool moving=p.pather.Moving;
            var from=p.DrawPos;
            p.Position=landing;
            p.Notify_Teleported(endCurrentJob:moving,resetTweenedPos:false);
            fx.Drag(p,from,landing.ToVector3Shifted());
            return true;
        }
    }
}
