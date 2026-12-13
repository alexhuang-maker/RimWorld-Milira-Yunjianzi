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
    public class CompProperties_Jellyfish:CompProperties
    {public CompProperties_Jellyfish():base(typeof(CompJellyfish)) {}}
    public class CompJellyfish:ThingComp
    {
        public bool initialized,collapsed;
        public int killedMask,deployedMask;
        public List<Pawn> companions=new List<Pawn>();
        public Pawn Pawn=>(Pawn)parent;
        public bool Airborne=>!collapsed&&!Pawn.Dead;
        public int Remaining=>3-((killedMask&1)!=0?1:0)-((killedMask&2)!=0?1:0)-((killedMask&4)!=0?1:0);
        public override void PostExposeData()
        {
            Scribe_Values.Look(ref initialized,"jellyInitialized");Scribe_Values.Look(ref collapsed,"jellyCollapsed");
            Scribe_Values.Look(ref killedMask,"jellyKilledMask");Scribe_Values.Look(ref deployedMask,"jellyDeployedMask");
            Scribe_Collections.Look(ref companions,"jellyCompanions",LookMode.Reference);
            if(Scribe.mode==LoadSaveMode.PostLoadInit&&companions==null)companions=new List<Pawn>();
        }
        public void EnsureCompanions()
        {
            if(initialized||collapsed)return;
            // Three independent draws, with replacement. Never reroll a surviving companion.
            while(companions.Count<3)
            {
                int slot=companions.Count;int role=Rand.Range(0,5);
                var p=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("YJZ_Entity_"+YunjianziEntities.Ids[role]),Pawn.Faction??Faction.OfEntities);
                var c=p.TryGetComp<CompYunjianziEntity>();c.jellyMaster=Pawn;c.jellySlot=slot;
                p.health.AddHediff(DefDatabase<HediffDef>.GetNamed("YJZ_JellyBond"));
                companions.Add(p);
            }
            initialized=true;
        }
        public void OnPawnSpawned(bool respawningAfterLoad)
        {
            if(collapsed){EnsureCollapsed();return;}
            Pawn.flight?.StartFlying();
            if(!initialized){EnsureCompanions();DeployCompanions();}
        }
        public void DeployCompanions()
        {
            if(!Pawn.Spawned||collapsed)return;
            var map=Pawn.Map;
            foreach(var pair in companions.Select((p,i)=>new{p,i}))
            {
                var p=pair.p;if(p==null||p.Dead||(killedMask&(1<<pair.i))!=0)continue;
                if(p.Spawned){deployedMask|=1<<pair.i;continue;}
                // A captured/caravan-held or previously deployed companion is never teleported or cloned.
                if((deployedMask&(1<<pair.i))!=0||p.holdingOwner!=null)continue;
                var cells=GenRadial.RadialCellsAround(Pawn.Position,7,true).Where(c=>c.InBounds(map)&&c.Standable(map)&&c.GetFirstPawn(map)==null).ToList();
                if(cells.Count==0)continue;
                GenSpawn.Spawn(p,cells.RandomElement(),map);deployedMask|=1<<pair.i;
                if(Pawn.GetLord()!=null&&p.GetLord()==null)Pawn.GetLord().AddPawn(p);
            }
            if(Pawn.GetLord()==null&&Pawn.Faction!=null&&Pawn.Faction!=Faction.OfPlayer)
                LordMaker.MakeNewLord(Pawn.Faction,new LordJob_AssaultColony(Pawn.Faction,canKidnap:false,canTimeoutOrFlee:false,canSteal:false),map,
                    companions.Where(p=>p!=null&&p.Spawned&&p.Map==map).Concat(new[]{Pawn}).ToList());
        }
        public void NotifyCompanionKilled(Pawn companion,int slot)
        {
            if(slot<0||slot>=companions.Count||companions[slot]!=companion||!companion.Dead)return;
            killedMask|=1<<slot;
            if(killedMask==7)Collapse();
        }
        public void Collapse()
        {
            if(collapsed||!initialized||killedMask!=7||Pawn.Dead)return;
            collapsed=true;
            // Land on solid ground even if the last bond breaks while hovering over water or orbital void.
            if(Pawn.Spawned&&!Pawn.Position.Standable(Pawn.Map))
            {
                var cell=Pawn.Map.AllCells.Where(c=>c.Standable(Pawn.Map)).OrderBy(c=>c.DistanceToSquared(Pawn.Position)).DefaultIfEmpty(IntVec3.Invalid).First();
                if(cell.IsValid){Pawn.Position=cell;Pawn.Notify_Teleported();}
            }
            EnsureCollapsed();Pawn.Drawer.renderer.SetAllGraphicsDirty();
            if(Pawn.Spawned)
            {
                EntityVisuals.Pulse(Pawn.Map,Pawn.DrawPos,1.4f);
                Messages.Message("缚生浮母的三道共生联系已断绝：它已坠地瘫痪，现在可以被击杀。",Pawn,MessageTypeDefOf.NeutralEvent);
            }
        }
        void EnsureCollapsed()
        {
            Pawn.flight?.ForceLand();Pawn.pather?.StopDead();
            var def=DefDatabase<HediffDef>.GetNamed("YJZ_JellyCollapse");
            if(!Pawn.health.hediffSet.HasHediff(def))Pawn.health.AddHediff(def);
            Pawn.stances?.stunner.StunFor(120,null,addBattleLog:false,showMote:true,disableRotation:true);
        }
        public override void CompTick()
        {
            if(!Pawn.Spawned||Pawn.Dead)return;
            if(collapsed){if(Pawn.IsHashIntervalTick(60))EnsureCollapsed();return;}
            if(!Pawn.Flying)Pawn.flight?.StartFlying();
            if(!Pawn.IsHashIntervalTick(30))return;
            EnsureCompanions();DeployCompanions();
            for(int i=0;i<companions.Count;i++)if(companions[i]?.Dead==true)NotifyCompanionKilled(companions[i],i);
        }
        public override void PostPreApplyDamage(ref DamageInfo dinfo,out bool absorbed)
        {absorbed=Airborne;if(absorbed)dinfo.SetAmount(0);}
        public override string CompInspectStringExtra()=>collapsed?"共生断绝：永久眩晕、瘫倒；无敌已解除":$"悬浮无敌 · 伴生邪物 {Remaining}/3\n击杀全部三只伴生邪物后，本体才会坠地并失去无敌。";
    }
    public class JobGiver_YunjianziJellyfish:ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            var c=pawn.TryGetComp<CompJellyfish>();if(c==null||!c.Airborne||pawn.Downed)return null;
            var nearby=c.companions.Where(p=>p!=null&&!p.Dead&&p.Spawned&&p.Map==pawn.Map).ToList();
            IntVec3 center=nearby.Count==0?pawn.Position:new IntVec3((int)nearby.Average(p=>p.Position.x),0,(int)nearby.Average(p=>p.Position.z));
            var cells=GenRadial.RadialCellsAround(center,5,true).Where(x=>x.InBounds(pawn.Map)&&x.Standable(pawn.Map)&&pawn.CanReach(x,PathEndMode.OnCell,Danger.Deadly)).ToList();
            if(cells.Count==0)return null;
            var job=JobMaker.MakeJob(JobDefOf.Goto,cells.RandomElement());job.expiryInterval=180;job.checkOverrideOnExpire=true;job.flying=true;
            return job;
        }
    }
    [HarmonyPatch(typeof(Pawn_FlightTracker),nameof(Pawn_FlightTracker.FlightTick))]
    public static class Patch_JellyFlightDuration
    {static void Prefix(Pawn ___pawn,ref int ___flyingTicks){if(___pawn.TryGetComp<CompJellyfish>()?.Airborne==true)___flyingTicks=-1;}}
    [HarmonyPatch(typeof(Pawn_FlightTracker),nameof(Pawn_FlightTracker.Notify_JobStarted))]
    public static class Patch_JellyFlightJobs
    {static bool Prefix(Pawn ___pawn,Job job){if(___pawn.TryGetComp<CompJellyfish>()?.Airborne!=true)return true;job.flying=true;return false;}}
    [HarmonyPatch(typeof(Pawn_FlightTracker),nameof(Pawn_FlightTracker.ForceLand))]
    public static class Patch_JellyFlightLanding
    {static bool Prefix(Pawn ___pawn)=>___pawn.TryGetComp<CompJellyfish>()?.Airborne!=true;}
    [HarmonyPatch(typeof(Pawn_FlightTracker),"get_CanFlyNow")]
    public static class Patch_JellyNoRecovery
    {static void Postfix(Pawn ___pawn,ref bool __result){if(___pawn.TryGetComp<CompJellyfish>()?.collapsed==true)__result=false;}}
    public class PawnRenderNode_Jellyfish:PawnRenderNode_AnimalPart
    {
        public PawnRenderNode_Jellyfish(Pawn pawn,PawnRenderNodeProperties props,PawnRenderTree tree):base(pawn,props,tree){}
        public override Graphic GraphicFor(Pawn pawn)=>pawn.TryGetComp<CompJellyfish>()?.collapsed==true?
            GraphicDatabase.Get<Graphic_YunjianziEntity>("Yunjianzi/Entities/JellyfishCollapsed",ShaderDatabase.Cutout,new Vector2(3.8f,3.8f),Color.white):base.GraphicFor(pawn);
    }
    [HarmonyPatch(typeof(PawnRenderer),nameof(PawnRenderer.BodyAngle))]
    public static class Patch_JellyCollapsedGraphicAngle
    {static void Postfix(Pawn ___pawn,ref float __result){if(___pawn.TryGetComp<CompJellyfish>()?.collapsed==true)__result=0;}}
    public class MapComponent_YunjianziJellyLinks:MapComponent
    {
        static readonly Material Mark=SolidColorMaterials.SimpleSolidColorMaterial(new Color(.84f,.55f,1f,1f));
        static readonly Material Thread=SolidColorMaterials.SimpleSolidColorMaterial(new Color(.65f,.35f,.82f,.4f));
        static Mesh gem;
        static Mesh Gem
        {
            get
            {
                if(gem!=null)return gem;gem=new Mesh();
                gem.vertices=new[]{new Vector3(0,0,.5f),new Vector3(.35f,0,0),new Vector3(0,0,-.5f),new Vector3(-.35f,0,0)};
                gem.triangles=new[]{0,1,2,0,2,3};gem.RecalculateNormals();return gem;
            }
        }
        public MapComponent_YunjianziJellyLinks(Map map):base(map){}
        public override void MapComponentUpdate()
        {
            if(Find.CurrentMap!=map)return;
            foreach(var p in map.mapPawns.AllPawnsSpawned)
            {
                var bond=p.TryGetComp<CompYunjianziEntity>();var master=bond?.jellyMaster;
                if(master==null||p.Dead||p.Position.Fogged(map)||master.TryGetComp<CompJellyfish>()?.Airborne!=true)continue;
                Vector3 at=p.DrawPos;at.y=AltitudeLayer.MetaOverlays.AltitudeFor();
                float pulse=1+.08f*Mathf.Sin(Find.TickManager.TicksGame*.08f);
                for(int i=0;i<3;i++)
                {
                    var loc=at+new Vector3((i-1)*.32f,0,1.15f+(i==1?.18f:0));
                    Graphics.DrawMesh(Gem,Matrix4x4.TRS(loc,Quaternion.identity,new Vector3(.42f,1,.42f)*pulse),Mark,0);
                }
                for(int i=0;i<16;i++)
                {
                    float a=i*Mathf.PI/8,b=(i+1)*Mathf.PI/8;
                    GenDraw.DrawLineBetween(at+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.68f,at+new Vector3(Mathf.Cos(b),0,Mathf.Sin(b))*.68f,Mark,.035f);
                }
                if(master.Spawned&&master.Map==map&&!master.Position.Fogged(map))
                    GenDraw.DrawLineBetween(master.DrawPos.WithY(at.y)+new Vector3(0,0,.65f),at+new Vector3(0,0,.65f),Thread,.035f);
            }
        }
    }
}
