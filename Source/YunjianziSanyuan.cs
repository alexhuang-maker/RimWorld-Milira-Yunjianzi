using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed class CompProperties_Sanyuan : CompProperties
    {
        public CompProperties_Sanyuan() { compClass = typeof(CompSanyuan); }
    }

    public sealed partial class CompYunjianziCultivation
    {
        internal CompSanyuan Sanyuan => Pawn?.apparel?.WornApparel
            .Select(a => a.TryGetComp<CompSanyuan>()).FirstOrDefault(c => c != null);
    }

    public sealed partial class CompYunjianziShenji
    {
        internal int sanyuanCombatTick = -99999;
    }

    internal static class SanyuanRules
    {
        internal const float Capacity = 100f;
        internal const int SweepTicks = 48;
        internal const int SweepCount = 3;
        internal const float SweepPower = 55f;
        internal const float FinisherPower = 2f * SweepPower;
        internal const float FinisherPenetration = 1.5f;
        internal const float ExtraSweepDegrees = 20f;
        internal static float Charge(float current, bool combined) => Mathf.Min(Capacity, current + (combined ? 10f : 4f));
        internal static float Feedback(float damage, bool combined) => Mathf.Min(20f, damage * .2f) + (combined ? 10f : 0f);
        internal static Vector3 Closest(Vector3 point, Vector3 start, Vector3 end)
        {
            Vector3 direction = end - start; direction.y = 0;
            float t = direction.sqrMagnitude < .001f ? 0 : Mathf.Clamp01(Vector3.Dot(point - start, direction) / direction.sqrMagnitude);
            return start + direction * t;
        }
        internal static Vector3 ClipPath(Vector3 start, Vector3 end, Func<Vector3, bool> traversable)
        {
            Vector3 safe = start;
            int steps = Mathf.CeilToInt((end - start).magnitude * 3f);
            for (int i = 1; i <= steps; i++)
            {
                Vector3 candidate = Vector3.Lerp(start, end, i / (float)steps);
                if (!traversable(candidate)) break;
                safe = candidate;
            }
            return safe;
        }
    }

    // The inventory object owns charge and volley state; unequipping stops all effects.
    public sealed class CompSanyuan : ThingComp
    {
        private float charge;
        private int coverUntil;
        internal int CoverTicks => Mathf.Max(0,coverUntil-GenTicks.TicksGame);
        private bool automaticVolley = true;
        private int volleyAge = -1;
        private Vector3 origin, endpoint;
        private Map volleyMap;
        private List<Pawn> swept = new List<Pawn>();
        private List<Pawn> marked = new List<Pawn>();
        private List<int> markExpiry = new List<int>();
        private readonly Dictionary<int, int> shotTicks = new Dictionary<int, int>();
        private readonly Dictionary<int, int> lastShooter = new Dictionary<int, int>();
        private readonly Dictionary<int, int> targetTicks = new Dictionary<int, int>();
        private readonly Dictionary<int, int> resonanceTicks = new Dictionary<int, int>();
        private readonly List<Tuple<Vector3, Vector3, int>> links = new List<Tuple<Vector3, Vector3, int>>();
        private readonly List<Vector3> beamTrail = new List<Vector3>(8);
        private Pawn Wearer => (parent as Apparel)?.Wearer;
        internal bool Active => Wearer?.Spawned == true && !Wearer.Dead && !Wearer.Downed &&
            Wearer.TryGetComp<CompYunjianziCultivation>()?.IsYunjianzi == true;
        private bool Enemy(Pawn pawn) => pawn != null && pawn.Spawned && !pawn.Dead && pawn.Map == Wearer?.Map && pawn.HostileTo(Wearer);

        internal void OnHit(Pawn shooter, Pawn target, float damage)
        {
            // Killing blows still contribute; the dead pawn may already be despawned.
            if (!Active || target == null || !target.HostileTo(Wearer) || shooter.Map != Wearer.Map || damage <= 0) return;
            int now = Find.TickManager.TicksGame;
            // Every real hit refreshes the same window, including the last shot of a burst.
            if (shooter.Faction == Wearer.Faction && shooter.TryGetComp<CompYunjianziShenji>()?.IsBoundTo(Wearer) == true)
                coverUntil = now + 180;
            // One credit per machine per half-second, irrespective of pellets/AoE.
            if (!shotTicks.TryGetValue(shooter.thingIDNumber, out int last) || now - last >= 30)
            {
                bool combined = lastShooter.TryGetValue(target.thingIDNumber, out int other) && other != shooter.thingIDNumber &&
                    targetTicks.TryGetValue(target.thingIDNumber, out int hit) && now - hit <= 120 &&
                    (!resonanceTicks.TryGetValue(target.thingIDNumber, out int proc) || now - proc >= 60);
                shotTicks[shooter.thingIDNumber] = now;
                lastShooter[target.thingIDNumber] = shooter.thingIDNumber;
                targetTicks[target.thingIDNumber] = now;
                if (combined) resonanceTicks[target.thingIDNumber] = now;
                charge = Mathf.Min(SanyuanRules.Capacity,charge+SanyuanRules.Charge(0,combined)*(1+.03f*Wearer.TryGetComp<CompYunjianziCultivation>().ThreadPower(Stitch.Link)));
                var cultivation = Wearer.TryGetComp<CompYunjianziCultivation>();
                cultivation.Shield += SanyuanRules.Feedback(damage, combined);
            }
            int index = marked.IndexOf(target);
            if (index < 0 || markExpiry[index] <= now) return;
            // Snapshot before nested damage; share never recursively invokes this method.
            foreach (Pawn neighbor in marked.Where((p, i) => p != target && markExpiry[i] > now && Enemy(p) &&
                p.Position.DistanceTo(target.Position) <= 6f && GenSight.LineOfSight(target.Position, p.Position, Wearer.Map)).ToArray())
            {
                if (links.Count >= 24) links.RemoveAt(0);
                links.Add(Tuple.Create(target.DrawPos, neighbor.DrawPos, now + 12));
                Deal(neighbor, damage * .25f);
            }
        }

        internal void TickWorn()
        {
            if (!Active) { volleyAge = -1; swept.Clear(); beamTrail.Clear(); return; }
            int now = Find.TickManager.TicksGame;
            links.RemoveAll(link => link.Item3 <= now);
            if (volleyAge >= 0)
            {
                if (volleyMap != Wearer.Map || Wearer.Position.DistanceTo(origin.ToIntVec3()) > 6f)
                { volleyAge = -1; swept.Clear(); beamTrail.Clear(); }
                else TickVolley();
            }
            if (automaticVolley && volleyAge < 0 && charge >= SanyuanRules.Capacity && now % 15 == 0 &&
                Wearer.CurJobDef!=HolyDefs.YJZ_HolyPrayer) TryStartVolley();
            if (now % 60 != 0) return;
            for (int i = marked.Count - 1; i >= 0; i--)
                if (markExpiry[i] <= now || !Enemy(marked[i])) { marked.RemoveAt(i); markExpiry.RemoveAt(i); }
            foreach (var dict in new[] { shotTicks, targetTicks, resonanceTicks })
                foreach (int key in dict.Where(p => now - p.Value > 600).Select(p => p.Key).ToArray()) dict.Remove(key);
            foreach (int key in lastShooter.Keys.Where(k => !targetTicks.ContainsKey(k)).ToArray()) lastShooter.Remove(key);
            RepairAllies(now);
        }

        private void RepairAllies(int now)
        {
            var cultivation = Wearer.TryGetComp<CompYunjianziCultivation>();
            foreach (Pawn ally in Wearer.Map.mapPawns.AllPawnsSpawned)
            {
                var shenji = ally.TryGetComp<CompYunjianziShenji>();
                if (shenji?.Owner != Wearer || ally.Dead || now - shenji.sanyuanCombatTick < 600 || ally.mindState?.enemyTarget != null) continue;
                var wound = ally.health.hediffSet.hediffs.OfType<Hediff_Injury>().FirstOrDefault(h => !h.IsPermanent() && h.Severity > 0);
                if (wound != null && cultivation.TrySpend(2f))
                {
                    float amount=Mathf.Min(3f+.5f*cultivation.ThreadPower(Stitch.Workshop), wound.Severity);
                    wound.Heal(amount);
                    if(amount>3f)cultivation.TraceWeave(ally,Stitch.Workshop);
                }
            }
        }

        private void TryStartVolley()
        {
            Pawn[] targets = Wearer.Map.mapPawns.AllPawnsSpawned.Where(p => Enemy(p) && !p.Downed &&
                p.Position.DistanceTo(Wearer.Position) <= 28f && GenSight.LineOfSight(Wearer.Position, p.Position, Wearer.Map)).ToArray();
            if (targets.Length == 0) return; // Retain full charge until a valid enemy exists.
            Pawn target = targets.OrderByDescending(p => targets.Count(q => q.Position.DistanceTo(p.Position) <= 5f))
                .ThenBy(p => p.Position.DistanceTo(Wearer.Position)).First();
            FireAtCell(target.Position);
        }

        internal void FireAtCell(IntVec3 cell)
        {
            if (!Active || !Wearer.Awake() || Wearer.stances.stunner.Stunned || volleyAge >= 0 ||
                charge < SanyuanRules.Capacity || !cell.InBounds(Wearer.Map) || cell.Fogged(Wearer.Map) ||
                !cell.InHorDistOf(Wearer.Position, 28) || !GenSight.LineOfSight(Wearer.Position, cell, Wearer.Map)) return;
            origin = Wearer.Position.ToVector3Shifted();
            Vector3 direction = cell.ToVector3Shifted() - origin; direction.y = 0;
            if (direction.sqrMagnitude < .1f) return;
            endpoint = origin + direction.normalized * Mathf.Min(30f, direction.magnitude + 6f);
            volleyMap = Wearer.Map; volleyAge = 0; charge = 0; swept.Clear(); beamTrail.Clear();
        }

        private Vector3 BeamEnd(int pass, float progress)
        {
            Vector3 direction = endpoint - origin; direction.y = 0;
            Vector3 side = new Vector3(-direction.z, 0, direction.x).normalized;
            progress = Mathf.Clamp01(progress);
            // The third ray's leading edge advances from the caster to the far
            // end. Damage, displacement and rendering all use this moving tip.
            if (pass == 2) return Vector3.Lerp(origin, endpoint, progress);
            // Rotate the old ray without extending its reach. The first hit
            // and visible frame are at 1/SweepTicks, then both return to aim.
            float sign = pass == 0 ? 1f : -1f;
            Vector3 ray = direction + side * (sign * 7f * (1f - progress));
            float remaining = Mathf.Clamp01((1f - progress) * SanyuanRules.SweepTicks / (SanyuanRules.SweepTicks - 1f));
            float angle = sign * SanyuanRules.ExtraSweepDegrees * Mathf.Deg2Rad * remaining;
            return origin + ray * Mathf.Cos(angle) + new Vector3(-ray.z, 0f, ray.x) * Mathf.Sin(angle);
        }

        private Vector3 Clip(Vector3 start, Vector3 end)
        {
            return SanyuanRules.ClipPath(start, end, candidate =>
            {
                IntVec3 cell = candidate.ToIntVec3();
                return cell.InBounds(Wearer.Map) && cell.Standable(Wearer.Map);
            });
        }

        private void TickVolley()
        {
            int pass = volleyAge / SanyuanRules.SweepTicks;
            int localAge = volleyAge % SanyuanRules.SweepTicks;
            if (localAge == 0)
            {
                swept.Clear();beamTrail.Clear();
                volleyMap.GetComponent<ElementMotion>().Play(SpellShape.Orrery,origin,2.3f+pass*.55f,2.3f+pass*.55f,
                    SanyuanRules.SweepTicks,(endpoint-origin).AngleFlat()+pass*120f);
            }
            // Only the two lateral sweeps leave a fan. The final ray extends
            // lengthwise and its previous tips can lie behind the emitter.
            if (pass < 2)
            {
                if (beamTrail.Count >= 8) beamTrail.RemoveAt(0);
                beamTrail.Add(Clip(origin, BeamEnd(pass, localAge / (float)SanyuanRules.SweepTicks)));
            }
            if (localAge % 3 == 0 || localAge == SanyuanRules.SweepTicks - 1)
            {
                float progress = (localAge + 1f) / SanyuanRules.SweepTicks;
                Vector3 end = Clip(origin, BeamEnd(pass, progress));
                bool finisher = pass == SanyuanRules.SweepCount - 1;
                float power = finisher ? SanyuanRules.FinisherPower : SanyuanRules.SweepPower;
                float damage = YunjianziStrength.Damage(power) * (1f + .04f * Wearer.TryGetComp<CompYunjianziCultivation>().ThreadPower(Stitch.Beam));
                foreach (Pawn target in Wearer.Map.mapPawns.AllPawnsSpawned.Where(Enemy).ToArray())
                {
                    Vector3 point = target.Position.ToVector3Shifted();
                    Vector3 nearest = SanyuanRules.Closest(point, origin, end);
                    if ((point - nearest).sqrMagnitude > 1.25f * 1.25f || swept.Contains(target) ||
                        !GenSight.LineOfSight(origin.ToIntVec3(), target.Position, Wearer.Map)) continue;
                    swept.Add(target);
                    Deal(target,damage,finisher ? SanyuanRules.FinisherPenetration : 1f);
                    if (!Enemy(target)) continue;
                    int index = marked.IndexOf(target);
                    if (index < 0) { marked.Add(target); markExpiry.Add(Find.TickManager.TicksGame + 480); }
                    else markExpiry[index] = Find.TickManager.TicksGame + 480;
                }
                foreach (Pawn target in swept.Where(Enemy).OrderByDescending(p => p.Position.DistanceTo(origin.ToIntVec3())).ToArray())
                {
                    if (PairedMelee.Active(target)) continue;
                    Vector3 pushEnd = pass == 2 ? end : Clip(origin, endpoint);
                    Vector3 far = Clip(target.Position.ToVector3Shifted(), pushEnd);
                    Vector3 from = target.Position.ToVector3Shifted();
                    float distance = (far - from).magnitude;
                    if (distance < .5f) continue;
                    Vector3 next = from + (far - from).normalized * Mathf.Min(1.5f, distance);
                    IntVec3 destination = next.ToIntVec3();
                    if (!destination.InBounds(Wearer.Map) || !destination.Standable(Wearer.Map) || destination.GetFirstPawn(Wearer.Map) != null) continue;
                    target.pather?.StopDead(); target.Position = destination; target.Notify_Teleported(true, false);
                }
            }
            volleyAge++;
            if (volleyAge >= SanyuanRules.SweepTicks * SanyuanRules.SweepCount) { volleyAge = -1; swept.Clear(); beamTrail.Clear(); }
        }

        private void Deal(Pawn target, float amount, float penetration = 1f)
        {
            SanyuanDamage.InsideEffect++;
            try { target.TakeDamage(new DamageInfo(DamageDefOf.Burn, amount, penetration, -1f, Wearer)); }
            finally { SanyuanDamage.InsideEffect--; }
        }

        public override string CompInspectStringExtra() => $"秘仪充能：{charge:0} / 100";
        public override void Notify_Unequipped(Pawn pawn)
        {
            base.Notify_Unequipped(pawn);
            coverUntil = 0;
            volleyAge = -1; swept.Clear(); marked.Clear(); markExpiry.Clear(); links.Clear(); beamTrail.Clear();
        }
        public override IEnumerable<Gizmo> CompGetWornGizmosExtra()
        {
            var cmd = new Command_ElementCycle {
                defaultLabel = "三曜归墟",
                Status = (automaticVolley ? "自动 " : "") + $"{charge:0}%",
                defaultDesc = "左键指定二十八格内的可见地点，消耗全部充能。前两道星光自左右扫合，将敌人推向远端。第三道汇聚三曜之力，沿中线贯穿敌阵，破甲之力更强。右键切换满充自动出击。",
                icon = YunjianziAbilityTextures.ThreeStars, Toggle = () => automaticVolley = !automaticVolley,
                action = () => {
                    var map = Wearer.Map;
                    var target = TargetingParameters.ForCell();
                    target.validator = t => Active && Wearer.Map == map && t.Cell != Wearer.Position && t.Cell.InBounds(map) &&
                        !t.Cell.Fogged(map) && t.Cell.InHorDistOf(Wearer.Position, 28) && GenSight.LineOfSight(Wearer.Position, t.Cell, map);
                    Find.Targeter.BeginTargeting(target, t => { if (Wearer?.Map == map) FireAtCell(t.Cell); });
                }
            };
            if (!Active || !Wearer.Awake() || Wearer.stances.stunner.Stunned) cmd.Disable("需要清醒且能行动。");
            else if (volleyAge >= 0 || charge < SanyuanRules.Capacity) cmd.Disable("需要充能达到100。");
            yield return cmd;
            if (Active) yield return Wearer.GetComp<CompYunjianziCultivation>().RallyCommand(this);
        }

        public override void CompDrawWornExtras()
        {
            if (!Active) return;
            SanyuanAppearance.Draw(Wearer, charge, volleyAge);
            foreach (var link in links)
            {
                Vector3 a = link.Item1, b = link.Item2;
                a.y = b.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                SanyuanBeamVfx.Line(a, b, .075f, SanyuanBeamVfx.Jade, Mathf.Clamp01((link.Item3 - Find.TickManager.TicksGame) / 12f));
            }
            if (volleyAge >= 0 && volleyMap == Wearer.Map)
            {
                int pass = volleyAge / SanyuanRules.SweepTicks;
                int age = volleyAge % SanyuanRules.SweepTicks;
                var end = Clip(origin, BeamEnd(pass, age / (float)SanyuanRules.SweepTicks));
                SanyuanBeamVfx.Draw(Wearer, end, endpoint - origin, pass, age, beamTrail);
            }
        }

        public override void PostExposeData()
        {
            Scribe_Values.Look(ref automaticVolley, "sanyuanAutomaticVolley", true);
            Scribe_Values.Look(ref charge, "sanyuanCharge");
            Scribe_Values.Look(ref coverUntil, "sanyuanCoverUntil");
            Scribe_Values.Look(ref volleyAge, "sanyuanVolleyAge", -1);
            Scribe_Values.Look(ref origin, "sanyuanOrigin"); Scribe_Values.Look(ref endpoint, "sanyuanEndpoint");
            Scribe_References.Look(ref volleyMap, "sanyuanMap");
            Scribe_Collections.Look(ref swept, "sanyuanSwept", LookMode.Reference);
            Scribe_Collections.Look(ref marked, "sanyuanMarked", LookMode.Reference);
            Scribe_Collections.Look(ref markExpiry, "sanyuanMarkExpiry", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                swept = swept ?? new List<Pawn>(); marked = marked ?? new List<Pawn>(); markExpiry = markExpiry ?? new List<int>();
                if (marked.Count != markExpiry.Count) { marked.Clear(); markExpiry.Clear(); }
                charge = Mathf.Clamp(charge, 0, 100);
                if (volleyAge >= 144 || volleyAge < -1) volleyAge = -1;
            }
        }
    }

    // The halo belongs to the head, between the wearer and the rear jade orbit.
    // Leave HAR's normal anchor intact in portraits and without the artifact.
    [HarmonyPatch]
    internal static class SanyuanRearHalo
    {
        private static System.Reflection.MethodBase TargetMethod() =>
            AccessTools.Method("AlienRace.AlienPawnRenderNodeWorker_BodyAddon:OffsetFor");

        private static void Postfix(PawnRenderNode node, PawnDrawParms parms, ref Vector3 __result)
        {
            if (parms.facing != Rot4.North || parms.Portrait ||
                node.GraphicFor(parms.pawn)?.path != "Yunjianzi/Pawn/Halo/YunjianziHalo") return;
            if (parms.pawn.TryGetComp<CompYunjianziCultivation>()?.Sanyuan?.Active == true)
                __result += new Vector3(-.16f, 0f, -.195f);
        }
    }

    [StaticConstructorOnStartup]
    internal static class SanyuanAppearance
    {
        internal const int RearJadeQueue = 3200;
        private static Material Spirit;
        private static Material RearSpirit;
        // Socket centres on Spirit.png in local plane coordinates. The ring, emitters
        // and moving glints share this transform, including the side-view offset.
        private static readonly Vector3[] sockets = {
            new Vector3(-.328f,0,-.166f), new Vector3(.305f,0,-.171f), new Vector3(0,0,.34f)
        };
        private static Matrix4x4 Ring(Pawn pawn)
        {
            var facing = pawn.Rotation;
            var center = pawn.DrawPos + pawn.Drawer.renderer.BaseHeadOffsetAt(facing);
            // The orbit sits behind the skull. Seen from the rear it must clear
            // both the back hair and the braid, including its lower arc.
            center.y = facing == Rot4.North ? AltitudeLayer.MoteOverhead.AltitudeFor() : pawn.DrawPos.y - .015f;
            if (facing == Rot4.East) center.x -= .215f;
            else if (facing == Rot4.West) center.x += .215f;
            return Matrix4x4.TRS(center, Quaternion.identity, new Vector3(facing.IsHorizontal ? .51f : 1.14f, 1f, 1.14f));
        }
        internal static Vector3 EmitterPosition(Pawn pawn, int pass) => Ring(pawn).MultiplyPoint3x4(sockets[pass]);

        internal static void Draw(Pawn pawn, float charge, int age)
        {
            if (Spirit == null)
            {
                Texture2D texture = ContentFinder<Texture2D>.Get("Yunjianzi/Apparel/SanyuanMiyi/Spirit", false);
                if (texture == null) return; // Art-selection builds have no final sprite yet.
                Spirit = MaterialPool.MatFrom(texture, ShaderDatabase.TransparentPostLight, Color.white);
                // Composite the jade over the additive head halo at their intersections.
                RearSpirit = MaterialPool.MatFrom(texture, ShaderDatabase.TransparentPostLight, Color.white, RearJadeQueue);
            }
            float time = (Find.TickManager.TicksGame % 3600 + pawn.thingIDNumber % 60) * (Mathf.PI * 2f / 3600f);
            float power = age >= 0 ? 1f : Mathf.Clamp01(charge / SanyuanRules.Capacity);
            var matrix = Ring(pawn);
            bool rear = pawn.Rotation == Rot4.North;
            Graphics.DrawMesh(MeshPool.plane10, matrix, rear ? RearSpirit : Spirit, 0);
            int active = age < 0 ? -1 : age / SanyuanRules.SweepTicks;
            for (int i=0; i<3; i++)
            {
                float phase = i * (Mathf.PI * 2f / 3f);
                float fill = active < 0 ? Mathf.Clamp01(power*3f-i) : i == active ? 1f : .12f;
                float pulse = .5f + .5f*Mathf.Sin(time*21f + phase);
                SanyuanBeamVfx.Starlight(matrix.MultiplyPoint3x4(sockets[i]),
                    .10f + fill*(.26f + .045f*pulse), i*120f+12f*pulse, .32f+fill*.65f, rear);
                // Three travelling pinpoints trace the outer orbit, clear of the face.
                float a = time*8f + phase;
                var orbit = matrix * Matrix4x4.Rotate(Quaternion.AngleAxis(-a*Mathf.Rad2Deg,Vector3.up));
                SanyuanBeamVfx.OrbitTrail(orbit, (.72f+.24f*power)*(.88f+.12f*pulse));
                SanyuanBeamVfx.Starlight(orbit.MultiplyPoint3x4(new Vector3(SanyuanBeamVfx.OrbitRadius,0,0)),
                    .14f + .09f*power, a*Mathf.Rad2Deg, (.72f+.24f*power)*(.78f+.22f*pulse), rear);
            }
        }
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.TakeDamage))]
    internal static class SanyuanDamage
    {
        internal static int InsideEffect;
        private static void Prefix(Thing __instance, ref DamageInfo dinfo, out bool __state)
        {
            __state=false;
            int now = Find.TickManager?.TicksGame ?? 0;
            var victim = (__instance as Pawn)?.TryGetComp<CompYunjianziShenji>();
            if (victim != null && dinfo.Def.harmsHealth) victim.sanyuanCombatTick = now;
            if (InsideEffect > 0 || !dinfo.Def.harmsHealth) return;
            if (dinfo.Instigator is not Pawn shooter) return;
            var shenji = shooter.TryGetComp<CompYunjianziShenji>();
            if (shooter.Faction == Faction.OfPlayer && YunjianziStrength.IsUnitAttack(shooter, shenji, dinfo))
                dinfo.SetAmount(YunjianziStrength.Damage(dinfo.Amount));
            if (shenji == null) return;
            shenji.sanyuanCombatTick = now;
            var master=shenji.Cultivation;
            if(master!=null && __instance.HostileTo(shenji.Owner))
                dinfo.SetAmount(dinfo.Amount*(master.Sanyuan?.Active==true?1.3f:1f)*master.WeaveFire(shenji.Pawn,__instance,dinfo,out __state));
        }
        private static void Postfix(Thing __instance, DamageInfo dinfo, DamageWorker.DamageResult __result, bool __state)
        {
            if (InsideEffect > 0 || __result == null || __result.totalDamageDealt <= 0 || !dinfo.Def.harmsHealth) return;
            Pawn attacker = dinfo.Instigator as Pawn;
            var mech=attacker?.TryGetComp<CompYunjianziShenji>();
            if (mech!=null && __instance is Pawn foe) mech.MirrorOrdinaryAttack(foe,dinfo);
            if(__state)mech?.Cultivation?.TraceWeave(__instance,Stitch.Salvo);
            if(mech?.Owner!=null && __instance.HostileTo(mech.Owner))
            {
                mech.Cultivation?.ConfirmVolley(attacker,__instance);
                mech.WeaveHit(__result.totalDamageDealt);
            }
            mech?.Cultivation?.Sanyuan?.OnHit(attacker, __instance as Pawn, __result.totalDamageDealt);
        }
    }
}
