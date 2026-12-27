using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    [DefOf]
    public static class SuimingDefs
    {
        public static DamageDef YJZ_SuimingSpell;
        public static ThingDef YJZ_SuimingFlame, YJZ_SuimingBolt;
        public static PawnKindDef YJZ_SuimingEcho;
        public static FleckDef YJZ_Fleck_SuimingCinder;
    }

    internal static class SuimingFire
    {
        internal const float SpellShare = .8f;
        internal static int BoltDamage(int realm,bool meteor) => realm == 4 ? (meteor ? 15 : 52) : (meteor ? 18 : 12) + 6 * realm;
        internal static float MeteorRadius(int realm) => realm == 4 ? 1.45f : 2.9f;
        internal static bool IsFire(DamageDef def) => def != null && (def == SuimingDefs.YJZ_SuimingSpell ||
            def == DamageDefOf.Flame || def == DamageDefOf.Burn ||
            (def.armorCategory == DamageDefOf.Flame.armorCategory && def.hediff == DamageDefOf.Burn.hediff));

        internal static void Hit(Thing target, Pawn caster, float total)
        {
            if (target == null || !target.Spawned || target.Destroyed) return;
            // Scale once before splitting the hit into spell and flame damage.
            total = YunjianziStrength.Damage(total);
            var arcane = new DamageInfo(SuimingDefs.YJZ_SuimingSpell, total * SpellShare, 0, -1, caster);
            target.TakeDamage(arcane);
            if (target.Spawned && !target.Destroyed && !(target is Pawn p && p.Dead))
                target.TakeDamage(new DamageInfo(DamageDefOf.Flame, total * (1f - SpellShare), 0, -1, caster));
        }

        internal static void Area(Map map, IntVec3 cell, Pawn caster, float radius, float damage)
        {
            foreach (var t in GenRadial.RadialDistinctThingsAround(cell, map, radius, true)
                .Where(t => (t is Pawn || t is Building_Turret) && t.HostileTo(caster)).ToList())
                Hit(t, caster, damage);
        }

        internal static SuimingFlame Kindle(Map map, IntVec3 cell, Pawn caster, bool fromGourd = false)
        {
            if (!cell.InBounds(map) || cell.GetTerrain(map).extinguishesFire) return null;
            var flame = cell.GetThingList(map).OfType<SuimingFlame>().FirstOrDefault(f => f.Source == caster);
            if (flame == null)
            {
                flame = (SuimingFlame)ThingMaker.MakeThing(SuimingDefs.YJZ_SuimingFlame);
                flame.Source = caster;
                flame.fireSize = .55f;
                GenSpawn.Spawn(flame, cell, map);
            }
            flame.Refresh(fromGourd);
            return flame;
        }

        internal static bool Enemy(Pawn p, Pawn source) => p != null && p.Spawned && !p.Dead &&
            !p.Downed && p.Map == source.Map && !p.Position.Fogged(p.Map) && p.HostileTo(source);
    }

    // A real Fire accepts vanilla extinguishing damage. Its lifetime and its two damage
    // channels belong to the spell, even on stone where an ordinary fire needs fuel.
    public sealed class SuimingFlame : Fire
    {
        internal Pawn Source;
        private int end;
        private bool returnLight;
        internal bool fromMeteor;
        internal int meteorTick=-1;
        internal void Refresh(bool fromGourd)
        {
            end = Find.TickManager.TicksGame + 600;
            returnLight |= fromGourd;
        }
        public override int UpdateRateTicks => 1;
        protected override void TickInterval(int delta)
        {
            if (!Spawned) return;
            if (Source == null || Source.Destroyed ||
                (!Position.Roofed(Map) && Map.weatherManager.RainRate > .1f && this.IsHashIntervalTick(90)))
            { Destroy(); return; }
            // Only the natural end of the last refresh should flare up.
            // Extinguishers and other removals go through Destroy directly.
            if (HolyLight.Now >= end)
            {
                Map.GetComponent<SuimingEffects>().Finish(Position.ToVector3Shifted(),
                    fromMeteor ? FireFinish.Meteor : FireFinish.Coal);
                Destroy();
                return;
            }
            if (this.IsHashIntervalTick(60))
            {
                GenTemperature.PushHeat(Position, Map, 12f);
                SuimingFire.Area(Map, Position, Source, 1.45f, 12f);
            }
            if (this.IsHashIntervalTick(14))
                SuimingFX.Ember(Map, DrawPos, 21f * Mathf.Sin(Find.TickManager.TicksGame + thingIDNumber), .86f, .43f);
        }
        protected override void DrawAt(Vector3 loc, bool flip = false)
        {
            int left=end-HolyLight.Now;
            float gather=Mathf.Clamp01(1f-left/12f);
            ElementMotionArt.DrawLoop(SpellShape.Coals,loc,HolyLight.Now+thingIDNumber,1.7f-.42f*gather,0);
            if(gather>0f)FirePlume.Gather(loc,gather);
        }
        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            if (returnLight && Spawned && Source?.Spawned == true && Source.Map == Map && !Source.Dead)
            {
                returnLight = false;
                var c = Source.TryGetComp<CompYunjianziCultivation>();
                if (c != null) c.Shield += 25f;
                SuimingFX.Trail(Map, "Return", DrawPos, Source.DrawPos, .6f, 30);
            }
            base.Destroy(mode);
        }
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref Source, "suimingSource");
            Scribe_Values.Look(ref end, "suimingFlameEnd");
            Scribe_Values.Look(ref returnLight, "suimingReturn");
            Scribe_Values.Look(ref fromMeteor, "suimingMeteorFlame");
            Scribe_Values.Look(ref meteorTick, "yjzLastMeteor",-1);
        }
    }

    public sealed class SuimingBolt : Thing
    {
        private Pawn source, target;
        private int age, delay, duration, realm;
        private bool meteor;
        private Vector3 start, last;
        public override int UpdateRateTicks => 1;
        internal static void Launch(Pawn source, LocalTargetInfo aim, Vector3 start, bool meteor, int delay, int realm)
        {
            var bolt = (SuimingBolt)ThingMaker.MakeThing(SuimingDefs.YJZ_SuimingBolt);
            var target = aim.Pawn;
            bolt.source = source; bolt.target = target; bolt.start = start; bolt.last = target?.DrawPos ?? aim.Cell.ToVector3Shifted();
            bolt.meteor = meteor; bolt.delay = delay; bolt.realm = realm;
            bolt.duration = meteor ? 26 : Mathf.Clamp((int)(Vector3.Distance(start, bolt.last) * 1.5f), 10, 70);
            GenSpawn.Spawn(bolt, meteor ? aim.Cell : source.Position, source.Map);
        }
        private Vector3 Point => Vector3.Lerp(start, last, Mathf.Clamp01((age - delay) / (float)Math.Max(1,duration)));
        protected override void TickInterval(int delta)
        {
            if (source == null || source.Destroyed || !Spawned) { Destroy(); return; }
            age += delta;
            if (target?.Spawned == true && target.Map == Map) last = target.DrawPos;
            if (age < delay) return;
            if ((age - delay) % 4 == 0)
                SuimingFX.Ember(Map, Point, (start - last).AngleFlat(), .75f, meteor ? .62f : .36f);
            var cell = Point.ToIntVec3();
            if (cell.InBounds(Map)) Position = cell;
            if (age < delay + duration) return;
            var at = last.ToIntVec3();
            if (at.InBounds(Map))
            {
                if (meteor) SuimingFire.Area(Map, at, source, SuimingFire.MeteorRadius(realm), SuimingFire.BoltDamage(realm,true));
                else if (target?.Spawned == true && target.Map == Map) SuimingFire.Hit(target, source, SuimingFire.BoltDamage(realm,false));
                var flame=SuimingFire.Kindle(Map, at, source);
                if(meteor && flame!=null){flame.fromMeteor=true;flame.meteorTick=HolyLight.Now;}
                SuimingFX.Pulse(Map, "Splash", last, meteor ? 3f : 1.45f);
            }
            Destroy();
        }
        protected override void DrawAt(Vector3 loc, bool flip = false)
        {
            if(age>=delay)ElementMotionArt.DrawLoop(SpellShape.Comet,Point,age+thingIDNumber,
                meteor?2.15f:1.32f,(start-last).AngleFlat());
        }
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref source, "caster"); Scribe_References.Look(ref target, "target");
            Scribe_Values.Look(ref start, "origin"); Scribe_Values.Look(ref last, "end");
            Scribe_Values.Look(ref age, "age"); Scribe_Values.Look(ref delay, "delay");
            Scribe_Values.Look(ref duration, "duration", 20); Scribe_Values.Look(ref realm, "realm", 1);
            Scribe_Values.Look(ref meteor, "meteor");
        }
    }

    public sealed partial class CompYunjianziCultivation
    {
        private int orbitStars, nextStar, rainReady, echoReady, mantleLayers, mantleUntil, autoVolleyAfterRain;
        private bool fireCombat;
        private int nextEmberStyle;
        private static readonly string[] emberArt = { "LiveEmber", "EmberWillow", "EmberFork" };
        private int EmberStyle(int index) => (nextEmberStyle + index + emberArt.Length - orbitStars % emberArt.Length) % emberArt.Length;
        private IntVec3 mantleCell = IntVec3.Invalid;
        private readonly List<Pawn> fireTargets = new List<Pawn>();
        private List<Pawn> fireEchoes = new List<Pawn>();
        internal bool InFireCombat => fireCombat && Pawn.Spawned && !Pawn.Dead;
        private Vector3 StarPoint(int index)
        {
            float a = Find.TickManager.TicksGame * .038f + index * (Mathf.PI * 2f / Math.Max(1, orbitStars));
            return Pawn.DrawPos + new Vector3(Mathf.Cos(a) * 1.20f, 0, .12f + Mathf.Sin(a) * .72f);
        }
        private void TickSuiming()
        {
            if (!Pawn.Spawned || !HasSkill(YunjianziSkills.EmberBody)) return;
            int now = Find.TickManager.TicksGame;
            foreach (var item in Pawn.apparel.WornApparel) item.TryGetComp<CompFireGourd>()?.TickWorn();
            if (Pawn.IsHashIntervalTick(30))
            {
                fireTargets.Clear();
                fireTargets.AddRange(Pawn.Map.mapPawns.AllPawnsSpawned.Where(p => SuimingFire.Enemy(p, Pawn)));
                fireCombat = fireTargets.Count > 0 && (Pawn.Drafted || Pawn.mindState?.enemyTarget != null ||
                    fireTargets.Any(p => p.Position.DistanceToSquared(Pawn.Position) <= 900 || p.mindState?.enemyTarget == Pawn));
                if (!fireCombat)
                {
                    // The unfired stars disperse into the caster, without launching a volley.
                    for(int i=0;i<orbitStars;i++)
                        SuimingFX.Trail(Pawn.Map,emberArt[EmberStyle(i)],StarPoint(i),Pawn.DrawPos,.48f,14+2*i);
                    if(mantleLayers>0)
                        SuimingFX.Trail(Pawn.Map,"Mantle",Pawn.DrawPos,Pawn.DrawPos,1.3f+mantleLayers*.045f,15);
                    orbitStars = 0; mantleLayers = 0; mantleCell = IntVec3.Invalid;
                }
            }
            if (!fireCombat) return;
            if (orbitStars < Realm && now >= nextStar) {
                orbitStars++;
                nextEmberStyle = (nextEmberStyle + 1) % emberArt.Length;
                nextStar = now + ElementDelay(120);
            }
            if (autoFireVolley && (Realm != 4 || now >= autoVolleyAfterRain) &&
                orbitStars >= (Realm == 4 ? 2 : Realm) && CanCycleElement && Pawn.IsHashIntervalTick(30) &&
                HasSkill(YunjianziSkills.FireVolley) && Energy >= ElementCost(YunjianziSkills.FireVolley))
            {
                bool InReach(Pawn e) => SuimingFire.Enemy(e, Pawn) && e.Position.InHorDistOf(Pawn.Position, 30) &&
                    GenSight.LineOfSight(Pawn.Position, e.Position, Pawn.Map);
                var current = Pawn.mindState?.enemyTarget as Pawn;
                var target = InReach(current) ? current : fireTargets.Where(InReach)
                    .OrderBy(e => e.Position.DistanceToSquared(Pawn.Position)).FirstOrDefault();
                if (target != null)
                {
                    // At Golden Core split automatic salvos to avoid losing both stars to one dying foe.
                    Pawn second = Realm == 4 ? fireTargets.Where(e => e != target && InReach(e))
                        .OrderBy(e => e.Position.DistanceToSquared(Pawn.Position)).FirstOrDefault() : null;
                    LaunchVolley(target, second);
                }
            }
            if (orbitStars > 0 && (now + Pawn.thingIDNumber) % 9 == 0)
                SuimingFX.Ember(Pawn.Map, StarPoint(now / 9 % orbitStars), 14f, .45f, .24f);
            if (HasSkill(YunjianziSkills.ScarletMantle) && Pawn.Position != mantleCell)
            {
                if (mantleCell.IsValid && Pawn.Position.DistanceToSquared(mantleCell) <= 2)
                    mantleLayers = Math.Min(10, mantleLayers + 1);
                mantleCell = Pawn.Position;
            }
        }

        internal void DrawSuiming()
        {
            if (!Pawn.Spawned || !fireCombat || !HasSkill(YunjianziSkills.EmberBody)) return;
            for (int i = 0; i < orbitStars; i++)
            {
                Vector3 star = StarPoint(i);
                int style = EmberStyle(i);
                float flicker = Mathf.Sin(i + Find.TickManager.TicksGame * (.12f + .025f * style));
                float lean = (star.z - Pawn.DrawPos.z) * 21f;
                SuimingFX.Draw("Star", star, .83f + .05f * flicker, lean);
                float sway = style == 1 ? 16f * flicker : style == 2 ? -7f * flicker : 0f;
                SuimingFX.Draw(emberArt[style], star + new Vector3(0, 0, -.09f), .43f + .035f * flicker, lean + sway);
            }
            if (mantleLayers > 0)
                SuimingFX.Draw("Mantle", Pawn.DrawPos, 1.3f + mantleLayers * .045f, 0);
            else if (mantleUntil > HolyLight.Now)
                SuimingFX.Draw("Mantle", Pawn.DrawPos, 1.3f * Mathf.SmoothStep(0f,1f,(mantleUntil-HolyLight.Now)/14f), 0);
        }
        private bool AbsorbSuimingDamage(ref DamageInfo damage)
        {
            if (damage.Amount <= 0 || !damage.Def.harmsHealth) return false;
            if (SuimingFire.IsFire(damage.Def) && HasSkill(YunjianziSkills.FlameRenewal))
            {
                float heal = damage.Amount;
                foreach (var injury in Pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>()
                    .Where(h => !h.IsPermanent()).OrderByDescending(h => h.BleedRate).ToList())
                {
                    float part = Mathf.Min(heal, injury.Severity);
                    injury.Heal(part); heal -= part; if (heal <= 0) break;
                }
                Shield += damage.Amount;
                if (Pawn.Spawned) SuimingFX.Pulse(Pawn.Map, "Lotus", Pawn.DrawPos, 1.5f);
                return true;
            }
            if (mantleLayers > 0 && HasSkill(YunjianziSkills.ScarletMantle) && damage.Amount >= 20f)
            {
                damage.SetAmount(Mathf.Max(0, damage.Amount - mantleLayers * 5f));
                mantleLayers = 0; mantleUntil = Find.TickManager.TicksGame + 22;
                if (Pawn.Spawned) SuimingFX.Pulse(Pawn.Map, "Ward", Pawn.DrawPos, 2f);
                return damage.Amount <= 0;
            }
            return false;
        }

        private IEnumerable<Gizmo> SuimingCommands()
        {
            if (HasSkill(YunjianziSkills.FireVolley))
            {
                var cmd = CycleCommand("燧焰诀·飞焰", YunjianziSkills.FireVolley,
                    "指定敌人或地面，现有火星齐射。无环身火星时可临时引一星，两秒内无法再次引星。起手消耗4点灵力，每星另耗灵力上限的1%（向上取整，至少3点）。自动时优先瞄准当前交战目标，其次选择三十格内最近的可见敌人。金丹期蓄至两星即可自动齐射，分击至多两敌。星落如雨期间继续蓄星，末轮落地后再自动齐射，手动不受限。其余境界待蓄满后齐射。",
                    autoFireVolley, () => autoFireVolley = !autoFireVolley,
                    () => AimFire(aim => LaunchVolley(aim)));
                cmd.defaultDesc += $"\n环身火星 {orbitStars}/{Realm}。本次齐射 {Math.Max(1,orbitStars)} 星，每颗火星命中时造成伤害。";
                if (!CanCastElement) cmd.Disable("需要清醒且能行动。");
                else if (orbitStars == 0 && HolyLight.Now < nextStar) cmd.Disable("引星剩余 " + CombatSeconds(nextStar-HolyLight.Now));
                yield return cmd;
            }
            var gourd = Pawn.apparel?.WornApparel.Select(a => a.TryGetComp<CompFireGourd>()).FirstOrDefault(c => c != null);
            if (gourd != null)
            {
                var cmd = new Command_Action { defaultLabel = "葫芦倾火", defaultDesc = "栖霞葫芦·倾火\n一次巡飞三处倾火，各倾一秒，转场半秒。首处可指定，后两处优先选择先前火泊未覆盖的敌群，无敌可选时在附近铺火。火液由落点铺开，每片宽3格、长5格，前两片横铺，第三片纵铺。墙后和灭火地形除外。每处留地二十四秒。每片火泊每半秒灼烧敌人，造成伤害。到期时，火泊覆盖的每格都会喷出地火，对每个敌人造成一次伤害，随后火焰消散。多片重叠时分别结算，同一葫芦留下的火迹也可叠加。自动施放优先选择火泊能覆盖最多敌人的落点，仅有单个目标时追踪敌人。手动与自动共用十二秒冷却。",
                    icon = YunjianziAbilityTextures.GourdPour, action = () => AimFire(aim => { if (Pawn.apparel.WornApparel.Contains(gourd.parent)) gourd.BeginPour(aim); }) };
                if (!CanCastElement) cmd.Disable("需要清醒且能行动。");
                else if (HolyLight.Now < gourd.Ready) cmd.Disable(CooldownText(gourd.Ready));
                yield return cmd;
            }
            if (HasSkill(YunjianziSkills.MeteorRain))
            {
                var cmd=new Command_Action {defaultLabel="燧焰诀·星落如雨",icon=ElementSkillArt.For(YunjianziSkills.MeteorRain),
                    defaultDesc=$"三轮星火落向全图可见敌人。无敌时可点选地面引落星雨。冷却{ElementSeconds(1200)}。\n每轮三星，每星对落点周围{SuimingFire.MeteorRadius(Realm):0.##}格内的敌人造成伤害。",
                    action=CastMeteorRain};
                if(linkEcho && HasSkill(YunjianziSkills.FlameEcho))cmd.defaultDesc+="\n已开启落星化身，末轮落地后若附近仍有敌人，另按分焰化身的消耗结算一次。";
                DescribeCast(cmd,YunjianziSkills.MeteorRain);
                if(!CanCastElement)cmd.Disable("需要清醒且能行动。");
                else if (HolyLight.Now < rainReady) cmd.Disable(CooldownText(rainReady));
                yield return cmd;
            }
            if (HasSkill(YunjianziSkills.FlameEcho))
                yield return FollowCommand("分焰化身",YunjianziSkills.FlameEcho,
                    $"从火焰处唤出至多五具分身，持续30秒，冷却{ElementSeconds(1800)}。每具自带{ShieldMax*.5f:0.#}点独立剑罡（本体上限的50%）。修得「噬血奉主」后，化身及其剑影的直接剑伤可同时为自身与本体回罡。开启落星化身后，手动星雨的末轮落地时从本轮余焰旁起身。只尝试一次，十二格内无可见敌人时跳过。",
                    "落星化身",linkEcho,()=>{linkEcho=!linkEcho;if(!linkEcho)echoAfterRain=0;},()=>CastFireEchoes(),echoReady);
        }

        private bool ValidFireAim(LocalTargetInfo aim) =>
            Pawn.Spawned && aim.IsValid && aim.Cell.InBounds(Pawn.Map) && !aim.Cell.Fogged(Pawn.Map) &&
            (!aim.HasThing || SuimingFire.Enemy(aim.Pawn, Pawn));

        private void AimFire(Action<LocalTargetInfo> cast)
        {
            var map = Pawn.Map;
            var parms = TargetingParameters.ForCell();
            parms.canTargetPawns = parms.canTargetHumans = parms.canTargetAnimals = parms.canTargetMechs = true;
            parms.validator = t => Pawn.Map == map && (t.HasThing ? SuimingFire.Enemy(t.Thing as Pawn, Pawn) :
                t.Cell.InBounds(map) && !t.Cell.Fogged(map));
            Find.Targeter.BeginTargeting(parms, aim => { if (Pawn.Map == map) cast(aim); });
        }

        private void LaunchVolley(LocalTargetInfo aim, Pawn secondary = null)
        {
            if (!CanCastElement || !HasSkill(YunjianziSkills.FireVolley) || !ValidFireAim(aim) ||
                (orbitStars == 0 && HolyLight.Now < nextStar) || !CastWithRobe(ElementCost(YunjianziSkills.FireVolley))) return;
            for (int i = 0; i < Math.Max(1, orbitStars); i++)
                SuimingBolt.Launch(Pawn, secondary != null && i % 2 == 1 ? new LocalTargetInfo(secondary) : aim,
                    StarPoint(i), false, 0, Realm);
            int fired=Math.Max(1,orbitStars);
            orbitStars = 0; nextStar = HolyLight.Now + ElementDelay(120);
            InvokeTraits(Omen.Fire,point:aim.Cell.ToVector3Shifted(),value:fired);
        }

        private void CastMeteorRain()
        {
            if (!CanCastElement || !HasSkill(YunjianziSkills.MeteorRain) || HolyLight.Now < rainReady) return;
            var targets = Pawn.Map.mapPawns.AllPawnsSpawned.Where(p => SuimingFire.Enemy(p, Pawn))
                .InRandomOrder().Select(p => new LocalTargetInfo(p)).ToList();
            if (targets.Count > 0) ReleaseMeteors(targets);
            else AimFire(aim => ReleaseMeteors(new List<LocalTargetInfo> { aim }));
        }

        private void ReleaseMeteors(List<LocalTargetInfo> targets)
        {
            if (!CanCastElement || !HasSkill(YunjianziSkills.MeteorRain) || HolyLight.Now < rainReady ||
                !targets.All(ValidFireAim) || targets.Count == 0 || !CastWithRobe(ElementCost(YunjianziSkills.MeteorRain))) return;
            int opening = Realm == 4 ? 30 : 0;
            int interval = Realm == 4 ? 90 : 30;
            for (int i = 0; i < 9; i++)
            {
                var aim = targets[i % targets.Count];
                var origin = (aim.Pawn?.DrawPos ?? aim.Cell.ToVector3Shifted()) + new Vector3(.6f, 0, 5f);
                SuimingBolt.Launch(Pawn, aim, origin, true, opening + i / 3 * interval + i % 3 * 4, Realm);
            }
            rainReady = HolyLight.Now + ElementDelay(1200);
            // The final bolt travels 26 ticks after the last staggered launch.
            int landed = HolyLight.Now + opening + 2*interval + 2*4 + 26 + 1;
            if (Realm == 4) autoVolleyAfterRain = landed;
            if (linkEcho && HasSkill(YunjianziSkills.FlameEcho)) echoAfterRain = landed;
        }

        private IEnumerable<IntVec3> MeteorEchoSites()
        {
            var map=Pawn.Map;
            foreach(var flame in map.listerThings.ThingsOfDef(SuimingDefs.YJZ_SuimingFlame).OfType<SuimingFlame>())
            {
                if(flame.Source!=Pawn || flame.meteorTick<0 || flame.meteorTick<HolyLight.Now-95 || flame.Position.Fogged(map)) continue;
                var at=flame.Position;
                if(!map.mapPawns.AllPawnsSpawned.Any(p=>p.Position.InHorDistOf(at,12) && BattleEnemy(p) &&
                    GenSight.LineOfSight(at,p.Position,map,true))) continue;
                foreach(var tile in GenRadial.RadialCellsAround(at,1.5f,true))
                    if(tile.InBounds(map) && tile.Standable(map) && !tile.Fogged(map) && tile.GetFirstPawn(map)==null &&
                        GenSight.LineOfSight(at,tile,map,true)) { yield return tile; break; }
            }
        }

        private void CastFireEchoes(bool linked=false)
        {
            if (!CanCastElement || !HasSkill(YunjianziSkills.FlameEcho) || HolyLight.Now < echoReady) return;
            fireEchoes.RemoveAll(p => p == null || p.Destroyed || p.Dead);
            IEnumerable<IntVec3> candidates=linked ? MeteorEchoSites() : Pawn.Map.listerThings.ThingsOfDef(ThingDefOf.Fire)
                .Concat(Pawn.Map.listerThings.ThingsOfDef(SuimingDefs.YJZ_SuimingFlame))
                .Where(f => f.Spawned && !f.Position.Fogged(Pawn.Map)).Select(f => f.Position).Distinct()
                .Where(c => c.Standable(Pawn.Map) && !fireEchoes.Any(p => p.Spawned && p.Position == c)).InRandomOrder();
            var cells=candidates.Distinct().Take(Math.Max(0,5-fireEchoes.Count)).ToList();
            if(cells.Count==0)
            {
                if(!linked)Messages.Message("需要可显化的火焰与空余化身名额。",Pawn,MessageTypeDefOf.RejectInput,false);
                return;
            }
            if(!CastWithRobe(ElementCost(YunjianziSkills.FlameEcho),!linked))return;
            echoAfterRain=0;
            foreach (var cell in cells)
            {
                var echo = (SuimingEcho)PawnGenerator.GeneratePawn(SuimingDefs.YJZ_SuimingEcho, Pawn.Faction);
                echo.Source = Pawn; GenSpawn.Spawn(echo, cell, Pawn.Map); fireEchoes.Add(echo);
                SuimingFX.Pulse(Pawn.Map, "Wave", cell.ToVector3Shifted(), 2f);
            }
            echoReady = Find.TickManager.TicksGame + ElementDelay(1800);
        }
        private void ExposeSuiming()
        {
            Scribe_Values.Look(ref orbitStars, "suimingStars");
            Scribe_Values.Look(ref nextEmberStyle, "suimingNextEmberStyle");
            Scribe_Values.Look(ref nextStar, "suimingNextStar");
            Scribe_Values.Look(ref rainReady, "suimingRainReady");
            Scribe_Values.Look(ref autoVolleyAfterRain, "yjzAutoVolleyAfterRain");
            Scribe_Values.Look(ref echoReady, "suimingEchoReady");
            Scribe_Values.Look(ref mantleLayers, "suimingMantle");
            Scribe_Values.Look(ref mantleCell, "suimingLastCell", IntVec3.Invalid);
            Scribe_Collections.Look(ref fireEchoes, "suimingEchoes", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && fireEchoes == null) fireEchoes = new List<Pawn>();
        }
    }

    [HarmonyPatch(typeof(HediffGiver_Heat), "OnIntervalPassed")]
    internal static class Patch_SuimingHeat
    {
        private static bool Prefix(Pawn pawn)
        {
            if (pawn.TryGetComp<CompYunjianziCultivation>()?.HasSkill(YunjianziSkills.HeatWard) != true) return true;
            var h = pawn.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.Heatstroke);
            if (h != null) pawn.health.RemoveHediff(h);
            if (pawn.Spawned && pawn.AmbientTemperature > 55f && pawn.IsHashIntervalTick(60))
                SuimingFX.Pulse(pawn.Map, "Heat", pawn.DrawPos, 1.4f);
            return false;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    internal static class Patch_SuimingFireDeath
    {
        private static void Prefix(Pawn __instance, DamageInfo? dinfo, out (Pawn owner, Map map, IntVec3 cell) __state)
        {
            __state = default;
            if (!dinfo.HasValue || !SuimingFire.IsFire(dinfo.Value.Def) || !__instance.Spawned || __instance.Dead) return;
            // A dead pawn no longer participates in normal hostility checks.
            foreach (var ally in __instance.Map.mapPawns.AllPawnsSpawned)
            {
                var c = ally.TryGetComp<CompYunjianziCultivation>();
                if (c?.InFireCombat == true && __instance.HostileTo(ally) && c.HasSkill(YunjianziSkills.FlameRenewal))
                { __state = (ally, __instance.Map, __instance.Position); break; }
            }
        }
        private static void Postfix(Pawn __instance, (Pawn owner, Map map, IntVec3 cell) __state)
        {
            if (__state.owner != null && __instance.Dead)
                SuimingFire.Kindle(__state.map, __state.cell, __state.owner);
        }
    }
}
