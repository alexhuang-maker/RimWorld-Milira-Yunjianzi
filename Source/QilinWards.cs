using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    [DefOf]
    public static class LinkDefs
    {
        public static HediffDef YJZ_LinkBreeze;
        public static HediffDef YJZ_LinkCover;
        public static HediffDef YJZ_LinkVeil;
        public static HediffDef YJZ_LinkHoof;
        public static HediffDef YJZ_LinkSeal;
        public static HediffDef YJZ_LinkGuard;
        public static HediffDef YJZ_LinkPouch;
        public static HediffDef YJZ_LinkDew;
        public static HediffDef YJZ_LinkVolley;
        static LinkDefs()=>DefOfHelper.EnsureInitializedInCtor(typeof(LinkDefs));
    }

    static partial class LinkEffects
    {
        internal static void Grant(Pawn p,HediffDef def,int amount=1)
        {
            var h=p.health.hediffSet.GetFirstHediffOfDef(def) ?? p.health.AddHediff(def);
            h.Severity=amount;
            HolyLight.Sparks(p,4);
        }

        // A pawn with no shield has no threshold to cross.
        internal static float ShieldRatio(Pawn p)
        {
            var q=p.TryGetComp<CompYunjianziSkyWyvern>();
            if(q!=null)return q.WardFraction;
            var c=p.TryGetComp<CompYunjianziCultivation>();
            if(c?.ShieldMax>0)return c.Shield/c.ShieldMax;
            var m=p.TryGetComp<CompYunjianziShenji>();
            if(m?.ShieldMax>0)return m.ShieldBrokenTicksRemaining>0 ? 0 : m.ShieldEnergy/m.ShieldMax;
            var s=WaterSurge.PersonalShield(p);
            if(s==null || s.ShieldState==ShieldState.Disabled)return -1;
            float max=s.parent.GetStatValue(StatDefOf.EnergyShieldEnergyMax);
            return max<=0 ? -1 : s.ShieldState==ShieldState.Resetting ? 0 : s.Energy/max;
        }

        internal static void CheckShield(Pawn p,float before)
        {
            if(!p.Spawned || p.Dead || before<=0)return;
            float after=ShieldRatio(p);
            if(after<0 || after>.3f)return;
            bool low=before>.3f, broken=after<=0;
            if(!low && !broken)return;
            if(low && p.health.hediffSet.GetFirstHediffOfDef(LinkDefs.YJZ_LinkSeal) is {} seal)
            {
                p.health.RemoveHediff(seal);
                Grant(p,LinkDefs.YJZ_LinkGuard);
            }
            CompYunjianziSkyWyvern.WardChanged(p,low,broken);
            if(broken && SpringLink.At(p).pool is {qilinDew:true} pool)
            {
                pool.qilinDew=false;
                HolyLight.SetTimed(p,LinkDefs.YJZ_LinkDew,150,600);
                HolyLight.Sparks(p,6);
            }
        }

        internal static bool Spend(Pawn p,HediffDef def)
        {
            var h=p.health.hediffSet.GetFirstHediffOfDef(def);
            if(h==null)return false;
            if(h.Severity<=1)p.health.RemoveHediff(h);
            else h.Severity-=1;
            HolyLight.Show(p.Map,p.DrawPos,HolyDefs.YJZ_HolyVeil,1.3f);
            return true;
        }

        internal static bool Absorb(Pawn p,HediffDef def,ref DamageInfo hit)
        {
            var h=p.health.hediffSet.GetFirstHediffOfDef(def);
            if(h==null)return false;
            float points=h.Severity;
            if(points<=hit.Amount)p.health.RemoveHediff(h);
            else h.Severity-=hit.Amount;
            if(points>=hit.Amount)return true;
            hit.SetAmount(hit.Amount-points);
            return false;
        }

        internal static Pawn AimedAt(Projectile shot) =>
            shot.usedTarget.Thing as Pawn ?? shot.intendedTarget.Thing as Pawn;

        internal static bool InterceptPersonal(Projectile shot)
        {
            var p=AimedAt(shot);
            if(p?.Spawned!=true || p.Map!=shot.Map || !shot.Position.InHorDistOf(p.Position,1.8f) ||
                shot.Launcher==null || !shot.Launcher.HostileTo(p))return false;
            var set=p.health.hediffSet;
            var ward=set.GetFirstHediffOfDef(LinkDefs.YJZ_LinkCover) ??
                     set.GetFirstHediffOfDef(LinkDefs.YJZ_LinkHoof);
            if(ward==null)return false;
            if(YJZBulletDodge.BeforeInterception(shot))return true;
            Spend(p,ward.def);
            shot.Destroy();
            return true;
        }
    }

    [HarmonyPatch(typeof(Pawn),nameof(Pawn.PreApplyDamage))]
    static class Patch_YJZ_LinkWards
    {
        static bool Prefix(Pawn __instance,ref DamageInfo dinfo,ref bool absorbed,out float __state)
        {
            __state=-1;
            var p=__instance;
            if(!p.Spawned || p.Dead || dinfo.Def==null || (!dinfo.Def.harmsHealth && dinfo.Def!=DamageDefOf.EMP))return true;
            if(dinfo.Amount>0 && dinfo.Def.harmsHealth &&
               (LinkEffects.Spend(p,LinkDefs.YJZ_LinkVeil) || LinkEffects.Spend(p,LinkDefs.YJZ_LinkGuard) ||
                LinkEffects.Absorb(p,LinkDefs.YJZ_LinkPouch,ref dinfo) || LinkEffects.Absorb(p,LinkDefs.YJZ_LinkDew,ref dinfo)))
            {
                absorbed=true;
                return false;
            }
            if(p.Faction==Faction.OfPlayer || p.health.hediffSet.HasHediff(LinkDefs.YJZ_LinkSeal))
                __state=LinkEffects.ShieldRatio(p);
            return true;
        }

        static void Postfix(Pawn __instance,float __state)
        {
            if(__state>0)LinkEffects.CheckShield(__instance,__state);
        }
    }

    // Fast shots can cross the last two cells in one tick.
    [HarmonyPatch(typeof(Projectile),"ImpactSomething")]
    static class Patch_YJZ_LinkImpact
    {
        static bool Prefix(Projectile __instance) => !__instance.Spawned || !LinkEffects.InterceptPersonal(__instance);
    }

    [HarmonyPatch(typeof(CompHasGatherableBodyResource),nameof(CompHasGatherableBodyResource.Gathered))]
    static class Patch_YJZ_QilinDew
    {
        static int Count(CompQilinSaliva gland) => gland.parent.Map.listerThings
            .ThingsOfDef(((CompProperties_QilinSaliva)gland.props).resourceDef).Sum(t=>t.stackCount);
        static void Prefix(CompHasGatherableBodyResource __instance,out int __state)
        {
            __state=__instance is CompQilinSaliva g && g.parent.Spawned ? Count(g) : -1;
        }
        static void Postfix(CompHasGatherableBodyResource __instance,int __state)
        {
            if(__state>=0 && __instance is CompQilinSaliva g && g.parent.Spawned && Count(g)>__state)
                g.parent.TryGetComp<CompYunjianziSkyWyvern>()?.GatherDew();
        }
    }

    public sealed partial class CompYunjianziSkyWyvern
    {
        internal float WardFraction=>shield/ShieldMax;

        internal void GatherDew()
        {
            if(Master?.LinkStyle!=3)return;
            var pool=Pawn.Map.GetComponent<JadeCourtyards>().nodes.Where(n=>!n.IsGate && n.parent.Spawned &&
                n.parent.Faction==Pawn.Faction).OrderBy(n=>n.parent.Position.DistanceToSquared(Pawn.Position)).FirstOrDefault();
            if(pool==null || pool.qilinDew)return;
            pool.qilinDew=true;
            HolyLight.Show(Pawn.Map,pool.parent.DrawPos,HolyDefs.YJZ_HolyLotus,1.8f);
        }

        internal static void WardChanged(Pawn target,bool low,bool broken)
        {
            if(!SpawnedByMap.TryGetValue(target.Map,out var group))return;
            foreach(var q in group)
                if(target.Faction==q.Pawn.Faction && q.Master is {} c)q.ShieldEvent(c,target,low,broken);
        }

        void ShieldEvent(CompYunjianziCultivation c,Pawn p,bool low,bool broken)
        {
            if(p==Owner || p==Pawn)lastShieldEvent=HolyLight.Now;
            if(low && pouch && !Pawn.Map.IsPlayerHome && c.LinkStyle==1)
            {
                pouch=false;
                HolyLight.SetTimed(p,LinkDefs.YJZ_LinkPouch,150,600);
                HolyLight.Sparks(p,6);
            }
            if(!broken)return;
            if(p==Pawn && c.WearingCloudSwordArray)blades=3;
            if(!pairedUsed && (p==Owner || p==Pawn) && c.LinkStyle==2 && Pawn.Position.InHorDistOf(Owner.Position,9))
            {
                pairedUsed=true;
                LinkEffects.Pulse(Pawn,3);
                LinkEffects.Pulse(Owner,3);
            }
        }

        bool InterceptBlade(Projectile shot)
        {
            if(blades<=0 || !shot.Position.InHorDistOf(Pawn.Position,3) || !LinkEffects.Enemy(shot.Launcher,Pawn) ||
                Master?.WearingCloudSwordArray!=true)return false;
            if(YJZBulletDodge.BeforeInterception(shot))return true;
            blades--;
            YunjianziPurpleLightning.Glow(shot.ExactPosition,Pawn.Map,1,realm:Stage);
            shot.Destroy();
            return true;
        }

        void DrawLinks()
        {
            if(Pawn.Map!=Find.CurrentMap)return;
            if(flagEnd>HolyLight.Now)
            {
                var pos=flagCell.ToVector3Shifted().WithY(AltitudeLayer.MoteOverhead.AltitudeFor());
                float scale=Mathf.Clamp01((flagEnd-HolyLight.Now)/18f);
                var banner=MaterialPool.MatFrom("Yunjianzi/Buildings/YunjianziBannerProjection",ShaderDatabase.Transparent);
                Graphics.DrawMesh(MeshPool.plane10,Matrix4x4.TRS(pos+Vector3.forward*1.1f,Quaternion.identity,
                    new Vector3(1.6f,1,2.4f)*scale),banner,0);
            }
            if(blades<=0)return;
            var mat=MaterialPool.MatFrom("Yunjianzi/Weapons/SwordShadow",ShaderDatabase.Transparent);
            for(int i=0;i<blades;i++)
            {
                float a=HolyLight.Now*2f+i*360f/blades;
                Vector3 at=Pawn.DrawPos+Quaternion.AngleAxis(a,Vector3.up)*Vector3.forward*2.1f;
                at.y=AltitudeLayer.MoteOverhead.AltitudeFor();
                Graphics.DrawMesh(MeshPool.plane10,Matrix4x4.TRS(at,Quaternion.AngleAxis(a+45,Vector3.up),
                    new Vector3(1.65f,1,1.65f)),mat,0);
            }
        }
    }
}
