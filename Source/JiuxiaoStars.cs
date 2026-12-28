using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Ricochets retain the primary weapon def, but are not primary shots.
    public sealed class Projectile_JiuxiaoBranch : AncotLibrary.Beam
    {
        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            var unit = (launcher as Pawn)?.TryGetComp<CompYunjianziShenji>();
            if (unit != null) unit.resolvingBranch = true;
            try { base.Impact(hitThing, blockedByShield); }
            finally { if (unit != null) unit.resolvingBranch = false; }
        }
    }

    internal sealed class StarFormation : IExposable
    {
        internal int remaining = 480, target, hits, nextSeal, nextReturn;
        internal Dictionary<int,int> marks = new();
        internal void LeaveMap()
        {
            target = hits = 0;
            marks.Clear();
        }
        public void ExposeData()
        {
            Scribe_Values.Look(ref remaining, "remaining", 480);
            Scribe_Values.Look(ref target, "target");
            Scribe_Values.Look(ref hits, "hits");
            Scribe_Values.Look(ref nextSeal, "nextSeal");
            Scribe_Values.Look(ref nextReturn, "nextReturn");
            Scribe_Collections.Look(ref marks, "marks", LookMode.Value, LookMode.Value);
        }
    }

    public sealed partial class CompYunjianziShenji
    {
        internal bool resolvingBranch;
        private StarFormation Battery => stars ??= new StarFormation();

        internal void Mark(Pawn enemy, int now)
        {
            if (!HostileUnit(enemy) || ActiveChip?.defName != StarChip || now < Battery.nextSeal) return;
            var marks = stars.marks;
            marks.RemoveAll(pair => pair.Value <= now);
            int id = enemy.thingIDNumber;
            if (marks.Count >= 3 && !marks.ContainsKey(id)) return;
            marks[id] = now + 360;
            stars.nextSeal = now + 240;
            TimedStatus(enemy, YJZDefOf.YJZ_Hediff_JiuxiaoStarSeal, 360);
            Field.Emit(SkyFx.Mark, enemy.DrawPos, enemy.DrawPos, 36, carrier: enemy);
        }

        internal void OnMarkedDeath(int id, int now)
        {
            if (stars == null || !stars.marks.Remove(id, out var until) || until <= now ||
                now < stars.nextReturn || ActiveChip?.defName != StarChip) return;
            stars.nextReturn = now + 360;
            stars.remaining -= Mathf.RoundToInt(stars.remaining * .35f);
            Trace(SkyFx.Return, Pawn.DrawPos, Pawn.DrawPos, 20);
        }

        private bool StarTarget(Pawn target, float range) => HostileUnit(target) &&
            Pawn.Position.InHorDistOf(target.Position, range) && !target.Position.Fogged(Pawn.Map) &&
            target.Position.GetRoof(Pawn.Map)?.isThickRoof != true;

        private void TickStars(int now)
        {
            if (Pawn.equipment?.Primary?.def.IsRangedWeapon != true || !Fighting(now) || !ReadyForChip) return;
            bool justCharged = Battery.remaining > 0;
            if (justCharged && --stars.remaining > 0) return;
            float range = Mathf.Max(SenseRange, Pawn.equipment.PrimaryEq.PrimaryVerb.verbProps.range);
            var main = Focus(Pawn);
            if (!StarTarget(main, range))
            {
                if (!justCharged && !Pawn.IsHashIntervalTick(10)) return;
                main = Enemies(Pawn.Position, range).FirstOrDefault(p => StarTarget(p, range));
            }
            if (main == null) return;

            // The additional barrels use neither the primary verb nor its stance.
            var group = Enemies(main.Position, 5f).Where(p => p != main && StarTarget(p, range + 5)).ToList();
            group.Insert(0, main);
            var pos = Pawn.DrawPos;
            var right = Vector3.Cross(Vector3.up, (main.DrawPos-pos).Yto0().normalized);
            Trace(SkyFx.Volley, pos, main.DrawPos, 30);
            int salvo = 0;
            stars.remaining = 480;
            for (int i = 0; i < 5; i++)
            {
                var foe = group[i % group.Count];
                var shot = (Projectile_JiuxiaoStarfall)GenSpawn.Spawn(YJZDefOf.YJZ_Projectile_JiuxiaoStarfall, Pawn.Position, Pawn.Map);
                if (i == 0) salvo = shot.thingIDNumber;
                shot.salvo = salvo;
                shot.lane = i - 2;
                shot.Launch(Pawn, pos + right * (.18f * shot.lane), foe.Position, foe,
                    ProjectileHitFlags.None, preventFriendlyFire: true);
            }
        }
    }

    // Saved on the map, independent of the shooter and of any subsequent
    // salvo already in flight. A new salvo never inherits penetration.
    internal sealed class StarVolley : IExposable
    {
        internal int id, expires;
        internal Dictionary<int,int> impacts = new();
        public void ExposeData()
        {
            Scribe_Values.Look(ref id, "id");
            Scribe_Values.Look(ref expires, "expires");
            Scribe_Collections.Look(ref impacts, "impacts", LookMode.Value, LookMode.Value);
        }
    }

    public sealed partial class JiuxiaoField
    {
        private List<StarVolley> volleys = new();
        private Dictionary<int,int> disruption = new();

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref volleys, "yjzStarVolleys", LookMode.Deep);
            Scribe_Collections.Look(ref disruption, "yjzDisruptUntil", LookMode.Value, LookMode.Value);
            volleys ??= new();
            disruption ??= new();
        }

        private void CleanChipState(int now)
        {
            if (now % 120 != 0) return;
            if (volleys.Count > 0) volleys.RemoveAll(v => now >= v.expires);
            if (disruption.Count > 0) disruption.RemoveAll(pair => now >= pair.Value);
        }

        internal int RecordImpact(int salvo, int victim)
        {
            var wave = volleys.FirstOrDefault(v => v.id == salvo);
            if (wave == null)
            {
                wave = new StarVolley { id = salvo, expires = GenTicks.TicksGame + 600 };
                volleys.Add(wave);
            }
            wave.impacts.TryGetValue(victim, out int prior);
            wave.impacts[victim] = prior + 1;
            return Mathf.Min(3, prior);
        }
    }

    public sealed class Projectile_JiuxiaoStarfall : Projectile
    {
        internal int salvo, lane;
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref salvo, "salvo");
            Scribe_Values.Look(ref lane, "lane");
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (Map == Find.CurrentMap && JiuxiaoArt.Visible(Map, drawLoc, 8))
                JiuxiaoArt.Meteor(origin, destination, lane, def.projectile.arcHeightFactor, DistanceCoveredFractionArc);
        }

        // The vanilla overhead impact collapses thin roofs before Impact().
        // Resolve the burst here so even a friendly roof remains untouched.
        protected override void ImpactSomething()
        {
            var map = Map;
            var center = Position;
            var caster = launcher as Pawn;
            var props = def.projectile;
            if (caster != null && center.GetRoof(map)?.isThickRoof != true)
            {
                var field = map.GetComponent<JiuxiaoField>();
                var source = caster.TryGetComp<CompYunjianziShenji>();
                var point = center.ToVector3Shifted();
                field.Emit(SkyFx.Impact, point, point, 24);
                foreach (var victim in GenRadial.RadialDistinctThingsAround(center, map, props.explosionRadius, true)
                    .OfType<Pawn>().OrderBy(p => p.thingIDNumber).ToArray())
                {
                    if (victim == caster || !victim.Spawned || victim.Dead || !victim.HostileTo(caster) ||
                        victim.Position.GetRoof(map)?.isThickRoof == true) continue;
                    float ap = ArmorPenetration + .15f * field.RecordImpact(salvo, victim.thingIDNumber);
                    JiuxiaoImpact.Apply(victim, new DamageInfo(DamageDef, DamageAmount, ap, -1, caster));
                    if (caster.Map == map && !caster.Dead) source?.Mark(victim, GenTicks.TicksGame);
                }
            }
            base.Impact(null);
        }
    }

    public sealed class HediffCompProperties_StarReturn : HediffCompProperties
    {
        public HediffCompProperties_StarReturn() => compClass = typeof(HediffComp_StarReturn);
    }

    public sealed class HediffComp_StarReturn : HediffComp
    {
        public override void Notify_PawnDied(DamageInfo? dinfo, Hediff culprit = null)
        {
            base.Notify_PawnDied(dinfo, culprit);
            // Pawn.Kill has already despawned the victim. Match the saved ID
            // and the caster-specific expiry, never the faction of the killer.
            foreach (var map in Find.Maps)
                foreach (var unit in map.GetComponent<JiuxiaoField>().units)
                    unit.OnMarkedDeath(Pawn.thingIDNumber, GenTicks.TicksGame);
        }
    }

    [HarmonyPatch(typeof(CoverUtility), nameof(CoverUtility.CalculateOverallBlockChance))]
    internal static class StarSealCover
    {
        private static void Postfix(LocalTargetInfo target, ref float __result)
        {
            if (__result > 0f && target.Thing is Pawn pawn &&
                pawn.health.hediffSet.HasHediff(YJZDefOf.YJZ_Hediff_JiuxiaoStarSeal)) __result = 0f;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PreApplyDamage))]
    internal static class StarSealDamage
    {
        private static void Prefix(Pawn __instance, ref DamageInfo dinfo)
        {
            if (dinfo.Def?.harmsHealth == true && (dinfo.Def.isRanged || dinfo.Weapon?.IsRangedWeapon == true) &&
                dinfo.Tool == null && dinfo.WeaponBodyPartGroup == null && dinfo.WeaponLinkedHediff == null &&
                __instance.health.hediffSet.HasHediff(YJZDefOf.YJZ_Hediff_JiuxiaoStarSeal))
                dinfo.SetAmount(dinfo.Amount * 1.25f);
        }
    }
}
