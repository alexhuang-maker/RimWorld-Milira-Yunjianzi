using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziSkyWyvern
    {
        // Ten regular pulses and a double final pulse divide the original
        // 72/120 burn and 36/60 EMP pools into twelve integral shares.
        const int BreathPulses = 11;
        int nextBreathPulse = BreathPulses, nextBreathBolt = 7;

        void TickBreathDamage(Pawn pawn)
        {
            int age = motion.BreathAge;
            Map map = pawn.Map;
            if (nextBreathPulse < BreathPulses &&
                age >= CloudQilinMotion.PulseTime(nextBreathPulse))
            {
                int pulse = nextBreathPulse++;
                ApplyBreathPulse(pawn, map, pulse);
            }
            if (pawn.Spawned && pawn.Map == map && !pawn.Dead && !pawn.Downed &&
                nextBreathBolt < motion.StrikeCount && age >= motion.StrikeTime(nextBreathBolt))
            {
                var strike = motion.StrikeCell(nextBreathBolt++);
                YunjianziLightningDamage.Apply(strike, map, pawn);
                YunjianziCombatEffects.ChargeSwordWardFromLightning(Owner);
            }
        }

        void ApplyBreathPulse(Pawn pawn, Map map, int pulse)
        {
            bool high = Stage >= 5;
            int shares = pulse == BreathPulses - 1 ? 2 : 1;
            float damage = (high ? 10f : 6f) * shares;
            // A short stun per contact lets the effect expire on leaving.
            int stun = (high ? 20 : 12 + pulse % 2) * shares;
            if (!high && shares == 2) stun = 25;
            var from = pawn.Position;
            var end = motion.BreathCell;
            Vector3 axis = end.ToVector3Shifted() - from.ToVector3Shifted();
            float length = axis.magnitude;
            var middle = (from.ToVector3Shifted() + axis * .5f).ToIntVec3();
            var candidates = new List<Thing>();
            // One query for the union of the jet and its impact. Freeze only
            // this pulse's recipients before TakeDamage can change the grid.
            foreach (Thing thing in GenRadial.RadialDistinctThingsAround(middle, map, length * .5f + 4.7f, true))
            {
                if (thing == pawn || (!(thing is Pawn) && !(thing is Building)) ||
                    thing is Pawn p && p.Dead || !thing.HostileTo(pawn)) continue;
                foreach (var cell in thing.OccupiedRect())
                {
                    if (!InBreath(cell, from, end, axis, length, map)) continue;
                    candidates.Add(thing);
                    break;
                }
            }
            foreach (Thing target in candidates)
            {
                if (!pawn.Spawned || pawn.Dead || pawn.Map != map || pawn.Downed) return;
                if (!target.Spawned || target.Map != map || target.Destroyed) continue;
                target.TakeDamage(new DamageInfo(DamageDefOf.Burn, YunjianziStrength.Damage(damage), high ? 2.2f : 1.1f, -1f, pawn));
                YunjianziEmp.Apply(target, pawn, damage * .5f);
                if (target is Pawn hit && hit.Spawned && !hit.Dead)
                    hit.stances?.stunner.StunFor(stun, pawn, addBattleLog: false);
            }
        }

        static bool InBreath(IntVec3 cell, IntVec3 from, IntVec3 end, Vector3 axis, float length, Map map)
        {
            if (cell.DistanceToSquared(end) <= 3.9f * 3.9f && GenSight.LineOfSight(end, cell, map, true))
                return true;
            if (length < .01f) return false;
            Vector3 rel = cell.ToVector3Shifted() - from.ToVector3Shifted();
            float t = Vector3.Dot(rel, axis) / (length * length);
            if (t <= 0 || t > 1) return false;
            float halfWidth = Mathf.Lerp(.4f, CloudQilinMotion.JetWidth(length) * .5f, t);
            return (rel - t * axis).sqrMagnitude <= halfWidth * halfWidth &&
                   GenSight.LineOfSight(from, cell, map, true);
        }
    }
}
