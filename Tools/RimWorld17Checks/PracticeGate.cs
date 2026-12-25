using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;
using UnityEngine;
using System.IO;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        const string WardPoolId="YJZ_Building_SpiritConvergencePool";
        const string WardGateId="YJZ_Building_CelestialDaoGate";
        static int wardReady,wardUntil,wardId;
        static CompJadeSpring SetNode(string id,int x,int z)
        {
            var b=Place<Building>(id,x,z);
            b.GetComp<CompPowerPlant>().UpdateDesiredPowerOutput();
            return b.GetComp<CompJadeSpring>();
        }
        static int wardCase,wardFilm;
        static CompJadeSpring filmGate,filmPool;
        static Pawn[] raiders;
        static void Raid(Pawn[] enemies)
        {
            LordMaker.MakeNewLord(Faction.OfEntities,new LordJob_AssaultColony(Faction.OfEntities,canKidnap:false,canTimeoutOrFlee:false,canSteal:false),map,enemies);
        }
        static void GateWalls(int x,int z)
        {
            for(int i=-3;i<=3;i++)
                for(int j=-3;j<=3;j++)
                {
                    if(Math.Max(Math.Abs(i),Math.Abs(j))==3)Place<Building>("Wall",x+i,z+j,ThingDefOf.Steel);
                    map.roofGrid.SetRoof(Cell(x+i,z+j),RoofDefOf.RoofConstructed);
                }
        }
        static void WardGround(int x,int z,int radius,bool enclosed=false)
        {
            foreach(var cell in CellRect.CenteredOn(Cell(x,z),radius).ClipInsideMap(map))
            {
                foreach(var t in cell.GetThingList(map).ToList())
                    if(t is Pawn other)Move(other,Cell(-33,0));
                    else if(t.def.destroyable)t.Destroy();
                map.terrainGrid.SetTerrain(cell,TerrainDefOf.Soil);
                map.roofGrid.SetRoof(cell,null);
                if(enclosed && Math.Max(Math.Abs(cell.x-Cell(x,z).x),Math.Abs(cell.z-Cell(x,z).z))==radius)
                    Place<Building>("Wall",cell.x-map.Center.x,cell.z-map.Center.z,ThingDefOf.Steel);
                if(enclosed)map.roofGrid.SetRoof(cell,RoofDefOf.RoofConstructed);
            }
        }
        static bool WardFilm()
        {
            const int x=103;
            int n=frame-(wardFilm==0?92:36);
            if(frame==13)
            {
                WardRealm(4);
                ChooseWards(cases[wardFilm+5].Split('+'));
                At(Now+((12-GenLocalDate.HourOfDay(map)+24)%24)*2500);
                Move(pawn,Cell(23,23));Move(mech,Cell(23,21));
                pawn.drafter.Drafted=true;mech.drafter.Drafted=true;
                filmGate=SetNode(WardGateId,-7,-12);
                filmPool=SetNode(WardPoolId,-1,-12);
                filmPool.reserve=800;
                GateWalls(-7,-12);
                WardGround(x,-12,12);
                Find.Selector.ClearSelection();
                Find.ScreenshotModeHandler.Active=true;
                Find.CameraDriver.SetRootPosAndSize(Cell(wardFilm==0?-5:x-1,-12).ToVector3Shifted(),wardFilm==0?6.6f:5.8f);
                Messages.Clear();
            }
            if(n>=-58 && n<-26)
            {
                for(int i=0;i<3;i++)Find.TickManager.DoSingleTick();
                Messages.Clear();
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"watch-"+(n+58).ToString("D3")+".png"));
            }
            if(n==-26)Find.CameraDriver.SetRootPosAndSize(Cell(x-1,-12).ToVector3Shifted(),5.8f);
            if(n==-10)
            {
                raiders=new[]{WardAttacker(x,-11),WardAttacker(x,-13),WardAttacker(x+2,-12)};
                Raid(raiders);
            }
            if(n<0)return false;
            if(n==5)map.GetComponent<JadeCourtyards>().TickGateWards(Now);
            if(n>=5)
                for(int i=0;i<3;i++)Find.TickManager.DoSingleTick();
            if(n==9)Check(filmPool.reserve<=606,"two slots against three raiders "+cases[wardFilm+5]);
            Messages.Clear();
            if(n<70)ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"watch-"+(32+70*wardFilm+n).ToString("D3")+".png"));
            if(n<74)return false;
            Note($"SCENE {cases[wardFilm+5]} guards={filmGate.Ward(0).summon?.Spawned}/{filmGate.Ward(1).summon?.Spawned} left={filmPool.reserve} gate={filmGate.parent.HitPoints} upright={raiders.Count(x=>x.Spawned && !x.Dead && !x.Downed)}");
            if(++wardFilm==3)return true;
            Reload(98);return false;
        }
        static readonly string[] cases={"thunder","water","holy","fire","wind","water+holy","thunder+fire","wind+water"};
        static Pawn WardAttacker(int x,int z)
        {
            var p=PawnGenerator.GeneratePawn(PawnKindDef.Named("YJZ_Entity_Blade"),Faction.OfEntities);
            GenSpawn.Spawn(p,Cell(x,z),map);
            p.GetComp<CompYunjianziEntity>().residenceRaider=true;
            return p;
        }
        static void ChooseWards(params string[] ids)
        {
            var paths=(List<string>)AccessTools.Field(typeof(CompYunjianziCultivation),"selectedDaoPaths").GetValue(c);
            paths.Clear();paths.AddRange(ids);
        }
        static void WardRealm(int value)=>pawn.health.hediffSet.GetFirstHediffOfDef(YJZDefOf.YJZ_CultivationRealm).Severity=value;
        static bool GateAudit()
        {
            var net=map.GetComponent<JadeCourtyards>();
            // Map generation is random. Isolate the designated raiders from any preexisting
            // hostile animals or other active threats in this disposable test map.
            if(phase!=96 && frame==13)
            {
                foreach(var other in map.mapPawns.AllPawnsSpawned.Where(net.Intruder).ToList())
                {
                    Note($"ambient {other} {other.Position}");
                    other.DeSpawn();
                }
            }
            if(phase==98)return WardFilm();
            if(phase==95)
            {
                var gate=SetNode(WardGateId,-15,-12);
                var a=SetNode(WardPoolId,4,-12);
                var b=SetNode(WardPoolId,24,-12);
                var isolated=SetNode(WardPoolId,17,21);
                GateWalls(-15,-12);
                WardGround(114,114,6,true);
                a.reserve=40;b.reserve=59;isolated.reserve=1000;
                net.TickGateWards(Now);
                Note($"gate={gate.Online} a={a.Online}/{a.hops} b={b.Online}/{b.hops} remote={isolated.hops} realm={c.Realm} stored={net.WardReserve()}");
                Check(gate.Online && b.hops==2 && net.WardReserve()==99,"multi hop linked reserves only");
                Check(gate.CompGetGizmosExtra().Count()==2,"no new manual defense actions");
                ChooseWards("water","holy","fire");
                Check(c.GatePath(0)=="water" && c.GatePath(1)==null,"one seat before golden core");
                WardRealm(4);
                Check(c.GatePath(1)=="holy" && c.GatePath(2)==null,"two permanent paths only");
                Check(!gate.CompGetGizmosExtra().OfType<Command_Toggle>().Any() && gate.WardDetails().Contains("圣卫临庭") &&
                    gate.WardDetails().Contains("潮灵护院"),"both slots automatic and read only");
                Check(c.RetreatDefense(platform,platform.GetComp<CompYunjianziMeditationSeat>(),true).Contains("潮灵护院"),"retreat shows live defense");
                var foe=WardAttacker(22,-7);
                Check(gate.WardReadout().Contains("全图") && !gate.Covers(foe.Position),"map-wide status distinct from local bonuses");
                net.TickGateWards(Now);
                Check(net.Intruder(foe) && a.reserve==40 && b.reserve==59 && gate.Ward(0).ready==0,"insufficient funds untouched");
                b.reserve=160;
                var relayPower=a.parent.GetComp<CompPowerTrader>();
                relayPower.PowerOn=false;
                net.TickGateWards(Now);
                Check(net.WardReserve()==0 && gate.Ward(0).ready==0 && b.reserve==160,"offline relay disconnects branch");
                relayPower.PowerOn=true;
                relayPower.parent.GetComp<CompPowerPlant>().UpdateDesiredPowerOutput();
                Move(foe,Cell(114,114));
                var distance=gate.parent.Position.DistanceTo(foe.Position);
                Check(distance>170 && gate.parent.Position.Roofed(map) && foe.Position.Roofed(map) &&
                    !GenSight.LineOfSight(gate.parent.Position,foe.Position,map,true) && !net.At(foe.Position).Active,
                    $"two enclosed rooms {distance:0.0} cells apart without local influence");
                b.reserve=100;
                Note($"far active={net.Intruder(foe)} cached={map.attackTargetsCache.TargetsHostileToColony.Contains(foe)} position={foe.Position} fog={foe.Position.Fogged(map)} a={a.reserve} b={b.reserve} total={net.WardReserve()} threats={string.Join(",",map.mapPawns.AllPawnsSpawned.Where(net.Intruder))}");
                float before=c.Energy;
                var at=foe.Position;
                net.TickGateWards(Now);
                var tide=gate.Ward(0).summon as WaterSpirit;
                Note($"tide={tide} at={tide?.Position} second={gate.Ward(1).summon} a={a.reserve} b={b.reserve} total={net.WardReserve()}");
                Check(tide?.gateWard==true && tide.Position.InHorDistOf(at,3) && gate.Ward(1).summon==null && b.reserve==0 && a.reserve==40,"water spirit lands inside distant room and pays fullest first");
                Check(tide.health.hediffSet.GetFirstHediffOfDef(WaterDefs.YJZ_WaterWard)?.Severity==48,"reinforced water shield");
                Check(foe.Position!=at && tide.Ready>Now && map.listerThings.ThingsOfDef(WaterDefs.YJZ_WaterBolt).Any(),"water bolt and autonomous push");
                Check(c.Energy==before && isolated.reserve==1000,"no draw from owner or isolated pool");
                Move(foe,Cell(17,18));
                net.TickGateWards(Now);
                Check(tide.Position.InHorDistOf(foe.Position,3) && isolated.reserve==1000 && net.WardReserve()==40,"retarget across walls without a second debit");
                Move(foe,at);
                b.reserve=60;
                net.TickGateWards(Now);
                var holy=gate.Ward(1).summon as MingshengGuardian;
                Note($"holy={holy} ready={gate.Ward(1).ready} left={net.WardReserve()} shield={holy?.health.hediffSet.HasHediff(HolyDefs.YJZ_HolyWard)}");
                Check(holy?.gateWard==true && holy.Position.InHorDistOf(at,3) && a.reserve==0 && b.reserve==0 && holy.health.hediffSet.HasHediff(HolyDefs.YJZ_HolyWard),"shield guard without mech and combined payment");
                foreach(var defender in new Pawn[]{holy,tide})
                    Check(!defender.Drafted && !defender.GetGizmos().OfType<Command>().Any() &&
                        !defender.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto,Cell(1,3))),"no draft or move orders "+defender.def.defName);
                holy.TakeDamage(new DamageInfo(DamageDefOf.Blunt,10,1f,-1,foe));
                Check(Math.Abs(holy.health.hediffSet.GetFirstHediffOfDef(HolyDefs.YJZ_HolyWard).Severity-14)<.01,"opening guard blocks 60 percent before shield");
                Check(gate.Ward(0).summon==tide && gate.Ward(0).until==Now+GateWard.Duration,"no double cast");
                At(Now+60);map.GetComponent<WaterMap>().MapComponentTick();
                Check(tide.health.hediffSet.HasHediff(WaterDefs.YJZ_WaterBoat),"independent allied ripple");
                wardReady=gate.Ward(0).ready;wardUntil=gate.Ward(0).until;wardId=tide.thingIDNumber;
                GameDataSaveLoader.SaveGame("PracticeGate");
                Reload(96,"PracticeGate");return false;
            }
            if(phase==96)
            {
                var gate=net.Primary;
                var tide=gate.Ward(0).summon;
                net.TickGateWards(Now);
                Check(gate.Ward(0).summon is WaterSpirit {gateWard:true} && tide.thingIDNumber==wardId &&
                    gate.Ward(1).summon is MingshengGuardian {gateWard:true} && gate.Ward(0).ready==wardReady &&
                    gate.Ward(0).until==wardUntil && net.WardReserve()<10,"midfight load preserves two summons and cooldowns");
                foreach(var node in net.nodes.Where(x=>x.upstream!=null))node.reserve=400;
                ChooseWards("wind","fire");net.TickGateWards(Now);
                Check(tide.Destroyed && gate.Ward(1).summon==null && net.WardReserve()==800 && gate.Ward(0).ready==wardReady,"respec retires wards without resetting cooldown");
                At(wardReady+1);
                var enemy=map.mapPawns.AllPawnsSpawned.First(p=>p.def.defName=="YJZ_Entity_Blade");
                Move(enemy,Cell(114,114));
                var side=WardAttacker(115,114);
                Move(mech,Cell(114,113));
                var hp=mech.health.summaryHealth.SummaryHealthPercent;
                var life=side.health.summaryHealth.SummaryHealthPercent;
                net.TickGateWards(Now);
                Note($"wind={enemy.health.hediffSet.HasHediff(WindDefs.YJZ_WindBind)} sideLife={life}->{side.health.summaryHealth.SummaryHealthPercent}");
                Check(enemy.health.hediffSet.HasHediff(WindDefs.YJZ_WindBind) && side.health.summaryHealth.SummaryHealthPercent<life,"wind and ground fire inside distant room");
                Check(net.WardReserve()==600 && mech.health.summaryHealth.SummaryHealthPercent==hp && !map.listerThings.ThingsOfDef(ThingDefOf.Fire).Any(),"no friendly damage or normal fires");
                c.ClearDaoChoices();net.TickGateWards(Now);
                Check(gate.Ward(0).until==0 && gate.Ward(1).until==0,"dao reset stops both");
                ChooseWards("thunder");At(gate.Ward(0).ready+1);
                var distant=WardAttacker(113,114);
                net.TickGateWards(Now);
                Check(gate.Ward(0).summon?.Position.InHorDistOf(Cell(114,114),4)==true &&
                    distant.health.summaryHealth.SummaryHealthPercent<1 && net.WardReserve()==500,"lightning crosses two sets of walls and roof");
                ChooseWards("holy");
                At(gate.Ward(0).ready+1);
                pawn.DeSpawn();
                WardAttacker(-10,-10);
                net.TickGateWards(Now);
                Check(gate.Ward(0).summon is MingshengGuardian && net.WardReserve()==400,"guard when owner off map");
                var keeper=gate.Ward(0).summon;
                gate.parent.GetComp<CompPowerTrader>().PowerOn=false;
                net.TickGateWards(Now);
                Check(keeper.Destroyed && gate.Ward(0).ready>Now,"shut down recalls guardian without resetting timer");
                wardCase=0;Reload(97);return false;
            }
            string which=cases[wardCase];
            Rand.PushState(801);
            try
            {
                WardRealm(4);
                ChooseWards(which.Split('+'));
                Move(pawn,Cell(23,23)); Move(mech,Cell(23,21));
                pawn.drafter.Drafted=true;mech.drafter.Drafted=true;
                var gate=SetNode(WardGateId,-8,-12);
                var pool=SetNode(WardPoolId,11,-12);
                pool.reserve=600;
                GateWalls(-8,-12);
                WardGround(103,-12,12);
                var e=WardAttacker(103,-12);
                Raid(new[]{e});
                var job=JobMaker.MakeJob(JobDefOf.AttackMelee,gate.parent);
                job.expiryInterval=1800;
                e.jobs.StartJob(job,JobCondition.InterruptForced);
                int start=Now,hp=gate.parent.HitPoints;
                net.TickGateWards(Now);
                Check(gate.Ward(0).ready>Now && pool.reserve==(which.Contains("+")?400:500),"paid "+which);
                if(which=="thunder")
                {
                    var beast=gate.Ward(0).summon;
                    Check(!beast.GetGizmos().OfType<Command>().Any() && !beast.jobs.TryTakeOrderedJob(
                        JobMaker.MakeJob(JobDefOf.Goto,Cell(20,20))),"no direct control of gate lightning spirit");
                }
                int count=0;
                while(Now-start<1080 && e.Spawned && !e.Downed && !e.Dead && gate.parent.Spawned && count++<1090)
                    Find.TickManager.DoSingleTick();
                Note($"FIGHT {which} ticks={Now-start} disabled={e.Downed||e.Dead||!e.Spawned} health={e.health.summaryHealth.SummaryHealthPercent:0.000} gateLost={hp-gate.parent.HitPoints} pool={pool.reserve} target={e.Position} gate={gate.Online}");
                Check(e.Dead || e.Downed || !e.Spawned || e.health.summaryHealth.SummaryHealthPercent<1,"combat hit "+which);
                At(start+1081);net.TickGateWards(Now);
                Check(gate.Ward(0).summon==null && gate.Ward(1).summon==null && gate.Ward(0).ready>Now,"lifetime and cooldown "+which);
            }
            finally {Rand.PopState();}
            if(++wardCase>=cases.Length){wardFilm=0;Reload(98);return false;}
            Reload(97);return false;
        }
    }
}
