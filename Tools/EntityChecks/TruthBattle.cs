using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;
namespace Yunjianzi
{
    [StaticConstructorOnStartup]
    public static class TruthBattle
    {
        public static bool running;
        static int start,lastLog;
        static Map map;
        static readonly List<Pawn> bosses=new List<Pawn>();
        static readonly List<List<Pawn>> squads=new List<List<Pawn>>();
        static readonly float[] dealt=new float[2],received=new float[2];
        static readonly List<string> lines=new List<string>();
        static string Report=>Path.Combine(GenFilePaths.SaveDataFolderPath,"truth-battle.txt");
        static TruthBattle()
        {
            if(!GenCommandLine.CommandLineArgPassed("YJZTruthBattle"))return;
            var h=new Harmony("yunjianzi.truth.battleaudit");
            h.Patch(AccessTools.Method(typeof(Root_Play),"Update"),postfix:new HarmonyMethod(typeof(TruthBattle),nameof(Play)));
            h.Patch(AccessTools.Method(typeof(Thing),nameof(Thing.TakeDamage)),postfix:new HarmonyMethod(typeof(TruthBattle),nameof(Damage)));
        }
        static void Damage(Thing __instance,DamageInfo dinfo,DamageWorker.DamageResult __result)
        {
            if(!running||__result==null)return;
            for(int i=0;i<bosses.Count;i++)
            {
                if(dinfo.Instigator==bosses[i])dealt[i]+=__result.totalDamageDealt;
                if(__instance==bosses[i])received[i]+=__result.totalDamageDealt;
            }
        }
        public static void Start()
        {
            try
            {
                map=Find.CurrentMap;
                // Only this generated audit map is modified.
                foreach(var p in map.mapPawns.AllPawnsSpawned.ToList())p.Destroy(DestroyMode.Vanish);
                foreach(var c in new CellRect(25,45,170,75).ClipInsideMap(map))
                {
                    foreach(var t in c.GetThingList(map).ToList())if(t.def.destroyable)t.Destroy(DestroyMode.Vanish);
                    map.terrainGrid.SetTerrain(c,TerrainDefOf.Soil);map.roofGrid.SetRoof(c,null);map.fogGrid.Unfog(c);
                }
                Rand.PushState(11292026);
                for(int i=0;i<2;i++)
                {
                    var center=new IntVec3(55+i*105,0,80);
                    var boss=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed(i==0?"YJZ_Entity_Truth":"YJZ_Entity_Tomb"),Faction.OfEntities);
                    GenSpawn.Spawn(boss,center,map);bosses.Add(boss);
                    var team=new List<Pawn>();squads.Add(team);
                    for(int j=0;j<6;j++)
                    {
                        var p=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
                        p.equipment.DestroyAllEquipment();p.apparel.DestroyAll();
                        p.skills.GetSkill(SkillDefOf.Shooting).Level=12;p.skills.GetSkill(SkillDefOf.Melee).Level=12;
                        var weapon=(ThingWithComps)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed(j<4?"Gun_ChargeRifle":"MeleeWeapon_LongSword"),j<4?null:ThingDefOf.Plasteel);
                        weapon.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Normal,ArtGenerationContext.Colony);
                        p.equipment.AddEquipment(weapon);
                        foreach(string name in new[]{"Apparel_PowerArmor","Apparel_PowerArmorHelmet"})
                        {
                            var armor=(Apparel)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed(name));
                            armor.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Normal,ArtGenerationContext.Colony);p.apparel.Wear(armor);
                        }
                        GenSpawn.Spawn(p,center+new IntVec3(j<4?8:2,0,(j%4)*3-4),map);p.drafter.Drafted=true;
                        p.mindState.mentalStateHandler.Reset();team.Add(p);
                        p.jobs.StartJob(Attack(p,boss,j<4),JobCondition.InterruptForced);
                    }
                    LordMaker.MakeNewLord(Faction.OfEntities,new LordJob_AssaultColony(Faction.OfEntities,canKidnap:false,canTimeoutOrFlee:false,canSteal:false),map,new[]{boss});
                    lines.Add($"STATS {boss.LabelShort}: HealthScale={boss.HealthScale}, torsoHP={boss.health.hediffSet.GetPartHealth(boss.RaceProps.body.corePart)}, bodySize={boss.BodySize}, sharp={boss.GetStatValue(StatDefOf.ArmorRating_Sharp)}, blunt={boss.GetStatValue(StatDefOf.ArmorRating_Blunt)}, meleePower={boss.def.tools[0].power}");
                }
                Rand.PopState();start=lastLog=Find.TickManager.TicksGame;running=true;
                lines.Add("SCENARIO: each boss vs 6 drafted colonists, 12 shooting/melee, normal marine armor+helmets, 4 charge rifles and 2 plasteel longswords, inside barrier. No player micro or cultivated abilities. 90 seconds maximum.");
                File.WriteAllLines(Report,lines);Find.CameraDriver.SetRootPosAndSize(bosses[0].DrawPos,14);
            }
            catch(Exception e){lines.Add("FAIL setup "+e);File.WriteAllLines(Report,lines);Application.Quit();}
        }
        static Job Attack(Pawn p,Pawn target,bool ranged)
        {
            var job=JobMaker.MakeJob(ranged?JobDefOf.AttackStatic:JobDefOf.AttackMelee,target);
            job.playerForced=true;job.maxNumStaticAttacks=9999;job.expiryInterval=10000;job.endIfCantShootInMelee=false;return job;
        }
        static void Play()
        {
            if(!running||LongEventHandler.AnyEventNowOrWaiting||Current.ProgramState!=ProgramState.Playing)return;
            try
            {
                foreach(var w in Find.WindowStack.Windows.Where(w=>w.forcePause).ToList()){w.forcePause=false;Find.WindowStack.TryRemove(w,false);}
                Find.TickManager.CurTimeSpeed=TimeSpeed.Superfast;
                int now=Find.TickManager.TicksGame;
                if(now-lastLog>=600)
                {
                    lastLog=now;
                    for(int i=0;i<2;i++)
                    {
                        var b=bosses[i];var c=b.TryGetComp<CompTruth>();
                        lines.Add($"t={(now-start)/60f:0.0}s {b.LabelShort} health={b.health.summaryHealth.SummaryHealthPercent:P1}, downed={b.Downed}, dead={b.Dead}, dealt={dealt[i]:0.0}, received={received[i]:0.0}, squadStanding={squads[i].Count(p=>!p.Dead&&!p.Downed)}/6"+(c!=null?$", inner={c.triangle+c.square+c.circle:0}, complete={c.complete:0}, phase2={c.secondPhase}, field={c.BarrierActive}":""));
                        for(int j=0;j<6;j++)
                        {
                            var p=squads[i][j];
                            if(p.Spawned&&!p.Dead&&!p.Downed&&!b.Dead&&!b.Downed&&p.CurJobDef!=JobDefOf.AttackStatic&&p.CurJobDef!=JobDefOf.AttackMelee)
                                p.jobs.StartJob(Attack(p,b,j<4),JobCondition.InterruptForced);
                        }
                    }
                    if(now-start<1800)ScreenshotTaker.TakeNonSteamShot("truth-live-battle");
                    File.WriteAllLines(Report,lines);
                }
                bool finished=Enumerable.Range(0,2).All(i=>bosses[i].Dead||bosses[i].Downed||squads[i].All(p=>p.Dead||p.Downed));
                if(now-start<5400&&!finished)return;
                lines.Add(dealt[0]>0&&received[0]>0?"PASS real AI combat: boss dealt damage and inside squad damaged its body":"FAIL actual AI damage evidence missing");
                lines.Add("END ticks="+(now-start));File.WriteAllLines(Report,lines);running=false;Application.Quit();
            }
            catch(Exception e){lines.Add("FAIL live battle "+e);File.WriteAllLines(Report,lines);running=false;Application.Quit();}
        }
    }
}
