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
        internal static Texture2D Icon(string sprite) => ContentFinder<Texture2D>.Get(Folder+sprite);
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
        internal void TickWater()
        {
            if(!Pawn.Spawned || !Pawn.IsHashIntervalTick(6) || !HasSkill(YunjianziSkills.Tread)) return;
            if(HolyLight.Now>=checkWaterCombat)
            {
                checkWaterCombat=HolyLight.Now+30;
                waterCombat=!Pawn.Downed && Pawn.Awake() && Pawn.Map.mapPawns.AllPawnsSpawned.Any(p=>
                    SuimingFire.Enemy(p,Pawn) && (Pawn.Drafted || p.Position.InHorDistOf(Pawn.Position,24)));
            }
            if(!waterCombat || Pawn.Downed) { lastRipple=IntVec3.Invalid; return; }
            if (autoWaterWave && CanCycleElement && HasSkill(YunjianziSkills.Wave) && HolyLight.Now >= nextWave &&
                Pawn.IsHashIntervalTick(30) && Energy >= ElementCost(YunjianziSkills.Wave))
                TryReleaseWave(true);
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
                bool ocean=HasSkill(YunjianziSkills.Ocean) && HolyLight.Now>=nextOcean;
                var cmd = CycleCommand(ocean ? "排浪 · 沧海横流" : "排浪", YunjianziSkills.Wave,
                    "悬停可预览浪势所及的地格，墙后不受波及。手动空放也消耗灵力，并进入十二秒冷却。排浪、重澜、沧海横流分别消耗灵力上限的6%、8%、10%，至少12点。同舟合浪只付一次。自动时仅在浪能命中敌人时起浪。",
                    autoWaterWave, () => autoWaterWave = !autoWaterWave, ReleaseWave);
                cmd.onHover = PreviewWave;
                if (!CanCastElement) cmd.Disable("需要清醒且能行动。");
                else if (HolyLight.Now < nextWave) cmd.Disable(CooldownText(nextWave));
                yield return cmd;
            }
            if (HasSkill(YunjianziSkills.Recoil))
                yield return WaterCommand("回澜护身", "立即从脚下起一道反击浪。与受击自动回澜共用八秒冷却。", "Ripple",
                    () => { if (CanCastElement) WaterRecoil(); }, nextRecoil);
            if (HasSkill(YunjianziSkills.EscortTide))
                yield return WaterCommand("护舟潮", "选择受同舟加持的友方，让其周围起浪。与该友方的自动护舟潮共用十二秒冷却。", "Wave",
                    () => WindTargeting(true, ally => ReleaseEscort(ally)), 0);
            var jade=WaterJade;
            if (jade != null && Pawn.Spawned)
            {
                var spirits = Pawn.Map.mapPawns.AllPawnsSpawned.OfType<WaterSpirit>().Where(spirit => spirit.owner == Pawn).ToList();
                if (spirits.Count > 0)
                    yield return WaterCommand("水灵起浪", "命令已就绪的水灵各起一道浪，与每只水灵的自动起浪共用三秒冷却。", "Wave",
                        () => { if (CanCastElement && WaterJade != null) foreach (var spirit in spirits) spirit.Surge(Pawn); }, spirits.Min(spirit => spirit.Ready));
            }
            if(jade!=null) yield return WaterCommand("沧浪佩 · 唤水灵","在身边召出三只水元素，巡护二十四秒，冷却四十秒。每只每1.5秒向8格内最近的可见敌人发射一枚水弹，造成6点基础伤害，近身时还能起浪驱敌。被击溃时爆发一次归潮，冲击六格内的可见敌人，造成32点基础伤害并推开四格。时限结束时静静消散。","Jade",CallWaters,jade.ready);
        }
        private Command_Action WaterCommand(string label,string desc,string sprite,Action act,int ready)
        {
            var cmd=new Command_Action {defaultLabel=label, defaultDesc=desc, icon=WaterDefs.Icon(sprite),action=act};
            if(!Pawn.Spawned || Pawn.Downed || !Pawn.Awake()) cmd.Disable("需要清醒且能行动。");
            else if(ready>HolyLight.Now) cmd.Disable(CooldownText(ready));
            return cmd;
        }

        internal void ReleaseWave() => TryReleaseWave(false);

        private IEnumerable<IntVec3> WaveSources(bool ocean)
        {
            yield return Pawn.Position;
            if(ocean)
                foreach(var ally in Pawn.Map.mapPawns.AllPawnsSpawned)
                    if(ally!=Pawn && HolyLight.Ally(ally,Pawn) && ally.health.hediffSet.HasHediff(WaterDefs.YJZ_WaterBoat))
                        yield return ally.Position;
        }
        private static int WaveRadius(bool caster,bool high) => caster ? (high ? 8 : 5) : 6;
        private List<IntVec3> previewCells;
        private int previewFrame=-1;
        private int previewMapId=-1;
        private void PreviewWave()
        {
            var map=Pawn.Map;
            if(map==null || map!=Find.CurrentMap)return;
            // Bound line-of-sight work even while the cursor stays over a full fleet.
            if(map.uniqueID!=previewMapId || previewFrame<0 || Time.frameCount-previewFrame>=6)
            {
                previewMapId=map.uniqueID;previewFrame=Time.frameCount;
                var covered=new HashSet<IntVec3>();
                bool high=HasSkill(YunjianziSkills.HighTide),first=true;
                foreach(var source in WaveSources(HasSkill(YunjianziSkills.Ocean) && HolyLight.Now>=nextOcean))
                {
                    foreach(var cell in GenRadial.RadialCellsAround(source,WaveRadius(first,high),true))
                        if(cell.InBounds(map) && !covered.Contains(cell) && !cell.Fogged(map) && GenSight.LineOfSight(source,cell,map,true))
                            covered.Add(cell);
                    first=false;
                }
                (previewCells??=new List<IntVec3>()).Clear();previewCells.AddRange(covered);
            }
            if(previewCells.Count>0) GenDraw.DrawFieldEdges(previewCells,new Color(.38f,.84f,.96f));
        }

        private void TryReleaseWave(bool automatic)
        {
            if(!CanCastElement || !HasSkill(YunjianziSkills.Wave) || HolyLight.Now<nextWave) return;
            bool high=HasSkill(YunjianziSkills.HighTide);
            var map=Pawn.Map;
            bool ocean = HasSkill(YunjianziSkills.Ocean) && HolyLight.Now >= nextOcean;
            var sources=WaveSources(ocean).ToList();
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
            if (!TrySpend(ElementCost(YunjianziSkills.Wave), !automatic)) return;
            nextWave = HolyLight.Now + 720;
            if (ocean) nextOcean = HolyLight.Now + 3600;
            for (int i = 0; i < sources.Count; i++)
                effects.CrestAt(sources[i], WaveRadius(i==0,high), i == 0 ? 2 : 1);
            foreach (var ally in shielded) WaterSurge.Refill(ally);
            foreach(var hit in hits)
            {
                if(!hit.target.Spawned) continue;
                bool wall=displaced.Add(hit.target) && WaterSurge.Push(hit.target,hit.source,hit.distance);
                bool slammed=hit.wall && wall;
                if(slammed)effects.WallSplash(hit.source,hit.target);
                float damage=(high ? 64f : 32f)+(slammed ? 32f : 0f);
                WaterSurge.Impact(hit.target,Pawn,damage);
            }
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
                map.GetComponent<ElementMotion>().Play(SpellShape.Spring,at.ToVector3Shifted(),2.9f,3.8f,42);
                map.GetComponent<WaterMap>().CrestAt(at,1,0);
                count++;
            }
            if(count>0) jade.ready=HolyLight.Now+2400;
        }
        internal bool ReleaseEscort(Pawn ally)
        {
            if (!CanCastElement || !HasSkill(YunjianziSkills.EscortTide) || ally?.Map != Pawn.Map ||
                !HolyLight.Ally(ally, Pawn) || !ally.health.hediffSet.HasHediff(WaterDefs.YJZ_WaterBoat) ||
                ally.health.hediffSet.HasHediff(WaterDefs.YJZ_BoatRest))
            {
                Messages.Message("请选择带有同舟且护舟潮已就绪的友方。", Pawn, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            HolyLight.SetTimed(ally, WaterDefs.YJZ_BoatRest, 1, 720);
            WaterSurge.Small(Pawn, ally, 3, 3);
            return true;
        }

        internal bool WaterRecoil()
        {
            if(!HasSkill(YunjianziSkills.Recoil) || HolyLight.Now<nextRecoil) return false;
            nextRecoil=HolyLight.Now+480;
            WaterSurge.Small(Pawn,Pawn,3,3,true);
            return true;
        }
    }

    internal static class WaterSurge
    {
        private static readonly AccessTools.FieldRef<CompShield,float> Energy=AccessTools.FieldRefAccess<CompShield,float>("energy");
        private static readonly AccessTools.FieldRef<CompShield,int> Reset=AccessTools.FieldRefAccess<CompShield,int>("ticksToReset");
        internal static void Impact(Pawn target,Pawn owner,float damage)
        {
            target.TakeDamage(new DamageInfo(WaterDefs.YJZ_TideImpact,damage,.55f,-1,owner));
        }
        internal static void Refill(Pawn p)
        {
            var cultivator=p.TryGetComp<CompYunjianziCultivation>();
            if(cultivator?.ShieldMax>0) { cultivator.Shield+=48; return; }
            var mech=p.TryGetComp<CompYunjianziShenji>();
            if(mech?.ShieldMax>0) { mech.RestoreWaterShield(48); return; }
            var shield=p.apparel?.WornApparel.Select(a=>a.TryGetComp<CompShield>()).FirstOrDefault(c=>c!=null) ?? p.TryGetComp<CompShield>();
            if(shield!=null)
            {
                float max=shield.parent.GetStatValue(StatDefOf.EnergyShieldEnergyMax);
                if(max>0) { Energy(shield)=Mathf.Min(max,shield.Energy+48*shield.Props.energyLossPerDamage); Reset(shield)=-1; return; }
            }
            HolyLight.SetTimed(p,WaterDefs.YJZ_WaterWard,48,360);
        }
        internal static bool Push(Pawn target,IntVec3 from,int steps)
        {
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
                .Where(p=>!p.Dead && !p.Downed && (p.HostileTo(owner)||p.HostileTo(owner.Faction)) &&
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
                if(health.HasHediff(WaterDefs.YJZ_WaterBoat))
                {
                    dinfo.SetAmount(dinfo.Amount*.75f);
                    if(!health.HasHediff(WaterDefs.YJZ_BoatRest))
                        foreach(var c in p.Map.GetComponent<HolyMap>().casters)
                            if(HolyLight.Ally(p,c.Pawn) && c.HasSkill(YunjianziSkills.EscortTide))
                            { HolyLight.SetTimed(p,WaterDefs.YJZ_BoatRest,1,720);WaterSurge.Small(c.Pawn,p,3,3);break; }
                }
            }
            var ward=health.GetFirstHediffOfDef(WaterDefs.YJZ_WaterWard);
            if(ward==null) return;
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
            var source = (launcher as WaterSpirit)?.owner;
            base.Impact(hitThing, blockedByShield);
            if (blockedByShield || map == null) return;
            var fx = map.GetComponent<ElementFlecks>();
            for (int i = -1; i <= 1; i++)
                fx.Throw(WaterDefs.YJZ_Fleck_WaterSpray, at, .55f, i*55, i*55, 2.4f, i*30);
            if (source?.Map == map && hitThing is Pawn p && p == intendedTarget.Thing &&
                p.Spawned && !p.Dead && !p.Downed && p.HostileTo(source))
                WaterSurge.Impact(p, source, DamageAmount);
        }
    }

    public sealed class WaterSpirit : Pawn
    {
        internal Pawn owner;
        internal int until,slot;
        private int ready, nextBolt;
        protected override void Tick()
        {
            base.Tick();
            if(!Spawned) return;
            if(owner?.Map!=Map || owner.Dead || HolyLight.Now>=until) { Destroy();return; }
            if(Downed) { Kill(null);return; }
            if(this.IsHashIntervalTick(11))Map.GetComponent<WaterMap>().SpiritCurrent(this);
            if(!this.IsHashIntervalTick(30)) return;
            Patrol();
            if (Spawned && !Downed && !stances.stunner.Stunned && HolyLight.Now >= nextBolt)
                TryWaterBolt();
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
        internal void Surge(Pawn source) => TrySurge(source,false);
        private void TrySurge(Pawn source,bool automatic)
        {
            if (!Spawned || Downed || owner != source || owner?.Map != Map || HolyLight.Now < ready || HolyLight.Now >= until) return;
            if(WaterSurge.Small(owner,this,3,2,requireEnemy:automatic))ready=HolyLight.Now+180;
        }
        internal void Patrol()
        {
            if(CurJobDef!=WaterDefs.YJZ_WaterPatrol)
                jobs.StartJob(JobMaker.MakeJob(WaterDefs.YJZ_WaterPatrol),JobCondition.InterruptForced);
            var effects=Map.GetComponent<WaterMap>();
            effects.Mark(owner,Position);
            TrySurge(owner,true);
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
            var source=owner;
            bool release=map!=null && source?.Map==map && !source.Dead && HolyLight.Now<until;
            // Remove the spirit before dealing damage, so a secondary damage
            // reaction cannot trigger the same spirit's last wave twice.
            Destroy();
            if(release)WaterSurge.LastTide(source,map,origin);
        }
        public override void ExposeData()
        {
            base.ExposeData(); Scribe_References.Look(ref owner,"waterSpiritOwner");Scribe_Values.Look(ref until,"waterSpiritUntil");
            Scribe_Values.Look(ref slot,"waterSpiritSlot");Scribe_Values.Look(ref ready,"waterSpiritSurge");
            Scribe_Values.Look(ref nextBolt,"waterSpiritNextBolt");
        }
    }
}
