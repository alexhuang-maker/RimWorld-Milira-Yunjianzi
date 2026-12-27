using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        internal void RainAuditJump(IntVec3 at) => TryCastSwordRain(at);
    }

    public sealed partial class ThingYunjianziSwordShadow
    {
        internal bool RainFlying => flightState == FlightState.SwordRain;
        internal bool RainFighting => target != null && (flightState == FlightState.Windup || flightState == FlightState.Charge);
        internal bool RainTouched => flightState == FlightState.Charge && hitThisRun.Count > 0;
        internal Vector3 RainPoint => exactPosition;
        internal float RainSize => RainScale;
        internal int RainCooldown { get => nextChargeTick; set => nextChargeTick = value; }
    }

    internal static partial class PracticeRuntime
    {
        static int[] rainIds;
        static int rainUntil, rainStart, rainLanded;
        static bool downwardCleave;
        static readonly List<int> rainHits = new List<int>();
        static void TraceRainHit(Thing target,bool rainLanding)
        {
            rainHits.Add(rainLanding ? target.thingIDNumber : -target.thingIDNumber);
        }
        static ThingYunjianziSwordShadow[] RainBlades() => map.listerThings.ThingsOfDef(YJZDefOf.YJZ_Projectile_SwordShadow)
            .OfType<ThingYunjianziSwordShadow>().Where(b=>b.Owner==pawn).OrderBy(b=>b.ShadowIndex).ToArray();
        static int RainEchoes() => map.listerThings.ThingsOfDef(YJZDefOf.YJZ_Thing_SwordRainEcho).Count;
        static void RainEnemy(int x, int z)
        {
            var enemy = WardAttacker(x,z);
            enemy.stances.stunner.StunFor(500,pawn);
        }
        static void RainStep()
        {
            bool held = !pawn.Spawned;
            // Rendering can advance a different number of frames while the midair save is written.
            // Sample the actual flight just before each step rather than casting the holder on frame 110.
            if (held && pawn.ParentHolder is PawnFlyerYunjianziSwordRain flyer &&
                SwordRainStroke.Angle(flyer.FlightDirection,flyer.FlightProgress)>90f)
                downwardCleave = RainBlades().All(b=>b.RainSize==0f);
            Find.TickManager.DoSingleTick();
            var blades=RainBlades();
            if(!rainIds.SequenceEqual(blades.Select(b=>b.thingIDNumber)))
                throw new Exception($"changed blade slots {Now-rainStart}, expected {rainIds.Length}, got {blades.Length}");
            if(!pawn.Spawned)
            {
                if(blades.Any(b=>!b.RainFlying || !b.Position.InBounds(map)) || rainHits.Count!=0)
                    throw new Exception("lost formation or damage in transit");
                return;
            }
            if(!held)return;
            Check(downwardCleave,"downward cleave while all blades are merged");
            downwardCleave=false;
            rainLanded=Now;
            Note($"landing tick {Now-rainStart} hits {string.Join(",",rainHits)} echoes {RainEchoes()}");
            Check(pawn.Position==Cell(7,14) && blades.All(b=>b.RainFlying && b.Position.DistanceTo(pawn.Position)<4),
                "all original blades landed together");
            Check(blades.Last().RainCooldown==rainUntil, "prior attack cooldown preserved");
            Check(RainEchoes()==1 && rainHits.Count==3 && rainHits.All(id=>id>0) && rainHits.Distinct().Count()==3 && !rainHits.Contains(mech.thingIDNumber),
                "one echo, one direct hit per nearby enemy, no friendly hits");
        }
        static bool RainAudit()
        {
            const string midair="PracticeRainMidair";
            if(phase==54)
            {
                WardRealm(4);c.AddCultivation(c.Missing,false);Perk(YunjianziSkills.SwordRain);
                Move(pawn,Cell(-7,14));pawn.drafter.Drafted=true;
                c.Energy=c.EnergyMax;
                Check(c.ShadowCount==0,"no sword slots");
                c.RainAuditJump(Cell(0,14));
                Check(!pawn.Spawned,"zero-blade takeoff");
                for(int i=0;i<100 && !pawn.Spawned;i++)Find.TickManager.DoSingleTick();
                Check(pawn.Spawned && RainBlades().Length==0 && RainEchoes()==1, "ordinary eight-slash jump without extra blades");
                for(int i=0;i<SwordRainEchoMotion.Duration+16;i++)Find.TickManager.DoSingleTick();
                pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(YJZDefOf.YJZ_Apparel_CloudSwordArray),true);
                Check(c.ShadowCount==6 && !RainBlades().Any(),"six fully docked swords");
                Perk(YunjianziSkills.SwordRainGolden);
                At(Now+60000);c.Energy=c.EnergyMax;
                c.RainAuditJump(Cell(-9,16));
                Check(!pawn.Spawned && RainBlades().Length==6,"docked swords join without enemies");
                for(int i=0;i<100 && !pawn.Spawned;i++)Find.TickManager.DoSingleTick();
                Check(pawn.Spawned && RainBlades().Length==6 && RainEchoes()==1,"six land with no enemies");
                var slots=RainBlades().Select(b=>b.thingIDNumber).ToArray();
                rainHits.Clear();
                c.RainAuditJump(Cell(5,15));
                Check(!pawn.Spawned && slots.SequenceEqual(RainBlades().Select(b=>b.thingIDNumber)), "immediate recast reuses the same swords during split");
                for(int i=0;i<8;i++)RainEnemy(2+i,18);
                for(int i=0;i<100 && !pawn.Spawned;i++)Find.TickManager.DoSingleTick();
                Check(pawn.Spawned && RainEchoes()==2 && slots.SequenceEqual(RainBlades().Select(b=>b.thingIDNumber)) &&
                    rainHits.Count==6 && rainHits.All(id=>id>0) && rainHits.Distinct().Count()==6, "two casts, two echoes, six blades hit six of eight foes");
                foreach(var p in map.mapPawns.AllPawnsSpawned.Where(p=>p.Faction==Faction.OfEntities).ToList())p.Destroy();
                int untilDocked=c.ShadowLaunchDelay(c.ShadowCount-1,true)+SwordRainStroke.ReleaseTicks+100;
                for(int i=0;i<untilDocked && RainBlades().Any();i++)Find.TickManager.DoSingleTick();
                Check(!RainBlades().Any(),"automatic return to case after battle");
                return true;
            }
            if(phase==53)
            {
                rainHits.Clear();rainLanded=0;
                Check(!pawn.Spawned && pawn.ParentHolder is PawnFlyerYunjianziSwordRain && RainBlades().Length==rainIds.Length,
                    "reloaded pawn in flyer and restored blades");
                for(int i=0;i<100 && !pawn.Spawned;i++)RainStep();
                Check(rainLanded!=0,"landed after midflight reload");
                for(int i=0;i<8;i++)RainStep();
                Check(rainHits.Count==3 && RainEchoes()==1,"no second impact on reload");
                Reload(54);return false;
            }
            if(frame==13)
            {
                new Harmony("local.yjz.practice.rain").Patch(AccessTools.Method(typeof(CompYunjianziCultivation),"OnShadowProjectileHit"),
                    prefix:new HarmonyMethod(typeof(PracticeRuntime),nameof(TraceRainHit)));
                WardRealm(5);c.AddCultivation(c.Missing,false);
                Perk(YunjianziSkills.SwordRain);
                Perk(YunjianziSkills.SwordShadowsI);Perk(YunjianziSkills.SwordShadowsII);Perk(YunjianziSkills.SwordShadowsIII);
                Move(pawn,Cell(-7,14));pawn.drafter.Drafted=true;
                pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(YJZDefOf.YJZ_Apparel_CloudSwordArray),true);
                Move(mech,Cell(6,11));mech.stances.stunner.StunFor(350,pawn);
                RainEnemy(-12,14);RainEnemy(8,14);RainEnemy(6,16);RainEnemy(10,12);
                RainEnemy(-3,17); // outside the landing area, still in pursuit range
                Check(c.ShadowCount==14,"six array blades and eight cultivated swords");
                Check(c.Realm==5 && SwordPalette.Edge.r<.2f && SwordPalette.Edge.g>.8f && SwordPalette.Edge.b==1f &&
                    LightningPalette.Edge(c.Realm).r==1f && LightningPalette.Edge(c.Realm).b<.2f &&
                    LightningPalette.Edge(3).b==1f && LightningPalette.Edge(3).g<.5f,
                    "cyan swords independent of golden and violet lightning");
                const string bladePath="Yunjianzi/Apparel/CloudSwordArray/CloudSwordBlade";
                Check(YJZDefOf.YJZ_Projectile_SwordShadow.graphicData.texPath==bladePath &&
                    YJZDefOf.YJZ_Fleck_SwordShadowAfterimage.graphicData.texPath==bladePath &&
                    YJZDefOf.YJZ_Fleck_SwordRainBlade.graphicData.texPath==bladePath,
                    "sword shadows, blink afterimages and rain share the winged blade");
                ThingYunjianziSwordShadow.Deploy(pawn,c.ShadowCount);
                Find.Selector.ClearSelection();Messages.Clear();Find.ScreenshotModeHandler.Active=true;
                Note($"film {Screen.width} x {Screen.height}");
            }
            Find.CameraDriver.SetRootPosAndSize(Cell(0,17).ToVector3Shifted(),9.8f);
            if(frame<24)return false;
            int n=frame-24;
            if(n==22)
            {
                var blades=RainBlades();
                Check(blades.Length==14 && blades.Any(b=>b.RainFighting) && blades.Any(b=>!b.Away),"mixed sortie and docked slots");
                rainIds=blades.Select(b=>b.thingIDNumber).ToArray();
                Check(!blades.Last().Away,"last slot still waiting in dock");
                rainUntil=Now+370;blades.Last().RainCooldown=rainUntil;
                var touched=blades.Where(b=>b.RainTouched).ToArray();
                rainHits.Clear();rainStart=Now;rainLanded=0;c.Energy=c.EnergyMax;
                c.RainAuditJump(Cell(7,14));
                if(touched.Length!=0)Check(touched.All(b=>b.RainCooldown==Now+30*blades.Length),"interrupted hits pay full pass cooldown");
                Check(!pawn.Spawned && pawn.ParentHolder is PawnFlyerYunjianziSwordRain, "actual cast lifted pawn");
            }
            if(n<22 || n>=142)Find.TickManager.DoSingleTick();
            else RainStep();
            if(n==37)
                Check(RainBlades().All(b=>b.RainSize>.8f) && RainBlades().Select(b=>b.RainPoint).Distinct().Count()==14,
                    "all fourteen blades visible before convergence");
            if(n==65)
            {
                var flyer=(PawnFlyerYunjianziSwordRain)pawn.ParentHolder;
                var hand=SwordRainStroke.Hand(flyer.DrawPos,flyer.FlightDirection,flyer.FlightProgress);
                Check(flyer.BladeCount==14 && RainBlades().All(b=>b.RainSize==0f && (b.RainPoint-hand).Yto0().magnitude<.8f),
                    "all blades joined at the hand, no duplicate flight meshes");
                Check(SwordRainStroke.Length(flyer.BladeCount,flyer.FlightProgress)>6f &&
                    SwordRainStroke.Angle(flyer.FlightDirection,flyer.FlightProgress)<0f, "raised greatsword");
                GameDataSaveLoader.SaveGame(midair);
            }
            if(n==115)Check(rainLanded>0 && rainHits.Count==3,"no extra slam on next ticks");
            if(n==133)Check(RainBlades().Any(b=>b.RainFighting),"autonomous attack resumed");
            Messages.Clear();
            if(n<164 && GenCommandLine.CommandLineArgPassed("YJZRainFilm"))
            {
                // The test clock is paused between single steps. Advance the
                // real-time impact flash by the same tick for capture.
                var lightning=map.GetComponent<MapComponent_YunjianziPurpleLightning>();
                var time=AccessTools.Field(typeof(MapComponent_YunjianziPurpleLightning),"visualTime");
                time.SetValue(lightning,(float)time.GetValue(lightning)+1f/60f);
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"rain-"+n.ToString("D3")+".png"));
            }
            if(n<170)return false;
            Reload(53,midair);return false;
        }
    }
}