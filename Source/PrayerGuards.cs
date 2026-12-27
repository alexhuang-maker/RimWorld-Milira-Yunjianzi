using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        // A spent prayer stays spent even if it lasts longer than a day.
        // The same timestamp also gates the next prayer across saves and maps.
        private int lastPrayerGuardTick=-1;
        private int PrayerGuardWait => lastPrayerGuardTick<0 ? 0 :
            Math.Max(0,GenDate.TicksPerDay-(HolyLight.Now-lastPrayerGuardTick));
        private bool CalledThisPrayer => Praying && lastPrayerGuardTick>=prayerStart;
        private bool CanCallPrayerGuards => Praying && Realm>=3 && CanPray && !CalledThisPrayer && PrayerGuardWait==0;

        private bool GuardTarget(Pawn ward) => ward is not MingshengGuardian &&
            HolyLight.Ally(ward,Pawn) && !ward.IsPrisoner && !ward.Position.Fogged(Pawn.Map);

        private Command_Action PrayerGuardCommand()
        {
            var icon=ElementSkillArt.For(YunjianziSkills.Guard);
            var cmd=new Command_Action {
                defaultLabel="圣光护卫",
                defaultDesc="静心祝 · 紫府\n指定自己、神机或其他同图友方，在其身边召来三名执盾持矛的圣卫。圣卫随行拦敌，各自被击溃时消散，收势时一同离去。\n\n每次祝祷限召一次，召唤后冷却24小时。无需额外灵力。",
                icon=icon,
                action=()=>{
                    if(!CanCallPrayerGuards)return;
                    // JobMaker can reuse the same Job object for another
                    // prayer, even when both orders happen while paused.
                    int jobId=Pawn.CurJob.loadID;
                    Find.Targeter.BeginTargeting(new TargetingParameters {
                        canTargetPawns=true, canTargetLocations=false, canTargetMechs=true,
                        canTargetHumans=true, canTargetAnimals=true, canTargetBuildings=false,
                        validator=t=>Pawn.CurJob?.loadID==jobId && t.Thing is Pawn p && GuardTarget(p)
                    },t=>{
                        if(Pawn.CurJob?.loadID==jobId && t.Thing is Pawn p)CallPrayerGuards(p);
                    },Pawn,mouseAttachment:icon);
                }
            };
            if(PrayerGuardWait>0)cmd.Disable("圣光护卫冷却中，还需 "+PrayerGuardWait.ToStringTicksToPeriod()+"。");
            else if(CalledThisPrayer)cmd.Disable("本次祝祷已经召过圣卫，下一次祝祷可再召。");
            else if(!CanCallPrayerGuards)cmd.Disable("需要紫府以上境界且正在静心祝祷。");
            return cmd;
        }

        private void CallPrayerGuards(Pawn ward)
        {
            if(!CanCallPrayerGuards || !GuardTarget(ward))return;
            var map=Pawn.Map;
            var center=ward.Position;
            var cells=GenRadial.RadialCellsAround(center,2.5f,false)
                .Where(c=>c.InBounds(map) && !c.Fogged(map) && c.Standable(map) && c.GetFirstPawn(map)==null &&
                    GenSight.LineOfSight(center,c,map,true)).ToList();
            if(cells.Count<3)
            {
                Messages.Message("受护者身边需要三处能落脚的空地。",ward,MessageTypeDefOf.RejectInput,false);
                return;
            }
            // Reserve distinct places before spending the charge. Prefer a
            // triangle with a gap in the middle for the beneficiary.
            var places=new List<IntVec3>(3);
            foreach(var offset in new[]{new IntVec3(-2,0,-1),new IntVec3(2,0,-1),new IntVec3(0,0,2)})
            {
                var cell=cells.OrderBy(c=>c.DistanceToSquared(center+offset)).First();
                cells.Remove(cell);
                places.Add(cell);
            }
            lastPrayerGuardTick=HolyLight.Now;
            foreach(var cell in places)SpawnHolyGuard(ward,cell,true);
        }

        private void SpawnHolyGuard(Pawn ward,IntVec3 cell,bool prayer)
        {
            var map=ward.Map;
            var guard=(MingshengGuardian)PawnGenerator.GeneratePawn(HolyDefs.YJZ_HolyGuard,Pawn.Faction);
            guard.Ward=ward;
            guard.Summoner=Pawn;
            if(prayer)guard.PrayerMaster=Pawn;
            else guard.End=HolyLight.Now+1200;
            GenSpawn.Spawn(guard,cell,map);
            HolyLight.Show(map,guard.DrawPos,HolyDefs.YJZ_HolyVeil,1.8f);
            map.GetComponent<HolyMap>().Shine(Radiance.Arrival,guard.DrawPos,57,guard,ward.DrawPos);
        }

        private void DismissPrayerGuards(Map map)
        {
            if(lastPrayerGuardTick<0 || map==null)return;
            foreach(var guard in map.mapPawns.AllPawnsSpawned.OfType<MingshengGuardian>()
                .Where(g=>g.PrayerMaster==Pawn).ToList())
                guard.Destroy();
        }
    }
}
