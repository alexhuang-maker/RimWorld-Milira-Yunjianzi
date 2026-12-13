using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace Yunjianzi
{
    public static class HuashenUtility
    {
        public static int Now=>Find.TickManager.TicksGame;
        public static List<Pawn> Enemies(Pawn boss,float radius)=>boss.Map.mapPawns.AllPawnsSpawned.Where(p=>p!=boss&&!p.Dead&&!p.Downed&&p.HostileTo(boss)&&p.Position.DistanceTo(boss.Position)<=radius).ToList();
        public static void Heal(Pawn pawn,float amount)
        {foreach(var h in pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h=>!h.IsPermanent()).ToList()){float n=Math.Min(h.Severity,amount);h.Heal(n);amount-=n;if(amount<=0)break;}}
    }
    public class CompProperties_Reincarnation:CompProperties
    {public CompProperties_Reincarnation():base(typeof(CompReincarnation)) {}}
    public class CompReincarnation:ThingComp
    {
        public Pawn Pawn=>(Pawn)parent;
        public int nextBind,bindUntil,nextSweep,sweepUntil;
        public Vector3 sweepDirection;
        public List<Pawn> targets=new List<Pawn>();
        public List<IntVec3> marks=new List<IntVec3>();
        public List<Building_BindingTentacle> bindings=new List<Building_BindingTentacle>();
        public bool Active=>Pawn.Spawned&&!Pawn.Dead&&!Pawn.Downed;
        public override void PostExposeData()
        {
            Scribe_Values.Look(ref nextBind,"cycleNextBind");Scribe_Values.Look(ref bindUntil,"cycleBindUntil");
            Scribe_Values.Look(ref nextSweep,"cycleNextSweep");Scribe_Values.Look(ref sweepUntil,"cycleSweepUntil");Scribe_Values.Look(ref sweepDirection,"cycleSweepDirection");
            Scribe_Collections.Look(ref targets,"cycleTargets",LookMode.Reference);Scribe_Collections.Look(ref marks,"cycleMarks",LookMode.Value);Scribe_Collections.Look(ref bindings,"cycleBindings",LookMode.Reference);
            if(targets==null)targets=new List<Pawn>();if(marks==null)marks=new List<IntVec3>();if(bindings==null)bindings=new List<Building_BindingTentacle>();
        }
        public bool BeginBind()
        {
            bindings.RemoveAll(b=>b==null||b.Destroyed);
            if(!Active||bindUntil>0||bindings.Count>0)return false;
            var pool=HuashenUtility.Enemies(Pawn,28).Where(p=>p.RaceProps.Humanlike&&!Bound(p)&&GenSight.LineOfSight(Pawn.Position,p.Position,Pawn.Map)).InRandomOrder().ToList();
            int count=pool.Count/2;if(count==0)return false;
            targets=pool.Take(count).ToList();marks=targets.Select(p=>p.Position).ToList();bindUntil=HuashenUtility.Now+120;nextBind=bindUntil+900;return true;
        }
        public static bool Bound(Pawn p)=>p?.health?.hediffSet.hediffs.OfType<Hediff_TentacleBound>().Any(h=>h.BindingAlive)==true;
        public void ResolveBind()
        {
            if(!Active)return;
            for(int i=0;i<targets.Count&&i<marks.Count;i++)
            {
                var p=targets[i];if(p==null||!p.Spawned||p.Map!=Pawn.Map||p.Dead||p.Downed||!p.HostileTo(Pawn)||Bound(p)||p.Position.DistanceTo(marks[i])>1.5f)continue;
                // Keep one able rescuer even if another target went down during the warning.
                if(HuashenUtility.Enemies(Pawn,28).Count(x=>x.RaceProps.Humanlike&&!Bound(x))<2)break;
                var b=(Building_BindingTentacle)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("YJZ_BindingTentacle"));
                b.victim=p;b.master=Pawn;b.SetFaction(Pawn.Faction);GenSpawn.Spawn(b,p.Position,Pawn.Map);
                var h=(Hediff_TentacleBound)HediffMaker.MakeHediff(DefDatabase<HediffDef>.GetNamed("YJZ_TentacleBound"),p);h.binding=b;p.health.AddHediff(h);
                p.jobs?.StopAll();p.pather?.StopDead();bindings.Add(b);
                HuashenVfx.Emit(Pawn.Map,HuashenVfxKind.BindRise,b.DrawPos,b.DrawPos,2.35f,36,Pawn);
            }
            bindUntil=0;targets.Clear();marks.Clear();
        }
        public void ReleaseAll(){foreach(var b in bindings.ToList())if(b!=null&&!b.Destroyed)b.Destroy();bindings.Clear();}
        public override void CompTick()
        {
            if(!Active){ReleaseAll();bindUntil=sweepUntil=0;return;}
            if(Pawn.stances.stunner.Stunned){bindUntil=sweepUntil=0;return;}
            int now=HuashenUtility.Now;
            if(bindUntil>0&&now>=bindUntil)ResolveBind();
            if(now>=nextBind&&Pawn.IsHashIntervalTick(30))BeginBind();
            if(sweepUntil>0&&now>=sweepUntil)
            {
                sweepUntil=0;
                foreach(var p in HuashenUtility.Enemies(Pawn,6))
                {var d=p.DrawPos-Pawn.DrawPos;d.y=0;if(Vector3.Dot(d.normalized,sweepDirection)<.35f)continue;
                    p.TakeDamage(new DamageInfo(DamageDefOf.Cut,48,1.1f,-1,Pawn));
                    if(!p.Dead&&!p.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("YJZ_EntityTendonSnare")))p.health.AddHediff(DefDatabase<HediffDef>.GetNamed("YJZ_EntityTendonSnare"));}
                HuashenVfx.Emit(Pawn.Map,HuashenVfxKind.Sweep,Pawn.DrawPos,Pawn.DrawPos,10,28,Pawn,Mathf.Atan2(sweepDirection.x,sweepDirection.z)*Mathf.Rad2Deg);
            }
            if(now>=nextSweep&&Pawn.IsHashIntervalTick(30))
            {var p=HuashenUtility.Enemies(Pawn,6).FirstOrDefault();if(p!=null){sweepDirection=(p.DrawPos-Pawn.DrawPos).normalized;sweepUntil=now+90;nextSweep=now+540;}}
        }
        public override void PostDraw()
        {
            if(!Active)return;
            if(bindUntil>HuashenUtility.Now)for(int i=0;i<marks.Count;i++)HuashenVfx.DrawBindWarning(marks[i].ToVector3Shifted(),1-(bindUntil-HuashenUtility.Now)/120f,i+Pawn.thingIDNumber);
            if(sweepUntil>HuashenUtility.Now)HuashenVfx.DrawSweepWarning(this);
        }
        public override string CompInspectStringExtra()=>"化神级 · 群体捆绑 / 环肢横扫 / 汲血\n缚身触手须由友军击破；离开预警圈可躲避捆绑。";
    }
    public class Hediff_TentacleBound:Hediff
    {
        public Building_BindingTentacle binding;
        public bool BindingAlive=>binding!=null&&binding.Spawned&&!binding.Destroyed&&binding.victim==pawn&&pawn.Spawned&&binding.Map==pawn.Map&&binding.master?.Spawned==true&&!binding.master.Dead&&!binding.master.Downed;
        public override bool ShouldRemove=>!BindingAlive;
        public override void ExposeData(){base.ExposeData();Scribe_References.Look(ref binding,"binding");}
        public override void Tick(){base.Tick();if(BindingAlive)pawn.pather?.StopDead();}
    }
    public class Building_BindingTentacle:Building
    {
        public Pawn victim,master;
        public override void ExposeData(){base.ExposeData();Scribe_References.Look(ref victim,"victim");Scribe_References.Look(ref master,"master");}
        protected override void Tick()
        {
            base.Tick();
            if(victim==null||victim.Dead||!victim.Spawned||victim.Map!=Map||master==null||master.Dead||master.Downed||!master.Spawned||master.Map!=Map||victim.Position.DistanceTo(Position)>2){Destroy();return;}
            if(this.IsHashIntervalTick(60))victim.TakeDamage(new DamageInfo(DamageDefOf.Cut,4,.6f,-1,master));
        }
        protected override void DrawAt(Vector3 drawLoc,bool flip=false)=>HuashenVfx.DrawBinding(this,drawLoc);
        public override void Destroy(DestroyMode mode=DestroyMode.Vanish)
        {if(victim!=null)foreach(var h in victim.health.hediffSet.hediffs.OfType<Hediff_TentacleBound>().Where(h=>h.binding==this).ToList())victim.health.RemoveHediff(h);if(Spawned)HuashenVfx.Emit(Map,HuashenVfxKind.BindBreak,DrawPos,DrawPos,2.3f,50,master);base.Destroy(mode);}
    }
    [HarmonyPatch(typeof(Verb),nameof(Verb.TryStartCastOn),new[]{typeof(LocalTargetInfo),typeof(LocalTargetInfo),typeof(bool),typeof(bool),typeof(bool),typeof(bool)})]
    public static class Patch_HuashenBindingCast
    {static bool Prefix(Verb __instance,ref bool __result){if(!__instance.CasterIsPawn||!CompReincarnation.Bound(__instance.CasterPawn))return true;__result=false;return false;}}
    [HarmonyPatch(typeof(Pawn_PathFollower),nameof(Pawn_PathFollower.StartPath))]
    public static class Patch_HuashenBindingPath
    {static bool Prefix(Pawn ___pawn)=>!CompReincarnation.Bound(___pawn);}

    [HarmonyPatch(typeof(Thing),nameof(Thing.TakeDamage))]
    public static class Patch_WorldErosionDamage
    {
        static void Prefix(ref DamageInfo dinfo){if(!(dinfo.Instigator is Pawn p))return;var h=p.health?.hediffSet.hediffs.OfType<Hediff_WorldErosion>().FirstOrDefault();if(h!=null)dinfo.SetAmount(dinfo.Amount*(1-.6f*h.Severity));}
        static void Postfix(Thing __instance,DamageInfo dinfo,DamageWorker.DamageResult __result)
        {
            if(__result.totalDamageDealt<=0||!(dinfo.Instigator is Pawn p)||p.Dead||p.TryGetComp<CompReincarnation>()==null||!(__instance is Pawn victim)||victim==p||!victim.HostileTo(p))return;
            HuashenUtility.Heal(p,__result.totalDamageDealt*.5f);
            if(p.Spawned&&victim.Spawned&&p.Map==victim.Map){HuashenVfx.Emit(p.Map,HuashenVfxKind.FleshHit,victim.DrawPos,victim.DrawPos,1.3f,24,p);HuashenVfx.Emit(p.Map,HuashenVfxKind.Drain,victim.DrawPos,p.DrawPos,1,42,p);}
        }
    }

    public class CompProperties_WorldEnd:CompProperties
    {public CompProperties_WorldEnd():base(typeof(CompWorldEnd)) {}}
    public class CompWorldEnd:ThingComp
    {
        public const float Radius=22;
        public const int Threshold=9,ExposureTicks=1200,PopulationCap=24,SporeCap=12;
        public Pawn Pawn=>(Pawn)parent;
        public int kills,exposedUntil,nextSpawn,nextReinforce,nextWave,waveUntil;
        public bool initialized;
        public List<Pawn> brood=new List<Pawn>();
        public List<Building_WorldSpore> spores=new List<Building_WorldSpore>();
        public List<Pawn> waveHit=new List<Pawn>();
        public bool Active=>Pawn.Spawned&&!Pawn.Dead&&!Pawn.Downed;
        public bool Shielded=>Active&&HuashenUtility.Now>=exposedUntil;
        bool visualShieldKnown,visualShield;
        public override void PostSpawnSetup(bool respawningAfterLoad){base.PostSpawnSetup(respawningAfterLoad);Pawn.Map.GetComponent<MapComponent_HuashenVfx>().Register(this);visualShieldKnown=respawningAfterLoad;visualShield=Shielded;}
        public override void PostExposeData()
        {
            if(Scribe.mode==LoadSaveMode.Saving)Prune();
            Scribe_Values.Look(ref kills,"endKills");Scribe_Values.Look(ref exposedUntil,"endExposedUntil");Scribe_Values.Look(ref initialized,"endInitialized");
            Scribe_Values.Look(ref nextSpawn,"endNextSpawn");Scribe_Values.Look(ref nextReinforce,"endNextReinforce");Scribe_Values.Look(ref nextWave,"endNextWave");Scribe_Values.Look(ref waveUntil,"endWaveUntil");
            Scribe_Collections.Look(ref brood,"endBrood",LookMode.Reference);Scribe_Collections.Look(ref spores,"endSpores",LookMode.Reference);
            Scribe_Collections.Look(ref waveHit,"endWaveHit",LookMode.Reference);if(waveHit==null)waveHit=new List<Pawn>();
            if(brood==null)brood=new List<Pawn>();if(spores==null)spores=new List<Building_WorldSpore>();
            if(Scribe.mode==LoadSaveMode.PostLoadInit)Prune();
        }
        void Prune(){spores.RemoveAll(s=>s==null||s.Destroyed);brood.RemoveAll(p=>p==null||p.Dead||p.Destroyed);waveHit.RemoveAll(p=>p==null||p.Destroyed);}
        public Pawn SpawnBrood(IntVec3 cell,int role)
        {
            brood.RemoveAll(p=>p==null||p.Dead||p.Destroyed);
            if(!Active||brood.Count>=PopulationCap||!cell.InBounds(Pawn.Map)||!cell.Standable(Pawn.Map))return null;
            var p=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("YJZ_Entity_"+YunjianziEntities.Ids[role]),Pawn.Faction);
            p.TryGetComp<CompYunjianziEntity>().broodMaster=Pawn;
            if(Pawn.Map.Tile.LayerDef.isSpace)p.health.AddHediff(DefDatabase<HediffDef>.GetNamed("YJZ_EntityVoidAdaptation"));
            GenSpawn.Spawn(p,cell,Pawn.Map);brood.Add(p);
            var lord=Pawn.GetLord();if(lord!=null)lord.AddPawn(p);
            else LordMaker.MakeNewLord(Pawn.Faction,new LordJob_AssaultColony(Pawn.Faction,canKidnap:false,canTimeoutOrFlee:false,canSteal:false),Pawn.Map,new[]{p});
            var story=GameComponent_YunjianziPursuit.Instance;
            if(story!=null)foreach(var n in story.nodes.Where(n=>n.entityBoss==Pawn))foreach(var w in n.waves.Where(w=>w.enemies.Contains(Pawn)))w.enemies.Add(p);
            return p;
        }
        public IntVec3 SpawnCell()=>GenRadial.RadialCellsAround(Pawn.Position,Radius-2,true).Where(c=>c.InBounds(Pawn.Map)&&c.Standable(Pawn.Map)&&c.GetEdifice(Pawn.Map)==null&&c.GetFirstPawn(Pawn.Map)==null&&c.DistanceTo(Pawn.Position)>5).InRandomOrder().DefaultIfEmpty(IntVec3.Invalid).First();
        public void NotifyBroodKilled(Pawn pawn)
        {
            if(!brood.Remove(pawn)||!pawn.Dead||!Shielded)return;
            kills+=YunjianziEntityRules.IsMedium(pawn.TryGetComp<CompYunjianziEntity>()?.Role??-1)?3:1;
            if(kills>=Threshold){kills=0;exposedUntil=HuashenUtility.Now+ExposureTicks;Pawn.flight?.ForceLand();waveUntil=0;visualShield=false;visualShieldKnown=true;HuashenVfx.Emit(Pawn.Map,HuashenVfxKind.Expose,Pawn.DrawPos,Pawn.DrawPos,9,75,Pawn);}
        }
        public void ClearField(){foreach(var s in spores.ToList())if(s!=null&&!s.Destroyed)s.Destroy();spores.Clear();}
        public override void PostPreApplyDamage(ref DamageInfo info,out bool absorbed)
        {
            absorbed=Shielded;
            if(absorbed){if(info.Amount>0){var dir=(info.Instigator?.DrawPos??Pawn.DrawPos+Vector3.forward)-Pawn.DrawPos;dir.y=0;HuashenVfx.Emit(Pawn.Map,HuashenVfxKind.ShieldHit,Pawn.DrawPos+dir.normalized*3.6f,Pawn.DrawPos,2.1f,30,Pawn);}info.SetAmount(0);}
            else info.SetAmount(info.Amount*1.25f);
        }
        public override void CompTick()
        {
            Prune();
            if(!Active){ClearField();return;}
            int now=HuashenUtility.Now;
            if(Shielded&&(!visualShieldKnown||!visualShield))HuashenVfx.Emit(Pawn.Map,HuashenVfxKind.Ascend,Pawn.DrawPos,Pawn.DrawPos,9,75,Pawn);
            visualShield=Shielded;visualShieldKnown=true;
            if(!initialized){initialized=true;for(int i=0;i<14;i++){var cell=SpawnCell();if(cell.IsValid)SpawnBrood(cell,i==0?5:i==1?6:Rand.Range(0,5));}nextSpawn=now+240;nextReinforce=now+900;}
            if(!Shielded){Pawn.flight?.ForceLand();return;}
            if(!Pawn.Flying)Pawn.flight?.StartFlying();
            if(Pawn.IsHashIntervalTick(60))foreach(var p in HuashenUtility.Enemies(Pawn,Radius))
            {var def=DefDatabase<HediffDef>.GetNamed("YJZ_WorldErosion");var h=p.health.hediffSet.GetFirstHediffOfDef(def)??p.health.AddHediff(def);h.Severity=Math.Min(1,h.Severity+.025f);((Hediff_WorldErosion)h).lastExposure=now;HuashenResistance.ErodeShield(p,h.Severity);}
            spores.RemoveAll(s=>s==null||s.Destroyed);brood.RemoveAll(p=>p==null||p.Dead||p.Destroyed);
            if(now>=nextSpawn){nextSpawn=now+300;for(int i=0;i<2&&spores.Count<SporeCap;i++){var cell=SpawnCell();if(!cell.IsValid||cell.GetThingList(Pawn.Map).Any(t=>t.def.category==ThingCategory.Item||t is Building_WorldSpore))continue;var s=(Building_WorldSpore)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("YJZ_WorldSpore"));s.master=Pawn;s.born=now;s.SetFaction(Pawn.Faction);GenSpawn.Spawn(s,cell,Pawn.Map);spores.Add(s);}}
            if(now>=nextReinforce){nextReinforce=now+900;for(int i=0;i<3;i++){var c=SpawnCell();if(c.IsValid)SpawnBrood(c,Rand.Range(0,5));}}
            if(Pawn.stances.stunner.Stunned){waveUntil=0;return;}
            if(now>=nextWave&&waveUntil==0&&HuashenUtility.Enemies(Pawn,15).Count>0){waveUntil=now+180;nextWave=now+900;waveHit.Clear();}
            if(waveUntil>0&&waveUntil-now<=60)
            {
                float radius=4+11*Mathf.Clamp01(1-(waveUntil-now)/60f);
                foreach(var p in HuashenUtility.Enemies(Pawn,radius).Where(p=>!waveHit.Contains(p)&&p.Position.DistanceTo(Pawn.Position)>=Math.Max(4,radius-.5f)))
                {waveHit.Add(p);p.TakeDamage(new DamageInfo(DamageDefOf.Blunt,30,.8f,-1,Pawn));if(!p.Dead&&!p.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("YJZ_EntityTendonSnare")))p.health.AddHediff(DefDatabase<HediffDef>.GetNamed("YJZ_EntityTendonSnare"));}
                if(now>=waveUntil){waveUntil=0;waveHit.Clear();}
            }
        }
        public override string CompInspectStringExtra()=>Shielded?$"化神级 · 悬浮无敌\n破盾进度 {kills}/{Threshold}（小型1，中型3）\n领域：停留叠加侵蚀；离开后逐渐恢复\n邪物 {brood.Count}/{PopulationCap} · 孢子 {spores.Count}/{SporeCap}":$"核心暴露：{Math.Max(0,exposedUntil-HuashenUtility.Now)/60f:F1} 秒\n承伤提高25%；暂停繁殖和领域侵蚀";
    }
    public class Building_WorldSpore:Building
    {
        public Pawn master;public int born;
        bool hatched;
        public override void ExposeData(){base.ExposeData();Scribe_References.Look(ref master,"master");Scribe_Values.Look(ref born,"born");}
        public override void SpawnSetup(Map map,bool respawningAfterLoad){base.SpawnSetup(map,respawningAfterLoad);if(!respawningAfterLoad)HuashenVfx.Emit(map,HuashenVfxKind.SeedFall,DrawPos,DrawPos,1,36,master);}
        protected override void Tick(){base.Tick();var c=master?.TryGetComp<CompWorldEnd>();if(c==null||!c.Active||master.Map!=Map){Destroy();return;}if(!c.Shielded){born++;return;}if(HuashenUtility.Now-born>=900&&this.IsHashIntervalTick(60)&&c.SpawnBrood(Position,Rand.Range(0,5))!=null){hatched=true;Destroy();}}
        protected override void DrawAt(Vector3 drawLoc,bool flip=false)=>HuashenVfx.DrawSpore(this,drawLoc);
        public override void Destroy(DestroyMode mode=DestroyMode.Vanish){if(Spawned)HuashenVfx.Emit(Map,hatched?HuashenVfxKind.Hatch:HuashenVfxKind.SporeCrush,DrawPos,DrawPos,2.2f,60,master);base.Destroy(mode);}
        public override string GetInspectString()=>base.GetInspectString()+$"\n孵化倒计时：{Math.Max(0,900-(HuashenUtility.Now-born))/60f:F1} 秒";
    }
    public class Hediff_WorldErosion:Hediff
    {
        public int lastExposure;
        public override void PostAdd(DamageInfo? dinfo){base.PostAdd(dinfo);if(pawn.Spawned)pawn.Map.GetComponent<MapComponent_HuashenVfx>().Register(this);}
        public override void ExposeData(){base.ExposeData();Scribe_Values.Look(ref lastExposure,"lastExposure");}
        public override void Tick(){base.Tick();if(pawn.Spawned&&pawn.IsHashIntervalTick(60))pawn.Map.GetComponent<MapComponent_HuashenVfx>().Register(this);if(HuashenUtility.Now-lastExposure>90)Severity=Math.Max(0,Severity-.0005f);}
        public override bool ShouldRemove=>Severity<=0;
    }
    [HarmonyPatch(typeof(Pawn_FlightTracker),nameof(Pawn_FlightTracker.FlightTick))]
    public static class Patch_WorldFlightTicks{static void Prefix(Pawn ___pawn,ref int ___flyingTicks){if(___pawn.TryGetComp<CompWorldEnd>()?.Shielded==true)___flyingTicks=-1;}}
    [HarmonyPatch(typeof(Pawn_FlightTracker),"get_CanFlyNow")]
    public static class Patch_WorldExposureGrounded{static void Postfix(Pawn ___pawn,ref bool __result){var c=___pawn.TryGetComp<CompWorldEnd>();if(c!=null&&!c.Shielded)__result=false;}}
    [HarmonyPatch(typeof(Pawn_FlightTracker),nameof(Pawn_FlightTracker.ForceLand))]
    public static class Patch_WorldFlightLand{static bool Prefix(Pawn ___pawn)=>___pawn.TryGetComp<CompWorldEnd>()?.Shielded!=true;}
    [HarmonyPatch(typeof(Pawn_FlightTracker),nameof(Pawn_FlightTracker.Notify_JobStarted))]
    public static class Patch_WorldFlightJobs{static bool Prefix(Pawn ___pawn,Job job){if(___pawn.TryGetComp<CompWorldEnd>()?.Shielded!=true)return true;job.flying=true;return false;}}
}
