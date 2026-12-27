using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziShenji
    {
        private int spearLastJob = -1, spearReadyAt, spearWindupJob = -1, spearReleaseAt;
        private int spearWindupWeapon = -1, spearWindupTarget = -1;

        private static bool HasSpearChargeOrder(Pawn p) =>
            p.CurJobDef == JobDefOf.AttackMelee && ShenjiWeaponLight.Kind(p.equipment?.Primary?.def) >= 5;

        private void TickOpeningSpear(Pawn p)
        {
            if (!HasSpearChargeOrder(p) || !p.Spawned || p.Downed || p.stances.stunner.Stunned || (p.stances.FullBodyBusy && !(p.stances.curStance is Stance_ShenjiThrow)))
            { spearWindupJob = -1; return; }
            Job order = p.CurJob;
            int now = Find.TickManager.TicksGame;
            if (spearLastJob == order.loadID || now < spearReadyAt) return;
            var target = order.targetA.Thing;
            if (target == null || target.Map != p.Map || !target.Spawned ||
                target is Pawn victim && (victim.Downed || victim.Dead) ||
                !(target.HostileTo(p) || order.playerForced && target is Building && target.Faction != p.Faction))
            { spearWindupJob = -1; return; }
            var weapon = p.equipment.Primary;
            bool high = ShenjiWeaponLight.Kind(weapon.def) == 6;
            float dist = p.Position.DistanceTo(target.Position);
            if (dist < 4 || dist > (high ? 18 : 14) || !GenSight.LineOfSightToThing(p.Position, target, p.Map))
            { spearWindupJob = -1; return; }
            if (spearWindupJob != order.loadID || spearWindupWeapon != weapon.thingIDNumber || spearWindupTarget != target.thingIDNumber)
            {
                spearWindupJob = order.loadID;
                spearWindupWeapon = weapon.thingIDNumber;
                spearWindupTarget = target.thingIDNumber;
                spearReleaseAt = now + 18;
                p.stances.SetStance(new Stance_ShenjiThrow(26,target,p.equipment.PrimaryEq.PrimaryVerb));
                p.rotationTracker.FaceTarget(target);
                var direction = (target.DrawPos - p.DrawPos).Yto0().normalized;
                ShenjiSpearArt.Emit(p.Map,p.DrawPos + direction * .75f,direction,high,0,p);
                return;
            }
            if (now < spearReleaseAt) return;
            if (!(p.stances.curStance is Stance_ShenjiThrow pose) || pose.focusTarg.Thing != target)
            { spearWindupJob = -1; return; }
            ThingDef def = DefDatabase<ThingDef>.GetNamed(high ? "YJZ_ShenjiOpeningSpear_Tianjiang" : "YJZ_ShenjiOpeningSpear_Lingwei");
            // Hold the throw while a friendly pawn is next to the intended impact.
            foreach (Thing other in GenRadial.RadialDistinctThingsAround(target.Position, p.Map, def.projectile.explosionRadius + .5f, true))
                if (other is Pawn ally && ally != target && !ally.Dead && !ally.HostileTo(p)) { spearWindupJob=-1; spearReadyAt=now+40; return; }
            var missile = (Projectile)GenSpawn.Spawn(def, p.Position, p.Map);
            var dir = (target.DrawPos - p.DrawPos).Yto0().normalized;
            missile.Launch(p, p.DrawPos + dir * .65f, target, target, ProjectileHitFlags.IntendedTarget, true, weapon);
            SpearMist.Release(p.Map,p.DrawPos + dir*.72f,dir.AngleFlat(),high,missile.thingIDNumber);
            DefDatabase<SoundDef>.GetNamed("Milira_SpearSkill_Fire").PlayOneShot(new TargetInfo(p.Position,p.Map));
            spearLastJob = order.loadID;
            spearReadyAt = now + 600;
            spearWindupJob = -1;
        }

        private void ExposeOpeningSpear()
        {
            Scribe_Values.Look(ref spearLastJob,"yjzOpeningSpearLastJob",-1);
            Scribe_Values.Look(ref spearReadyAt,"yjzOpeningSpearReadyAt");
            Scribe_Values.Look(ref spearWindupJob,"yjzOpeningSpearWindupJob",-1);
            Scribe_Values.Look(ref spearWindupWeapon,"yjzOpeningSpearWeapon",-1);
            Scribe_Values.Look(ref spearWindupTarget,"yjzOpeningSpearTarget",-1);
            Scribe_Values.Look(ref spearReleaseAt,"yjzOpeningSpearReleaseAt");
        }
    }

    public sealed class Stance_ShenjiThrow : Stance_Busy
    {
        public Stance_ShenjiThrow() {}
        public Stance_ShenjiThrow(int ticks,LocalTargetInfo target,Verb verb):base(ticks,target,verb) {}
        public override void StanceTick()
        {
            Pawn p=stanceTracker.pawn;
            if(!p.Spawned || p.CurJobDef!=JobDefOf.AttackMelee || p.CurJob.targetA!=focusTarg || focusTarg.Thing?.Map!=p.Map)
            { Expire(); return; }
            p.rotationTracker.FaceTarget(focusTarg);
            base.StanceTick();
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(PawnRenderUtility),nameof(PawnRenderUtility.DrawEquipmentAiming))]
    internal static class ShenjiThrownSpearPose
    {
        static bool Prefix(Thing eq,Vector3 drawLoc,float aimAngle)
        {
            if(!(eq.ParentHolder is Pawn_EquipmentTracker holder) || !(holder.pawn.stances.curStance is Stance_ShenjiThrow pose)
                || eq!=holder.Primary || ShenjiWeaponLight.Kind(eq.def)<5) return true;
            var d=(pose.focusTarg.CenterVector3-holder.pawn.DrawPos).Yto0().normalized;
            if(d.sqrMagnitude<.001f)return true;
            int t=Find.TickManager.TicksGame-pose.startedTick;
            float reach=t<17 ? -.15f*Mathf.Clamp01(t/12f) : .25f*(1f-Mathf.Clamp01((t-18)/8f));
            var size=eq.Graphic.drawSize;
            var matrix=Matrix4x4.TRS(drawLoc+d*reach,Quaternion.AngleAxis(d.AngleFlat()-90,Vector3.up),
                new Vector3(size.x,1,size.y));
            var material=eq.Graphic.MatSingleFor(eq);
            EquipmentInk.Draw(MeshPool.plane10,matrix,material,false);
            Graphics.DrawMesh(MeshPool.plane10,matrix,material,0);
            return false;
        }
    }

    public sealed class Projectile_ShenjiOpeningSpear : Bullet
    {
        int visualAge;
        bool High => def.defName == "YJZ_ShenjiOpeningSpear_Tianjiang";
        public override void ExposeData(){base.ExposeData();Scribe_Values.Look(ref visualAge,"yjzSpearFlightAge");}
        protected override void TickInterval(int delta)
        {

            base.TickInterval(delta);
            visualAge+=delta;
            if(!Spawned || !SpearMist.Visible(Map,ExactPosition))return;
            var d=(destination-origin).Yto0().normalized;
            SpearMist.Flight(Map,ExactPosition,d,High,visualAge,thingIDNumber);
        }
        protected override void DrawAt(Vector3 drawLoc,bool flip=false)
            => ShenjiSpearArt.Spear(drawLoc,(destination-origin).AngleFlat(),High,1f,1f,true,visualAge);

        protected override void Impact(Thing hitThing,bool blockedByShield=false)
        {
            var map=Map;
            var at=ExactPosition;
            var center=Position;
            var dir=(destination-origin).Yto0().normalized;
            var instigator=launcher;
            var weapon=equipmentDef;
            var damage=DamageAmount;
            var penetration=ArmorPenetration;
            var props=def.projectile;
            if(!blockedByShield)ShenjiSpearArt.EmitImpact(map,center.ToVector3Shifted(),dir,High,props.explosionRadius);
            base.Impact(hitThing,blockedByShield);
            if(blockedByShield || map==null)return;
            if (High && instigator is Pawn { Spawned: true } general && general.Map == map)
                general.TryGetComp<CompYunjianziShenji>()?.PlantFlag(center, GenTicks.TicksGame);
            // Snapshot before damaging destructible targets. The point target is hit by Bullet.Impact only.
            var spill=new System.Collections.Generic.List<Thing>();
            foreach(var t in GenRadial.RadialDistinctThingsAround(center,map,props.explosionRadius,true))
            {
                if(t==hitThing || t==instigator || !(t is Pawn || t is Building) || t.Faction!=null && instigator!=null && !t.HostileTo(instigator))continue;
                Vector3 delta=(t.Position.ToVector3Shifted()-center.ToVector3Shifted()).Yto0();
                if(delta.sqrMagnitude<.01f || Vector3.Dot(delta.normalized,dir)<.8660254f ||
                    !GenSight.LineOfSight(center,t.Position,map,true))continue;
                spill.Add(t);
            }
            foreach(var t in spill)if(t.Spawned)t.TakeDamage(new DamageInfo(props.damageDef,damage,penetration,dir.AngleFlat(),instigator,null,weapon));
        }
    }
}
