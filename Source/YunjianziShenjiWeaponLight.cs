using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    [DefOf]
    public static class ShenjiLightDefs
    {
        public static FleckDef YJZ_Fleck_ShenjiPlume, YJZ_Fleck_ShenjiStar, YJZ_Fleck_ShenjiIris, YJZ_Fleck_ShenjiSilk, YJZ_Fleck_ShenjiLance;
        static ShenjiLightDefs() => DefOfHelper.EnsureInitializedInCtor(typeof(ShenjiLightDefs));
    }

    internal static class ShenjiWeaponLight
    {
        // The bore on the 512px Gauss art ends at (420, 241.5), above
        // the pivot. Align it in mesh space so flipping and rotation agree.
        internal static void AlignGaussBore(ref Matrix4x4 matrix)
        {
            matrix = matrix * Matrix4x4.Translate(new Vector3(0f, 0f, -14.5f / 512f));
        }

        internal static int Kind(ThingDef def)
        {
            switch (def?.defName)
            {
                case "YJZ_Weapon_Shenji_Assault": return 1;
                case "YJZ_Weapon_Shenji_Gauss": return 2;
                case "YJZ_Weapon_Shenji_Gatling": return 3;
                case "YJZ_Weapon_Shenji_Legendary": return 4;
                case "YJZ_Weapon_ShenjiSpear_Lingwei": return 5;
                case "YJZ_Weapon_ShenjiSpear_Tianjiang": return 6;
                default: return 0;
            }
        }

        private static void Draw(Map map, FleckDef def, Vector3 at, float angle, float width, float length, float speed=0f, float spin=0f)
        {
            var cell=at.ToIntVec3();
            if(map!=Find.CurrentMap || !cell.InBounds(map) || cell.Fogged(map) || !Find.CameraDriver.CurrentViewRect.ExpandedBy(2).Contains(cell)) return;
            Rand.PushState();
            try
            {
                var f=FleckMaker.GetDataStatic(at,map,def,1f);
                f.exactScale=new Vector3(width,1f,length);
                f.rotation=angle; f.velocityAngle=angle; f.velocitySpeed=speed; f.rotationRate=spin; f.airTimeLeft=.4f;
                map.flecks.CreateFleck(f);
            }
            finally { Rand.PopState(); }
        }

        internal static void Attack(Verb verb, bool melee)
        {
            int kind=Kind(verb.EquipmentSource?.def);
            if(kind==0 || kind==4 || melee!=(kind>=5) || verb.CasterPawn?.Map==null || !verb.CurrentTarget.IsValid) return;
            var pawn=verb.CasterPawn; var map=pawn.Map; var from=pawn.DrawPos; var end=verb.CurrentTarget.CenterVector3;
            if (kind == 2 && verb.CurrentTarget.HasThing) end = verb.CurrentTarget.Thing.DrawPos;
            var d=end-from; d.y=0; if(d.sqrMagnitude<.001f)return; d.Normalize();
            float a=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
            var tip=from+d*(kind==1?.84f:1.04f); var side=new Vector3(d.z,0,-d.x);
            var plume=ShenjiLightDefs.YJZ_Fleck_ShenjiPlume;var star=ShenjiLightDefs.YJZ_Fleck_ShenjiStar;
            var iris=ShenjiLightDefs.YJZ_Fleck_ShenjiIris;
            switch(kind)
            {
                case 1: Draw(map,plume,tip,a-45,.45f,.8f); break;
                case 2:
                    var gun = verb.EquipmentSource;
                    float grip = (.4f + gun.def.equippedDistanceOffset) * pawn.ageTracker.CurLifeStage.equipmentDrawDistanceFactor;
                    tip = from + d * (grip + gun.Graphic.drawSize.x * (164f / 512f));
                    Draw(map,iris,tip,a,.77f,.25f);
                    Draw(map,star,tip+d*.26f,a,.31f,1.05f,2f);
                    break;
                case 3: Draw(map,star,tip+d*.18f,a,.40f,1.20f,4f);
                        Draw(map,star,tip+side*.16f,a,.18f,.25f);Draw(map,star,tip-side*.16f,a,.18f,.25f);break;
                case 5: case 6:
                    ShenjiSpearArt.Emit(map,end,d,kind==6,2);
                    break;
            }
        }

        internal static void Impact(int kind, Map map, Vector3 at)
        {
            if(map==null)return;
            if(kind==1)Draw(map,ShenjiLightDefs.YJZ_Fleck_ShenjiPlume,at,-28,.35f,.46f);
            if(kind==2)Draw(map,ShenjiLightDefs.YJZ_Fleck_ShenjiIris,at,0,.64f,.64f);
            if(kind==3)Draw(map,ShenjiLightDefs.YJZ_Fleck_ShenjiStar,at,25,1.20f,1.20f);
        }
    }

    [HarmonyPatch(typeof(Verb_LaunchProjectile),"TryCastShot")]
    internal static class Patch_ShenjiLightShot
    {
        static void Prefix(Verb_LaunchProjectile __instance,int ___burstShotsLeft)
        {
            if (___burstShotsLeft == __instance.BurstShotCount && __instance.Caster is Pawn p &&
                p.TryGetComp<CompYunjianziShenji>() is { } unit && __instance.EquipmentSource == p.equipment?.Primary)
                unit.chipVolley++;
        }
        static void Postfix(Verb_LaunchProjectile __instance,bool __result){if(__result)ShenjiWeaponLight.Attack(__instance,false);}
    }

    [HarmonyPatch(typeof(Verb_MeleeAttack),"TryCastShot")]
    internal static class Patch_ShenjiLightThrust
    { static void Postfix(Verb_MeleeAttack __instance,bool __result){if(__result)ShenjiWeaponLight.Attack(__instance,true);} }

    [HarmonyPatch(typeof(Bullet),"Impact")]
    internal static class Patch_ShenjiLightBullet
    { static void Prefix(Bullet __instance,ThingDef ___equipmentDef,bool blockedByShield){if(!blockedByShield && ShenjiWeaponLight.Kind(___equipmentDef)==1)ShenjiWeaponLight.Impact(1,__instance.Map,__instance.ExactPosition);} }
}
