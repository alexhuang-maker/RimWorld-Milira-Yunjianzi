using System.Collections.Generic;
using System.Linq;
using AncotLibrary;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    public sealed class Building_YunjianziSwordRainTurret : Building_SpinTurretGun
    {
        private static readonly CachedMaterial HoveringSwordMat = new CachedMaterial(
            "Yunjianzi/Buildings/Security/SwordNurturingPool_Sword",
            ShaderDatabase.Cutout);
        private static MaterialPropertyBlock chargeTint;
        private static readonly CachedMaterial LockOverlayMat = new CachedMaterial(
            "Yunjianzi/Buildings/Security/SwordNurturingPool_LockOverlay",
            ShaderDatabase.Cutout);

        private const int ManualFlight = 76;
        private int returnTick = -1;
        private int launchTick = -100;
        private IntVec3 pendingManualTarget = IntVec3.Invalid;
        private int pendingManualStrikeTick;
        private int manualCooldownUntilTick;

        public override LocalTargetInfo TryFindNewTarget()
        {
            if (!Spawned || Map == null || AttackVerb == null)
            {
                return LocalTargetInfo.Invalid;
            }

            IAttackTargetSearcher searcher = TargSearcher();
            List<Thing> candidates = Map.attackTargetsCache
                .GetPotentialTargetsFor(searcher)
                .Select(target => target.Thing)
                .Where(IsEligibleAutoTarget)
                .ToList();
            if (candidates.Count == 0)
            {
                return LocalTargetInfo.Invalid;
            }

            const float strikeRadius = 2.5f;
            float radiusSquared = strikeRadius * strikeRadius;
            Thing best = null;
            int bestCount = -1;
            float bestThreat = -1f;
            float bestDistance = float.MaxValue;

            foreach (Thing candidate in candidates)
            {
                int count = 0;
                float threat = 0f;
                foreach (Thing nearby in candidates)
                {
                    if (nearby.Position.DistanceToSquared(candidate.Position) > radiusSquared) continue;
                    count++;
                    Pawn pawn = nearby as Pawn;
                    threat += pawn != null ? Mathf.Max(1f, pawn.MarketValue) : 1f;
                }

                float distance = candidate.Position.DistanceToSquared(Position);
                if (count > bestCount
                    || count == bestCount && threat > bestThreat
                    || count == bestCount && Mathf.Approximately(threat, bestThreat) && distance < bestDistance)
                {
                    best = candidate;
                    bestCount = count;
                    bestThreat = threat;
                    bestDistance = distance;
                }
            }

            return best ?? LocalTargetInfo.Invalid;
        }

        private bool IsEligibleAutoTarget(Thing thing)
        {
            if (thing == null || thing.Destroyed || !thing.Spawned || !IsValidTarget(thing)) return false;
            float distance = thing.Position.DistanceTo(Position);
            return distance >= AttackVerb.verbProps.EffectiveMinRange(thing, this)
                && distance <= AttackVerb.EffectiveRange;
        }

        protected override void Tick()
        {
            base.Tick();
            if (pendingManualTarget.IsValid
                && Find.TickManager.TicksGame >= pendingManualStrikeTick)
            {
                ReleaseManualStrike();
            }
        }

        internal void SwordDeparted(int duration)
        {
            launchTick = GenTicks.TicksGame;
            SwordArriving(launchTick + duration);
        }

        internal void SwordArriving(int tick) => returnTick = Mathf.Max(returnTick, tick + 74);

        internal void DrawManualFlight(int now)
        {
            int left = pendingManualStrikeTick - now;
            if (pendingManualTarget.IsValid && left > 0 && left <= ManualFlight && !Position.Fogged(Map))
                SwordPoolArt.Fly(DrawPos, pendingManualTarget.ToVector3Shifted(), ManualFlight-left, ManualFlight);
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            // This is a fixed cultivation pool, not a rotating gun top.  The
            // restrained sword is a separate realtime layer so it can breathe.
            base.DrawAt(drawLoc, flip);
            Vector3 swordPos = HoveringSwordDrawPos(drawLoc);
            int now = GenTicks.TicksGame;
            int left = pendingManualTarget.IsValid ? pendingManualStrikeTick - now - ManualFlight : burstWarmupTicksLeft;
            int age = pendingManualTarget.IsValid && left <= 0 ? -left : now - launchTick;
            bool away = now < returnTick || (pendingManualTarget.IsValid && left <= 0);
            if (!away && returnTick >= 0 && now < returnTick + 32)
            {
                SwordPoolArt.Reform(drawLoc, swordPos, (now-returnTick)/32f);
            }
            else if (!away)
            {
                Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(swordPos, Quaternion.identity,
                    new Vector3(.72f, 1f, 1.42f)), HoveringSwordMat.Material, 0);
                if (left > 0) DrawCharge(swordPos, drawLoc);
            }
            if ((!away && left > 0) || (age >= 0 && age < 24))
            {
                SwordPoolArt.Cast(drawLoc, swordPos, left, away ? age : -1);
            }

            // Redraw only the near half of the central binding ring above the
            // sword.  The far half remains in the base layer, so the blade
            // visibly threads through the restraint instead of sitting on it.
            Vector3 lockPos = drawLoc;
            lockPos.y = AltitudeLayer.MoteOverhead.AltitudeFor() + .004f;
            Vector2 drawSize = def.graphicData.drawSize;
            Graphics.DrawMesh(
                MeshPool.plane10,
                Matrix4x4.TRS(lockPos, Quaternion.identity,
                    new Vector3(drawSize.x, 1f, drawSize.y)),
                LockOverlayMat.Material,
                0);
        }

        private static void DrawCharge(Vector3 sword, Vector3 pool)
        {
            float phase = GenTicks.TicksGame % 48 / 48f;
            float pulse = .5f - .5f * Mathf.Cos(phase * 2f * Mathf.PI);
            float height = sword.y + .002f;
            var jade = new Vector3(sword.x, height, sword.z + .311f);
            var socket = new Vector3(pool.x, height, pool.z + .03f);
            var aqua = new Color(.12f, 1f, .95f, .32f + .22f * pulse);
            var soft = SpringView.Art.Soft;
            DrawLight(soft, (jade + socket) * .5f, .29f, jade.z - socket.z + .32f, aqua);
            DrawLight(soft, jade, .42f, .42f, aqua);
            DrawLight(SpringView.Art.StarGlint, jade, .23f, .34f, new Color(.93f, 1f, 1f, .58f + .4f * pulse));
            DrawLight(soft, socket, .48f, .36f, aqua);
            float diameter = .39f + phase * .84f;
            // The water extends beyond the near lip's occlusion patch.
            socket.y = sword.y + .006f;
            float opacity = Mathf.SmoothStep(0f, .7f, phase * 6f) * (1f - phase);
            DrawLight(SpringView.Art.Ripple, socket, diameter, diameter * .82f, new Color(.62f, 1f, 1f, opacity));
        }

        private static void DrawLight(Material brush, Vector3 at, float width, float depth, Color color)
        {
            chargeTint ??= new MaterialPropertyBlock();
            chargeTint.SetColor(ShaderPropertyIDs.Color, color);
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(at, Quaternion.identity,
                new Vector3(width, 1f, depth)), brush, 0, null, 0, chargeTint);
        }

        internal static Vector3 HoveringSwordDrawPos(Vector3 basePos, int tick = -1)
        {
            float bob = Mathf.Sin((tick < 0 ? GenTicks.TicksGame : tick) * Mathf.PI * 2f / 150f) * .12f;
            basePos.z += .58f + bob;
            basePos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            return basePos;
        }

        public override void DrawExtraSelectionOverlays()
        {
            Verb verb = AttackVerb;
            if (verb == null)
            {
                return;
            }

            Vector3 center = GenThing.TrueCenter(
                Position,
                Rotation,
                def.Size,
                AltitudeLayer.MetaOverlays.AltitudeFor());
            GenDraw.DrawCircleOutline(center, verb.EffectiveRange);
            if (verb.verbProps.minRange > 0f)
            {
                GenDraw.DrawCircleOutline(center, verb.verbProps.minRange);
            }
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo gizmo in base.GetGizmos())
            {
                if (gizmo is Command_VerbTarget)
                {
                    // Building_SpinTurretGun exposes its gun verb directly.
                    // Replace that route with OrderAttack below so the chosen
                    // cell becomes this building's forced target reliably.
                    continue;
                }
                yield return gizmo;
            }

            if (Faction == Faction.OfPlayer && AttackVerb != null)
            {
                Command_Action manualStrike = new Command_Action
                {
                    defaultLabel = "手动指定剑气落点",
                    defaultDesc = "将养剑台下一轮的交错剑气投向指定目标。",
                    icon = ContentFinder<Texture2D>.Get("UI/Commands/Attack"),
                    hotKey = KeyBindingDefOf.Misc4,
                    action = BeginManualTargeting
                };
                if (Find.TickManager.TicksGame < manualCooldownUntilTick || pendingManualTarget.IsValid)
                {
                    manualStrike.Disable(pendingManualTarget.IsValid
                        ? "剑意正在凝聚"
                        : "养剑台尚在温养剑意");
                }
                yield return manualStrike;
            }
        }

        private void BeginManualTargeting()
        {
            TargetingParameters parameters = AttackVerb.verbProps.targetParams;
            Find.Targeter.BeginTargeting(
                parameters,
                QueueManualStrike,
                null,
                null,
                ContentFinder<Texture2D>.Get("UI/Commands/Attack"));
        }

        private void QueueManualStrike(LocalTargetInfo target)
        {
            if (!Spawned || Map == null || AttackVerb == null || !target.IsValid) return;
            float distance = (target.Cell - Position).LengthHorizontal;
            if (distance < AttackVerb.verbProps.minRange)
            {
                Messages.Message("MessageTargetBelowMinimumRange".Translate(), this,
                    MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (distance > AttackVerb.EffectiveRange)
            {
                Messages.Message("MessageTargetBeyondMaximumRange".Translate(), this,
                    MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (!AttackVerb.Available())
            {
                Messages.Message("养剑台当前无法出剑。", this,
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            pendingManualTarget = target.Cell;
            pendingManualStrikeTick = Find.TickManager.TicksGame + 144;
        }

        private void ReleaseManualStrike()
        {
            IntVec3 target = pendingManualTarget;
            pendingManualTarget = IntVec3.Invalid;
            if (!Spawned || Map == null || !target.InBounds(Map)) return;

            ThingYunjianziCrossSwordStrike strike =
                (ThingYunjianziCrossSwordStrike)ThingMaker.MakeThing(
                    DefDatabase<ThingDef>.GetNamed("YJZ_Thing_CrossSwordStrike"));
            strike.Initialize(this, 2.5f, 224, .45f);
            GenSpawn.Spawn(strike, target, Map);
            SwordArriving(GenTicks.TicksGame);
            manualCooldownUntilTick = Find.TickManager.TicksGame + 1080;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref pendingManualTarget, "yjz_manualSwordTarget", IntVec3.Invalid);
            Scribe_Values.Look(ref pendingManualStrikeTick, "yjz_manualSwordStrikeTick", 0);
            Scribe_Values.Look(ref manualCooldownUntilTick, "yjz_manualSwordCooldown", 0);
            Scribe_Values.Look(ref returnTick, "yjz_swordReturn", -1);
            Scribe_Values.Look(ref launchTick, "yjz_swordLaunch", -100);
        }
    }

    public sealed class PlaceWorker_YunjianziTurretRadius : PlaceWorker
    {
        public override AcceptanceReport AllowsPlacing(
            BuildableDef checkingDef,
            IntVec3 loc,
            Rot4 rot,
            Map map,
            Thing thingToIgnore = null,
            Thing thing = null)
        {
            ThingDef turretDef = (ThingDef)checkingDef;
            VerbProperties verb = turretDef.building.turretGunDef.Verbs.Find(
                candidate => candidate.verbClass == typeof(Verb_Shoot)
                    || typeof(Verb_Spray).IsAssignableFrom(candidate.verbClass));
            if (verb != null)
            {
                Vector3 center = GenThing.TrueCenter(
                    loc,
                    rot,
                    turretDef.Size,
                    AltitudeLayer.MetaOverlays.AltitudeFor());
                if (verb.range > 0f)
                {
                    GenDraw.DrawCircleOutline(center, verb.range);
                }
                if (verb.minRange > 0f)
                {
                    GenDraw.DrawCircleOutline(center, verb.minRange);
                }
            }
            return true;
        }
    }

    /// <summary>
    /// A high-arc sword casket. The carrier itself does not explode: on impact
    /// it unfolds into two short sword-rain waves whose combined nominal damage
    /// matches one complete Milira heavy-rocket salvo (8 x 28 = 224).
    /// </summary>
    public sealed class ProjectileYunjianziSwordRainShell : Projectile
    {
        private int launchTick = -1, flightTicks;
        private Vector3 socket;

        public override void Launch(Thing launcher, Vector3 origin, LocalTargetInfo usedTarget,
            LocalTargetInfo intendedTarget, ProjectileHitFlags hitFlags, bool preventFriendlyFire = false,
            Thing equipment = null, ThingDef targetCoverDef = null)
        {
            base.Launch(launcher, origin, usedTarget, intendedTarget, hitFlags, preventFriendlyFire, equipment, targetCoverDef);
            launchTick = GenTicks.TicksGame;
            flightTicks = ticksToImpact;
            socket = launcher?.DrawPos ?? origin;
            (launcher as Building_YunjianziSwordRainTurret)?.SwordDeparted(flightTicks);
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false) { } // SwordPoolFlights draws the arc.

        internal void DrawFlight()
        {
            // Overhead projectiles can tick in batches. Animate between simulation updates.
            if (flightTicks > 0 && !Position.Fogged(Map))
                SwordPoolArt.Fly(socket, DestinationCell.ToVector3Shifted(), GenTicks.TicksGame-launchTick, flightTicks);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref launchTick, "yjz_swordLaunch", -1);
            Scribe_Values.Look(ref flightTicks, "yjz_swordFlight", 0);
            Scribe_Values.Look(ref socket, "yjz_swordSocket");
        }

        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map impactMap = Map;
            IntVec3 impactCell = Position;
            Thing shotInstigator = launcher;

            if (!blockedByShield && impactMap != null && impactCell.InBounds(impactMap))
            {
                (shotInstigator as Building_YunjianziSwordRainTurret)?.SwordArriving(GenTicks.TicksGame);
                ThingYunjianziCrossSwordStrike strike =
                    (ThingYunjianziCrossSwordStrike)ThingMaker.MakeThing(
                        DefDatabase<ThingDef>.GetNamed("YJZ_Thing_CrossSwordStrike"));
                strike.Initialize(shotInstigator, 2.5f, YunjianziStrength.Blast(224), .45f);
                GenSpawn.Spawn(strike, impactCell, impactMap);
            }

            base.Impact(hitThing, blockedByShield);
        }
    }

    /// <summary>
    /// Two deliberate spirit-sword cuts: northwest to southeast, followed by
    /// northeast to southwest.  Each cut applies one quarter of the shell's
    /// nominal damage. Their intersection releases the remaining half.
    /// </summary>
    public sealed class ThingYunjianziCrossSwordStrike : Thing
    {
        internal const int EndTick = 100; // Allow the final wave to dissipate after tick 72.
        private Thing instigator;
        private int startTick;
        private int stagesReleased;
        private float blastRadius = 2.5f;
        private int totalDamage = 224;
        private float armorPenetration = .45f;

        public void Initialize(Thing source, float radius, int damage, float armorPenetration)
        {
            instigator = source;
            blastRadius = Mathf.Max(1f, radius);
            // Resolve one complete Milira rocket salvo as two quarter-strength
            // cuts followed by a half-strength X-shaped detonation.
            totalDamage = Mathf.Max(3, damage);
            this.armorPenetration = Mathf.Max(0f, armorPenetration);
            startTick = Find.TickManager.TicksGame;
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            int elapsed = Find.TickManager.TicksGame - startTick;
            SwordPoolArt.Strike(drawLoc, elapsed, blastRadius);
        }

        protected override void Tick()
        {
            base.Tick();
            if (!Spawned || Map == null)
            {
                if (!Destroyed) Destroy(DestroyMode.Vanish);
                return;
            }

            int elapsed = Find.TickManager.TicksGame - startTick;
            while (stagesReleased < 3)
            {
                int releaseTick = stagesReleased == 0 ? 26 : stagesReleased == 1 ? 66 : 72;
                if (elapsed < releaseTick) break;
                if (stagesReleased < 2) ReleaseSlash();
                else ReleaseFinalBurst();
                stagesReleased++;
            }
            if (elapsed >= EndTick) Destroy(DestroyMode.Vanish);
        }

        private void ReleaseSlash()
        {
            GenExplosion.DoExplosion(
                Position,
                Map,
                blastRadius,
                DamageDefOf.Cut,
                instigator,
                Mathf.Max(1, totalDamage / 4),
                armorPenetration,
                SoundDefOf.BulletImpact_Ground);
        }

        private void ReleaseFinalBurst()
        {
            GenExplosion.DoExplosion(
                Position,
                Map,
                blastRadius,
                DamageDefOf.Cut,
                instigator,
                Mathf.Max(1, totalDamage - 2 * (totalDamage / 4)),
                armorPenetration,
                SoundDefOf.BulletImpact_Ground);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref instigator, "yjz_crossSwordInstigator");
            Scribe_Values.Look(ref startTick, "yjz_crossSwordStartTick", 0);
            Scribe_Values.Look(ref stagesReleased, "yjz_crossSwordWaves", 0);
            Scribe_Values.Look(ref blastRadius, "yjz_crossSwordRadius", 2.5f);
            Scribe_Values.Look(ref totalDamage, "yjz_crossSwordDamage", 224);
            Scribe_Values.Look(ref armorPenetration, "yjz_crossSwordArmorPenetration", .45f);
        }
    }
}
