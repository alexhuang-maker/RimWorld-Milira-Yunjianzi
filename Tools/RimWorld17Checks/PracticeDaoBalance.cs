using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        // Change only the chosen branches on a disposable copy of the loadout.
        // Do not reforge, replace or roll any piece of equipment.
        internal void AuditDaoBuild(int kit, int maxRealm=4)
        {
            string[] paths={"thunder","fire","holy","water","wind"};
            selectedDaoPaths=paths.Where((_,i)=>(kit & (1<<i))!=0).ToList();
            if(selectedDaoPaths.Count>2)throw new Exception("too many paths");
            learnedSkills.RemoveAll(id=>YunjianziSkills.DaoPathFor(YunjianziSkills.Get(id))!=null);
            foreach(var node in YunjianziSkills.All)
                if(node.Realm<=maxRealm && selectedDaoPaths.Contains(YunjianziSkills.DaoPathFor(node)))learnedSkills.Add(node.Id);
            knownPaths=-1;
            autoFireVolley=(kit&2)!=0;autoWaterWave=(kit&8)!=0;repeatOrder=(kit&16)!=0;
            autoBlink=true;
            if(HasSkill(YunjianziSkills.LightningEnchantment)!=((kit&1)!=0) ||
               HasSkill(YunjianziSkills.MeteorRain)!=autoFireVolley || HasSkill(YunjianziSkills.Bless)!=((kit&4)!=0) ||
               HasSkill(YunjianziSkills.HighTide)!=autoWaterWave || HasSkill(YunjianziSkills.WindOrder)!=repeatOrder)
                throw new Exception("bad branch assignment");
        }
        internal int AuditSavedDaoMask()
        {
            int mask = 0;
            string[] paths = { "thunder", "fire", "holy", "water", "wind" };
            for (int i = 0; i < paths.Length; i++)
                if (selectedDaoPaths.Contains(paths[i])) mask |= 1 << i;
            return mask;
        }
        internal void AuditDaoCast(int kit,IntVec3 center)
        {
            if((kit&64)!=0)
            {
                if((kit&2)!=0) { CastMeteorRain();if(rainReady<=HolyLight.Now)throw new Exception("no meteors"); }
                if((kit&1)!=0) { TryStartArrayStormBarrage(center);if(thunderSpearChargeEndTick<=HolyLight.Now)throw new Exception("no spear"); }
            }
            if((kit&128)!=0 && (kit&4)!=0)
            {
                CallGuard();
                if(guardReady<=HolyLight.Now)throw new Exception("no guard");
            }
        }
    }

    internal static partial class PracticeRuntime
    {
        // Low five bits are thunder, fire, light, water, wind. 32 identifies a
        // loadout, 64 adds manual attacks, 128 adds one friendly machine.
        // 256 keeps the saved nodes and settings (low five bits must match).
        // With -YJZStrengthPair, bit 512 selects 100%, bit 1024 the previous 50% baseline.
        static void DaoPlan()
        {
            foreach(var line in File.ReadLines(Path.Combine(Folder,"dao.plan")))
            {
                var w=line.Split(' ').Select(int.Parse).ToArray();
                bladeTrials.Add((32|w[0],w[1]!=0,w[2]));
            }
            File.WriteAllText(Path.Combine(Folder,"party.csv"),"kit,open,seed,mech,guard,guardTicks,wards,wardTaken,mechDamage,guardDamage,energy\n");
        }
        // Run after the last trial, on a fresh copy. This must never affect
        // damage attribution, learned nodes or the random stream of a trial.
        static int daoCastAt, sideFoeId, farFoeId;
        static bool CheckDaoTiming()
        {
            var water = map.GetComponent<WaterMap>();
            if (phase == 4898)
            {
                float basis = c.SwordDamage;
                c.AuditDaoBuild(0);
                Check(c.DirectSwordFactor == 1f,"no path retains the entire sword hit");
                c.AuditDaoBuild(8);
                Check(c.DirectSwordFactor == .75f,"one offensive path");
                c.AuditDaoBuild(24);
                pawn.drafter.Drafted = true;
                Check(c.DirectSwordFactor == .5f && c.SwordDamage == basis,"dual paths preserve full affix basis");
                Move(pawn, Cell(-10,-9));
                var main = BlinkFoe(-7,-9);
                sideFoeId = BlinkFoe(-5,-8).thingIDNumber;
                farFoeId = BlinkFoe(5,-9).thingIDNumber;
                c.Energy = c.EnergyMax;
                daoCastAt = Now;
                c.GiveWindOrder(main);
                Check(c.UnderOrder(main) && c.WindDamageFor(main,mech)==6f,"machine keeps original wind bonus");
                water.LeaveUndertow(pawn,true,4);
                GameDataSaveLoader.SaveGame("PracticeDaoTide");
                Reload(4899,"PracticeDaoTide");
                return false;
            }
            Pawn side = map.mapPawns.AllPawnsSpawned.First(p=>p.thingIDNumber==sideFoeId);
            Pawn far = map.mapPawns.AllPawnsSpawned.First(p=>p.thingIDNumber==farFoeId);
            Pawn target = c.WindTarget;
            At(daoCastAt+89);
            Check(target != null && c.WindDamageFor(side,pawn)==0f,"no premature spread after reload");
            At(daoCastAt+90);
            Check(c.WindDamageFor(side,pawn)==16f && c.DirectSwordFactor==.30f,"wind spreads after a second and a half");
            At(daoCastAt+180);
            Check(c.WindDamageFor(side,pawn)==30f && c.WindDamageFor(side,mech)==0 &&
                c.WindDamageFor(far,pawn)==0 && c.WindTarget==target && !c.UnderOrder(side),
                "mature order follows pending tide without changing machine focus");
            At(daoCastAt+270);
            Check(c.WindDamageFor(side,pawn)==0 && c.WindDamageFor(target,mech)==10 && c.DirectSwordFactor==.5f,
                "spread expires exactly at the return tick");
            water.LeaveUndertow(pawn,true,4);
            At(daoCastAt+360);
            Check(c.WindDamageFor(side,pawn)>0,"active before respec");
            c.ClearDaoChoices();
            Check(c.DirectSwordFactor==1f && c.WindDamageFor(side,pawn)==0 &&
                c.WindDamageFor(target,pawn)==0,"respec releases sword and stops wind");
            return true;
        }
        static int guardTicks,wards;
        static float wardTaken,mechDamage,guardDamage;
        static void DaoSetup(int kit)
        {
            if(GenCommandLine.CommandLineArgPassed("YJZStrengthPair"))
                if ((kit & (512 | 1024)) == 0) YunjianziStrength.Settings.ResetDefaults();
                else YunjianziStrength.Settings.SetAll((kit & 512) != 0 ? 100 : 50);
            if ((kit & 256) == 0) c.AuditDaoBuild(kit);
            else if (c.AuditSavedDaoMask() != (kit & 31)) throw new Exception("saved path mismatch");
            if((kit&128)==0)mech.DeSpawn();
            else
            {
                Move(mech,Cell(-6,-9));
                if((kit&4)!=0)
                {
                    c.Pray();
                    for(int i=0;i<181;i++)Find.TickManager.DoSingleTick();
                    c.Pray();
                }
            }
            guardTicks=wards=0;
            wardTaken=mechDamage=guardDamage=0;
            foreach(var ally in new[]{mech,pawn})
                if(ally.Spawned && WardValue(ally)>0)wards++;
        }
        static float WardValue(Pawn p)=>p.health.hediffSet.GetFirstHediffOfDef(HolyDefs.YJZ_HolyWard)?.Severity??0;
        internal static class WardAudit
        {
            internal static void DaoWardStart(Thing __instance,DamageInfo __0,out float __state)
            {
                if (bladeFoes!=null && __0.Def==WindDefs.YJZ_WindCut && __0.Instigator==pawn &&
                    __instance is Pawn victim && bladeFoes.Contains(victim) && !c.UnderOrder(victim))
                {
                    var trial=bladeTrials[phase-4900];
                    Note($"TIDE WIND kit={trial.kit} rain={trial.rain} seed={trial.seed} tick={Now-bladeStart}");
                }
                __state=bladeFoes!=null && (__instance==pawn || __instance==mech) ? WardValue((Pawn)__instance) : 0f;
            }
            internal static void DaoWardEnd(Thing __instance,DamageWorker.DamageResult __result,float __state)
            {
                if(bladeFoes==null)return;
                if(__state>0)wardTaken+=Math.Max(0,__state-WardValue((Pawn)__instance));
                if(__instance==mech)mechDamage+=__result?.totalDamageDealt??0;
                if(__instance is MingshengGuardian)guardDamage+=__result?.totalDamageDealt??0;
            }
        }
        static void DaoSummary(int kit,bool rain,int seed)
        {
            string row=FormattableString.Invariant($"{kit},{(rain?1:0)},{seed},{((kit&128)!=0?mech.def.defName:"-")},{(guardTicks>0?1:0)},{guardTicks},{wards},{wardTaken:F2},{mechDamage:F2},{guardDamage:F2},{c.Energy:F1}");
            File.AppendAllText(Path.Combine(Folder,"party.csv"),row+"\n");
        }
    }
}
