using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Each queued blade owns exactly one hit. The same curve and clock drive
    // its picture, including after a save made during the volley.
    internal sealed class WindFlight : IExposable
    {
        internal Pawn target,fallback;
        internal Vector3 start,bend;
        internal int launched,due;
        public void ExposeData()
        {
            Scribe_References.Look(ref target,"target");
            Scribe_References.Look(ref fallback,"fallback");
            Scribe_Values.Look(ref start,"start");
            Scribe_Values.Look(ref bend,"bend");
            Scribe_Values.Look(ref launched,"launched");
            Scribe_Values.Look(ref due,"due");
        }
    }
    internal sealed class WindFormation : IExposable
    {
        internal IntVec3 flag;
        internal JiuxiaoGate portal,legacyGate;
        internal int gateEnd=>portal?.end??0;
        internal int flagEnd,flagReady,shadowReady,cuts;
        internal int coverReady;
        // Transient pose times and facing do not affect combat.
        internal int jabAt=-100,blockAt=-100;
        internal Vector3 facing;
        internal Rot4 view;
        internal int flank=-1;
        private int row=-1;
        internal Vector3 Post=>flag.ToVector3Shifted()+new Vector3(1.76f*flank,0,1.28f*row);
        // Pick a clear place once. Combat range stays anchored at the flag,
        // and walking past the projection cannot flip it to the opposite side.
        internal void ChoosePost(Map map)
        {
            int best=int.MinValue;
            for(int z=-1;z<=1;z++)
                for(int x=-1;x<=1;x+=2)
                {
                    var at=flag+new IntVec3(x*2,0,z);
                    if(!at.InBounds(map) || at.Fogged(map) || !at.Standable(map))continue;
                    int score=z<0?3:z==0?1:0;
                    if(at.GetFirstPawn(map)!=null)score-=30;
                    for(int i=-1;i<=1;i++)
                        for(int j=-1;j<=1;j++)
                        {
                            if(i==0 && j==0)continue;
                            var near=at+new IntVec3(i,0,j);
                            if(near.InBounds(map) && near.GetFirstPawn(map)!=null)
                                score-=i==0 || j==0?5:0;
                        }
                    if(score<=best)continue;
                    best=score;
                    flank=x;
                    row=z;
                }
        }
        internal Material image;
        internal void Retire(Map map)
        {
            if(image==null)return;
            var fx=map?.GetComponent<SuimingEffects>();
            if(fx!=null)fx.RetireProjection(image,flag.ToVector3Shifted(),Rot4.South,-1,false);
            else SuimingEffects.DisposeProjection(image);
            image=null;
        }
        internal List<int> shooters=new();
        internal List<WindFlight> flights;
        internal Pawn stab,release;
        public void ExposeData()
        {
            if(Scribe.mode==LoadSaveMode.LoadingVars)legacyGate=JiuxiaoGate.ReadLegacy();
            Scribe_Values.Look(ref flag,"flag");
            Scribe_Values.Look(ref flagEnd,"flagEnd");
            Scribe_Values.Look(ref flagReady,"flagReady");
            Scribe_Values.Look(ref shadowReady,"shadowReady");
            Scribe_Values.Look(ref coverReady,"coverReady");
            Scribe_Values.Look(ref flank,"flank",-1);
            Scribe_Values.Look(ref row,"projectionRow",-1);
            Scribe_Values.Look(ref cuts,"cuts");
            Scribe_Collections.Look(ref shooters,"shooters",LookMode.Value);
            Scribe_Collections.Look(ref flights,"flights",LookMode.Deep);
            Scribe_References.Look(ref stab,"stab");
            Scribe_References.Look(ref release,"release");
        }
    }
    public sealed partial class CompYunjianziShenji
    {
        internal WindFormation GateWind=>wind;
        internal float WindShieldCost(DamageInfo hit,int now,float cost,bool melee)
        {
            if(hit.Instigator==null || !hit.Instigator.HostileTo(Pawn) || ActiveChip?.defName!=WindChip)return cost;
            if(wind!=null && now<wind.gateEnd)return cost*.5f;
            return melee?cost:cost*.75f;
        }
        // One interception per flag, regardless of how many allies are inside.
        private bool TryFlagGuard(DamageInfo hit,int now)
        {
            if(!Pawn.Spawned || Pawn.Downed || hit.Def==null || hit.Amount<=0 || !hit.Def.harmsHealth ||
                hit.Def==DamageDefOf.EMP || hit.Instigator==null || !hit.Instigator.HostileTo(Pawn))return false;
            foreach(var source in Field.units)
            {
                var w=source.wind;
                if(w==null || source==this || now>=w.flagEnd || now<w.coverReady || !Comrade(source) ||
                    !Pawn.Position.InHorDistOf(w.flag,4) || !Clear(w.flag,Pawn.Position) ||
                    source.ActiveChip?.defName!=WindChip)continue;
                w.coverReady=now+120;
                w.blockAt=now;
                Trace(SkyFx.Parry,Pawn.DrawPos,hit.Instigator.DrawPos,18);
                Field.Emit(SkyFx.Cover,w.Post,Pawn.DrawPos,20,w.flag.ToVector3Shifted());
                return true;
            }
            return false;
        }
        internal void PlantFlag(IntVec3 at,int now)
        {
            if (!Pawn.Spawned || Pawn.Downed || !at.InBounds(Pawn.Map) || ActiveChip?.defName!=WindChip ||
                wind!=null && now<wind.flagReady) return;
            wind??=new WindFormation();
            wind.Retire(Pawn.Map);
            wind.flag=at;
            wind.flagEnd=now+480;
            wind.flagReady=now+600;
            wind.shadowReady=now;
            wind.coverReady=now;
            wind.jabAt=wind.blockAt=-100;
            wind.ChoosePost(Pawn.Map);
            wind.facing=at.ToVector3Shifted()-wind.Post;
            Trace(SkyFx.Flag,at.ToVector3Shifted(),Pawn.DrawPos,28);
        }
        private void RaiseGate(IntVec3 at,int now)
        {
            wind??=new WindFormation();
            var d=at-Pawn.Position;
            Field.OpenGate(this,new JiuxiaoGate{
                center=at,axis=Mathf.Abs(d.x)>=Mathf.Abs(d.z)?new IntVec3(0,0,1):new IntVec3(1,0,0),
                opened=now,end=now+JiuxiaoGate.Lifetime});
            wind.cuts=0;
            wind.shooters.Clear();
        }
        private void StoreAttack(DamageInfo info)
        {
            if (wind==null) return;
            if (CloseStrike(info)) wind.cuts++;
            else wind.shooters.Add(info.Instigator.thingIDNumber);
            if(wind.portal!=null)wind.portal.thrust=true;
        }
        private void WindStrike(Pawn target,int now)
        {
            if (wind==null) return;
            if (wind.cuts>0 || wind.shooters.Count>0) wind.release=target;
            if (now>=wind.flagEnd || now<wind.shadowReady || !Pawn.Position.InHorDistOf(wind.flag,4f)) return;
            wind.stab=target;
            wind.shadowReady=now+60;
        }
        private void DrawBlades(Pawn victim,bool expire)
        {
            if (expire)
            {
                for(int i=0;i<guardCount;i++) wind.shooters.Add(-1);
                guardCount=0;
            }
            if(wind.cuts>0)
            {
                Trace(SkyFx.Cleave,Pawn.DrawPos,Pawn.DrawPos,23);
                var targets=Enemies(Pawn.Position,3);
                foreach(var p in targets)
                    if(CanReach(p,Pawn.Position,3))
                    {
                        StopEnemy(p,60+30*(wind.cuts-1));
                        RelicHit(p,6*wind.cuts,true);
                    }
                wind.cuts=0;
            }
            if (wind.shooters.Count>0)
            {
                var targets=Enemies(Pawn.Position,40);
                int now=GenTicks.TicksGame;
                for(int i=0;i<wind.shooters.Count;i++)
                {
                    int id=wind.shooters[i];
                    var p=targets.FirstOrDefault(t=>t.thingIDNumber==id && CanReach(t,Pawn.Position)) ??
                        (CanReach(victim,Pawn.Position)?victim:targets.FirstOrDefault(t=>CanReach(t,Pawn.Position)));
                    if(p==null) continue;
                    var from=Pawn.DrawPos;
                    var delta=(p.DrawPos-from).Yto0();
                    var normal=new Vector3(-delta.z,0,delta.x).normalized;
                    float lane=wind.shooters.Count==1?.4f:i-(wind.shooters.Count-1)*.5f;
                    var bend=(from+p.DrawPos)*.5f+normal*lane*Mathf.Clamp(delta.magnitude*.58f,1.45f,3.75f);
                    var start=JiuxiaoArt.Orbit(from,i,wind.shooters.Count,now);
                    if(i==0)
                    {
                        // Keep the original instant interruption on release.
                        Field.Emit(SkyFx.WindEdge,start,p.DrawPos,11,bend);
                        StrikeWind(p);
                    }
                    else (wind.flights??=new List<WindFlight>(2)).Add(new WindFlight{
                        start=start,bend=bend,launched=now,due=now+i*12,target=p,fallback=victim});
                }
                wind.shooters.Clear();
            }
            wind.release=null;
        }
        private void StrikeWind(Pawn target)
        {
            StopEnemy(target,75);
            RelicHit(target,6,true);
        }
        private void TickFlights(int now)
        {
            var flights=wind.flights;
            for(int i=0;i<flights.Count;)
            {
                var blade=flights[i];
                if(!HostileUnit(blade.target))
                    blade.target=CanReach(blade.fallback,Pawn.Position)?blade.fallback:
                        Enemies(Pawn.Position,40).FirstOrDefault(t=>CanReach(t,Pawn.Position));
                if(blade.target!=null && now<blade.due){i++;continue;}
                flights.RemoveAt(i);
                if(CanReach(blade.target,Pawn.Position))StrikeWind(blade.target);
            }
        }
        private IntVec3 GateEdge(JiuxiaoGate gate,int sign)
        {
            IntVec3 end=gate.center;
            for(int i=1;i<=gate.Reach;i++)
            {
                var next=gate.center+gate.axis*(sign*i);
                if(!next.InBounds(Pawn.Map) || !next.CanBeSeenOver(Pawn.Map))break;
                end=next;
            }
            return end;
        }
        static HediffDef gateWeight;
        private void SuppressAtGate(JiuxiaoGate gate,Pawn p,int now,bool crush)
        {
            if(PairedMelee.Active(p))return;
            gateWeight??=DefDatabase<HediffDef>.GetNamed("YJZ_Hediff_JiuxiaoGateWeight");
            var slow=p.health.hediffSet.GetFirstHediffOfDef(gateWeight);
            if(slow==null)p.health.AddHediff(gateWeight);
            else slow.TryGetComp<HediffComp_Disappears>().ticksToDisappear=30;

            int id=p.thingIDNumber;
            bool first=!gate.pulled.Contains(id);
            if(first || crush)
            {
                if(first)
                {
                    gate.pulled.Add(id);
                    gate.RestoreShields();
                }
                StopEnemy(p,first?90:36);
                PullToGate(p,gate.center);
                return;
            }
            // Cancel only an actual attack warm-up, never a burst or a recovery stance.
            if(gate.rank>=2 && p.stances?.curStance is Stance_Warmup aim &&
                aim.verb?.verbProps is { Ranged:true, violent:true, ai_IsWeapon:true } &&
                (!gate.aimReady.TryGetValue(id,out int ready) || now>=ready))
            {
                aim.Interrupt();
                gate.aimReady[id]=now+JiuxiaoGate.SuppressionInterval;
                gate.lastSilence=now;
            }
        }
        private void PullToGate(Pawn p,IntVec3 center)
        {
            var dest=p.Position;
            for(int i=0;i<2 && dest!=center;i++)
            {
                var next=dest+new IntVec3(System.Math.Sign(center.x-dest.x),0,System.Math.Sign(center.z-dest.z));
                if(!next.InBounds(Pawn.Map) || !next.Standable(Pawn.Map) || next.GetFirstPawn(Pawn.Map)!=null)break;
                dest=next;
            }
            if(dest==p.Position)return;
            Trace(SkyFx.Pull,p.DrawPos,dest.ToVector3Shifted());
            p.pather?.StopDead();
            p.Position=dest;
            p.Notify_Teleported(false,true);
        }
        private bool InsideGate(JiuxiaoGate gate,IntVec3 at,Vector3 left,Vector3 right)
        {
            var offset=at-gate.center;
            return Mathf.Abs(offset.x*gate.axis.x+offset.z*gate.axis.z)<=gate.Reach &&
                OnSegment(at.ToVector3Shifted(),left,right,gate.Width) && Clear(gate.center,at);
        }
        internal void PreviewCloud(JiuxiaoGate gate)
        {
            CaptureCloud(gate,gate.nextCrush,GateEdge(gate,-1).ToVector3Shifted(),GateEdge(gate,1).ToVector3Shifted());
        }
        private void CaptureCloud(JiuxiaoGate gate,int tick,Vector3 left,Vector3 right)
        {
            // A rank III footprint fits in four exact 20-bit integers. Clip the
            // ONE painted sheet in the shader without drawing individual tiles.
            var cross=new IntVec3(gate.axis.z,0,gate.axis.x);
            var cells=Vector4.zero;
            int half=Mathf.FloorToInt(gate.Width);
            int index=0;
            for(int x=-gate.Reach;x<=gate.Reach;x++)
                for(int z=-half;z<=half;z++,index++)
                {
                    var at=gate.center+gate.axis*x+cross*z;
                    // LineOfSight deliberately omits the endpoint. A solid
                    // wall can never host a target and should not be lit.
                    if(InsideGate(gate,at,left,right) && at.CanBeSeenOver(Pawn.Map))
                        cells[index/20]+=1<<(index%20);
                }
            gate.cloudCells=cells;
            gate.cloudAt=tick;
        }
        internal void GatePulse(JiuxiaoGate gate,int now,bool close,bool crush)
        {
            var left=GateEdge(gate,-1).ToVector3Shifted();
            var right=GateEdge(gate,1).ToVector3Shifted();
            var center=gate.center.ToVector3Shifted();
            bool thrust=gate.thrust || close;
            if(crush)
            {
                gate.lastCrush=now;
                CaptureCloud(gate,now,left,right);
            }
            gate.thrust=false;
            foreach(var p in Enemies(gate.center,gate.Reach+gate.Width))
            {
                var at=p.Position;
                if(!InsideGate(gate,at,left,right))continue;
                if(!close || !gate.pulled.Contains(p.thingIDNumber))SuppressAtGate(gate,p,now,crush);
                if(thrust)
                {
                    StopEnemy(p,60);
                    RelicHit(p,4,true);
                }
            }
            if(thrust)
            {
                Trace(SkyFx.Thrust,left,center,14);
                Trace(SkyFx.Thrust,right,center,14);
            }
        }
        private void TickWind(int now)
        {
            if(wind.flights?.Count>0)TickFlights(now);
            bool expiry=guardUntil>0 && now>=guardUntil;
            if(wind.release!=null || expiry) DrawBlades(wind.release,expiry);
            if(expiry)guardUntil=0;
            if(now<wind.flagEnd)
            {
                if(wind.stab!=null)
                {
                    Pawn p=wind.stab;
                    wind.stab=null;
                    if(CanReach(p,Pawn.Position,3))
                    {
                        Trace(SkyFx.Spear,wind.Post,p.DrawPos);
                        wind.jabAt=now;
                        wind.facing=(p.DrawPos-wind.Post).Yto0();
                        StopEnemy(p,36);
                        RelicHit(p,6,true);
                    }
                }
                if(now>=wind.shadowReady && !Pawn.Position.InHorDistOf(wind.flag,4) && now%6==0)
                {
                    var p=Enemies(wind.flag,4).Where(t=>Clear(wind.flag,t.Position))
                        .OrderByDescending(t=>AimsAtAlly(t,true)).FirstOrDefault();
                    if(p!=null)
                    {
                        wind.shadowReady=now+60;
                        Trace(SkyFx.Spear,wind.Post,p.DrawPos);
                        wind.jabAt=now;
                        wind.facing=(p.DrawPos-wind.Post).Yto0();
                        StopEnemy(p,36);
                        RelicHit(p,6,true);
                    }
                }
                PrepareShadow(now);
            }
            else wind.Retire(Pawn.Map);
            if(now>=wind.flagReady && wind.gateEnd==0 && guardUntil==0 && !(wind.flights?.Count>0))wind=null;
        }
        internal void PrepareShadow(int now)
        {
            if(wind==null || now>=wind.flagEnd || Pawn.Map!=Find.CurrentMap ||
                Pawn.Dead || Pawn.Downed || wind.flag.Fogged(Pawn.Map))return;
            if(wind.facing.sqrMagnitude<.001f)wind.facing=wind.flag.ToVector3Shifted()-wind.Post;
            var dir=wind.facing;
            Rot4 view=Mathf.Abs(dir.x)>=Mathf.Abs(dir.z)?(dir.x>0?Rot4.East:Rot4.West):
                (dir.z>0?Rot4.North:Rot4.South);
            if(wind.image!=null && wind.view==view)return;
            wind.Retire(Pawn.Map);
            wind.view=view;
            wind.image=JiuxiaoArt.Capture(Pawn,view);
        }
    }
}
