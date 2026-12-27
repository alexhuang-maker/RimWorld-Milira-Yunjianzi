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
            blade.rotation = 180f + Rand.Range(-14f, 14f);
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
                YunjianziStrength.Blast(damagePerWave), armorPenetration, SoundDefOf.BulletImpact_Ground);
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

        private bool InDomainRange(IntVec3 cell) => cell.InBounds(Pawn.Map) && cell.InHorDistOf(Pawn.Position,DomainRadius);

        private void TickThunderDomain()
        {
            if (domainEndTick > 0 && !DomainActive)
            {
                // The player already paid for a spear. Natural expiry must not cancel
                // its windup or truncate the twenty-second barrage.
                if (!HasSkill(YunjianziSkills.ArrayCore)) CloseThunderDomain();
                else domainEndTick=0;
            }
            TickArrayStormBarrage();
            if (domainEndTick > 0 && Pawn.IsHashIntervalTick(24))
                YunjianziPurpleLightning.Glow(Pawn.DrawPos, Pawn.Map, .85f, Realm);
        }

        private IEnumerable<Gizmo> GetThunderDomainGizmos()
        {
            bool active=DomainActive;
            var toggle=new Command_Action
            {
                defaultLabel=active ? "霄雷诀·收起领域" : "霄雷诀·领域展开",
                defaultDesc=$"以自身为中心展开 {DomainRadius:0} 格的随身领域。开阵消耗50点灵力，持续60秒。也可直接指定雷遁或雷枪落点，确认后一起开阵。"+
                    (active ? "\n领域剩余 "+CombatSeconds(domainEndTick-HolyLight.Now)+"。主动收起会结束蓄力与落雷。" : ""),
                icon=YunjianziAbilityTextures.ImmortalArray,
                action=()=>
                {
                    if(DomainActive) CloseThunderDomain();
                    else if(CanCastElement && HasSkill(YunjianziSkills.ArrayCore) && CastWithRobe(DomainCost)) OpenThunderDomain();
                }
            };
            if(!active && (!CanCastElement || Energy+.001f<DomainCost)) toggle.Disable("需要清醒且能行动，并有50点灵力。");
            yield return toggle;
            if (CanUseThunderStep)
            {
                Command_Action blink = new Command_Action
                {
                    defaultLabel = "霄雷诀·雷遁",
                    defaultDesc = $"瞬移到 {DomainRadius:0} 格内的可站立位置。掌握紫电惊雷后，落定时推开近敌并扰乱机械。\n\n雷遁消耗{ElementCost(YunjianziSkills.ArrayTeleport)}点灵力，冷却"+RobeSeconds(1200)+"。"+
                        (DomainActive ? "\n领域剩余 "+CombatSeconds(domainEndTick-HolyLight.Now) : "\n尚未展开领域，选定落点时额外消耗50点灵力开阵。"),
                    icon = YunjianziAbilityTextures.ArrayTeleport,
                    action = BeginArrayBlink
                };
                int remaining = arrayBlinkReadyTick - Find.TickManager.TicksGame;
                if (remaining > 0) blink.Disable("冷却中：" + (remaining / 60f).ToString("0.0") + "秒");
                else if (!CanCastElement) blink.Disable("需要清醒且能行动。");
                else if (Energy + .001f < BlinkCost) blink.Disable($"灵力不足，需要{BlinkCost:0}点。");
                yield return blink;
            }
            if(HasSkill(YunjianziSkills.ArrayStorm))
            {
                var storm=new Command_Action
                {
                    defaultLabel="霄雷诀·万钧天狱",
                    defaultDesc=$"手动选定 {DomainRadius:0} 格内的落点。蓄力两秒后掷出雷枪，沿途半径3格贯穿，落点半径7.5格爆发。贯穿与爆发均会造成伤害，对敌方建筑威力尤强，穿甲1000%。沿途每个目标最多命中一次，落点独立结算。九霄仙絮的雷伤加成仍然生效。落地后持续引雷二十秒。金丹期蓄力时，剑击引雷威力降低，投枪与引雷共用半秒间隔。\n消耗{ElementCost(YunjianziSkills.ArrayStorm)}点灵力，冷却"+RobeSeconds(600)+"。"+
                        (active ? "" : "\n尚未展开领域，选定落点时额外消耗50点灵力开阵。"),
                    icon=YunjianziAbilityTextures.ThunderWind,
                    action=BeginArrayStormBarrage
                };
                if(!CanCastElement) storm.Disable("需要清醒且能行动。");
                else if(thunderSpearChargeEndTick>0)storm.Disable("雷枪正在蓄力。");
                else if(HolyLight.Now<arrayStormReadyTick)storm.Disable(CooldownText(arrayStormReadyTick));
                else if(Energy+.001f<SpearCost)storm.Disable($"灵力不足，需要{SpearCost:0}点。");
                yield return storm;
            }
        }

        private float BlinkCost => ElementCost(YunjianziSkills.ArrayTeleport) + (DomainActive ? 0f : DomainCost);
        private float SpearCost => ElementCost(YunjianziSkills.ArrayStorm) + (DomainActive ? 0f : DomainCost);

        private void OpenThunderDomain()
        {
            domainEndTick = Find.TickManager.TicksGame + DomainDuration;
            InvokeTraits(Omen.Thunder);
            YunjianziPurpleLightning.Burst(Pawn.DrawPos, Pawn.Map, 1.4f, Realm);
            YunjianziPurpleLightning.ImpactWave(Pawn.DrawPos, Pawn.Map, DomainRadius, 1f, Realm);
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            Bell?.Cancel(Pawn);
            map?.GetComponent<HolyMap>()?.casters.Remove(this);
            prayerStart = -1;
            ClearMandates(map);
            ClearFollowUps();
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
            var map=Pawn.Map;
            Find.Targeter.BeginTargeting(parms, target=>{if(Pawn.Map==map) TryArrayBlink(target.Cell);});
        }

        private void TryArrayBlink(IntVec3 cell)
        {
            if (InMeleeAnimation || !CanCastElement || !HasSkill(YunjianziSkills.ArrayCore) || !CanUseThunderStep || HolyLight.Now<arrayBlinkReadyTick) return;
            if (!InDomainRange(cell) || !cell.Standable(Pawn.Map))
            {
                Messages.Message("目标必须是霄雷领域内的可站立位置。", Pawn, MessageTypeDefOf.RejectInput);
                return;
            }
            if (!CastWithRobe(BlinkCost)) return;
            if (!DomainActive) OpenThunderDomain();
            Map map = Pawn.Map;
            IntVec3 originCell = Pawn.Position;
            Vector3 origin = Pawn.DrawPos;
            Pawn.pather.StopDead();
            Pawn.Position = cell;
            Pawn.Notify_Teleported(false, true);
            arrayBlinkReadyTick = Find.TickManager.TicksGame + RobeCooldown(1200);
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
            if(thunderSpearChargeEndTick>0 || HolyLight.Now<arrayStormReadyTick || Energy+.001f<SpearCost)return;
            var map=Pawn.Map;
            Find.Targeter.BeginTargeting(new TargetingParameters{canTargetLocations=true,canTargetPawns=true},
                target=>{if(Pawn.Map==map)TryStartArrayStormBarrage(target.Cell);});
        }

        private void TryStartArrayStormBarrage(IntVec3 cell)
        {
            if(!CanCastElement || !HasSkill(YunjianziSkills.ArrayStorm) || !HasSkill(YunjianziSkills.ArrayCore) ||
                thunderSpearChargeEndTick>0 || HolyLight.Now<arrayStormReadyTick)return;
            if(!InDomainRange(cell))
            {
                Messages.Message("目标地点必须位于霄雷领域范围内。",Pawn,MessageTypeDefOf.RejectInput,false);
                return;
            }
            if(!CastWithRobe(SpearCost))return;
            if(!DomainActive)OpenThunderDomain();
            thunderSpearChargeTarget=cell;
            thunderSpearChargeEndTick=HolyLight.Now+120;
            arrayStormTarget=IntVec3.Invalid;
            arrayStormEndTick=0;
            arrayStormReadyTick=HolyLight.Now+RobeCooldown(600);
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
                if (Realm == 4) swordThunderReady = Math.Max(swordThunderReady, HolyLight.Now + 30);
                thunderSpearChargeEndTick = 0;
                thunderSpearChargeTarget = IntVec3.Invalid;
                return;
            }
            if (arrayStormEndTick <= Find.TickManager.TicksGame || !arrayStormTarget.IsValid ||
                Pawn == null || Pawn.Map == null || !Pawn.Spawned) return;
            if (Find.TickManager.TicksGame < arrayStormNextStrikeTick) return;
            if (!HasSkill(YunjianziSkills.ArrayCore))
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
            float damage = YunjianziStrength.Damage(Realm == 4 ? 15f : (Realm >= 5 ? 68f : 54f) * 1.15f);
            YunjianziCombatEffects.ShowLightningAt(strikeCell, Pawn.Map, Pawn, 5f,
                Mathf.Clamp(.895f + Realm * .09f, .8f, 1.5f), damage, .25f + Realm * .18f,
                Mathf.Max(YunjianziLightningDamage.MinimumRadius, (Realm >= 5 ? 1.5f : 1.2f) * Mathf.Sqrt(1.15f)));
            arrayStormNextStrikeTick += 60;
        }

        internal void NotifyThunderSpearImpact(IntVec3 cell, bool arrivedFromLeft)
        {
            if (Pawn == null || Pawn.Map == null || !cell.InBounds(Pawn.Map)) return;
            arrayStormTarget = cell;
            arrayStormNextStrikeTick = Find.TickManager.TicksGame + (Realm == 4 ? 60 : 0);
            arrayStormEndTick = Find.TickManager.TicksGame + 1200;
            ThingYunjianziThunderSpearAnchor anchor =
                (ThingYunjianziThunderSpearAnchor)ThingMaker.MakeThing(YJZDefOf.YJZ_Effect_ThunderSpearAnchor);
            GenSpawn.Spawn(anchor, cell, Pawn.Map);
            // A spear arriving from the left keeps its tail to the upper-left,
            // while its spearhead is buried toward the lower-right.
            anchor.Initialize(arrivedFromLeft, 1200, Realm);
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
                if (destination == enemy.Position || PairedMelee.Active(enemy)) continue;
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
