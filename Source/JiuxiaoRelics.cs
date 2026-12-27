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
    // The map owns shared gates. Individual flags, blades and wards stay on their caster.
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
            RestoreGates();
        }
        internal void Register(CompYunjianziShenji unit)
        {
            if (!units.Contains(unit)) units.Add(unit);
        }
        public override void MapRemoved()
        {
            gates.Clear();
            flashes.Clear();
            foreach(var unit in units)unit.RetireImages(null);
            units.Clear();
        }
        public override void MapComponentTick()
        {
            int now = GenTicks.TicksGame;
            TickGates(now);
            if (now % 10 != 0) return;
            for (int i=units.Count-1;i>=0;i--)
            {
                var u = units[i];
                if (u.Pawn.Map != map) { LeaveGate(u); units.RemoveAt(i); continue; }
                if (u.CanCommand) u.CommandTick(now, this);
            }
        }
    }

    public sealed partial class CompYunjianziShenji
    {
        private JiuxiaoField Field => Pawn.Map.GetComponent<JiuxiaoField>();
        private WindFormation wind;
        internal void RetireImages(Map map)
        {
            wind?.Retire(map);
            stars?.Retire(map);
        }
        private StarFormation stars;
        private CommandWard ward;
        internal int chipVolley;
        private void ExposeRelics()
        {
            Scribe_Deep.Look(ref wind,"yjzWindFormation");
            Scribe_Deep.Look(ref stars,"yjzStarFormation");
            Scribe_Deep.Look(ref ward,"yjzCommandWard");
            Scribe_Values.Look(ref chipVolley,"yjzChipVolley");
        }
        public override void PostDeSpawn(Map map,DestroyMode mode=DestroyMode.Vanish)
        {
            var field=map.GetComponent<JiuxiaoField>();
            field?.LeaveGate(this);
            field?.units.Remove(this);
            // Fixed map positions must never follow a caravan onto another map.
            RetireImages(map);
            wind = null;
            stars = null;
            ward?.LeaveField();
            base.PostDeSpawn(map,mode);
        }
        private void TickRelics(int now)
        {
            if (wind != null)
            {
                if (ActiveChip?.defName != WindChip) { Field.LeaveGate(this); wind.Retire(Pawn.Map); wind=null; guardCount=guardUntil=0; }
                else TickWind(now);
            }
            if (stars != null)
            {
                if (ActiveChip?.defName != StarChip) { stars.Retire(Pawn.Map); stars=null; }
                else TickStars(now);
            }
            if (ward?.pending != null) ResolveProjection(now);
        }
        internal bool Comrade(CompYunjianziShenji other) =>
            other != null && ownerThingId >= 0 && other.ownerThingId == ownerThingId &&
            other.Pawn.Spawned && !other.Pawn.Downed && !other.Pawn.Dead &&
            other.Pawn.Map == Pawn.Map && other.Pawn.Faction == Pawn.Faction;
        private bool HostileUnit(Thing t) => t is Pawn { Spawned:true, Dead:false, Downed:false } &&
            t.Map == Pawn.Map && t.HostileTo(Pawn);
        private bool Clear(IntVec3 from,IntVec3 to) => from.InBounds(Pawn.Map) && to.InBounds(Pawn.Map) &&
            (from==to || GenSight.LineOfSight(from,to,Pawn.Map,true));
        private bool CanReach(Thing t,IntVec3 from, float radius=40f) =>
            HostileUnit(t) && from.InHorDistOf(t.Position,radius) && Clear(from,t.Position);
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
        private static bool OnSegment(Vector3 p, Vector3 a, Vector3 b, float width=.64f)
        {
            var d=(b-a).Yto0();
            var v=(p-a).Yto0();
            float t=d.sqrMagnitude<.001f?0:Mathf.Clamp01(Vector3.Dot(v,d)/d.sqrMagnitude);
            return (v-d*t).sqrMagnitude<=width*width;
        }
        private static bool CloseStrike(DamageInfo hit) => hit.Tool!=null || hit.WeaponBodyPartGroup!=null ||
            hit.WeaponLinkedHediff!=null || hit.Weapon?.IsMeleeWeapon==true;
        private void RelicHit(Pawn enemy, int amount, bool blade=false)
        {
            if (!HostileUnit(enemy)) return;
            var kind=blade ? DamageDefOf.Cut : YJZDefOf.YJZ_Projectile_ShenjiChainLaser.projectile.damageDef;
            JiuxiaoImpact.Apply(enemy,new DamageInfo(kind,YunjianziStrength.Damage(amount),.85f,-1,Pawn));
        }
        private void StopEnemy(Pawn p,int ticks)
        {
            if (!HostileUnit(p) || PairedMelee.Active(p)) return;
            p.stances?.CancelBusyStanceHard();
            p.stances?.stunner?.StunFor(ticks,Pawn,false,false);
        }
        private void Trace(SkyFx effect,Vector3 a,Vector3 b,int ticks=18) => Field.Emit(effect,a,b,ticks);
    }
}
