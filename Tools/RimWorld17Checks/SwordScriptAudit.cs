using HarmonyLib;
using RimWorld;
using Verse;
using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;

namespace Yunjianzi
{
    internal static partial class RobeAudit
    {
        static MapComponent_BladeFlight flights;
        static int flightCount, bladeId, savedStart;
        static Pawn enemy,other,friend;
        static CompZhuxie soul;
        static int Now=>Find.TickManager.TicksGame;
        static float Loss(Pawn p)=>p.Dead?9999:p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h=>h.Severity);
        static void AdvanceFx(int ticks)
        {
            for(int i=0;i<ticks;i++){Find.TickManager.DebugSetTicksGame(Now+1);flights.MapComponentTick();}
        }
        static Pawn SpawnAt(int x,int z,Faction faction)
        {
            var p=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("Mech_CentipedeGunner"),faction);
            GenSpawn.Spawn(p,new IntVec3(x,0,z),map);return p;
        }
        static void Hit(Pawn victim)
        {
            var d=new DamageInfo(DamageDefOf.Cut,1,20,-1,pawn,null,YJZDefOf.YJZ_Weapon_Zhuxie);
            d.SetIgnoreArmor(true);victim.TakeDamage(d);
        }
        static void CheckVolleys()
        {
            pawn.Position=new IntVec3(86,0,89);pawn.Notify_Teleported();
            soul.slots=Enumerable.Repeat(-1,5).ToList();
            flights.flights.Clear();
            var target=SpawnAt(89,89,Faction.OfMechanoids);
            var origin=pawn.Position.ToVector3Shifted();
            var end=target.Position.ToVector3Shifted();
            var block=GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall,ThingDefOf.Steel),new IntVec3(87,0,89),map);
            var obstructed=new BladeFlight{owner=pawn,a=origin,b=end,skill=Stitch.Pierce,damage=60,start=Now,end=Now+7};
            flights.Add(obstructed);AdvanceFx(25);
            Req(obstructed.done&&Loss(target)==0,"sword crossed wall");
            block.Destroy();
            target.Destroy(DestroyMode.Vanish);
            Say("PASS wall blocks pierce");
            for(int realm=1;realm<=5;realm++)
            {
                c.RealmHediff.Severity=realm;
                soul.path.xp=RobePath.Cost(realm*10);soul.merit=CompZhuxie.Cost(realm*10);
                soul.path.picks=Enumerable.Range(0,10*realm).Select(i=>
                    (int)new[]{Stitch.Twin,Stitch.Stars,Stitch.Pierce,Stitch.LastGift,Stitch.Spirit}[i%5]*4+3).ToList();
                AdvanceFx(150);
                soul.path.chain=soul.starCount=0;
                var victim=SpawnAt(87,89,Faction.OfMechanoids);
                var rear=SpawnAt(89,89,Faction.OfMechanoids);
                var ally=SpawnAt(88,89,Faction.OfPlayer);
                for(int i=0;i<3;i++)Hit(victim);
                var barrage=flights.flights.ToArray();
                Req(barrage.Length==7&&barrage.Count(f=>f.skill==Stitch.Pierce)==1,"excess combo "+realm+" "+barrage.Length);
                float booked=barrage.Sum(f=>f.damage);
                float before=Loss(victim)+Loss(rear);
                c.Energy=0;AdvanceFx(45);
                float dealt=Loss(victim)+Loss(rear)-before;
                Req(dealt>0&&Loss(ally)==0&&c.Energy>0&&soul.path.chain==0&&soul.starCount==0&&
                    flights.flights.Count==0&&barrage.All(f=>f.done),"volley resolution "+realm);
                Say($"PASS extreme r{realm} 3 strikes, 7 flights, raw={booked:0.0}, injuries={(dealt>9000?"lethal":dealt.ToString("0.0"))}, energy={c.Energy:0.0}, friendly=0, extra=0");
                foreach(var p in new[]{victim,rear,ally})if(p.Spawned)p.Destroy(DestroyMode.Vanish);
            }
            for(int i=0;i<120;i++)flights.Add(new BladeFlight{owner=pawn,a=origin,b=end,skill=Stitch.Twin,damage=1,start=Now,end=Now+12});
            Req(flights.flights.Count==80,"flight limit");
            AdvanceFx(30);Req(flights.flights.Count==0,"cleanup");
            Say("PASS 120 simultaneous submissions capped at 80, all expired");
        }
        static void ScriptSetup()
        {
            if(!c.HoldingZhuxie)AccessTools.Method(c.GetType(),"SummonZhuxie").Invoke(c,null);
            soul=c.Blade;bladeId=pawn.equipment.Primary.thingIDNumber;
            c.RealmHediff.Severity=3;
            c.AddCultivation(500,false);c.Energy=c.EnergyMax;
            soul.path.xp=RobePath.Cost(30);soul.merit=CompZhuxie.Cost(30);
            soul.grades=Enumerable.Repeat(60,30).ToList();
            soul.path.picks=Enumerable.Range(70,12).Select(i=>i*4+1).ToList();
            flights=map.GetComponent<MapComponent_BladeFlight>();
            pawn.pather.StopDead();pawn.Position=new IntVec3(91,0,96);pawn.Notify_Teleported();
            enemy=SpawnAt(93,96,Faction.OfMechanoids);other=SpawnAt(96,96,Faction.OfMechanoids);
            friend=SpawnAt(94,97,Faction.OfPlayer);
            Find.Selector.ClearSelection();
            Find.CameraDriver.SetRootPosAndSize(new Vector3(93,0,96),11);
            Req(c.ShadowCount==1,"forge "+c.ShadowCount);
            c.OnShadowProjectileHit(enemy,0);
            Req(soul.mark==enemy && flights.flights.Any(f=>f.skill==Stitch.Ricochet),"shadow brand and bounce");
            float old=Loss(other);
            c.Energy=0;
            AdvanceFx(14);
            Req(Loss(other)>old&&soul.mark==other&&c.Energy>0,"transfer or spirit "+Loss(other));
            Say("PASS physical shadow hit, bounce dealt damage, transferred mark and restored energy");
            c.OnShadowProjectileHit(enemy,0);
            c.OnShadowProjectileHit(enemy,0);
            Req(flights.flights.Any(f=>f.skill==Stitch.RecallEdge),"no recall");
            old=Loss(enemy);AdvanceFx(20);
            Req(Loss(enemy)>old,"no recall hit");
            Say("PASS three shadow hits recall through enemies");
            Hit(enemy);
            Req(flights.flights.Any(f=>f.skill==Stitch.Pierce)&&flights.flights.Any(f=>f.skill==Stitch.Brand),"real melee trigger "+soul.path.chain);
            float friendBefore=Loss(friend);
            old=Loss(other);AdvanceFx(18);
            Req(Loss(other)>old&&Loss(friend)==friendBefore,"pierce damage or friendly fire");
            Say("PASS melee detonates mark and pierces second target; ally intact");
            Hit(enemy);
            Req(soul.starCount==2&&soul.path.chain==2,"chain progress "+soul.path.chain);
            soul.mark=enemy;soul.brandUntil=Now+240;
            Say("PASS charge 2/3");
        }
        static void ScriptFrames()
        {
            if(++frame==6 || frame==27||frame==48||frame==68) Messages.Clear();
            if(stage==20){
                if(frame==14)ScreenshotTaker.TakeNonSteamShot("stars");
                if(frame==18){
                    Hit(enemy);
                    Req(flights.flights.Count(f=>f.skill==Stitch.Twin)==2&&flights.flights.Count(f=>f.skill==Stitch.Stars)==4,"twin combo");
                    AdvanceFx(7);
                }
                if(frame==34)ScreenshotTaker.TakeNonSteamShot("cross");
                if(frame==41){
                    float previous=Loss(other);
                    AdvanceFx(21);
                    Req(Loss(other)>previous,"third combo no damage");
                    Say("PASS 2 cross cuts + 4 homing swords; second enemy took damage");
                    c.Shield=1;var damage=new DamageInfo(DamageDefOf.Cut,20,1,-1,other);
                    c.PostPreApplyDamage(ref damage,out _);
                    Req(flights.flights.Any(f=>f.skill==Stitch.Counter),"shield riposte");
                    AdvanceFx(9);
                }
                if(frame==54)ScreenshotTaker.TakeNonSteamShot("counter");
                if(frame==60){
                    AdvanceFx(21);Req(!enemy.Dead,"arena lost target");
                    var echo=(ThingYunjianziSwordRainEcho)ThingMaker.MakeThing(YJZDefOf.YJZ_Thing_SwordRainEcho);
                    GenSpawn.Spawn(echo,enemy.Position,map);
                    echo.Initialize(pawn,40,4,enemy.DrawPos);
                    AccessTools.Method(echo.GetType(),"HitAlongSegment").Invoke(echo,new object[]{enemy.DrawPos-Vector3.forward,enemy.DrawPos+Vector3.forward});
                    Req(flights.flights.Any(f=>f.skill==Stitch.Downpour),"rainfall");
                    echo.Destroy();
                    var extra=SpawnAt(97,97,Faction.OfMechanoids);Defeat(extra,pawn);
                    Req(flights.flights.Any(f=>f.skill==Stitch.LastGift),"kill gift");
                    AdvanceFx(8);
                }
                if(frame==75)ScreenshotTaker.TakeNonSteamShot("fall");
                if(frame<86)return;
                // RimWorld advances ticks on map initialization. Schedule these two impacts
                // past that interval and distinguish them from new shadow procs on load.
                savedStart=Now+90;
                foreach(var f in flights.flights.Where(f=>!f.done)){f.end+=savedStart-f.start;f.start=savedStart;}
                flightCount=flights.flights.Count(f=>!f.done);Req(flightCount>0,"no active flight");
                // Archive the sword on the ground, with an unclaimed upgrade and a pending seal.
                soul.slots[0]=-2;
                saved=soul.Cards;
                Req(pawn.equipment.TryDropEquipment(pawn.equipment.Primary,out var lost,pawn.Position),"drop");
                Req(!soul.CanLearn&&!soul.Learn(saved[0],30)&&!soul.Choose(0,0)&&c.ShadowCount==1,"unarmed gating");
                oldKills=soul.kills;
                var v=SpawnAt(98,95,Faction.OfMechanoids);Defeat(v,pawn);
                Req(soul.kills==oldKills,"unarmed kill");
                Say("PASS counter, RainEcho, kill trigger; empty hand denies 3 upgrade paths");
                GameDataSaveLoader.SaveGame("ScriptFlight");stage=21;frame=0;GameDataSaveLoader.LoadGame("ScriptFlight");return;
            }
            if(stage==21){
                if(frame<26)return;
                map=Find.CurrentMap;pawn=map.mapPawns.AllPawnsSpawned.Single(p=>p.thingIDNumber==tid);
                c=pawn.TryGetComp<CompYunjianziCultivation>();soul=c.Blade;r=c.WornRobe;
                flights=map.GetComponent<MapComponent_BladeFlight>();
                Req(!c.HoldingZhuxie&&flights.flights.Count(v=>!v.done&&v.start==savedStart&&v.owner==pawn)==flightCount&&soul.Cards.SequenceEqual(saved)&&soul.path.picks.Count==12&&c.ShadowCount==1,$"unarmed reload sword={c.HoldingZhuxie}, flights={flights.flights.Count(v=>!v.done&&v.start==savedStart&&v.owner==pawn)}/{flightCount}, now={Now}, cards={string.Join(",",soul.Cards)}/{string.Join(",",saved)}, learned={soul.path.picks.Count}, shadow={c.ShadowCount}");
                var pending=flights.flights.Where(f=>f.start==savedStart).ToList();
                AdvanceFx(savedStart+25-Now);Req(pending.All(f=>f.done),"reload impact");
                var foe=SpawnAt(96,93,Faction.OfMechanoids);
                c.Energy=c.EnergyMax;
                bool blink=(bool)AccessTools.Method(c.GetType(),"TryBlink").Invoke(c,new object[]{foe,true});
                Req(blink && flights.flights.Any(f=>f.skill==Stitch.Rift)&&flights.flights.Any(f=>f.skill==Stitch.Downpour),"rift combo "+blink);
                Say("PASS unarmed save/load, passive sword effect, delayed impacts, blink + falling blade");
                win=new RobeWindow(c,r){swordPage=true};Find.WindowStack.Add(win);
                frame=0;stage=22;return;
            }
            if(frame==14)ScreenshotTaker.TakeNonSteamShot("unarmed");
            if(frame<23)return;win.Close();
            var sword=map.listerThings.ThingsOfDef(YJZDefOf.YJZ_Weapon_Zhuxie).OfType<ThingWithComps>().Single(t=>t.thingIDNumber==bladeId);
            sword.DeSpawn();pawn.equipment.AddEquipment(sword);
            Req(c.Blade==soul&&soul.Choose(0,0)&&soul.Learn(saved[0],30),"re-equip");
            c.CheckSwordPowers(Enemy("Mech_CentipedeGunner",Faction.OfMechanoids),Enemy("YJZ_Entity_Tomb",Faction.OfEntities),Req,Say);
            CheckVolleys();Say("PASS SCRIPT");done=true;Application.Quit();
        }
        static int oldKills;
    }
}
