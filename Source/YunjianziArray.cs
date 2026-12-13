using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    [StaticConstructorOnStartup]
    public sealed class ThingYunjianziLightningChain : Thing
    {
        // Retained for old saves / callers. New chains are purely transient map VFX.
        private bool visualRegistered;
        private List<Vector3> points = new List<Vector3>();
        private int expireTick;

        public void Initialize(List<Vector3> sourcePoints)
        {
            points = sourcePoints == null ? new List<Vector3>() : sourcePoints.ToList();
            expireTick = Find.TickManager.TicksGame + 24;
        }

        protected override void Tick()
        {
            base.Tick();
            if (Find.TickManager.TicksGame >= expireTick && !Destroyed) Destroy(DestroyMode.Vanish);
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (visualRegistered || points == null || points.Count < 2 || Map != Find.CurrentMap ||
                Find.TickManager.TicksGame >= expireTick) return;
            visualRegistered = true;
            YunjianziPurpleLightning.Chain(points, Map);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref points, "yjz_chainPoints", LookMode.Value);
            Scribe_Values.Look(ref expireTick, "yjz_chainExpireTick", 0);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && points == null) points = new List<Vector3>();
        }
    }

    [StaticConstructorOnStartup]
    public sealed class ThingYunjianziThunderSpearAnchor : Thing
    {
        private static readonly Material LeftMaterial = MaterialPool.MatFrom(
            "Yunjianzi/Effects/ThunderSpear/ThunderSpear_PlantedLeft", ShaderDatabase.MoteGlow);
        private static readonly Material RightMaterial = MaterialPool.MatFrom(
            "Yunjianzi/Effects/ThunderSpear/ThunderSpear_PlantedRight", ShaderDatabase.MoteGlow);
        private bool pointsRight;
        private int visualRealm = 4;
        private int expireTick;

        public void Initialize(bool spearPointsRight, int durationTicks, int realm = 4)
        {
            pointsRight = spearPointsRight;
            visualRealm = realm;
            expireTick = Find.TickManager.TicksGame + durationTicks;
        }

        protected override void Tick()
        {
            base.Tick();
            if (Find.TickManager.TicksGame >= expireTick && !Destroyed) Destroy(DestroyMode.Vanish);
            else if (Spawned)
            {
                // Keep the planted weapon itself rigid.  Motion comes from
                // short-lived electrical particles around the impact point.
                if (this.IsHashIntervalTick(20))
                    YunjianziPurpleLightning.Glow(DrawPos, Map, .72f, realm: visualRealm);
                if (this.IsHashIntervalTick(13))
                {
                    Vector3 outer = DrawPos + Vector3Utility.RandomHorizontalOffset(Rand.Range(.35f, 1.15f));
                    YunjianziPurpleLightning.Arc(outer, DrawPos, Map, .42f, realm: visualRealm);
                }
                if (this.IsHashIntervalTick(9))
                    FleckMaker.ThrowMicroSparks(DrawPos + Vector3Utility.RandomHorizontalOffset(.28f), Map);
                if (this.IsHashIntervalTick(47))
                    YunjianziPurpleLightning.Burst(DrawPos, Map, .38f, realm: visualRealm);
            }
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            drawLoc.y = Altitudes.AltitudeFor(AltitudeLayer.ItemImportant);
            float size = 3.4f * ThunderSpearGlow.ChargeAndAnchorScale;
            Matrix4x4 matrix = Matrix4x4.TRS(drawLoc, Quaternion.identity, new Vector3(size, 1f, size));
            Graphics.DrawMesh(MeshPool.plane10, matrix, pointsRight ? RightMaterial : LeftMaterial, 0, null, 0, ThunderSpearGlow.ForRealm(visualRealm));
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref visualRealm, "yjz_thunderSpearVisualRealm", 4);
            Scribe_Values.Look(ref pointsRight, "yjz_thunderSpearPointsRight", false);
            Scribe_Values.Look(ref expireTick, "yjz_thunderSpearAnchorExpireTick", 0);
        }
    }

    public sealed class ThingYunjianziSwordRain : Thing
    {
        private Thing instigator;
        private int realmAtCast;
        private int startTick;
        private int wavesReleased;
        private int waveCount = 2;
        private float blastRadius = 3.9f;
        private int damagePerWave = 42;
        private float armorPenetration = .62f;

        public void Initialize(Pawn caster, int realm, int waves, float radius)
        {
            Initialize((Thing)caster, realm, waves, radius, 42, .62f);
        }

        public void Initialize(Thing caster, int realm, int waves, float radius, int damagePerWave, float armorPenetration)
        {
            instigator = caster;
            realmAtCast = realm;
            waveCount = Mathf.Max(2, waves);
            blastRadius = Mathf.Max(1f, radius);
            this.damagePerWave = Mathf.Max(1, damagePerWave);
            this.armorPenetration = Mathf.Max(0f, armorPenetration);
            startTick = Find.TickManager.TicksGame;
        }

        // This Thing is only a timed gameplay driver. All visible content is
        // emitted as Flecks, so drawing the driver itself would show RimWorld's
        // magenta missing-texture square at the impact center.
        protected override void DrawAt(Vector3 drawLoc, bool flip = false) { }

        protected override void Tick()
        {
            base.Tick();
            if (!Spawned || Map == null)
            {
                if (!Destroyed) Destroy(DestroyMode.Vanish);
                return;
            }

            int elapsed = Find.TickManager.TicksGame - startTick;
            int finalWaveTick = 35 + (waveCount - 1) * 47;
            if (elapsed < finalWaveTick + 18 && this.IsHashIntervalTick(2)) SpawnFallingBlade();
            while (wavesReleased < waveCount && elapsed >= 35 + wavesReleased * 47)
            {
                ReleaseWave();
                wavesReleased++;
            }
            if (elapsed >= finalWaveTick + 30) Destroy(DestroyMode.Vanish);
        }

        private void SpawnFallingBlade()
        {
            float angle = Rand.Range(0f, 360f);
            float distance = Mathf.Sqrt(Rand.Value) * blastRadius;
            Vector3 point = Position.ToVector3Shifted();
            point.x += Mathf.Cos(angle * Mathf.Deg2Rad) * distance;
            point.z += Mathf.Sin(angle * Mathf.Deg2Rad) * distance;
            FleckCreationData blade = FleckMaker.GetDataStatic(point, Map, YJZDefOf.YJZ_Fleck_SwordRainBlade,
                Rand.Range(.78f, 1.22f));
            blade.rotation = Rand.Range(-14f, 14f);
            Map.flecks.CreateFleck(blade);
            if (Rand.Chance(.25f)) FleckMaker.ThrowLightningGlow(point, Map, Rand.Range(.35f, .75f));
        }

        private void ReleaseWave()
        {
            for (int i = 0; i < 18; i++) SpawnFallingBlade();
            FleckCreationData impact = FleckMaker.GetDataStatic(Position.ToVector3Shifted(), Map,
                YJZDefOf.YJZ_Fleck_SwordRainImpact, 1.25f);
            impact.rotation = Rand.Range(0f, 360f);
            Map.flecks.CreateFleck(impact);
            FleckMaker.ThrowLightningGlow(Position.ToVector3Shifted(), Map, 3.2f);
            FleckMaker.ThrowMicroSparks(Position.ToVector3Shifted(), Map);

            GenExplosion.DoExplosion(Position, Map, blastRadius, DamageDefOf.Cut, instigator,
                damagePerWave, armorPenetration, SoundDefOf.BulletImpact_Ground);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            // Keep the original save key so pre-turret saves continue to load.
            // Pawn references written by older versions are valid Thing refs.
            Scribe_References.Look(ref instigator, "yjz_swordRainOwner");
            Scribe_Values.Look(ref realmAtCast, "yjz_swordRainRealm", 3);
            Scribe_Values.Look(ref startTick, "yjz_swordRainStartTick", 0);
            Scribe_Values.Look(ref wavesReleased, "yjz_swordRainWaves", 0);
            Scribe_Values.Look(ref waveCount, "yjz_swordRainWaveCount", 2);
            Scribe_Values.Look(ref blastRadius, "yjz_swordRainRadius", 3.9f);
            Scribe_Values.Look(ref damagePerWave, "yjz_swordRainDamage", 42);
            Scribe_Values.Look(ref armorPenetration, "yjz_swordRainArmorPenetration", .62f);
        }
    }

    public sealed partial class CompYunjianziCultivation
    {
        private static readonly Material ThunderSpearChargeMaterial = MaterialPool.MatFrom(
            "Yunjianzi/Effects/ThunderSpear/ThunderSpear", ShaderDatabase.MoteGlow);
        private int arrayBlinkReadyTick;
        private int arrayStormReadyTick;
        private int arrayStormEndTick;
        private int arrayStormNextStrikeTick;
        private IntVec3 arrayStormTarget = IntVec3.Invalid;
        private int thunderSpearChargeEndTick;
        private IntVec3 thunderSpearChargeTarget = IntVec3.Invalid;

        private const int DomainDuration = 3600;
        private const float DomainCost = 50f;
        private int domainEndTick;
        private bool DomainActive => domainEndTick > Find.TickManager.TicksGame && Pawn.Spawned && !Pawn.Dead
            && HasSkill(YunjianziSkills.ArrayCore);
        private float DomainRadius => (4f + Realm) * 3f;

        private bool DomainCovers(IntVec3 cell) => DomainActive && cell.InBounds(Pawn.Map)
            && cell.DistanceTo(Pawn.Position) <= DomainRadius;

        private void TickThunderDomain()
        {
            if (domainEndTick > 0 && !DomainActive)
            {
                CloseThunderDomain();
                return;
            }
            TickArrayStormBarrage();
            if (domainEndTick > 0 && Pawn.IsHashIntervalTick(24))
                YunjianziPurpleLightning.Glow(Pawn.DrawPos, Pawn.Map, .85f, Realm);
        }

        private IEnumerable<Gizmo> GetThunderDomainGizmos()
        {
            bool active = DomainActive;
            var toggle = new Command_Action
            {
                defaultLabel = active ? "霄雷诀·收起领域" : "霄雷诀·领域展开",
                defaultDesc = "以自身为中心展开霄雷领域，移动与遁行时领域随身。当前半径" + DomainRadius.ToString("0") +
                    "格。展开消耗50点灵力，持续60秒，可提前收起。" +
                    (active ? "\n领域剩余 " + CombatSeconds(domainEndTick - Find.TickManager.TicksGame) : ""),
                icon = YunjianziAbilityTextures.ImmortalArray,
                action = active ? (Action)CloseThunderDomain : OpenThunderDomain
            };
            if (!active && Energy + .001f < DomainCost) toggle.Disable("灵力不足：需要50点。");
            yield return toggle;
            if (active && CanUseThunderStep)
            {
                Command_Action blink = new Command_Action
                {
                    defaultLabel = "霄雷诀·雷遁",
                    defaultDesc = "化作电光，瞬移到领域内的可站立位置。掌握相应法门后，落定时还会释放震雷，推开近敌并扰乱机械。\n\n消耗100点灵力，冷却20秒。",
                    icon = YunjianziAbilityTextures.ArrayTeleport,
                    action = BeginArrayBlink
                };
                int remaining = arrayBlinkReadyTick - Find.TickManager.TicksGame;
                if (remaining > 0) blink.Disable("冷却中：" + (remaining / 60f).ToString("0.0") + "秒");
                else if (Energy + .001f < 100f) blink.Disable("灵力不足：需要100点。");
                yield return blink;
            }
            if (active && HasSkill(YunjianziSkills.ArrayStorm))
            {
                Command_Action storm = new Command_Action
                {
                    defaultLabel = "霄雷诀·万钧天狱",
                    defaultDesc = "在手中凝聚紫电雷枪并直线掷向领域内目标。沿途半径3格贯穿、落点半径7.5格爆发，每段基础伤害" + ThingYunjianziThunderSpear.DamageAtRealm(Realm).ToString("0") + "、穿甲1000%，可伤及敌方建筑；同一目标沿途只命中一次，落点独立结算。九霄仙絮的雷伤加成仍然生效。随后枪尖斜插入地，持续20秒引动天雷轰击。\n\n蓄力不超过2秒，消耗500点灵力，冷却10秒。",
                    icon = YunjianziAbilityTextures.ThunderWind,
                    action = BeginArrayStormBarrage
                };
                int remaining = arrayStormReadyTick - Find.TickManager.TicksGame;
                if (remaining > 0) storm.Disable("冷却中：" + (remaining / 60f).ToString("0.0") + "秒");
                else if (Energy + .001f < 500f) storm.Disable("灵力不足：需要500点。");
                yield return storm;
            }
        }

        private void OpenThunderDomain()
        {
            if (DomainActive || Realm < 1 || !Pawn.Spawned || !HasSkill(YunjianziSkills.ArrayCore) || !TrySpend(DomainCost)) return;
            domainEndTick = Find.TickManager.TicksGame + DomainDuration;
            YunjianziPurpleLightning.Burst(Pawn.DrawPos, Pawn.Map, 1.4f, Realm);
            YunjianziPurpleLightning.ImpactWave(Pawn.DrawPos, Pawn.Map, DomainRadius, 1f, Realm);
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            Bell?.Cancel(Pawn);
            map?.GetComponent<HolyMap>()?.casters.Remove(this);
            prayerStart = -1;
            CloseThunderDomain();
            base.PostDeSpawn(map, mode);
        }

        private void CloseThunderDomain()
        {
            domainEndTick = 0;
            thunderSpearChargeEndTick = 0;
            arrayStormEndTick = 0;
        }

        // Older saves can already know this node in the first realm.
        private bool CanUseThunderStep => HasSkill(YunjianziSkills.ArrayTeleport)
            && Realm >= YunjianziSkills.Get(YunjianziSkills.ArrayTeleport).Realm;

        private void BeginArrayBlink()
        {
            if (Find.TickManager.TicksGame < arrayBlinkReadyTick) return;
            TargetingParameters parms = new TargetingParameters();
            parms.canTargetLocations = true;
            parms.canTargetPawns = false;
            Find.Targeter.BeginTargeting(parms, delegate(LocalTargetInfo target) { TryArrayBlink(target.Cell); });
        }

        private void TryArrayBlink(IntVec3 cell)
        {
            if (!CanUseThunderStep) return;
            if (!DomainCovers(cell) || !cell.Standable(Pawn.Map))
            {
                Messages.Message("目标必须是霄雷领域内的可站立位置。", Pawn, MessageTypeDefOf.RejectInput);
                return;
            }
            if (!TrySpend(100f)) return;
            Map map = Pawn.Map;
            IntVec3 originCell = Pawn.Position;
            Vector3 origin = Pawn.DrawPos;
            Pawn.pather.StopDead();
            Pawn.Position = cell;
            Pawn.Notify_Teleported(false, true);
            arrayBlinkReadyTick = Find.TickManager.TicksGame + 1200;
            YunjianziCombatEffects.ShowThunderStep(origin, Pawn.DrawPos, map, Realm);
            ThunderBeastUtility.TrySummon(Pawn, originCell, map, true);
            ThunderBeastUtility.TrySummon(Pawn, cell, map, true);
            if (HasSkill(YunjianziSkills.ArrayTeleportShock))
            {
                YunjianziPurpleLightning.Burst(Pawn.DrawPos, map, 1.5f, realm: Realm);
                ApplyArrayBlinkKnockback(cell, map);
            }
        }

        private void BeginArrayStormBarrage()
        {
            if (Find.TickManager.TicksGame < arrayStormReadyTick || Energy + .001f < 500f) return;
            TargetingParameters parms = new TargetingParameters();
            parms.canTargetLocations = true;
            parms.canTargetPawns = true;
            Find.Targeter.BeginTargeting(parms, delegate(LocalTargetInfo target) { TryStartArrayStormBarrage(target.Cell); });
        }

        private void TryStartArrayStormBarrage(IntVec3 cell)
        {
            if (!DomainCovers(cell))
            {
                Messages.Message("目标地点必须位于霄雷领域内。", Pawn, MessageTypeDefOf.RejectInput);
                return;
            }
            if (!TrySpend(500f)) return;
            thunderSpearChargeTarget = cell;
            thunderSpearChargeEndTick = Find.TickManager.TicksGame + 120;
            arrayStormTarget = IntVec3.Invalid;
            arrayStormEndTick = 0;
            arrayStormReadyTick = Find.TickManager.TicksGame + 600;
            Messages.Message("紫电聚形，万钧雷枪正在凝成。", Pawn, MessageTypeDefOf.ThreatBig, false);
        }

        private void TickArrayStormBarrage()
        {
            if (thunderSpearChargeEndTick > 0)
            {
                if (Pawn == null || Pawn.Map == null || !Pawn.Spawned || Pawn.Dead)
                {
                    thunderSpearChargeEndTick = 0;
                    thunderSpearChargeTarget = IntVec3.Invalid;
                    return;
                }
                if (Find.TickManager.TicksGame < thunderSpearChargeEndTick)
                {
                    if (Find.TickManager.TicksGame % 18 == 0)
                    {
                        Vector3 hand = Pawn.DrawPos + new Vector3(.3f, 0f, .4f);
                        YunjianziPurpleLightning.Arc(hand, hand + new Vector3(.15f, 0f, 1.35f), Pawn.Map, .6f, realm: Realm);
                    }
                    return;
                }
                ThingYunjianziThunderSpear spear = (ThingYunjianziThunderSpear)ThingMaker.MakeThing(YJZDefOf.YJZ_Projectile_ThunderSpear);
                GenSpawn.Spawn(spear, Pawn.Position, Pawn.Map);
                spear.Initialize(Pawn, thunderSpearChargeTarget, Realm);
                thunderSpearChargeEndTick = 0;
                thunderSpearChargeTarget = IntVec3.Invalid;
                return;
            }
            if (arrayStormEndTick <= Find.TickManager.TicksGame || !arrayStormTarget.IsValid ||
                Pawn == null || Pawn.Map == null || !Pawn.Spawned) return;
            if (Find.TickManager.TicksGame < arrayStormNextStrikeTick) return;
            if (!DomainActive)
            {
                arrayStormEndTick = 0;
                arrayStormTarget = IntVec3.Invalid;
                return;
            }

            float bombardRadius = 2.5f + Realm * .5f;
            List<Thing> enemies = GenRadial.RadialDistinctThingsAround(arrayStormTarget, Pawn.Map, bombardRadius, true)
                .Where(t => t != null && t.Spawned && t.HostileTo(Pawn) &&
                    ((t is Pawn && !((Pawn)t).Dead) || t is Building_Turret)).ToList();
            IntVec3 strikeCell;
            if (enemies.Count > 0)
                strikeCell = enemies.RandomElement().Position;
            else
            {
                List<IntVec3> cells = GenRadial.RadialCellsAround(arrayStormTarget, bombardRadius, true)
                    .Where(c => c.InBounds(Pawn.Map)).ToList();
                strikeCell = cells.Count > 0 ? cells.RandomElement() : arrayStormTarget;
            }
            float damage = (Realm >= 5 ? 68f : 54f) * 1.15f;
            YunjianziCombatEffects.ShowLightningAt(strikeCell, Pawn.Map, Pawn, 5f,
                Mathf.Clamp(.895f + Realm * .09f, .8f, 1.5f), damage, .25f + Realm * .18f,
                Mathf.Max(YunjianziLightningDamage.MinimumRadius, (Realm >= 5 ? 1.5f : 1.2f) * Mathf.Sqrt(1.15f)));
            arrayStormNextStrikeTick += 60;
        }

        internal void NotifyThunderSpearImpact(IntVec3 cell, bool arrivedFromLeft)
        {
            if (Pawn == null || Pawn.Map == null || !cell.InBounds(Pawn.Map)) return;
            arrayStormTarget = cell;
            arrayStormNextStrikeTick = Find.TickManager.TicksGame;
            arrayStormEndTick = Find.TickManager.TicksGame + 1200;
            ThingYunjianziThunderSpearAnchor anchor =
                (ThingYunjianziThunderSpearAnchor)ThingMaker.MakeThing(YJZDefOf.YJZ_Effect_ThunderSpearAnchor);
            GenSpawn.Spawn(anchor, cell, Pawn.Map);
            // A spear arriving from the left keeps its tail to the upper-left,
            // while its spearhead is buried toward the lower-right.
            anchor.Initialize(arrivedFromLeft, 1200, Realm);
            Messages.Message("雷枪镇地，万钧天狱展开。", new TargetInfo(cell, Pawn.Map), MessageTypeDefOf.ThreatBig, false);
        }

        private void DrawThunderSpearCharge(Vector3 pawnDrawPos)
        {
            if (thunderSpearChargeEndTick <= Find.TickManager.TicksGame || !thunderSpearChargeTarget.IsValid ||
                Pawn == null || Pawn.Map == null || !Pawn.Spawned) return;
            float progress = 1f - Mathf.Clamp01((thunderSpearChargeEndTick - Find.TickManager.TicksGame) / 120f);
            float eased = Mathf.SmoothStep(.18f, 1f, progress);
            Vector3 direction = thunderSpearChargeTarget.ToVector3Shifted() - pawnDrawPos;
            direction.y = 0f;
            if (direction.sqrMagnitude < .001f) direction = Vector3.forward;
            direction.Normalize();
            Vector3 loc = pawnDrawPos + direction * .58f;
            loc.y = Altitudes.AltitudeFor(AltitudeLayer.MoteOverhead);
            float angle = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float pulse = 1f + Mathf.Sin(Find.TickManager.TicksGame * .36f) * .07f;
            float scale = eased * pulse * ThunderSpearGlow.ChargeAndAnchorScale;
            Matrix4x4 matrix = Matrix4x4.TRS(loc, Quaternion.AngleAxis(angle, Vector3.up),
                new Vector3(1.55f * scale, 1f, 3.1f * scale));
            Graphics.DrawMesh(MeshPool.plane10, matrix, ThunderSpearChargeMaterial, 0, null, 0, ThunderSpearGlow.ForRealm(Realm));
        }

        private void ApplyArrayBlinkKnockback(IntVec3 center, Map map)
        {
            int effectiveRealm = HasSkill(YunjianziSkills.ArrayTeleportMastery) ? 5 : Mathf.Min(Realm, 4);
            int radius = Mathf.Clamp(effectiveRealm - 2, 1, 3);
            int distance = Mathf.Clamp(effectiveRealm - 1, 2, 4);
            YunjianziLightningDamage.ApplyEmpArea(center, map, Pawn, radius);
            List<Pawn> enemies = GenRadial.RadialDistinctThingsAround(center, map, radius, true)
                .OfType<Pawn>()
                .Where(p => p != Pawn && !p.Dead && p.Spawned && p.HostileTo(Pawn))
                .ToList();
            for (int index = 0; index < enemies.Count; index++)
            {
                Pawn enemy = enemies[index];
                int dx = Math.Sign(enemy.Position.x - center.x);
                int dz = Math.Sign(enemy.Position.z - center.z);
                if (dx == 0 && dz == 0)
                {
                    Rot4 fallback = new Rot4(index % 4);
                    dx = fallback.FacingCell.x;
                    dz = fallback.FacingCell.z;
                }
                IntVec3 direction = new IntVec3(dx, 0, dz);
                IntVec3 destination = enemy.Position;
                for (int step = 1; step <= distance; step++)
                {
                    IntVec3 candidate = enemy.Position + direction * step;
                    if (!candidate.InBounds(map) || !candidate.Standable(map) || candidate.Fogged(map) || candidate.GetFirstPawn(map) != null) break;
                    destination = candidate;
                }
                if (destination == enemy.Position) continue;
                Vector3 from = enemy.DrawPos;
                if (enemy.pather != null) enemy.pather.StopDead();
                enemy.Position = destination;
                enemy.Notify_Teleported(false, true);
                YunjianziCombatEffects.ShowKnockback(from, enemy.DrawPos, map, Realm);
            }
        }

        private void ExposeArrayData()
        {
            Scribe_Values.Look(ref domainEndTick, "yjz_thunderDomainEndTick", 0);
            Scribe_Values.Look(ref arrayBlinkReadyTick, "yjz_arrayBlinkReadyTick", 0);
            Scribe_Values.Look(ref arrayStormReadyTick, "yjz_arrayStormReadyTick", 0);
            Scribe_Values.Look(ref arrayStormEndTick, "yjz_arrayStormEndTick", 0);
            Scribe_Values.Look(ref arrayStormNextStrikeTick, "yjz_arrayStormNextStrikeTick", 0);
            Scribe_Values.Look(ref arrayStormTarget, "yjz_arrayStormTarget", IntVec3.Invalid);
            Scribe_Values.Look(ref thunderSpearChargeEndTick, "yjz_thunderSpearChargeEndTick", 0);
            Scribe_Values.Look(ref thunderSpearChargeTarget, "yjz_thunderSpearChargeTarget", IntVec3.Invalid);
        }
    }

}
