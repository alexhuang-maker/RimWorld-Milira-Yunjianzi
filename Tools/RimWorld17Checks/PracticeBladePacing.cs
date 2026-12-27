using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        internal string AuditBladeProfile => FormattableString.Invariant(
            $"r={Realm} shadows={ShadowCount} factor={BladeFactor:F3} sword={SwordDamage:F2} blink={BlinkOpening:F2}/{BlinkDamage:F2} ordinary={ShadowDamage:F2} landing={RainShadowDamage:F2} rain={SwordRainDamage} ap={SwordArmorPenetration} auto={autoBlink} charge={swordRainCharges} energy={EnergyMax:F0} skills={learnedSkills.Count}");
    }

    internal static partial class PracticeRuntime
    {
        // Optional PracticeBladeLoadout is a copy of the training map with a
        // saved build. Every trial reloads the map, including all proc timers.
        static readonly List<(int kit,bool rain,int seed)> bladeTrials=new();
        static int bladeSteps,bladeFirst,bladeNow,bladeChain,bladeMax;
        // Record the returned damage, not just the requested damage. Attribute
        // nested hits to their own call site and count actual enemy attacks.
        static List<Pawn> bladeFoes;
        static int bladeStart;
        static readonly List<string> bladeEvents=new();
        static void BladeHitStart(Thing __instance,out bool __state)
            => __state=bladeFoes!=null && __instance is Pawn victim && bladeFoes.Contains(victim) && Standing(victim);
        static void BladeHitEnd(Thing __instance,DamageInfo __0,DamageWorker.DamageResult __result,bool __state)
        {
            if(!__state)return;
            var victim=(Pawn)__instance;
            var calls=new System.Diagnostics.StackTrace(1,false).GetFrames();
            string path=string.Join("/",calls.Select(f=>f.GetMethod())
                .Where(m=>m?.DeclaringType?.Namespace=="Yunjianzi")
                .Select(m=>m.Name).TakeWhile(name=>name!=nameof(RunBladePacing)).Take(6));
            if(__0.Instigator is MingshengGuardian)path="Guardian/"+path;
            else if(__0.Instigator==mech)path="Machine/"+path;
            bladeEvents.Add(FormattableString.Invariant($"{Now-bladeStart},{bladeFoes.IndexOf(victim)},hit,{__0.Def.defName},{__0.Amount:F3},{__result?.totalDamageDealt??0:F3},{(Standing(victim)?1:0)},{path}"));
        }

        static void BladeStance(Stance __0)
        {
            if (bladeFoes!=null && __0 is Stance_Cooldown cd && cd.verb?.CasterPawn==pawn && cd.verb.IsMeleeAttack)
                Note($"SWING {Now-bladeStart} ticks={cd.ticksLeft} def={cd.verb.EquipmentSource?.def.defName} cd={c.SwordCooldown} stat={pawn.GetStatValue(StatDefOf.MeleeCooldownFactor)}");
        }
        static void BladeEnemyAttack(Pawn __instance,Verb __1)
        {
            if(bladeFoes==null || !bladeFoes.Contains(__instance))return;
            var target=__1.CurrentTarget.Thing;
            if(target!=pawn && target!=mech && target is not MingshengGuardian)return;
            bladeEvents.Add($"{Now-bladeStart},{bladeFoes.IndexOf(__instance)},attack,{(__1.IsMeleeAttack?"melee":"ranged")},0,0,1,");
        }
        static void CountBlink(bool __result)
        {
            if(!__result)return;
            if(bladeSteps++==0)bladeFirst=Now;
            if(bladeNow!=Now){bladeNow=Now;bladeChain=0;}
            bladeMax=Math.Max(bladeMax,++bladeChain);
        }
        static bool BladePacingAudit()
        {
            if(phase==0)
            {
                File.WriteAllText(Path.Combine(Folder,"hits.csv"),"kit,open,seed,tick,foe,event,def,raw,dealt,standing,call\n");
                var h=new Harmony("local.yjz.practice.pacing");
                h.Patch(AccessTools.Method(typeof(Thing),nameof(Thing.TakeDamage),new[]{typeof(DamageInfo)}),
                    prefix:new HarmonyMethod(typeof(PracticeRuntime),nameof(BladeHitStart)),
                    postfix:new HarmonyMethod(typeof(PracticeRuntime),nameof(BladeHitEnd)));
                h.Patch(AccessTools.Method(typeof(Pawn_StanceTracker),nameof(Pawn_StanceTracker.SetStance)),
                    postfix:new HarmonyMethod(typeof(PracticeRuntime),nameof(BladeStance)));
                h.Patch(AccessTools.Method(typeof(Pawn),nameof(Pawn.Notify_UsedVerb),new[]{typeof(Pawn),typeof(Verb)}),
                    postfix:new HarmonyMethod(typeof(PracticeRuntime),nameof(BladeEnemyAttack)));
                h.Patch(
                    AccessTools.Method(typeof(CompYunjianziCultivation),"TryBlink"),
                    postfix:new HarmonyMethod(typeof(PracticeRuntime),nameof(CountBlink)));
                bool loadout=File.Exists(Path.Combine(Folder,"Saves","PracticeBladeLoadout.rws"));
                bool dao=GenCommandLine.CommandLineArgPassed("YJZDaoBalance");
                if(dao)
                {
                    if(!loadout)throw new Exception("PracticeBladeLoadout.rws is required");
                    DaoPlan();
                    var ward=new Harmony("local.yjz.practice.wards");
                    ward.Patch(AccessTools.Method(typeof(Thing),nameof(Thing.TakeDamage),new[]{typeof(DamageInfo)}),
                        prefix:new HarmonyMethod(typeof(WardAudit),nameof(WardAudit.DaoWardStart)){priority=Priority.First},
                        postfix:new HarmonyMethod(typeof(WardAudit),nameof(WardAudit.DaoWardEnd)));
                }
                bool repeat=GenCommandLine.CommandLineArgPassed("YJZBladeRepeat");
                if(repeat && !loadout)throw new Exception("PracticeBladeLoadout.rws is required");
                if(!dao)foreach(int kit in repeat?new[]{6}:new[]{6,2,3,4,1,5})
                {
                    if(kit==6 && !loadout)continue;
                    for(int n=0;n<(repeat?12:kit==6?6:2);n++)
                    {
                        bladeTrials.Add((kit,false,n));
                        if(kit>=2)bladeTrials.Add((kit,true,n));
                    }
                }
                File.WriteAllText(Path.Combine(Folder,"pacing.csv"),"kit,open,seed,foes,left1,left2p5,left5,left10,leftEnd,ticks,blink,alive,shield,firstBlink,longestChain,gear\n");
            }
            else
            {
                Bind();
                if (phase == 4898 || phase == 4899) return CheckDaoTiming();
                var (kit,rain,seed)=bladeTrials[phase-4900];
                RunBladePacing(kit,rain,seed);
                if(phase-4900+1==bladeTrials.Count)
                {
                    if (kit < 32 || !GenCommandLine.CommandLineArgPassed("YJZDaoChecks")) return true;
                    Reload(4898,"PracticeBladeLoadout");
                    return false;
                }
            }
            int next=phase==0?4900:phase+1;
            Reload(next,bladeTrials[next-4900].kit>=6?"PracticeBladeLoadout":"PracticeStart");
            return false;
        }

        static void RunBladePacing(int kit,bool rain,int seed)
        {
            if(kit>=6)
            {
                Check(c.Realm==4 && c.WearingCloudSwordArray && pawn.equipment.Primary?.def==YJZDefOf.YJZ_Weapon_Zhuxie,
                    "loadout with cloud array and sword");
                Move(pawn,Cell(-10,-9));
                if(kit>=32)DaoSetup(kit);else mech.DeSpawn();
                pawn.drafter.Drafted=true;
            }
            else
            {
                EquipShare(kit);
                foreach(var member in shareTeam)if(member.Spawned)member.DeSpawn();
            }
            c.Energy=c.EnergyMax;
            c.Shield=c.ShieldMax;
            if(seed==0 && !rain)Note("PROFILE "+kit+" "+c.AuditBladeProfile);
            var squad=new List<Pawn>();
            var faction=Find.FactionManager.AllFactionsListForReading.First(f=>f.def.defName=="AncientsHostile" && f.HostileTo(Faction.OfPlayer));
            bool tribal=seed%2==0;
            int count=tribal?6:8;
            string melee=tribal?"Tribal_Warrior":"Mercenary_Slasher";
            string ranged=tribal?"Tribal_Archer":"Mercenary_Gunner";
            Rand.PushState(17863+seed);
            try
            {
                for(int i=0;i<count;i++)
                {
                    var enemy=PawnGenerator.GeneratePawn(PawnKindDef.Named(i%2==0?melee:ranged),faction);
                    GenSpawn.Spawn(enemy,Cell(6+i%2*3,-12+i/2*2),map);
                    squad.Add(enemy);
                }
                if(!squad.All(p=>p.HostileTo(pawn) && !p.Position.Fogged(map)))throw new Exception("targets must be visible hostiles");
                LordMaker.MakeNewLord(faction,new LordJob_AssaultColony(faction,canKidnap:false,canTimeoutOrFlee:false,canSteal:false),map,squad);
                string gear=string.Join("+",squad.Select(p=>p.equipment?.Primary?.def.defName??"unarmed"));
                int start=Now;
                bladeEvents.Clear();bladeFoes=squad;bladeStart=start;
                int[] left=new int[4];
                bladeSteps=bladeMax=bladeChain=0;
                bladeFirst=-1;
                if(kit>=32)c.AuditDaoCast(kit,Cell(7,-9));
                if(rain && !c.ShareJump(Cell(7,-9)))throw new Exception("pacing rain unavailable "+kit);
                int limit=GenCommandLine.CommandLineArgPassed("YJZStrengthPair")?3600:1200;
                for(int tick=1;tick<=limit && squad.Any(Standing);tick++)
                {
                    // StartJob cancels a busy stance by default. Retarget only
                    // between swings, so the harness cannot reset recovery.
                    if(Standing(pawn) && pawn.Drafted && tick%12==1 && !pawn.stances.FullBodyBusy)Aim(pawn,squad);
                    Find.TickManager.DoSingleTick();
                    if((kit&128)!=0 && map.mapPawns.AllPawnsSpawned.Any(p=>p is MingshengGuardian))guardTicks++;
                    if(tick==60)left[0]=squad.Count(Standing);
                    if(tick==150)left[1]=squad.Count(Standing);
                    if(tick==300)left[2]=squad.Count(Standing);
                    if(tick==600)left[3]=squad.Count(Standing);
                }
                if(kit>1 && kit<32 && !rain && c.BlinkAuditTime==0 && squad.Any(Standing))throw new Exception("no blink recorded");
                if(c.Realm<5 && bladeMax>Math.Max(1,c.Realm-1))throw new Exception("exceeded blink chain limit");
                var row=FormattableString.Invariant($"{kit},{(rain?1:0)},{seed},{count},{left[0]},{left[1]},{left[2]},{left[3]},{squad.Count(Standing)},{Now-start},{bladeSteps},{(Standing(pawn)?1:0)},{c.Shield:0},{(bladeFirst<0?-1:bladeFirst-start)},{bladeMax},{gear}");
                File.AppendAllText(Path.Combine(Folder,"pacing.csv"),row+"\n");
                File.AppendAllLines(Path.Combine(Folder,"hits.csv"),bladeEvents.Select(line=>$"{kit},{(rain?1:0)},{seed},{line}"));
                if(kit>=32)
                {
                    DaoSummary(kit,rain,seed);
                    foreach(var enemy in squad.Where(Standing))
                        Note($"OUTSTANDING kit={kit} rain={rain} seed={seed} index={squad.IndexOf(enemy)} pos={enemy.Position} job={enemy.CurJobDef?.defName} player={pawn.Position} playerJob={pawn.CurJobDef?.defName}");
                }
                Note("PACING "+row);
            }
            finally {bladeFoes=null;Rand.PopState();}
        }
    }
}
