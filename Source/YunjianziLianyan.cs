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
    [DefOf]
    public static class WaterDefs
    {
        public static HediffDef YJZ_TreadSpeed, YJZ_WaterBoat, YJZ_WaterWard, YJZ_BoatRest, YJZ_WavePoise;
        public static PawnKindDef YJZ_WaterSpirit;
        public static ThingDef YJZ_WaterBolt;
        public static JobDef YJZ_WaterPatrol;
        public static DamageDef YJZ_TideImpact;
        public static FleckDef YJZ_Fleck_WaterSpray, YJZ_Fleck_TidePearl, YJZ_Fleck_TideFoam;
        internal const string Folder="Yunjianzi/Lianyan/";
    }

    public sealed class CompProperties_WaterJade : CompProperties
    {
        public CompProperties_WaterJade() { compClass=typeof(CompWaterJade); }
    }
    public sealed class CompWaterJade : ThingComp
    {
        internal int ready;
        public override void PostExposeData() => Scribe_Values.Look(ref ready,"callWatersReady");
    }
    public sealed class WaterTimer : HediffWithComps
    {
        public override bool Visible => false;
    }

    public sealed partial class CompYunjianziCultivation
    {
        internal const int EscortRadius = 24;
        private int nextWave, nextOcean, nextRecoil;
        private IntVec3 lastRipple=IntVec3.Invalid;
        private bool waterCombat;
        private int checkWaterCombat;
        private CompWaterJade WaterJade => Pawn.apparel?.WornApparel.Select(a=>a.TryGetComp<CompWaterJade>()).FirstOrDefault(c=>c!=null);
        private void ExposeWater()
        {
            Scribe_Values.Look(ref nextWave,"waterWaveReady");
            Scribe_Values.Look(ref nextOcean,"waterOceanReady");
            Scribe_Values.Look(ref nextRecoil,"waterRecoilReady");
        }
        internal string WaterAutoState(string id)
        {
            if(id==YunjianziSkills.EscortTide) return "自动 · 每人独立";
            int ready=id==YunjianziSkills.Recoil ? nextRecoil : nextOcean;
            return ready>HolyLight.Now ? "自动 · "+CombatSeconds(ready-HolyLight.Now) : "自动 · 就绪";
        }

        internal void TickWater()
        {
            if(!Pawn.Spawned || !Pawn.IsHashIntervalTick(6) || !HasSkill(YunjianziSkills.Tread)) return;
            if(HolyLight.Now>=checkWaterCombat)
            {
                checkWaterCombat=HolyLight.Now+30;
                // A six-cell wave from a friend at the edge can reach beyond the aura.
                int range=HasSkill(YunjianziSkills.EscortTide) ? EscortRadius+6 : 24;
                waterCombat=!Pawn.Downed && Pawn.Awake() && Pawn.Map.mapPawns.AllPawnsSpawned.Any(p=>
                    SuimingFire.Enemy(p,Pawn) && (Pawn.Drafted || p.Position.InHorDistOf(Pawn.Position,range)));
            }
            if(!waterCombat || Pawn.Downed || !Pawn.Awake()) { lastRipple=IntVec3.Invalid; return; }
            if(Pawn.IsHashIntervalTick(30) && CanCastElement)
            {
                bool oceanReady=HasSkill(YunjianziSkills.Ocean) && HolyLight.Now>=nextOcean && Energy>=ElementCost(YunjianziSkills.Ocean);
                if(HasSkill(YunjianziSkills.EscortTide))
                {
                    var water=Pawn.Map.GetComponent<WaterMap>();
                    foreach(var ally in Pawn.Map.mapPawns.AllPawnsSpawned)
                        if(ally is not WaterSpirit && !ally.Downed && InEscortRange(ally) && ally.Awake())
                            water.Mark(Pawn,ally.Position,ally);
                }
                if(oceanReady) TryReleaseWave(true,true);
                if(autoWaterWave && CanCycleElement && HasSkill(YunjianziSkills.Wave) && HolyLight.Now>=nextWave &&
                    Energy>=ElementCost(YunjianziSkills.Wave))
                    TryReleaseWave(true);
            }
            if(Pawn.IsHashIntervalTick(30) || !lastRipple.IsValid) HolyLight.SetTimed(Pawn,WaterDefs.YJZ_TreadSpeed,1,40);
            if(!lastRipple.IsValid || lastRipple.DistanceToSquared(Pawn.Position)>=4 || !Pawn.pather.Moving)
            {
                Pawn.Map.GetComponent<WaterMap>().Mark(Pawn,Pawn.Position);
                lastRipple=Pawn.Position;
            }
        }

        internal IEnumerable<Gizmo> WaterCommands()
        {
            if(HasSkill(YunjianziSkills.Wave))
            {
                bool high=HasSkill(YunjianziSkills.HighTide);
                var cmd = CycleCommand("排浪", YunjianziSkills.Wave,
                    $"初浪对{WaveRadius(true,high)}格内的敌人造成伤害并将其推开{(high ? 6 : 4)}格。"+
                    "初浪命中4.5秒后，回潮自当前所在处涌出，再次造成伤害，不再推敌。悬停可预览浪势所及的地格，墙后不受首浪波及。手动空放也消耗灵力，并进入"+ElementSeconds(720)+"冷却。排浪消耗灵力上限的6%，重澜为8%，至少12点。自动时仅在浪能命中敌人时起浪。",
                    autoWaterWave, () => autoWaterWave = !autoWaterWave, ReleaseWave);
                cmd.onHover = PreviewWave;
                if (!CanCastElement) cmd.Disable("需要清醒且能行动。");
                else if (HolyLight.Now < nextWave) cmd.Disable(CooldownText(nextWave));
                yield return cmd;
            }
            var jade=WaterJade;
            if(jade!=null) yield return WaterCommand("召唤水灵","沧浪佩·唤水灵\n在身边召出三只水元素，巡护二十四秒，冷却四十秒。每只出场时披上48点水衣，持续六秒。每只每1.5秒向8格内最近的可见敌人发射一枚水弹，造成伤害，三格内有可见敌人时自动起浪驱敌，每只独立冷却三秒。被击溃时爆发一次归潮，冲击六格内的可见敌人，造成伤害并推开四格。时限结束时静静消散。",YunjianziAbilityTextures.CallWaters,CallWaters,jade.ready);
        }
        private Command_Action WaterCommand(string label,string desc,Texture2D art,Action act,int ready)
        {
            var cmd=new Command_Action {defaultLabel=label, defaultDesc=desc, icon=art,action=act};
            if(!Pawn.Spawned || Pawn.Downed || !Pawn.Awake()) cmd.Disable("需要清醒且能行动。");
            else if(ready>HolyLight.Now) cmd.Disable(CooldownText(ready));
            return cmd;
        }

        internal void ReleaseWave() => TryReleaseWave(false);

        private IEnumerable<IntVec3> WaveSources(bool ocean)
        {
            yield return Pawn.Position;
            if(!ocean) yield break;
            var water=Pawn.Map.GetComponent<WaterMap>();
            // Fresh wakes cover their own cell immediately. The map reconciles
            // the Boat hediff later this tick, after pawns have acted.
            foreach(var ally in Pawn.Map.mapPawns.AllPawnsSpawned)
                if(ally!=Pawn && HolyLight.Ally(ally,Pawn) && (ally.health.hediffSet.HasHediff(WaterDefs.YJZ_WaterBoat) ||
                    water.FreshEscort(Pawn,ally))) yield return ally.Position;
        }
        private static int WaveRadius(bool caster,bool high) => caster ? (high ? 8 : 5) : 6;
        private List<IntVec3> previewCells;
        private int previewFrame=-1;
        private int previewMapId=-1;
        private void PreviewWave()
        {
            var map=Pawn.Map;
            if(map==null || map!=Find.CurrentMap)return;
            // Manual preview covers only the caster. The fleet casts independently.
            if(map.uniqueID!=previewMapId || previewFrame<0 || Time.frameCount-previewFrame>=6)
            {
                previewMapId=map.uniqueID;previewFrame=Time.frameCount;
                (previewCells??=new List<IntVec3>()).Clear();
                int radius=WaveRadius(true,HasSkill(YunjianziSkills.HighTide));
                foreach(var cell in GenRadial.RadialCellsAround(Pawn.Position,radius,true))
                    if(cell.InBounds(map) && !cell.Fogged(map) && GenSight.LineOfSight(Pawn.Position,cell,map,true))
                        previewCells.Add(cell);
            }
            if(previewCells.Count>0) GenDraw.DrawFieldEdges(previewCells,new Color(.38f,.84f,.96f));
        }

        private void TryReleaseWave(bool automatic, bool ocean=false)
        {
            string skill=ocean ? YunjianziSkills.Ocean : YunjianziSkills.Wave;
            if(!CanCastElement || !HasSkill(skill) || HolyLight.Now<(ocean ? nextOcean : nextWave)) return;
            bool high=HasSkill(YunjianziSkills.HighTide);
            var map=Pawn.Map;
            var sources=WaveSources(ocean).ToList();
            // Don't scan every friendly wave's cells if the battle is out of reach.
            if(ocean && !map.mapPawns.AllPawnsSpawned.Any(p=>SuimingFire.Enemy(p,Pawn) &&
                sources.Any(origin=>p.Position.InHorDistOf(origin,8)))) return;
            var effects=map.GetComponent<WaterMap>();
            var shielded=new HashSet<Pawn>();
            var jade=WaterJade;
            // Snapshot every origin before moving anyone. Each emitter keeps its own hit,
            // even when several allies occupy the same tile or their artwork is merged.
            var hits=new List<(Pawn target,IntVec3 source,int distance,bool wall)>();
            var displaced=new HashSet<Pawn>();
            for(int i=0;i<sources.Count;i++)
            {
                var source=sources[i];
                int radius=WaveRadius(i==0,high);
                foreach(var target in GenRadial.RadialDistinctThingsAround(source,map,radius,true).OfType<Pawn>())
                {
                    if(target.Dead || !GenSight.LineOfSight(source,target.Position,map,true)) continue;
                    if(HolyLight.Ally(target,Pawn)) { if(jade!=null) shielded.Add(target); continue; }
                    if(!target.Downed && (!automatic || !target.Position.Fogged(map)) && (target.HostileTo(Pawn) || target.HostileTo(Pawn.Faction)))
                        hits.Add((target,source,i==0 ? (high ? 6 : 4) : 5,i==0 && high));
                }
            }
            if (automatic && hits.Count == 0) return;
            if (!CastWithRobe(ElementCost(skill), !automatic)) return;
            if (ocean) nextOcean = HolyLight.Now + ElementDelay(3600);
            else nextWave = HolyLight.Now + ElementDelay(720);
            for (int i = 0; i < sources.Count; i++)
                effects.CrestAt(sources[i], WaveRadius(i==0,high), i == 0 ? 2 : 1);
            int refill=48+4*CloudFaith.Bless(Pawn,"water");
            foreach (var ally in shielded) WaterSurge.Refill(ally,refill);
            foreach(var hit in hits)
            {
                if(!hit.target.Spawned) continue;
                bool wall=displaced.Add(hit.target) && WaterSurge.Push(hit.target,hit.source,hit.distance);
                bool slammed=hit.wall && wall;
                if(slammed)effects.WallSplash(hit.source,hit.target);
                float initial=ocean ? (high ? 64f : 32f) : WaterSurge.CrestDamage(Realm,high);
                WaterSurge.Impact(hit.target,Pawn,initial+(slammed ? 32f : 0f));
            }
            if (!ocean && displaced.Count>0) effects.LeaveUndertow(Pawn,high,Realm);
            if(displaced.Count>0)InvokeTraits(Omen.Water,wave:displaced);
        }
        internal void CallWaters()
        {
            var jade=WaterJade;
            if(!Pawn.Spawned || Pawn.Downed || !Pawn.Awake() || jade==null || HolyLight.Now<jade.ready || !HasSkill(YunjianziSkills.Tread)) return;
            var map=Pawn.Map;
            int existing=map.mapPawns.AllPawnsSpawned.OfType<WaterSpirit>().Count(s=>s.owner==Pawn);
            var cells=GenRadial.RadialCellsAround(Pawn.Position,4,true).Where(c=>c.InBounds(map) && c.Standable(map) &&
                c.GetFirstPawn(map)==null && GenSight.LineOfSight(Pawn.Position,c,map,true)).ToList();
            int count=0;
            for(int i=existing;i<3 && cells.Count>0;i++)
            {
                int index=cells.Count*i/3;
                var at=cells[index];cells.RemoveAt(index);
                var spirit=(WaterSpirit)PawnGenerator.GeneratePawn(WaterDefs.YJZ_WaterSpirit,Pawn.Faction);
                spirit.owner=Pawn;spirit.until=HolyLight.Now+1440;spirit.slot=i;
                GenSpawn.Spawn(spirit,at,map);
                WaterSurge.GiveWaterWard(spirit);
                map.GetComponent<ElementMotion>().Play(SpellShape.Spring,at.ToVector3Shifted(),2.9f,3.8f,42);
                map.GetComponent<WaterMap>().CrestAt(at,1,0);
                count++;
            }
            if(count>0) jade.ready=HolyLight.Now+2400;
        }
        private bool InEscortRange(Pawn ally) => ally!=Pawn && ally.Position.InHorDistOf(Pawn.Position,EscortRadius) &&
            HolyLight.Ally(ally,Pawn);

        internal bool CanEscort(Pawn ally) => CanCastElement && HasSkill(YunjianziSkills.EscortTide) && InEscortRange(ally);

        internal bool WaterRecoil()
        {
            if(!HasSkill(YunjianziSkills.Recoil) || HolyLight.Now<nextRecoil) return false;
            nextRecoil=HolyLight.Now+ElementDelay(480);
            WaterSurge.Small(Pawn,Pawn,3,3,true);
            return true;
        }
    }

    internal static class WaterSurge
    {
        internal static int CrestDamage(int realm, bool high) =>
            realm == 4 ? (high ? 26 : 22) : (high ? 32 : 12);
        internal static int ReturnDamage(int realm, bool high) =>
            realm == 4 ? (high ? 72 : 42) : (high ? 40 : 28);
        private static readonly AccessTools.FieldRef<CompShield,float> Energy=AccessTools.FieldRefAccess<CompShield,float>("energy");
        private static readonly AccessTools.FieldRef<CompShield,int> Reset=AccessTools.FieldRefAccess<CompShield,int>("ticksToReset");
        internal static void Impact(Pawn target,Pawn owner,float damage)
        {
            target.TakeDamage(new DamageInfo(WaterDefs.YJZ_TideImpact,YunjianziStrength.Damage(damage),.55f,-1,owner));
        }
        internal static CompShield PersonalShield(Pawn p)
        {
            if (p.apparel != null)
                foreach (var item in p.apparel.WornApparel)
                    if (item.TryGetComp<CompShield>() is CompShield worn) return worn;
            return p.TryGetComp<CompShield>();
        }
        internal static void Refill(Pawn p,int amount=48)
        {
            var cultivator=p.TryGetComp<CompYunjianziCultivation>();
            if(cultivator?.ShieldMax>0) { cultivator.Shield+=amount; return; }
            var mech=p.TryGetComp<CompYunjianziShenji>();
            if(mech?.ShieldMax>0) { mech.RestoreWaterShield(amount); return; }
            if(p.TryGetComp<CompSummonShield>()?.Refill(amount)==true) return;
            var shield=PersonalShield(p);
            if(shield!=null)
            {
                float max=shield.parent.GetStatValue(StatDefOf.EnergyShieldEnergyMax);
                if(max>0) { Energy(shield)=Mathf.Min(max,shield.Energy+amount*shield.Props.energyLossPerDamage); Reset(shield)=-1; return; }
            }
            GiveWaterWard(p,amount);
        }
        internal static void GiveWaterWard(Pawn p,int amount=48) => HolyLight.SetTimed(p,WaterDefs.YJZ_WaterWard,amount,360);
        internal static bool Push(Pawn target,IntVec3 from,int steps)
        {
            if (PairedMelee.Active(target)) return false;
            var map=target.Map;
            var start=target.Position;
            var dir=(start-from).ToVector3();
            if(dir.sqrMagnitude<.01f) dir=target.Rotation.FacingCell.ToVector3();
            dir/=Mathf.Max(Mathf.Abs(dir.x),Mathf.Abs(dir.z));
            var last=start;
            bool wall=false;
            for(int i=1;i<=steps;i++)
            {
                var dest=start+new IntVec3(Mathf.RoundToInt(dir.x*i),0,Mathf.RoundToInt(dir.z*i));
                if(!dest.InBounds(map)) break;
                if(!dest.Walkable(map)) { wall=dest.GetEdifice(map)?.def.Fillage==FillCategory.Full; break; }
                if(!GenSight.LineOfSight(last,dest,map,true) || dest.GetFirstPawn(map)!=null) break;
                last=dest;
            }
            if(start!=last) { target.Position=last;target.Notify_Teleported(); }
            return wall;
        }
        internal static bool Small(Pawn owner,Pawn center,int radius,int steps,bool personal=false,bool requireEnemy=false)
        {
            var enemies=GenRadial.RadialDistinctThingsAround(center.Position,center.Map,radius,true).OfType<Pawn>()
                .Where(p=>!p.Dead && !p.Downed && (p.HostileTo(owner)||p.HostileTo(owner.Faction)) &&
                    (center is not WaterSpirit {gateWard:true} || center.Map.GetComponent<JadeCourtyards>().Intruder(p)) &&
                    GenSight.LineOfSight(center.Position,p.Position,center.Map,true)).ToList();
            if(requireEnemy && enemies.Count==0)return false;
            center.Map.GetComponent<WaterMap>().CrestAt(center.Position,radius,0);
            foreach(var enemy in enemies)
            {
                if(personal || !enemy.health.hediffSet.HasHediff(WaterDefs.YJZ_WavePoise))
                {
                    Push(enemy,center.Position,steps);
                    HolyLight.SetTimed(enemy,WaterDefs.YJZ_WavePoise,1,120);
                }
                Impact(enemy,owner,center is WaterSpirit ? 12f : 24f);
            }
            return true;
        }

        internal static void LastTide(Pawn owner,Map map,IntVec3 origin)
        {
            const int radius=6;
            map.GetComponent<WaterMap>().CrestAt(origin,radius,WaterMap.LastTidePriority);
            var targets=GenRadial.RadialDistinctThingsAround(origin,map,radius,true).OfType<Pawn>()
                .Where(p=>!p.Dead && !p.Downed && (owner is WaterSpirit {gateWard:true}
                    ? map.GetComponent<JadeCourtyards>().Intruder(p)
                    : p.HostileTo(owner)||p.HostileTo(owner.Faction)) &&
                    GenSight.LineOfSight(origin,p.Position,map,true)).ToList();
            foreach(var p in targets)
            {
                if(!p.Spawned || p.Map!=map || p.Dead || p.Downed)continue;
                Push(p,origin,4);
                HolyLight.SetTimed(p,WaterDefs.YJZ_WavePoise,1,120);
                Impact(p,owner,32f);
            }
        }
    }

    [HarmonyPatch(typeof(Thing),nameof(Thing.TakeDamage))]
    internal static class WaterDamage
    {
        [HarmonyPriority(Priority.First)]
        private static void Prefix(Thing __instance,ref DamageInfo dinfo)
        {
            if(__instance is not Pawn p || !p.Spawned || dinfo.Amount<=0 || !dinfo.Def.harmsHealth) return;
            var health=p.health.hediffSet;
            // Tools identify pawn melee hits, including natural attacks and gun-butt strikes.
            bool melee=dinfo.Instigator is Pawn enemy && p.Faction!=null && (enemy.HostileTo(p) || enemy.HostileTo(p.Faction)) &&
                (dinfo.Tool!=null || dinfo.Weapon?.IsMeleeWeapon==true || dinfo.WeaponBodyPartGroup!=null) && !dinfo.Def.isRanged;
            if(melee)
            {
                if(p.TryGetComp<CompYunjianziCultivation>()?.WaterRecoil()==true) dinfo.SetAmount(dinfo.Amount*.4f);
                var boat=health.GetFirstHediffOfDef(WaterDefs.YJZ_WaterBoat);
                if(boat!=null)
                {
                    float reduction = .25f + .10f * boat.CurStageIndex;
                    dinfo.SetAmount(dinfo.Amount * (1f - reduction));
                    if(!health.HasHediff(WaterDefs.YJZ_BoatRest))
                        foreach(var c in p.Map.GetComponent<HolyMap>().casters)
                            if(c.CanEscort(p))
                            { HolyLight.SetTimed(p,WaterDefs.YJZ_BoatRest,1,720);WaterSurge.Small(c.Pawn,p,3,3);break; }
                }
            }
            var ward=health.GetFirstHediffOfDef(WaterDefs.YJZ_WaterWard);
            // A whole-hit deflection leaves the temporary water layer untouched.
            if(ward==null || p.TryGetComp<CompSummonShield>()?.Active==true) return;
            float absorbed=Mathf.Min(ward.Severity,dinfo.Amount);
            dinfo.SetAmount(dinfo.Amount-absorbed);
            if(absorbed>=ward.Severity) p.health.RemoveHediff(ward); else ward.Severity-=absorbed;
        }
    }

    public sealed class WaterBolt : Projectile
    {
        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            var map = Map;
            var at = Position.ToVector3Shifted();
            var spirit = launcher as WaterSpirit;
            var source = spirit?.Source;
            base.Impact(hitThing, blockedByShield);
            if (blockedByShield || map == null) return;
            var fx = map.GetComponent<ElementFlecks>();
            for (int i = -1; i <= 1; i++)
                fx.Throw(WaterDefs.YJZ_Fleck_WaterSpray, at, .55f, i*55, i*55, 2.4f, i*30);
            if (source?.Map == map && hitThing is Pawn p && p == intendedTarget.Thing &&
                p.Spawned && !p.Dead && !p.Downed && p.HostileTo(source))
                WaterSurge.Impact(p, source, spirit.gateWard ? DamageAmount*1.5f : DamageAmount);
        }
    }

    public sealed class WaterSpirit : Pawn
    {
        internal Pawn owner;
        internal bool gateWard;
        internal Pawn Source => gateWard ? this : owner;
        internal int until,slot;
        private int ready, nextBolt;
        protected override void Tick()
        {
            base.Tick();
            if(!Spawned) return;
            if(Source?.Map!=Map || Source.Dead || HolyLight.Now>=until) { Destroy();return; }
            if(Downed) { Kill(null);return; }
            if(this.IsHashIntervalTick(11))Map.GetComponent<WaterMap>().SpiritCurrent(this);
            if(gateWard || !this.IsHashIntervalTick(30)) return;
            Patrol();
            if (Spawned && !Downed && !stances.stunner.Stunned && HolyLight.Now >= nextBolt)
                TryWaterBolt();
        }
        internal void GuardTide(Pawn target)
        {
            Map.GetComponent<WaterMap>().Mark(this,Position);
            if(HolyLight.Now>=nextBolt && Position.InHorDistOf(target.Position,10f))
            {
                var bolt=(Projectile)GenSpawn.Spawn(WaterDefs.YJZ_WaterBolt,Position,Map);
                bolt.Launch(this,target,target,ProjectileHitFlags.IntendedTarget,true);
                nextBolt=HolyLight.Now+60;
            }
            if(HolyLight.Now>=ready && WaterSurge.Small(this,this,5,3,requireEnemy:true))
                ready=HolyLight.Now+150;
        }
        private void TryWaterBolt()
        {
            foreach (var thing in GenRadial.RadialDistinctThingsAround(Position, Map, 8f, true))
            {
                if (thing is not Pawn target || target.Dead || target.Downed || !target.HostileTo(owner) ||
                    !GenSight.LineOfSight(Position, target.Position, Map, true)) continue;
                var bolt = (Projectile)GenSpawn.Spawn(WaterDefs.YJZ_WaterBolt, Position, Map);
                bolt.Launch(this, target, target, ProjectileHitFlags.IntendedTarget, true);
                nextBolt = HolyLight.Now + 90;
                return;
            }
        }
        internal int Ready => ready;
        internal void Patrol()
        {
            if(CurJobDef!=WaterDefs.YJZ_WaterPatrol)
                jobs.StartJob(JobMaker.MakeJob(WaterDefs.YJZ_WaterPatrol),JobCondition.InterruptForced);
            var effects=Map.GetComponent<WaterMap>();
            effects.Mark(owner,Position);
            if(HolyLight.Now>=ready && WaterSurge.Small(owner,this,3,2,requireEnemy:true))
                ready=HolyLight.Now+3*GenTicks.TicksPerRealSecond;
            // Orbit separate stations around the owner. Wakes on intervening tiles also grant Boat.
            var angle=(slot*120+(HolyLight.Now/180%6)*60)*Mathf.Deg2Rad;
            var station=owner.Position+new IntVec3(Mathf.RoundToInt(Mathf.Sin(angle)*3),0,Mathf.RoundToInt(Mathf.Cos(angle)*3));
            if(!station.InBounds(Map) || !station.Standable(Map)) station=owner.Position;
            if(!Position.InHorDistOf(station,1.4f) && (!pather.Moving || pather.Destination.Cell!=station))
                pather.StartPath(station,PathEndMode.Touch);
        }
        public override void Kill(DamageInfo? dinfo,Hediff exactCulprit=null)
        {
            if(Destroyed)return;
            var map=Map;
            var origin=Position;
            var source=Source;
            bool release=map!=null && source?.Map==map && !source.Dead && HolyLight.Now<until;
            // Remove the spirit before dealing damage, so a secondary damage
            // reaction cannot trigger the same spirit's last wave twice.
            Destroy();
            if(release)WaterSurge.LastTide(source,map,origin);
        }
        public override void ExposeData()
        {
            base.ExposeData(); Scribe_References.Look(ref owner,"waterSpiritOwner");Scribe_Values.Look(ref until,"waterSpiritUntil");
            Scribe_Values.Look(ref gateWard,"yjzGateWard");
            Scribe_Values.Look(ref slot,"waterSpiritSlot");Scribe_Values.Look(ref ready,"waterSpiritSurge");
            Scribe_Values.Look(ref nextBolt,"waterSpiritNextBolt");
        }
    }
}
