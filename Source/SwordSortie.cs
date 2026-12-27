using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    public sealed partial class ThingYunjianziSwordShadow
    {
        internal const float Range = 25.9f;
        const int ScanTicks = 6;
        const int AimTicks = 8;
        // Tactical decisions are shared only within one launcher's group.
        // This cache is disposable: no attack or cooldown state lives here.
        sealed class Contacts
        {
            public readonly List<Thing> foes = new List<Thing>();
            public readonly HashSet<Thing> engaged = new HashSet<Thing>();
            public bool prayer;
            public int mapId;
            public int tick = -1;
        }
        static readonly ConditionalWeakTable<Pawn, Contacts> scans = new ConditionalWeakTable<Pawn, Contacts>();
        Vector3 velocity, aimOrigin;
        float aimAngle;
        bool launching;
        int passNumber;

        static bool InPrayer(Pawn caster) => caster.CurJobDef==HolyDefs.YJZ_HolyPrayer &&
            !caster.Downed && caster.TryGetComp<CompYunjianziCultivation>()?.Praying==true;

        internal static bool CanEngage(Pawn caster, Thing candidate)
            => CanEngage(caster,candidate,InPrayer(caster));

        static bool CanEngage(Pawn caster, Thing candidate,bool prayer)
        {
            if (candidate == null || candidate == caster || candidate.Destroyed || !candidate.Spawned ||
                candidate.Map != caster.Map || (!prayer && !candidate.Position.InHorDistOf(caster.Position, Range))) return false;
            if (candidate is Pawn p ? p.Dead || p.Downed : !(candidate is Building_Turret)) return false;
            if(!candidate.HostileTo(caster))return false;
            return !prayer || (candidate is IAttackTarget threat && GenHostility.IsActiveThreatTo(threat,caster.Faction));
        }

        static List<Thing> Enemies(Pawn caster, int now, bool force = false)
        {
            var scan = scans.GetValue(caster, _ => new Contacts());
            bool prayer=InPrayer(caster);
            if (scan.mapId == caster.Map.uniqueID && scan.prayer==prayer && scan.tick <= now &&
                now - scan.tick < (force ? 1 : ScanTicks)) return scan.foes;
            scan.prayer=prayer;
            scan.tick = now;
            scan.mapId = caster.Map.uniqueID;
            scan.foes.Clear();
            scan.engaged.Clear();
            // Pawns and turrets are both IAttackTarget. This avoids a cell-by-cell
            // search every tick while the formation is returning.
            foreach (var thing in caster.Map.listerThings.ThingsInGroup(ThingRequestGroup.AttackTarget))
            {
                if(prayer && thing is Pawn fighter && fighter.mindState?.enemyTarget is Thing target && !fighter.Downed)
                {
                    if(HolyLight.Ally(fighter,caster)) scan.engaged.Add(target);
                    else if(target is Pawn ally && HolyLight.Ally(ally,caster)) scan.engaged.Add(fighter);
                }
                if(CanEngage(caster,thing,prayer))scan.foes.Add(thing);
            }
            if(prayer && scan.foes.Exists(scan.engaged.Contains))
                scan.foes.RemoveAll(foe=>!scan.engaged.Contains(foe));
            // Stable slots prevent constant changes when enemies cross paths.
            scan.foes.Sort((a,b) => a.thingIDNumber.CompareTo(b.thingIDNumber));
            return scan.foes;
        }

        // Launch every missing slot in a single combat check. Individual slots
        // leave in sequence, and an existing airborne sword is never replaced.
        internal static void Deploy(Pawn caster, int count, bool forRain = false)
        {
            if (count <= 0 || caster == null || !caster.Spawned || caster.Downed || caster.Dead) return;
            var enemies = forRain ? null : Enemies(caster,Find.TickManager.TicksGame);
            if (!forRain && enemies.Count == 0) return;
            int present = 0;
            foreach (Thing item in caster.Map.listerThings.ThingsOfDef(YJZDefOf.YJZ_Projectile_SwordShadow))
            {
                if (!(item is ThingYunjianziSwordShadow sword) || sword.owner != caster || sword.shadowIndex >= count) continue;
                present |= 1 << sword.shadowIndex;
                if (forRain) sword.JoinRain(count);
            }
            for (int i=0;i<count;i++)
            {
                if ((present & (1 << i)) != 0) continue;
                var sword = (ThingYunjianziSwordShadow)ThingMaker.MakeThing(YJZDefOf.YJZ_Projectile_SwordShadow);
                sword.Initialize(caster,i,forRain ? null : enemies[i % enemies.Count]);
                GenSpawn.Spawn(sword,caster.Position,caster.Map);
                if (forRain) sword.JoinRain(count);
            }
        }

        Thing SelectTarget(int now)
        {
            if (owner.Downed) return null;
            bool lost = target != null && !ValidTarget(target);
            var candidates = Enemies(owner,now,lost || flightState==FlightState.Returning);
            if (candidates.Count == 0) return null;
            // Assign neighbouring swords to different opponents. Give a newly
            // arrived opponent precedence over the last completed pass.
            int offset = (shadowIndex + passNumber) % candidates.Count;
            Thing fallback = null;
            for (int i=0;i<candidates.Count;i++)
            {
                var choice = candidates[(offset+i)%candidates.Count];
                if (!ValidTarget(choice)) continue;
                if (choice != previousTarget) return choice;
                fallback = choice;
            }
            return fallback;
        }

        void BeginReturn(int now)
        {
            if (returnTick >= 0) return;
            returnStart = exactPosition;
            returnTangent = velocity.sqrMagnitude > .0001f ? velocity.normalized :
                Quaternion.AngleAxis(facingAngle,Vector3.up)*Vector3.forward;
            float distance=Vector3.Distance(returnStart,Dock(out _));
            returnLength = Mathf.Max(15f,Mathf.Min(distance,Range)*1.48f+Mathf.Max(0,distance-Range)*.42f+9f);
            returnTick = now;
            target = null;
            flightState = FlightState.Returning;
        }

        void MoveHome(int now)
        {
            var home = Dock(out _);
            float t = Mathf.Clamp01((now-returnTick)/returnLength);
            var heading = (home-returnStart).normalized;
            float distance = Vector3.Distance(home,returnStart);
            var bend = Across(heading)*Hand*Mathf.Min(4f,distance*.30f);
            float ease = t*t*(3-2*t)*.68f + t*.32f;
            exactPosition = ClampToMap(Cubic(returnStart,returnStart+returnTangent*Mathf.Min(3,distance*.35f)+bend,
                home-heading*Mathf.Min(2.1f,distance*.3f)+bend,home,ease));
            if (t < 1) return;
            returnTick = -1;
            flightState = FlightState.Idle;
            exactPosition = home;
        }

        void BeginAim(int now, bool fromDock)
        {
            launching = fromDock;
            aimOrigin = exactPosition;
            aimAngle = facingAngle;
            windupUntilTick = now + AimTicks;
            flightState = FlightState.Windup;
        }

        void Circle(int now)
        {
            var center = ClampToMap(target.DrawPos);
            var radial = exactPosition-center;
            float distance = radial.magnitude;
            if(distance>11f && InPrayer(owner))
            {
                // Long-haul travel follows the moving foe. Only the final
                // attack pass can damage targets along the route.
                var forward=-radial/distance;
                float speed=Mathf.Clamp(.082f*distance,.9f,2.75f);
                var drift=Across(forward)*Hand*(.16f+.19f*Mathf.Sin(now*.048f+shadowIndex));
                velocity=Vector3.MoveTowards(velocity,forward*speed+drift,.19f);
                exactPosition=ClampToMap(exactPosition+velocity);
                return;
            }
            float phase = now*.041f+shadowIndex*2.4f;
            float radius = 3.8f + Spread*1.55f + .72f*Mathf.Sin(phase);
            if (distance < .05f) radial = new Vector3(Mathf.Cos(phase),0,Mathf.Sin(phase));
            else radial /= distance;
            // Damped radial correction plus tangential drift. Retain momentum
            // across changes of destination, including an interrupted recall.
            float cruise = .19f+.065f*Mathf.Cos(phase*.72f);
            var desired = radial*Mathf.Clamp((radius-distance)*.14f,-.62f,.46f)
                + Across(radial)*(Hand*cruise);
            velocity = Vector3.MoveTowards(velocity,desired,.089f);
            exactPosition = ClampToMap(exactPosition+velocity);
            if (now>=nextChargeTick && (distance>=2.3f || now-nextChargeTick>12))
                BeginAim(now,false);
        }

        void Fly(int now, CompYunjianziCultivation comp, int count)
        {
            // A manual order can redirect an incoming pass. Once contact has
            // occurred, it belongs to the next pass and cannot reset recovery.
            bool striking = flightState==FlightState.Charge;
            bool touched = striking && hitThisRun.Count!=0;
            bool valid = !owner.Downed && ValidTarget(target);
            if (flightState==FlightState.Idle)
            {
                exactPosition=Dock(out _);
                if (now<nextChargeTick && passNumber==0) return;
            }
            Thing chosen = SelectTarget(now);
            if (striking && valid && (touched || chosen==target))
            {
                TickCharge(now,comp,count);
                return;
            }
            if (touched) EndPass(now,count);
            if (chosen==null)
            {
                if (flightState==FlightState.Idle)
                {
                    if (now>=nextChargeTick) Destroy(DestroyMode.Vanish);
                    return;
                }
                BeginReturn(now);
                MoveHome(now);
                return;
            }
            if (flightState==FlightState.Idle)
            {
                target=chosen;
                bool distant=comp?.Praying==true && (target.DrawPos-exactPosition).sqrMagnitude>121f;
                if (now>=nextChargeTick && !distant) BeginAim(now,true);
                else
                {
                    // A fresh encounter can begin during recovery. Leave the
                    // dock now, but retain the next legal attack tick.
                    velocity=Vector3.zero;
                    flightState=FlightState.Circling;
                }
            }
            else if (flightState==FlightState.Returning || striking || !valid)
            {
                returnTick=-1;
                flightState=FlightState.Circling;
            }
            target=chosen;
            if (flightState==FlightState.Circling) Circle(now);
            else TickWindup(now);
        }

        void EndPass(int now,int count)
        {
            previousTarget=target;
            passNumber++;
            nextChargeTick=now+Mathf.Max(90,count*30);
            flightState=FlightState.Circling;
            hitThisRun.Clear();
        }
    }
}
