using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public class CompProperties_Truth : CompProperties
    { public CompProperties_Truth():base(typeof(CompTruth)){} }

    public class CompTruth : ThingComp
    {
        public float triangle=360,square=480,circle=300,complete;
        public int exposedUntil,nextMend,mendUntil,nextScan,scanUntil,scanShape=-1,copyUntil,copyType=-1;
        public bool secondPhase;
        public Pawn scanTarget;
        public IntVec3 strike=IntVec3.Invalid;
        public int strikeUntil,nextStrike,triangleWeakUntil;
        public Pawn Pawn=>(Pawn)parent;
        public bool Active=>Pawn.Spawned && !Pawn.Dead && !Pawn.Downed;
        public bool Vulnerable=>Now<exposedUntil;
        // The outer exclusion field has no hit points and never falls with the inner shields.
        public bool BarrierActive=>Active;
        public int Now=>Find.TickManager.TicksGame;
        public float Radius=>Pawn.TryGetComp<CompTruthBarrier>().Props.radius;
        public bool Has(int shape)=>secondPhase?complete>0:(shape==0?triangle:shape==1?square:circle)>0;
        internal bool StoneLit(int i)=>(scanUntil>Now&&scanShape==i)||(i==2&&mendUntil>Now)||
            (i==0&&triangleWeakUntil>Now)||(secondPhase&&i==(Now/240)%3);
        public Vector3 Center=>Pawn.Position.ToVector3Shifted();
        public bool Outside(Vector3 pos)=>TruthRules.Outside(pos.x-Center.x,pos.z-Center.z,Radius);
        public override void PostExposeData()
        {
            Scribe_Values.Look(ref triangle,"truthTriangle",360);Scribe_Values.Look(ref square,"truthSquare",480);
            Scribe_Values.Look(ref circle,"truthCircle",300);Scribe_Values.Look(ref complete,"truthComplete");
            Scribe_Values.Look(ref secondPhase,"truthPhase");Scribe_Values.Look(ref exposedUntil,"truthExposed");
            Scribe_Values.Look(ref nextMend,"truthNextMend");Scribe_Values.Look(ref mendUntil,"truthMend");
            Scribe_Values.Look(ref nextScan,"truthNextScan");Scribe_Values.Look(ref scanUntil,"truthScan");
            Scribe_Values.Look(ref scanShape,"truthScanShape",-1);Scribe_Values.Look(ref copyUntil,"truthCopyUntil");
            Scribe_Values.Look(ref copyType,"truthCopyType",-1);Scribe_References.Look(ref scanTarget,"truthTarget");
            Scribe_Values.Look(ref strike,"truthStrike",IntVec3.Invalid);Scribe_Values.Look(ref strikeUntil,"truthStrikeUntil");
            Scribe_Values.Look(ref nextStrike,"truthNextStrike");
            Scribe_Values.Look(ref triangleWeakUntil,"truthTriangleWeak");
        }
        public override void CompTick()
        {
            if(!Active){scanUntil=mendUntil=strikeUntil=0;return;}
            if(Pawn.stances?.stunner.Stunned==true){scanUntil=mendUntil=strikeUntil=0;return;}
            if(!secondPhase && Pawn.health.summaryHealth.SummaryHealthPercent<=.5f)
            {secondPhase=true;complete=600;exposedUntil=0;Flash();}
            if(exposedUntil>0 && Now>=exposedUntil)
            {
                exposedUntil=0;
                if(secondPhase)complete=300;
                else {triangle=180;square=240;circle=150;}
                BossVfx.Emit(Pawn.Map,BossVfxKind.TruthRebuild,Pawn.DrawPos,Pawn.DrawPos,2.2f,72,1,Pawn);
            }
            if(Vulnerable)return;
            if(mendUntil>0 && Now>=mendUntil)
            {
                mendUntil=0;
                if(Has(2))
                {
                    if(secondPhase)complete=Math.Min(600,complete+60);
                    else {if(triangle>0)triangle=Math.Min(360,triangle+45);if(square>0)square=Math.Min(480,square+45);}
                    BossVfx.Emit(Pawn.Map,BossVfxKind.TruthMend,BossVfx.Stone(this,2),Pawn.DrawPos,.9f,50,2,Pawn);
                }
            }
            if(Now>=nextMend && Has(2)){nextMend=Now+600;mendUntil=Now+90;}
            if(scanUntil>0 && Now>=scanUntil)
            {
                scanUntil=0;
                if(scanTarget!=null && scanTarget.Spawned && !scanTarget.Dead && scanTarget.Map==Pawn.Map
                    && !Outside(scanTarget.DrawPos) && Has(scanShape) && Beneficial(scanTarget)!=null)
                {copyType=scanShape;copyUntil=Now+600;BossVfx.Emit(Pawn.Map,BossVfxKind.TruthCopy,scanTarget.DrawPos+new Vector3(0,0,.65f),BossVfx.Stone(this,scanShape),1,48,scanShape,Pawn);}
            }
            if(Now>=nextScan && parent.IsHashIntervalTick(30))
            {
                nextScan=Now+900;
                scanTarget=Pawn.Map.mapPawns.AllPawnsSpawned.FirstOrDefault(p=>p.HostileTo(Pawn)&&!p.Dead&&!p.Downed
                    && !Outside(p.DrawPos) && GenSight.LineOfSight(Pawn.Position,p.Position,Pawn.Map) && Beneficial(p)!=null);
                if(scanTarget!=null)
                {
                    scanShape=Classify(Beneficial(scanTarget));
                    if(Has(scanShape))scanUntil=Now+120;
                }
            }
            if(strikeUntil>0 && Now>=strikeUntil)
            {
                strikeUntil=0;
                if(strike.InBounds(Pawn.Map))
                {
                    bool hit=false;
                    foreach(var p in Pawn.Map.mapPawns.AllPawnsSpawned.Where(p=>!p.Dead&&p.HostileTo(Pawn)
                        && p.Position.DistanceTo(strike)<=2.3f && GenSight.LineOfSight(Pawn.Position,p.Position,Pawn.Map)).ToList())
                    {hit=true;p.TakeDamage(new DamageInfo(DamageDefOf.Cut,32,.8f,-1,Pawn));}
                    if(!hit)triangleWeakUntil=Now+120;
                    BossVfx.Emit(Pawn.Map,BossVfxKind.TruthStrike,strike.ToVector3Shifted(),Pawn.DrawPos,2.3f,48,0,Pawn);
                }
            }
            if(Now>=nextStrike && parent.IsHashIntervalTick(30))
            {
                var p=Pawn.Map.mapPawns.AllPawnsSpawned.Where(p=>p.HostileTo(Pawn)&&!p.Dead&&!p.Downed
                    && !Outside(p.DrawPos)&&GenSight.LineOfSight(Pawn.Position,p.Position,Pawn.Map))
                    .OrderBy(p=>p.Position.DistanceToSquared(Pawn.Position)).FirstOrDefault();
                if(p!=null){strike=p.Position;strikeUntil=Now+90;nextStrike=Now+(secondPhase?360:480);}
            }
        }
        static Hediff Beneficial(Pawn p)=>p.health.hediffSet.hediffs.FirstOrDefault(h=>!h.def.isBad
            && h.TryGetComp<HediffComp_Disappears>()!=null && h.CurStage!=null
            && ((h.CurStage.statOffsets?.Any(s=>s.value>0)??false)||(h.CurStage.statFactors?.Any(s=>s.value>1)??false)));
        static int Classify(Hediff h)
        {
            string names=string.Join(" ",(h.CurStage.statOffsets??new System.Collections.Generic.List<StatModifier>()).Select(s=>s.stat.defName)
                .Concat((h.CurStage.statFactors??new System.Collections.Generic.List<StatModifier>()).Select(s=>s.stat.defName)));
            return names.Contains("Armor")?1:names.Contains("Healing")?2:0;
        }
        public float AttackFactor=> (Has(0)?1.35f:1f)*(copyUntil>Now&&copyType==0?1.25f:1f);
        public void Flash()=>BossVfx.Emit(Pawn.Map,Vulnerable?BossVfxKind.TruthBreak:BossVfxKind.TruthRebuild,Pawn.DrawPos,Pawn.DrawPos,2.5f,70,1,Pawn);
        public override void PostPreApplyDamage(ref DamageInfo dinfo,out bool absorbed)
        {
            absorbed=false;if(!Active||dinfo.Amount<=0)return;
            if(Vulnerable){dinfo.SetAmount(dinfo.Amount*1.35f);return;}
            // Fixed world-facing sectors make deliberate positioning possible even as the pawn turns.
            Vector3 delta=(dinfo.Instigator?.Position.ToVector3Shifted()??Center+Vector3.forward)-Center;
            float angle=Mathf.Repeat(Mathf.Atan2(delta.z,delta.x)*Mathf.Rad2Deg,360);
            int shape=(int)(angle/120);
            float multiplier=(shape==2&&mendUntil>Now)||(scanUntil>Now&&shape==scanShape)?2f:1f;
            if(shape==0 && triangleWeakUntil>Now)multiplier=Math.Max(multiplier,1.5f);
            float corner=Mathf.Repeat(angle-(-Now*.12f+60),90);
            if(shape==1 && (corner<12||corner>78))multiplier=Math.Max(multiplier,1.5f);
            if(secondPhase && shape==(Now/240)%3)multiplier=Math.Max(multiplier,1.5f);
            bool hadShield=Has(shape);
            float remaining=dinfo.Amount;
            if(secondPhase)remaining=TruthRules.Absorb(ref complete,remaining,multiplier);
            else if(shape==0)remaining=TruthRules.Absorb(ref triangle,remaining,multiplier);
            else if(shape==1)remaining=TruthRules.Absorb(ref square,remaining,multiplier);
            else remaining=TruthRules.Absorb(ref circle,remaining,multiplier);
            if(hadShield)BossVfx.Emit(Pawn.Map,Has(shape)?BossVfxKind.TruthHit:BossVfxKind.TruthBreak,Has(shape)?Center+delta.normalized*1.9f:BossVfx.Stone(this,shape),Center,Has(shape)?.75f:1.2f,Has(shape)?24:55,shape,Pawn);
            if(!Has(2))mendUntil=0;
            if(scanUntil>0&&!Has(scanShape))
            {
                scanUntil=0;
                if(scanTarget!=null&&!scanTarget.Dead)
                {
                    var def=DefDatabase<HediffDef>.GetNamed("YJZ_TruthInsight");
                    var existing=scanTarget.health.hediffSet.GetFirstHediffOfDef(def);
                    if(existing!=null)scanTarget.health.RemoveHediff(existing);
                    scanTarget.health.AddHediff(def);
                    if(scanTarget.Spawned&&scanTarget.Map==Pawn.Map)BossVfx.Emit(Pawn.Map,BossVfxKind.TruthInterrupt,BossVfx.Stone(this,scanShape),scanTarget.DrawPos+new Vector3(0,0,.65f),1,50,scanShape,Pawn);
                }
            }
            if((secondPhase?complete:triangle+square+circle)<=0)
            {exposedUntil=Now+450;scanUntil=mendUntil=strikeUntil=0;copyUntil=0;Flash();}
            if(Has(1))remaining*=.8f;
            if(copyUntil>Now&&copyType==1)remaining*=.8f;
            if(copyUntil>Now&&copyType==2&&Has(2))
            {if(secondPhase)complete=Math.Min(600,complete+remaining*.1f);else circle=Math.Min(300,circle+remaining*.1f);}
            dinfo.SetAmount(remaining);absorbed=remaining<=0;
        }
        public override string CompInspectStringExtra()=>
            $"隔绝领域：不可击碎 · 半径 {Radius:0.#} 格（百机长 ×2）\n"+
            (Vulnerable?$"公理崩解：{(exposedUntil-Now)/60f:0.0} 秒":secondPhase?$"完备之盾：{complete:0}/600":$"锐理 {triangle:0} · 恒理 {square:0} · 复理 {circle:0}")+
            "\n进入领域，按方位击破几何构件；发光构件承受更多护盾伤害。";
        public override void PostDraw()
        {
            if(!Active)return;
            for(int i=0;i<3;i++)
            {
                if(!Has(i))continue;
                TruthVisuals.StoneFrame(BossVfx.Stone(this,i),i,Pawn.Rotation,StoneLit(i));
            }
            BossVfx.DrawTruth(this);
        }
    }
    public class CompProperties_TruthBarrier:CompProperties_ProjectileInterceptor
    { public CompProperties_TruthBarrier(){compClass=typeof(CompTruthBarrier);radius=12;hitPoints=-1;interceptGroundProjectiles=interceptAirProjectiles=true;drawWithNoSelection=true;minIdleAlpha=.11f;color=new Color(.66f,.10f,.17f);} }
    public class CompTruthBarrier:CompProjectileInterceptor
    {
        public CompTruth Truth=>parent.TryGetComp<CompTruth>();
        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            // Copy properties before changing radius: never mutate another pawn's shared Def.
            var source=DefDatabase<ThingDef>.GetNamedSilentFail("Mech_Centurion")?.GetCompProperties<CompProperties_ProjectileInterceptor>();
            props=new CompProperties_TruthBarrier{radius=(source?.radius??6)*TruthRules.RadiusMultiplier};
        }
        public override void PostDraw()
        {
            // Keep interception intact, but draw the boundary below the pawns.
            var c=Truth;
            if(c?.BarrierActive==true&&!c.Pawn.Position.Fogged(c.Pawn.Map))BossVfx.TruthEdge(c);
        }
        public override string CompInspectStringExtra()=>null;
    }
    [HarmonyPatch(typeof(CompProjectileInterceptor),"Active",MethodType.Getter)]
    public static class TruthBarrierActive
    {
        static bool Prefix(CompProjectileInterceptor __instance,ref bool __result)
        {
            if(!(__instance is CompTruthBarrier b))return true;
            __result=b.Truth?.BarrierActive==true;return false;
        }
    }
    [HarmonyPatch(typeof(CompProjectileInterceptor),nameof(CompProjectileInterceptor.CheckIntercept))]
    public static class TruthProjectileBoundary
    {
        static bool Prefix(CompProjectileInterceptor __instance,Vector3 lastExactPos,Vector3 newExactPos,ref bool __result)
        {
            if(!(__instance is CompTruthBarrier barrier))return true;
            var c=barrier.Truth;__result=false;
            if(c?.BarrierActive==true)
            {
                var a=lastExactPos-c.Center;var b=newExactPos-c.Center;
                __result=TruthRules.Crosses(a.x,a.z,b.x,b.z,c.Radius);
                if(__result)BossVfx.BoundaryHit(c,lastExactPos,newExactPos);
            }
            return false;
        }
    }
    public static class TruthBoundary
    {
        [ThreadStatic] public static bool SpatiallyResolved;
        public static bool Blocks(Map map,Vector3 destination,Vector3 origin)
        {
            if(map==null)return false;
            foreach(var thing in map.listerThings.ThingsInGroup(ThingRequestGroup.ProjectileInterceptor))
            {
                var truth=thing.TryGetComp<CompTruth>();
                if(truth?.BarrierActive==true && !truth.Outside(destination) && truth.Outside(origin))
                {BossVfx.BoundaryHit(truth,origin,destination);return true;}
            }
            return false;
        }
    }
    [HarmonyPatch(typeof(Thing),nameof(Thing.TakeDamage))]
    public static class TruthDirectDamage
    {
        static bool Prefix(Thing __instance,ref DamageInfo dinfo,ref DamageWorker.DamageResult __result)
        {
            if(!TruthBoundary.SpatiallyResolved && __instance.Spawned && dinfo.Instigator is Thing source && source.Spawned && source.Map==__instance.Map
                && TruthBoundary.Blocks(__instance.Map,__instance.Position.ToVector3Shifted(),source.Position.ToVector3Shifted()))
            {__result=new DamageWorker.DamageResult();return false;}
            var truth=dinfo.Instigator?.TryGetComp<CompTruth>();
            if(truth?.Active==true && __instance!=truth.Pawn)dinfo.SetAmount(dinfo.Amount*truth.AttackFactor);
            return true;
        }
    }
    [HarmonyPatch(typeof(Explosion),"AffectCell")]
    public static class TruthExplosionBoundary
    {
        static bool Prefix(Explosion __instance,IntVec3 c,out bool __state)
        {
            __state=TruthBoundary.SpatiallyResolved;
            if(TruthBoundary.Blocks(__instance.Map,c.ToVector3Shifted(),__instance.Position.ToVector3Shifted()))return false;
            TruthBoundary.SpatiallyResolved=true;return true;
        }
        static void Finalizer(bool __state){TruthBoundary.SpatiallyResolved=__state;}
    }
    // Bullet trajectories already crossed the vanilla interception pipeline. Do not reclassify
    // a valid inside shot when its shooter moves outside before impact.
    [HarmonyPatch(typeof(Bullet),"Impact")]
    public static class TruthBulletImpact
    {
        static void Prefix(out bool __state){__state=TruthBoundary.SpatiallyResolved;TruthBoundary.SpatiallyResolved=true;}
        static void Finalizer(bool __state){TruthBoundary.SpatiallyResolved=__state;}
    }
    [StaticConstructorOnStartup]
    public static class TruthVisuals
    {
        static readonly string[] stones={"Left","Right","Keystone","RearWingL","RearWingR","RearKey","FlankE","FlankW","SideKeyE","SideKeyW"};
        static readonly Material[,] stoneMaterials=new Material[stones.Length,2];
        public static readonly Material Gold=SolidColorMaterials.SimpleSolidColorMaterial(new Color(.88f,.67f,.32f,.85f));
        public static readonly Material White=SolidColorMaterials.SimpleSolidColorMaterial(new Color(1f,.67f,.69f,.9f));
        public static readonly Material Dome=SolidColorMaterials.SimpleSolidColorMaterial(new Color(.66f,.10f,.17f,.35f));
        // Draw and emit from the same three points, including the moving head offset.
        // Stone identities remain attached to the creature when it turns.
        static bool Near(Rot4 r,int i)=>i==(r==Rot4.East?0:1);
        internal static Vector3 CrownStone(Pawn pawn,int shape)
        {
            var pose=pawn.TryGetComp<CompYunjianziEntity>()?.pose;
            var pos=pawn.DrawPos+(pose?.CrownOffset??Vector3.zero);
            float beat=pose?.CrownBeat??Find.TickManager.TicksGame*.025f;
            var r=pawn.Rotation;
            bool key=shape==2;
            if(r.IsHorizontal)
            {
                bool near=Near(r,shape);
                pos.x+=(r==Rot4.East?1:-1)*(key?.92f:near?-.66f:-1.27f);
                pos.z+=key?3.54f:near?2.67f:3.23f;
            }
            else
            {
                float span=1.88f+.044f*Mathf.Sin(beat);
                pos.x+=(shape==0?-span:shape==1?span:0)*(r==Rot4.North?-1:1);
                pos.z+=key?3.58f:2.56f;
            }
            pos.z+=key?.074f*Mathf.Sin(beat+.8f):.048f*Mathf.Sin(beat);
            return pos;
        }
        public static void StoneFrame(Vector3 pos,int shape,Rot4 facing,bool lit)
        {
            bool key=shape==2,side=facing.IsHorizontal,near=Near(facing,shape);
            int dir=facing==Rot4.East?0:1;
            int id=side?(key?8+dir:near?6+dir:3+dir):
                facing==Rot4.North?(key?5:4-shape):shape;
            int state=lit?1:0;
            var material=stoneMaterials[id,state];
            if(material==null)
            {
                var texture=ContentFinder<Texture2D>.Get("Yunjianzi/Entities/TruthCrown"+stones[id]);
                Color tint=lit?new Color(1f,.64f,.59f):Color.white;
                material=MaterialPool.MatFrom(texture,ShaderDatabase.Cutout,tint);
                stoneMaterials[id,state]=material;
            }
            pos.y=AltitudeLayer.Pawn.AltitudeFor()+(side?(key?-.02f:near?-.03f:-.06f):facing==Rot4.North?.035f:-.035f);
            float width=side?(key?1.16f:near?2.38f:1.85f):key?1.32f:2.40f;
            float angle=key?0:(shape==0?1:-1)*Mathf.Sin(Find.TickManager.TicksGame*.025f)*3.5f;
            var transform=Matrix4x4.TRS(pos,Quaternion.AngleAxis(angle,Vector3.up),new Vector3(width,1,key?2.51f:2.56f));
            Graphics.DrawMesh(MeshPool.plane10,transform,material,0);
        }
        public static void Polygon(Vector3 p,float radius,int sides,float angle,Material mat,float width)
        {
            p.y=AltitudeLayer.MetaOverlays.AltitudeFor();
            for(int i=0;i<sides;i++)
            {
                float a=(angle+360f*i/sides)*Mathf.Deg2Rad,b=(angle+360f*(i+1)/sides)*Mathf.Deg2Rad;
                GenDraw.DrawLineBetween(p+new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius),p+new Vector3(Mathf.Cos(b)*radius,0,Mathf.Sin(b)*radius),mat,width);
            }
        }
    }
}
