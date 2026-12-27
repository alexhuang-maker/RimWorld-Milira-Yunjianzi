using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // One map-owned control area. Guard charges, the forge, and each flag remain on their caster.
    internal sealed class JiuxiaoGate : IExposable
    {
        internal const int Lifetime=360, MergeRadius=10, MaxRank=3;
        internal IntVec3 center,axis;
        internal int opened,end,rank=1,lastPulse=-1;
        // A refresh at full size must not restart the materialisation.
        internal int grewAt=-100;
        internal IntVec3 growFrom;
        internal int previousRank;
        internal const int SuppressionInterval=120;
        internal int nextCrush;
        internal int lastCrush=-100,lastSilence=-100;
        // Transient preview, replaced by the actual footprint on impact.
        internal int cloudAt=-1;
        internal Vector4 cloudCells;
        internal Dictionary<int,int> aimReady=new();
        internal bool thrust;
        internal List<int> pulled=new();
        internal readonly List<CompYunjianziShenji> members=new();
        internal List<int> savedMembers;
        internal int Reach=>rank*2+1;
        internal float Width=>rank-.36f;
        internal CompYunjianziShenji Leader
        {
            get
            {
                foreach(var u in members)
                    if(u.Pawn.Spawned && !u.Pawn.Dead && !u.Pawn.Downed)return u;
                return null;
            }
        }
        internal void RestoreShields()
        {
            foreach(var u in members)
                if(u.Pawn.Spawned && !u.Pawn.Dead && !u.Pawn.Downed)u.RestoreWaterShield(u.ShieldMax*.04f);
        }
        public void ExposeData()
        {
            Scribe_Values.Look(ref center,"center");
            Scribe_Values.Look(ref axis,"axis");
            Scribe_Values.Look(ref opened,"opened");
            Scribe_Values.Look(ref end,"end");
            Scribe_Values.Look(ref rank,"rank",1);
            Scribe_Values.Look(ref lastPulse,"lastPulse",-1);
            Scribe_Values.Look(ref nextCrush,"nextCrush");
            Scribe_Collections.Look(ref aimReady,"aimReady",LookMode.Value,LookMode.Value);
            Scribe_Values.Look(ref thrust,"thrust");
            Scribe_Collections.Look(ref pulled,"pulled",LookMode.Value);
            if(Scribe.mode==LoadSaveMode.Saving)savedMembers=members.Select(u=>u.Pawn.thingIDNumber).ToList();
            Scribe_Collections.Look(ref savedMembers,"casters",LookMode.Value);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)
            {
                pulled??=new List<int>();
                aimReady??=new Dictionary<int,int>();
                // Pre-suppression saves do not carry a pulse deadline.
                if(rank==MaxRank && nextCrush<=0)nextCrush=GenTicks.TicksGame+SuppressionInterval;
            }
        }
        // Old saves stored independent gates inside each wind formation.
        internal static JiuxiaoGate ReadLegacy()
        {
            int until=0,hits=0;
            Scribe_Values.Look(ref until,"gateEnd");
            if(until<=0)return null;
            var gate=new JiuxiaoGate{opened=until-Lifetime,end=until};
            Scribe_Values.Look(ref gate.center,"gate");
            Scribe_Values.Look(ref gate.axis,"axis");
            Scribe_Values.Look(ref hits,"thrusts");
            Scribe_Collections.Look(ref gate.pulled,"pulled",LookMode.Value);
            gate.pulled??=new List<int>();
            gate.thrust=hits>0;
            return gate;
        }
    }

    public sealed partial class JiuxiaoField
    {
        internal List<JiuxiaoGate> gates=new();
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref gates,"yjzHeavenGates",LookMode.Deep);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)gates??=new List<JiuxiaoGate>();
        }
        private void RestoreGates()
        {
            foreach(var gate in gates)
            {
                if(gate.savedMembers==null)continue;
                gate.members.Clear();
                foreach(int id in gate.savedMembers)
                {
                    var unit=units.FirstOrDefault(u=>u.Pawn.thingIDNumber==id);
                    if(unit?.GateWind!=null && !gate.members.Contains(unit))Attach(gate,unit);
                }
                gate.savedMembers=null;
            }
            gates.RemoveAll(g=>g.members.Count==0);
            foreach(var u in units)
            {
                var legacy=u.GateWind?.legacyGate;
                if(legacy==null)continue;
                u.GateWind.legacyGate=null;
                if(legacy.end>GenTicks.TicksGame && legacy.center.InBounds(map))OpenGate(u,legacy);
            }
        }
        static void Attach(JiuxiaoGate gate,CompYunjianziShenji u)
        {
            gate.members.Add(u);
            u.GateWind.portal=gate;
        }
        internal void LeaveGate(CompYunjianziShenji u)
        {
            var gate=u.GateWind?.portal;
            if(gate==null)return;
            gate.members.Remove(u);
            u.GateWind.portal=null;
            if(gate.members.Count==0)gates.Remove(gate);
        }
        bool ClearGate(IntVec3 a,IntVec3 b)=>a==b || GenSight.LineOfSight(a,b,map,true);
        internal void OpenGate(CompYunjianziShenji u,JiuxiaoGate cast)
        {
            var prior=u.GateWind.portal;
            var at=cast.center;
            JiuxiaoGate found=null;
            foreach(var g in gates)
            {
                if(g.end<=GenTicks.TicksGame || g.members[0].Pawn.Faction!=u.Pawn.Faction ||
                    !at.InHorDistOf(g.center,JiuxiaoGate.MergeRadius) || !ClearGate(g.center,at))continue;
                if(found==null || at.DistanceToSquared(g.center)<at.DistanceToSquared(found.center))found=g;
            }
            if(prior!=found)LeaveGate(u);
            if(found==null)
            {
                gates.Add(cast);
                Attach(cast,u);
                return;
            }
            if(found!=prior)Attach(found,u);
            // Only growth can shift the centre. At full size a refresh cannot replay
            // the opening animation, drag the line around or reset first-contact hits.
            if(found.rank<JiuxiaoGate.MaxRank)
            {
                var old=found.center;
                if(found.grewAt!=cast.opened && found.opened<cast.opened)
                {
                    found.grewAt=cast.opened;
                    found.growFrom=old;
                    found.previousRank=found.rank;
                }
                var mid=new IntVec3((old.x+at.x)/2,0,(old.z+at.z)/2);
                if(mid.Standable(map) && ClearGate(old,mid) && ClearGate(mid,at))found.center=mid;
                found.rank++;
                if(found.rank==JiuxiaoGate.MaxRank)
                    found.nextCrush=cast.opened+JiuxiaoGate.SuppressionInterval;
            }
            found.end=Mathf.Max(found.end,cast.end);
            found.opened=Mathf.Min(found.opened,cast.opened);
            found.thrust|=cast.thrust;
            foreach(int id in cast.pulled)if(!found.pulled.Contains(id))found.pulled.Add(id);
        }
        internal void TickGates(int now)
        {
            for(int i=gates.Count-1;i>=0;i--)
            {
                var g=gates[i];
                bool close=now>=g.end;
                bool crush=!close && g.rank==JiuxiaoGate.MaxRank && now>=g.nextCrush;
                if(!close && !crush && !g.thrust && (g.end-now)%3!=2)continue;
                if(g.lastPulse==now)continue;
                var lead=g.Leader;
                g.lastPulse=now;
                if(crush)g.nextCrush=now+JiuxiaoGate.SuppressionInterval;
                if(lead!=null)lead.GatePulse(g,now,close,crush);
                if(!close)continue;
                foreach(var u in g.members)u.GateWind.portal=null;
                gates.RemoveAt(i);
            }
        }
    }
}
