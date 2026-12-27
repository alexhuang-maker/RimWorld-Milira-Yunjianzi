using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static Pawn[] beamTargets;
        static readonly float[] beamPower=new float[3];
        static int beamPass,beamHits,beamFriendly;
        static float beamApplied;

        static void RecordSweep(Thing __instance,DamageInfo dinfo,DamageWorker.DamageResult __result)
        {
            if(beamTargets==null || dinfo.Instigator!=pawn || dinfo.Def!=DamageDefOf.Burn ||
               SanyuanDamage.InsideEffect==0 || __instance is not Pawn victim) return;
            if(victim.Faction==pawn.Faction) beamFriendly++;
            if(!beamTargets.Contains(victim)) return;
            if(Mathf.Abs(dinfo.ArmorPenetrationInt-(beamPass==2 ? 1.5f : 1f))>.001f)
                throw new System.Exception("wrong beam penetration");
            beamHits++;
            beamPower[beamPass]+=dinfo.Amount;
            beamApplied+=__result.totalDamageDealt;
        }

        // Keep the gunner stationary between beam ticks, but allow each sweep to displace it.
        // Use real regional damage, armour and hit parts. Only the charge events are supplied.
        static void SanyuanAudit()
        {
            PrepareRally(3);
            var instrument=c.Sanyuan;
            Check(YunjianziStrength.Settings.damage==40 && c.ThreadPower(Stitch.Beam)==0 &&
                  c.ThreadPower(Stitch.Link)==0,"40% strength without beam or charge affixes");
            new Harmony("local.yjz.sweep.trace").Patch(AccessTools.Method(typeof(Thing),nameof(Thing.TakeDamage)),
                postfix:new HarmonyMethod(typeof(PracticeRuntime),nameof(RecordSweep)));
            Move(mech,Cell(7,0));
            var cap=AccessTools.Field(typeof(CompSanyuan),"charge");
            var age=AccessTools.Field(typeof(CompSanyuan),"volleyAge");
            const int trials=16;
            for(int n=0;n<2;n++)
            {
                System.Array.Clear(beamPower,0,beamPower.Length);
                beamHits=0;beamApplied=0;
                for(int k=0;k<trials;k++)
                {
                    Rand.PushState(731940+n*100+k);
                    try
                    {
                        beamTargets=n==0 ? new[]{ChipFoe(16,0)} :
                            new[]{ChipFoe(16,0),ChipFoe(14,4),ChipFoe(14,-4)};
                        for(int hit=0;hit<25;hit++)
                        {
                            At(Now+30);
                            instrument.OnHit(mech,beamTargets[0],10f);
                            if(hit==23 && (float)cap.GetValue(instrument)!=96f)
                                throw new System.Exception("wrong charge before 25th hit");
                        }
                        if((float)cap.GetValue(instrument)!=100f) throw new System.Exception("not fully charged");
                        instrument.FireAtCell(beamTargets[0].Position);
                        if((float)cap.GetValue(instrument)!=0f) throw new System.Exception("failed to start volley");
                        for(int i=0;i<SanyuanRules.SweepCount*SanyuanRules.SweepTicks;i++)
                        {
                            beamPass=i/SanyuanRules.SweepTicks;
                            At(Now+1);
                            instrument.TickWorn();
                        }
                        if((int)age.GetValue(instrument)!=-1 || (float)cap.GetValue(instrument)!=0f)
                            throw new System.Exception("volley duration or self charge");
                        foreach(var p in beamTargets) if(p.Spawned) p.DeSpawn();
                        beamTargets=null;
                    }
                    finally { Rand.PopState(); }
                }
                Note($"Centipedes={1+2*n} trials={trials} avg hits={beamHits/(float)trials:F2} before armour={beamPower[0]/trials:F2}/{beamPower[1]/trials:F2}/{beamPower[2]/trials:F2} actual={beamApplied/trials:F2}");
                if(n==0)
                    Check(beamHits==trials*3 && Mathf.Abs(beamPower[0]/trials-22f)<.01f &&
                          Mathf.Abs(beamPower[1]/trials-22f)<.01f && Mathf.Abs(beamPower[2]/trials-44f)<.01f,
                          "sweeps and finisher apply base strength once");
                Check(beamApplied>0 && beamPower.All(v=>v>0) && beamFriendly==0,"all three passes hit, no friendly fire or self charge");
            }
        }
    }
}
