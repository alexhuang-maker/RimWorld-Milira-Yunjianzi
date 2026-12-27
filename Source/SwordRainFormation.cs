using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed partial class ThingYunjianziSwordShadow
    {
        private int rainReleaseTick;

        private void JoinRain(int count)
        {
            // Interrupt the old trajectory, never the recovery earned by its hit.
            if (flightState == FlightState.Charge && hitThisRun.Count > 0)
                EndPass(Find.TickManager.TicksGame, count);
            if (!Away)
            {
                exactPosition = Dock(out var tilt);
                facingAngle = tilt.eulerAngles.y;
            }
            // Use the same saved starting pose as the normal windup. Even a save
            // during the initial recall retains each blade's own point of origin.
            aimOrigin = exactPosition;
            aimAngle = facingAngle;
            target = null;
            hitThisRun.Clear();
            returnTick = -1;
            launching = pathReady = false;
            rainReleaseTick = 0;
            flightState = FlightState.SwordRain;
        }

        private Vector3 RainOffset(int count)
        {
            // Alternate inner and outer points for a dense formation.
            float angle = (shadowIndex + .5f) * (2f * Mathf.PI / count);
            float radius = count <= 6 ? 1.75f : (shadowIndex & 1) == 0 ? 2.85f : 1.66f;
            return new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * radius;
        }

        private float RainScale
        {
            get
            {
                if (owner.ParentHolder is PawnFlyerYunjianziSwordRain flyer)
                {
                    float fold = SwordRainStroke.Fold(flyer.FlightProgress, shadowIndex, flyer.BladeCount);
                    return 1f - SwordRainStroke.Ease(.45f, 1f, fold);
                }
                int age = Find.TickManager.TicksGame - rainReleaseTick + SwordRainStroke.ReleaseTicks;
                return SwordRainStroke.Ease(1, SwordRainStroke.ReleaseTicks, age);
            }
        }

        private void FollowRain(PawnFlyerYunjianziSwordRain flyer)
        {
            float t = flyer.FlightProgress;
            float recall = SwordRainStroke.Ease(0,.18f,t);
            float fold = SwordRainStroke.Fold(t,shadowIndex,flyer.BladeCount);
            Vector3 forward = flyer.FlightDirection;
            Vector3 hand = SwordRainStroke.Hand(flyer.DrawPos,forward,t);
            if (fold >= 1f)
            {
                // Each slot still exists with its own cooldown while the flyer
                // renders the single combined blade. No charge path is swept.
                MoveRainBlade(hand, false);
                return;
            }

            Vector3 side = Across(forward)*Hand;
            int rank = shadowIndex / 2;
            float span = rank * Mathf.Min(.61f, 4.8f / Mathf.Max(1, (flyer.BladeCount - 1) / 2));
            Vector3 wing = side * (1.05f + span) - forward * (.4f + span * .72f);
            Vector3 point = Vector3.Lerp(aimOrigin, flyer.DrawPos + wing, recall);
            point += side * (Spread * Mathf.Sin(recall * Mathf.PI));
            Vector3 approach = (hand - point).Yto0();
            float heading = Mathf.Atan2(approach.x,approach.z) * Mathf.Rad2Deg;
            float lift = Mathf.Atan2(forward.x,forward.z)*Mathf.Rad2Deg;
            facingAngle = Mathf.LerpAngle(Mathf.LerpAngle(aimAngle,lift,recall), heading,
                SwordRainStroke.Ease(0f,.49f,fold));
            MoveRainBlade(Vector3.Lerp(point,hand,fold) - forward*(Mathf.Sin(fold*Mathf.PI)*.56f));
        }

        private void MoveRainBlade(Vector3 point, bool trace = true)
        {
            Vector3 before = exactPosition;
            exactPosition = ClampToMap(point);
            velocity = exactPosition - before;
            Position = exactPosition.ToIntVec3();
            if (trace) (wake ??= new BossVfx.SwordWake()).Record(exactPosition, facingAngle);
            else wake?.Clear();
        }

        private void SplitBlade(Vector3 center, Vector3 direction, int count, int now, int launchDelay)
        {
            aimAngle = SwordRainStroke.Angle(direction,1f);
            Vector3 along = Quaternion.AngleAxis(aimAngle,Vector3.up) * Vector3.forward;
            float slot = (shadowIndex + .5f) / count;
            aimOrigin = ClampToMap(SwordRainStroke.Hand(center,direction,1f)
                + along * (slot * Mathf.Min(2.55f, SwordRainStroke.Length(count,1f)*.42f)));
            exitPoint = ClampToMap(center + RainOffset(count));
            facingAngle = aimAngle;
            MoveRainBlade(aimOrigin,false);
            velocity = Vector3.zero;
            rainReleaseTick = now + SwordRainStroke.ReleaseTicks;
            nextChargeTick = Mathf.Max(nextChargeTick, rainReleaseTick + launchDelay);
            SwordPalette.Sparks(aimOrigin, Map);
            FleckMaker.Static(aimOrigin, Map, YJZDefOf.YJZ_Fleck_SwordRainAura, .94f);
        }

        private void ReleaseRain(int now)
        {
            float t = 1f - (rainReleaseTick - now)/(float)SwordRainStroke.ReleaseTicks;
            float u = t*(2f-t);
            facingAngle = Mathf.LerpAngle(aimAngle,180f,u);
            MoveRainBlade(Vector3.Lerp(aimOrigin,exitPoint,u) + Vector3.forward*(.5f*Mathf.Sin(t*Mathf.PI)));
        }

        // Only the flyer's one-shot landing callback can deal impact damage.
        // Neither the recall nor the flight sweeps a damage segment across the map.
        internal static void LandRain(Pawn caster, float radius, Vector3 direction)
        {
            var comp = caster.TryGetComp<CompYunjianziCultivation>();
            int count = comp?.ShadowCount ?? 0;
            if (count <= 0) return;
            Map map = caster.Map;
            var blades = map.listerThings.ThingsOfDef(YJZDefOf.YJZ_Projectile_SwordShadow)
                .OfType<ThingYunjianziSwordShadow>()
                .Where(b => b.owner == caster && b.flightState == FlightState.SwordRain && b.shadowIndex < count)
                .OrderBy(b => b.shadowIndex).ToList();
            if (blades.Count == 0) return;
            int now = Find.TickManager.TicksGame;
            IntVec3 center = caster.Position;
            foreach (var blade in blades) blade.SplitBlade(center.ToVector3Shifted(), direction, count, now, comp.ShadowLaunchDelay(blade.shadowIndex,true));
            YunjianziPurpleLightning.ImpactWave(center.ToVector3Shifted(), map, radius, .80f, SwordPalette.Cyan);

            // Resolve the formation as one wave. Each blade can strike one foe
            // and each foe gets at most one direct hit, regardless of sword count.
            var foes = Enemies(caster, now, true)
                .Where(t => t.Position.InHorDistOf(center, radius) && GenSight.LineOfSight(center, t.Position, map, true))
                .OrderBy(t => t.Position.DistanceToSquared(center)).ToList();
            int index = 0;
            foreach (var foe in foes)
            {
                if (index == blades.Count || !caster.Spawned || caster.Dead) break;
                if (!CanEngage(caster, foe)) continue;
                var blade = blades[index++];
                Vector3 at = foe.DrawPos;
                MapComponent_CloudCuts.Play(map, at + Vector3.forward * 1.35f, at, .95f);
                blade.Strike(foe, comp);
            }
        }
    }
}
