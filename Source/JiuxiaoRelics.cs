using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Scope particle merging to extra chip hits. Never change the weapon hit,
    // the electrical effects of other pawns, or damage processing itself.
    [HarmonyPatch(typeof(FleckManager),nameof(FleckManager.CreateFleck))]
    internal static class JiuxiaoImpact
    {
        [System.ThreadStatic] private static Pawn recipient;
        internal static void Apply(Pawn enemy,DamageInfo damage)
        {
            Pawn previous=recipient;
            recipient=enemy;
            SanyuanDamage.InsideEffect++;
            try { enemy.TakeDamage(damage); }
            finally { SanyuanDamage.InsideEffect--;recipient=previous; }
        }
        private static bool Prefix(FleckManager __instance,ref FleckCreationData __0)
        {
            if(recipient==null || !recipient.Spawned || recipient.Map.flecks!=__instance)return true;
            string name=__0.def?.defName;
            if(name!="PlainFlash" && name!="ElectricalSpark")return true;
            if(!recipient.Position.InHorDistOf(__0.spawnPosition.ToIntVec3(),1.5f))return true;
            if(!recipient.Map.GetComponent<JiuxiaoField>().FirstSpark(recipient.thingIDNumber,name=="PlainFlash"))return false;
            __0.scale*=name=="PlainFlash" ? .47f : .72f;
            return true;
        }
    }
    public sealed partial class JiuxiaoField : MapComponent
    {
        private readonly Dictionary<(int,bool),int> sparks=new();
        private int lastSpark;
        internal bool FirstSpark(int target,bool flash)
        {
            int now=GenTicks.TicksGame;
            if(now-lastSpark>=6 || now<lastSpark)sparks.Clear();
            lastSpark=now;
            var key=(target,flash);
            if(sparks.TryGetValue(key,out int prior) && now-prior<6)return false;
            sparks[key]=now;
            return true;
        }
        internal readonly List<CompYunjianziShenji> units = new();
        public JiuxiaoField(Map map) : base(map) {}
        public override void FinalizeInit()
        {
            base.FinalizeInit();
            units.Clear();
            foreach(var p in map.mapPawns.AllPawnsSpawned)
                if(p.TryGetComp<CompYunjianziShenji>() is { } unit)Register(unit);
        }
        internal void Register(CompYunjianziShenji unit)
        {
            if (!units.Contains(unit)) units.Add(unit);
        }
        public override void MapRemoved()
        {
            flashes.Clear();
            units.Clear();
        }
        public override void MapComponentTick()
        {
            int now = GenTicks.TicksGame;
            CleanChipState(now);
            if (now % 10 != 0) return;
            for (int i=units.Count-1;i>=0;i--)
            {
                var u = units[i];
                if (u.Pawn.Map != map) { units.RemoveAt(i); continue; }
                if (u.HasCommander) u.CommandTick(now, this);
            }
        }
    }

    public sealed partial class CompYunjianziShenji
    {
        private JiuxiaoField Field => Pawn.Map.GetComponent<JiuxiaoField>();
        private WindFormation wind;
        private StarFormation stars;
        private CommandWard ward;
        public override void PostDeSpawn(Map map,DestroyMode mode=DestroyMode.Vanish)
        {
            map.GetComponent<JiuxiaoField>()?.units.Remove(this);
            // Despawning invalidates map positions, never a cooldown.
            wind?.LeaveMap();
            stars?.LeaveMap();
            ward=null;
            base.PostDeSpawn(map,mode);
        }

        private bool Fighting(int now) => now-sanyuanCombatTick < DisengageTicks ||
            contactUntil > now && (rushUntil <= now || Pawn.Map.attackTargetsCache.TargetsHostileToColony.Count > 0);

        private bool ReadyForChip => Pawn.Spawned && !Pawn.Downed && !Pawn.Dead && Pawn.Awake() &&
            !Pawn.InMentalState && !Pawn.stances.stunner.Stunned && Pawn.needs?.energy?.currentCharger == null &&
            !PairedMelee.Active(Pawn);

        private void TickRelics(int now)
        {
            if (Pawn.kindDef != YJZDefOf.YJZ_Shenji_Tianjiang) return;
            var chip = ActiveChip?.defName;
            if (chip == WindChip) TickWind(now);
            else wind?.LeaveMap();
            if (chip == StarChip) TickStars(now);
            else stars?.LeaveMap();
        }

        private static Pawn Focus(Pawn p)
        {
            if (p.stances?.curStance is Stance_Busy busy && busy.focusTarg.Thing is Pawn focus) return focus;
            if (p.CurJobDef == JobDefOf.AttackMelee || p.CurJobDef == JobDefOf.AttackStatic)
                return p.CurJob.targetA.Thing as Pawn;
            return p.mindState?.enemyTarget as Pawn;
        }

        internal static void TimedStatus(Pawn target, HediffDef def, int duration)
        {
            var effect = target.health.hediffSet.GetFirstHediffOfDef(def) ?? target.health.AddHediff(def);
            if (effect?.TryGetComp<HediffComp_Disappears>() is { } timer) timer.ticksToDisappear = duration;
        }

        internal bool Comrade(CompYunjianziShenji other) =>
            other != null && ownerThingId >= 0 && other.ownerThingId == ownerThingId &&
            other.Pawn.Spawned && !other.Pawn.Downed && !other.Pawn.Dead &&
            other.Pawn.Map == Pawn.Map && other.Pawn.Faction == Pawn.Faction;
        private bool HostileUnit(Thing t) => t is Pawn { Spawned:true, Dead:false, Downed:false } &&
            t.Map == Pawn.Map && t.HostileTo(Pawn);
        private bool Clear(IntVec3 from,IntVec3 to) => from.InBounds(Pawn.Map) && to.InBounds(Pawn.Map) &&
            (from==to || GenSight.LineOfSight(from,to,Pawn.Map,true));
        // Cache distance keys for the sort. Clear references before returning
        // a separate snapshot so that recursive damage cannot mutate it.
        private long[] enemyOrder=System.Array.Empty<long>();
        private Pawn[] enemyBuffer=System.Array.Empty<Pawn>();
        private Pawn[] Enemies(IntVec3 center, float radius)
        {
            // Snapshot before dealing damage: a kill can mutate mapPawns and the attack-target cache.
            var pawns=Pawn.Map.mapPawns.AllPawnsSpawned;
            float maxSquared=radius*radius;
            int count=0;
            for(int i=0,total=pawns.Count;i<total;i++)
            {
                var candidate=pawns[i];
                var cell=candidate.Position;
                int dx=cell.x-center.x,dz=cell.z-center.z;
                int d=dx*dx+dz*dz;
                if(d>maxSquared || !HostileUnit(candidate))continue;
                if(count==enemyBuffer.Length)
                {
                    int capacity=System.Math.Max(8,count*2);
                    System.Array.Resize(ref enemyBuffer,capacity);
                    System.Array.Resize(ref enemyOrder,capacity);
                }
                // Signed distance first, then the same signed ID order used by ThenBy.
                enemyOrder[count]=((long)d<<32)|(uint)(candidate.thingIDNumber^int.MinValue);
                enemyBuffer[count++]=candidate;
            }
            if(count==0)return System.Array.Empty<Pawn>();
            if(count>1)System.Array.Sort(enemyOrder,enemyBuffer,0,count);
            var result=new Pawn[count];
            System.Array.Copy(enemyBuffer,result,count);
            System.Array.Clear(enemyBuffer,0,count);
            return result;
        }
        private void Trace(SkyFx effect,Vector3 a,Vector3 b,int ticks=18) => Field.Emit(effect,a,b,ticks);
    }
}
