using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    // Record where each projectile actually stopped, including a blocked branch.
    public sealed class Projectile_JiuxiaoBranch : AncotLibrary.Beam
    {
        internal int sourceRay;
        protected override void Impact(Thing hitThing,bool blockedByShield=false)
        {
            var unit=(launcher as Pawn)?.TryGetComp<CompYunjianziShenji>();
            unit?.BranchRay(sourceRay,origin,blockedByShield || hitThing==null ? ExactPosition : hitThing.DrawPos);
            // The branch retains the primary weapon def. It is not a change of aim or a new shot.
            if(unit!=null)unit.resolvingBranch=true;
            try { base.Impact(hitThing,blockedByShield); }
            finally { if(unit!=null)unit.resolvingBranch=false; }
        }
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref sourceRay,"yjzSourceRay");
        }
    }
    internal sealed class StarPath : IExposable
    {
        internal int shot,volley;
        internal List<Vector3> points=new();
        internal void Add(Vector3 a,Vector3 b) { points.Add(a.Yto0());points.Add(b.Yto0()); }
        public void ExposeData()
        {
            Scribe_Values.Look(ref shot,"shot");
            Scribe_Values.Look(ref volley,"volley");
            Scribe_Collections.Look(ref points,"points",LookMode.Value);
        }
    }
    internal sealed class StarFormation : IExposable
    {
        internal Pawn main;
        internal List<int> marks=new(),snared=new();
        internal int end,echo,fire,remaining,sweepVolley;
        internal int focusTick=-100,mirrorSide,splitTick=-100;
        // Cached once per visible cast, never saved or used for target selection.
        internal Material reflection;
        internal void Retire(Map map)
        {
            if(reflection==null)return;
            var effects=map?.GetComponent<SuimingEffects>();
            if(effects!=null)effects.RetireProjection(reflection,a,Rot4.South,-1,false);
            else SuimingEffects.DisposeProjection(reflection);
            reflection=null;
        }
        internal Vector3 MirrorCenter(Vector3 source,int tick)
            =>source+new Vector3(1.08f,0,.76f+.062f*Mathf.Sin(tick*.053f));
        internal bool sweep,folded;
        internal Vector3 a,b,c,apex;
        internal List<StarPath> rays=new();
        // a remains the original mark and fold centre even when it lies
        // between two other marks on the same edge.
        internal Vector3 Vertex(int n)=>n==0?(apex==Vector3.zero?a:apex):n==1?b:c;
        internal bool Inside(Vector3 v)
        {
            float Side(Vector3 p,Vector3 q)=>(q.x-p.x)*(v.z-p.z)-(q.z-p.z)*(v.x-p.x);
            Vector3 first=Vertex(0);
            float x=Side(first,b),y=Side(b,c),z=Side(c,first);
            return (x>=0 && y>=0 && z>=0)||(x<=0 && y<=0 && z<=0);
        }
        public void ExposeData()
        {
            Scribe_References.Look(ref main,"main");
            Scribe_Collections.Look(ref marks,"marks",LookMode.Value);
            Scribe_Collections.Look(ref snared,"snared",LookMode.Value);
            Scribe_Values.Look(ref end,"end");
            Scribe_Values.Look(ref echo,"echo");
            Scribe_Values.Look(ref fire,"fire");
            Scribe_Values.Look(ref remaining,"remaining");
            Scribe_Values.Look(ref sweepVolley,"sweepVolley");
            Scribe_Values.Look(ref sweep,"sweep");
            Scribe_Values.Look(ref folded,"folded");
            Scribe_Values.Look(ref a,"a");
            Scribe_Values.Look(ref b,"b");
            Scribe_Values.Look(ref c,"c");
            Scribe_Values.Look(ref apex,"apex");
            Scribe_Collections.Look(ref rays,"rays",LookMode.Deep);
        }
    }
    public sealed partial class CompYunjianziShenji
    {
        private StarPath currentRay;
        internal bool resolvingBranch;
        private float BeamRange=>Pawn.equipment?.Primary?.def.IsRangedWeapon==true ?
            Pawn.equipment.PrimaryEq?.PrimaryVerb?.verbProps.range??40f : 40f;
        internal void BeginChipRay(int shot,int volley,Vector3 a,Vector3 b)
        {
            if (ActiveChip?.defName!=StarChip) return;
            currentRay=new StarPath{shot=shot,volley=volley};
            currentRay.Add(a,b);
            if (stars!=null && stars.echo>GenTicks.TicksGame && stars.rays.Count<3 &&
                !stars.rays.Any(r=>r.volley==volley)) stars.rays.Add(currentRay);
        }
        internal void EndChipRay()=>currentRay=null;
        internal void BranchRay(int shot,Vector3 a,Vector3 b)
        {
            if (stars?.echo>GenTicks.TicksGame && shot!=0)
                stars.rays.FirstOrDefault(r=>r.shot==shot)?.Add(a,b);
        }
        private void OnStarHit(Pawn target,int now)
        {
            if(stars==null || stars.folded || now>=stars.end || !stars.marks.Contains(target.thingIDNumber)) return;
            int volley=currentRay?.volley??chipVolley;
            if(stars.sweepVolley==volley)return;
            stars.sweepVolley=volley;
            stars.sweep=true;
        }
        private void WeaveStars(List<Pawn> marks,int now)
        {
            var ray=currentRay??new StarPath{volley=chipVolley};
            if(currentRay==null)ray.Add(Pawn.DrawPos,marks[0].DrawPos);
            var a=marks[0].Position.ToVector3Shifted().Yto0();
            var forward=(a-Pawn.Position.ToVector3Shifted()).Yto0().normalized;
            if(forward.sqrMagnitude<.1f)forward=Vector3.forward;
            Vector3 b=marks.Count>1 ? marks[1].Position.ToVector3Shifted().Yto0() :
                a+Quaternion.AngleAxis(58,Vector3.up)*forward*3.5f;
            Vector3 c=marks.Count>2 ? marks[2].Position.ToVector3Shifted().Yto0() :
                a+Quaternion.AngleAxis(-58,Vector3.up)*forward*3.5f;
            Vector3 apex=Vector3.zero;
            Vector3 Bound(Vector3 v)=>new Vector3(Mathf.Clamp(v.x,.5f,Pawn.Map.Size.x-.5f),0,Mathf.Clamp(v.z,.5f,Pawn.Map.Size.z-.5f));
            b=Bound(b);c=Bound(c);
            if((b-a).sqrMagnitude<.1f)
            {
                b=c;
                if((b-a).sqrMagnitude<.1f)b=a+Vector3.right*(a.x<Pawn.Map.Size.x*.5f?3:-3);
            }
            if(Mathf.Abs(Vector3.Cross(b-a,c-a).y)<(marks.Count==3?.5f:1.5f))
            {
                // Use the two outer marks as the base. A spectral vertex must
                // never displace an end of a real row, including at map edges.
                bool middle=marks.Count==3 && Vector3.Dot(b-a,c-a)<0;
                if(!middle && marks.Count==3 && (c-a).sqrMagnitude>(b-a).sqrMagnitude)b=c;
                Vector3 edge=(b-a).normalized;
                Vector3 normal=new Vector3(edge.z,0,-edge.x)*3f;
                Vector3 tip=Bound(a+normal),other=Bound(a-normal);
                if((tip-a).sqrMagnitude<(other-a).sqrMagnitude)tip=other;
                if(middle)apex=tip;
                else c=tip;
            }
            stars?.Retire(Pawn.Map);
            foreach(var mark in marks)
                Field.Emit(SkyFx.Mark,mark.DrawPos,mark.DrawPos,42,carrier:mark);
            stars=new StarFormation{main=marks[0],marks=marks.Select(p=>p.thingIDNumber).ToList(),
                a=a,b=b,c=c,apex=apex,end=now+360,echo=now+180,fire=now,remaining=3,sweepVolley=ray.volley,sweep=true};
            stars.rays.Add(ray);
        }
        private bool StarLine(Vector3 pos)=>TouchedEdge(pos)>=0;
        private int TouchedEdge(Vector3 pos)
        {
            for(int i=0;i<3;i++)
            {
                Vector3 a=stars.Vertex(i),b=stars.Vertex((i+1)%3);
                if(OnSegment(pos,a,b) && Clear(a.ToIntVec3(),b.ToIntVec3()))return i;
            }
            return -1;
        }
        private void PulseStars(bool close)
        {
            var center=stars.a.ToIntVec3();
            if(stars.sweep || close)
                for(int i=0;i<3;i++)
                {
                    var a=stars.Vertex(i);
                    var b=stars.Vertex((i+1)%3);
                    if(Clear(a.ToIntVec3(),b.ToIntVec3()))
                        Field.Emit(close?SkyFx.Fold:SkyFx.Sweep,a,b,20,stars.a);
                }
            int litEdges=0;
            foreach(var p in Enemies(center,6f))
            {
                var pos=p.Position.ToVector3Shifted();
                int touched=TouchedEdge(pos);
                bool edge=touched>=0;
                if(edge && !stars.snared.Contains(p.thingIDNumber))
                {
                    if(!stars.sweep && !close && (litEdges & (1<<touched))==0)
                    {
                        Field.Emit(SkyFx.Sweep,stars.Vertex(touched),stars.Vertex((touched+1)%3),14);
                        litEdges|=1<<touched;
                    }
                    stars.snared.Add(p.thingIDNumber);
                    StopEnemy(p,36);
                    RelicHit(p,15);
                }
                if(stars.sweep && edge)RelicHit(p,18);
                if(close && (edge || stars.Inside(pos)) && Clear(center,pos.ToIntVec3())) RelicHit(p,36);
            }
            stars.sweep=false;
        }
        private void ReturnLight()
        {
            stars.echo=0;
            // Stage the visual fronts only. Keep the original damage tick and per-ray hit set.
            bool branched=stars.rays.Any(r=>r.points.Count>2);
            int mainDelay=branched?6:0;
            foreach(var ray in stars.rays)
            {
                var hit=new HashSet<int>();
                for(int i=ray.points.Count-1;i>0;i-=2)
                {
                    var from=ray.points[i];var to=ray.points[i-1];
                    if(!Clear(from.ToIntVec3(),to.ToIntVec3()))continue;
                    Field.Emit(SkyFx.Echo,from,to,i==1?14:10,delay:i==1?mainDelay:0);
                    foreach(var p in Enemies(from.ToIntVec3(),(to-from).magnitude+1))
                        if(OnSegment(p.Position.ToVector3Shifted(),from,to) && hit.Add(p.thingIDNumber))
                            RelicHit(p,24);
                }
            }
            if(CanReach(stars.main,Pawn.Position,BeamRange))
            {
                stars.focusTick=GenTicks.TicksGame+mainDelay+9;
                Field.Emit(SkyFx.Fusion,stars.MirrorCenter(Pawn.DrawPos,stars.focusTick),stars.main.DrawPos,22,delay:mainDelay+9);
                RelicHit(stars.main,32);
            }
            stars.rays.Clear();
        }
        private bool AimsAtAlly(Pawn p,bool rear=false)
        {
            var ally=LockedTarget(p)?.TryGetComp<CompYunjianziShenji>();
            return Comrade(ally) && (!rear || ally.Pawn.equipment?.Primary?.def.IsMeleeWeapon!=true);
        }
        private static Pawn LockedTarget(Pawn p)
        {
            if (p.stances?.curStance is Stance_Busy busy && busy.focusTarg.Thing is Pawn focus) return focus;
            if (p.CurJobDef==JobDefOf.AttackMelee || p.CurJobDef==JobDefOf.AttackStatic)
                return p.CurJob?.targetA.Thing as Pawn;
            return p.mindState?.enemyTarget as Pawn;
        }
        private void SplitLight()
        {
            float range=BeamRange;
            var foes=Enemies(Pawn.Position,range).Where(p=>Clear(Pawn.Position,p.Position)).ToArray();
            Pawn backup=foes.FirstOrDefault(p=>p==stars.main)??foes.FirstOrDefault(p=>stars.marks.Contains(p.thingIDNumber));
            Pawn shooter=foes.FirstOrDefault(p=>p.equipment?.Primary?.def.IsRangedWeapon==true && AimsAtAlly(p))??backup;
            Pawn pursuer=foes.FirstOrDefault(p=>p!=shooter && (p.equipment?.Primary?.def.IsRangedWeapon!=true ||
                p.CurJobDef==JobDefOf.AttackMelee) && AimsAtAlly(p,true) && p.Position.InHorDistOf(LockedTarget(p).Position,7))
                ??backup;
            var origin=stars.MirrorCenter(Pawn.DrawPos,GenTicks.TicksGame);
            foreach(int sign in new[]{-1,1})
            {
                var enemy=sign<0?shooter:pursuer;
                if(!CanReach(enemy,Pawn.Position,range))continue;
                var delta=(enemy.DrawPos-origin).Yto0();
                var normal=new Vector3(-delta.z,0,delta.x).normalized;
                var bend=origin+delta*.5f+normal*(sign*Mathf.Min(1.74f,delta.magnitude*.3f));
                stars.splitTick=GenTicks.TicksGame;
                Field.Emit(SkyFx.Split,origin,enemy.DrawPos,21,bend);
                RelicHit(enemy,16);
            }
            stars.fire+=120;
            stars.remaining--;
        }
        private void TickStars(int now)
        {
            bool fell=!HostileUnit(stars.main);
            if(stars.echo>0 && (now>=stars.echo || fell))ReturnLight();
            bool close=fell || now>=stars.end;
            if(!stars.folded && (stars.sweep || close || now%3==0)) PulseStars(close);
            if(close)stars.folded=true;
            if(now<stars.end && now>=stars.fire && stars.remaining>0)SplitLight();
            if(now>=stars.end){stars.Retire(Pawn.Map);stars=null;}
        }
    }
}
