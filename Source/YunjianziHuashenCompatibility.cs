using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
namespace Yunjianzi
{
 [StaticConstructorOnStartup]
 public static class HuashenAnimationCompatibility
 {
  static HuashenAnimationCompatibility()
  {
   var type=AccessTools.TypeByName("AM.Controller.ActionController");if(type==null)return;
   foreach(var name in new[]{"CanBeExecutedPredicates","CanBeGrappledPredicates"})
    (AccessTools.Field(type,name)?.GetValue(null) as System.Collections.Generic.List<Predicate<Pawn>>)?.Add(p=>!HuashenResistance.Applies(p));
  }
 }
 // Optional compatibility, limited to these three entities. Ordinary pawns retain the original skills.
 public static class HuashenResistance
 {
  public static bool Applies(Pawn p){int role=p?.TryGetComp<CompYunjianziEntity>()?.Role??-1;return role==8||role==11||role==12;}
  public static void ErodeShield(Pawn pawn,float severity)
  {
   if(pawn.apparel==null)return;
   foreach(var comp in pawn.apparel.WornApparel.SelectMany(a=>a.AllComps))
   {
    var type=comp.GetType();if(!(comp is CompShield)&&type.FullName!="MiliraImperium.Comp_DeflectorShield")continue;
    var field=AccessTools.Field(type,"energy");if(field==null)continue;
    float energy=Convert.ToSingle(field.GetValue(comp));if(energy<=0)continue;
    energy=Math.Max(0,energy-1.2f*severity);field.SetValue(comp,energy);
    if(energy<=0)AccessTools.Method(type,"Break")?.Invoke(comp,null);
   }
  }
  public static void Smite(Pawn victim,Pawn caster)
  {if(victim==null||victim.Dead)return;float damage=victim.RaceProps.body.corePart.def.GetMaxHealth(victim)*.18f;victim.TakeDamage(new DamageInfo(DamageDefOf.Blunt,damage,99,-1,caster,victim.RaceProps.body.corePart));if(!victim.Dead)victim.stances.stunner.StunFor(90,caster,addBattleLog:false);}
 }
 [HarmonyPatch(typeof(Pawn_HealthTracker),nameof(Pawn_HealthTracker.ShouldBeDowned))]
 public static class Patch_HuashenNoDowning
 {static void Postfix(Pawn ___pawn,ref bool __result){if(HuashenResistance.Applies(___pawn))__result=false;}}
 [HarmonyPatch]
 public static class Patch_HuashenVoidPiercing
 {
  static bool Prepare()=>AccessTools.TypeByName("MiliraImperium.MiliraImperium_Pawn_TakeDamage_Patch")!=null;
  static MethodBase TargetMethod()=>AccessTools.Method(AccessTools.TypeByName("MiliraImperium.MiliraImperium_Pawn_TakeDamage_Patch"),"Prefix");
  static bool Prefix(Thing __0,ref DamageInfo __1,ref bool __result)
  {
   if(!(__0 is Pawn victim)||victim.kindDef.defName!="Milira_DarkWarrior"||!(__1.Instigator is Pawn attacker))return true;
   bool boss=HuashenResistance.Applies(attacker),brood=attacker.TryGetComp<CompYunjianziEntity>()?.broodMaster?.TryGetComp<CompWorldEnd>()!=null;
   if(!boss&&!brood)return true;
   __1.SetAmount(__1.Amount*(boss?.65f:.5f));__result=true;return false;
  }
 }
 [HarmonyPatch]
 public static class Patch_HuashenSmite
 {
  static bool Prepare()=>AccessTools.TypeByName("MiliraImperium.CompAbilityEffect_SmiteVital")!=null;
  static MethodBase TargetMethod()=>AccessTools.Method(AccessTools.TypeByName("MiliraImperium.CompAbilityEffect_SmiteVital"),"Apply",new[]{typeof(LocalTargetInfo),typeof(LocalTargetInfo)});
  static bool Prefix(CompAbilityEffect __instance,LocalTargetInfo target){if(!HuashenResistance.Applies(target.Pawn))return true;HuashenResistance.Smite(target.Pawn,__instance.parent.pawn);return false;}
 }
 [HarmonyPatch]
 public static class Patch_HuashenChoke
 {
  static bool Prepare()=>AccessTools.TypeByName("MiliraImperium.CompAbilityEffect_PsionicChokeAoE")!=null;
  static MethodBase TargetMethod()=>AccessTools.Method(AccessTools.TypeByName("MiliraImperium.CompAbilityEffect_PsionicChokeAoE"),"Apply",new[]{typeof(LocalTargetInfo),typeof(LocalTargetInfo)});
  static bool Prefix(CompAbilityEffect __instance,LocalTargetInfo target)
  {
   var caster=__instance.parent.pawn;if(!caster.Spawned||!target.IsValid)return true;
   float radius=Convert.ToSingle(AccessTools.Field(__instance.props.GetType(),"radius").GetValue(__instance.props));
   var list=caster.Map.mapPawns.AllPawnsSpawned.Where(p=>!p.Dead&&p.HostileTo(caster)&&p.Position.DistanceTo(target.Cell)<=radius).ToList();
   if(!list.Any(HuashenResistance.Applies))return true;
   bool choke=(bool)AccessTools.Field(__instance.props.GetType(),"applyChoke").GetValue(__instance.props),down=(bool)AccessTools.Field(__instance.props.GetType(),"forceDown").GetValue(__instance.props);
   foreach(var p in list)
   {
    if(p==null||p.Dead||!p.Spawned)continue;
    if(HuashenResistance.Applies(p)){if(choke||down)p.stances.stunner.StunFor(90,caster,addBattleLog:false);continue;}
    if(choke)p.health.AddHediff(DefDatabase<HediffDef>.GetNamed("Milira_PsionicChoke"));
    // Adding the hediff can itself kill corpse-less entities and clear their trackers.
    if(down&&!p.Dead&&!p.Downed){p.jobs?.StopAll();p.health.forceDowned=true;}
   }
   return false;
  }
 }
 [HarmonyPatch]
 public static class Patch_HuashenDoom
 {
  static bool Prepare()=>AccessTools.TypeByName("MiliraImperium.MiliraImperiumDoomManager")!=null;
  static MethodBase TargetMethod()=>AccessTools.Method(AccessTools.TypeByName("MiliraImperium.MiliraImperiumDoomManager"),"AddDoomSeverity");
  static bool Prefix(Pawn target,float amount)
  {if(!HuashenResistance.Applies(target))return true;if(!target.Dead&&amount>0)target.TakeDamage(new DamageInfo(DamageDefOf.Blunt,Math.Min(120,amount*6),99));return false;}
 }
 [HarmonyPatch]
 public static class Patch_HuashenDeflectorPressure
 {
  static bool Prepare()=>AccessTools.TypeByName("MiliraImperium.Comp_DeflectorShield")!=null;
  static MethodBase TargetMethod()=>AccessTools.Method(AccessTools.TypeByName("MiliraImperium.Comp_DeflectorShield"),"PostPreApplyDamage");
  static void Prefix(ThingComp __instance,DamageInfo dinfo,ref float ___energy)
  {
   if(!(dinfo.Instigator is Pawn attacker)||!HuashenResistance.Applies(attacker)||dinfo.Amount<=0||dinfo.Def==DamageDefOf.SurgicalCut||dinfo.Def==DamageDefOf.EMP)return;
   if(Convert.ToInt32(AccessTools.Property(__instance.GetType(),"ShieldState").GetValue(__instance))!=0)return;
   var p=__instance.props;float cap=Convert.ToSingle(AccessTools.Field(p.GetType(),"damageCap").GetValue(p));
   float loss=Convert.ToSingle(AccessTools.Field(p.GetType(),"energyLossPerDamage").GetValue(p));
   // The ordinary hit still owns absorption, shield breaking and its reset timer.
   // Boss impacts apply four times their impact energy, with a sixty-unit input cap.
   ___energy-=Math.Max(0,Math.Min(dinfo.Amount,60)*4-Math.Min(dinfo.Amount,cap))*loss;
  }
 }
}
