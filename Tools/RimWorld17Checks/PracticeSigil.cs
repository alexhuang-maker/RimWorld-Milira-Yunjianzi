using System.IO;
using System.Collections.Generic;
using HarmonyLib;
using Verse.AI;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        // This fixture steps DoSingleTick explicitly, including during capture and reload.
        static bool HoldSigilClock() => false;
        static int sigilStart;
        static bool SigilAudit()
        {
            if(phase==47)
            {
                PrepareRally(3);Move(pawn,Cell(15,15));pawn.drafter.Drafted=true;
                foreach(var p in RallyTeam())p.drafter.Drafted=true;
                c.Energy=c.EnergyMax;
                Check(c.Rally(c.Sanyuan)==2,"form seals before saving");
                sigilStart=Now;
                for(int i=0;i<6;i++)Find.TickManager.DoSingleTick();
                Save(48,"PracticeOpenSigils");return false;
            }
            if(phase==48)
            {
                Check(map.GetComponent<MapComponent_SanyuanGates>().Opening(pawn) &&
                    c.Rally(c.Sanyuan)==0 && c.rallyReady==0,"pending gate survives reload and blocks a second order");
                while(Now<sigilStart+SanyuanGate.OpenTicks)Find.TickManager.DoSingleTick();
                Check(c.rallyReady==sigilStart+SanyuanGate.OpenTicks+1800 &&
                    RallyTeam().All(m=>m.Position.InHorDistOf(pawn.Position,5)) &&
                    c.Energy==c.EnergyMax-Mathf.Ceil(c.EnergyMax*.04f),"one landing and one payment after mid-cast reload");
                Reload(49);return false;
            }
            if(phase==49)
            {
                PrepareRally(3);Move(pawn,Cell(15,15));pawn.drafter.Drafted=true;
                c.Energy=c.EnergyMax;
                Check(c.Rally(c.Sanyuan)==2,"open both seals");
                foreach(var v in GenAdj.AdjacentCells)Place<Building>("Wall",15+v.x,15+v.z,ThingDefOf.Steel);
                for(int i=0;i<14;i++)Find.TickManager.DoSingleTick();
                Check(c.rallyReady==0 && c.Energy==c.EnergyMax && !map.GetComponent<MapComponent_SanyuanGates>().Opening(pawn)
                    && RallyTeam().All(m=>!m.Position.InHorDistOf(pawn.Position,5)),"obstructed after opening, no payment or teleport");
                foreach(var v in GenAdj.AdjacentCells) Cell(15+v.x,15+v.z).GetEdifice(map).Destroy();
                Check(c.Rally(c.Sanyuan)==2,"retry after removing walls");
                Place<Building>("Wall",17,15,ThingDefOf.Steel);
                for(int i=0;i<SanyuanGate.OpenTicks;i++)Find.TickManager.DoSingleTick();
                var partial=(List<SanyuanGate>)AccessTools.Field(typeof(MapComponent_SanyuanGates),"gates").GetValue(map.GetComponent<MapComponent_SanyuanGates>());
                Check(partial.Count==1 && partial[0].landed && partial[0].cells.Count==1 &&
                    partial[0].team.Count==1 && partial[0].team[0].Position==Cell(13,15),
                    "occupied destination dropped, remaining marker stays with its own machine");
                if(GenCommandLine.CommandLineArgPassed("YJZRallyAudit")){Reload(2000);return false;}
                return true;
            }
            int count=phase==45 ? 2 : 9;
            if(frame==13)
            {
                PrepareRally(count==2?3:5);
                if(count==9)
                {
                    Perk(YunjianziSkills.ShenjiDualControl);Perk(YunjianziSkills.ShenjiQuadControl);
                    for(int i=0;i<7;i++)new ScenPart_YunjianziStartingShenji().GrantAt(pawn,Cell(-18,i+9));
                }
                Move(pawn,Cell(15,15)); pawn.drafter.Drafted=true;pawn.Rotation=Rot4.South;
                int n=0;
                foreach(var p in RallyTeam())
                {
                    Move(p,Cell(-16,10+n++));
                    p.drafter.Drafted=true;
                    p.Rotation=Rot4.South;
                }
                c.Energy=c.EnergyMax;
                Find.Selector.ClearSelection();Find.ScreenshotModeHandler.Active=true;
                Note($"film {Screen.width} x {Screen.height}");
            }
            Find.CameraDriver.SetRootPosAndSize(Cell(15,15).ToVector3Shifted(),7.85f);
            if(frame<26)return false;
            int f=frame-26;
            var gates=map.GetComponent<MapComponent_SanyuanGates>();
            if(f<10)
            {
                c.RallyCommand(c.Sanyuan).GizmoUpdateOnMouseover();
                if(f==9)Check(c.rallyReady==0 && c.Energy==c.EnergyMax && !gates.Opening(pawn),"preview costs nothing and opens no gates");
            }
            if(f==10)
            {
                sigilStart=Now;
                Check(c.Rally(c.Sanyuan)==count && c.Rally(c.Sanyuan)==0,"single pre-cast per owner");
            }
            if(f!=10)
                for(int i=0;i<(count==9 && f>22 ? 3 : 1);i++) Find.TickManager.DoSingleTick();
            if(f>22) gates.AdvanceMarks(1f/60f);
            var team=RallyTeam();
            // At pause PreDrawPosCalculation multiplies smoothing by zero. Sync to real path progress.
            foreach(var machine in team) machine.Drawer.tweener.ResetTweenedPosToRoot();
            if(f>=10 && Now-sigilStart<SanyuanGate.OpenTicks)
            {
                if(team.Any(m=>m.Position.InHorDistOf(pawn.Position,5)) || c.rallyReady!=0)
                    throw new System.Exception("early landing");
            }
            if(f==22)
                Check(team.Length==count && team.All(m=>m.Position.InHorDistOf(pawn.Position,5)) &&
                    team.Select(m=>m.Position).Distinct().Count()==count &&
                    team.All(m=>team.Any(other=>other.Position.z==m.Position.z && other.Position.x+m.Position.x==2*pawn.Position.x)) &&
                    c.rallyReady==sigilStart+SanyuanGate.OpenTicks+1800,
                    $"{count} separate seals, landed after {c.rallyReady-1800-sigilStart} ticks");
            if(f==22)
            {
                var messages=(List<Message>)AccessTools.Field(typeof(Messages),"liveMessages").GetValue(null);
                var msg=messages.Single(m=>m.text.Contains("台神机归位"));
                Check(msg.lookTargets.targets.Count==count && team.All(p=>msg.lookTargets.targets.Any(t=>t.Thing==p)),
                    "rally message points to each arrival, not the caller");
            }
            // Exercise the mobile marker while the seal stays behind. Only this fixture orders a move.
            if(f==55 && count==2)
            {
                var runner=team.OrderBy(p=>p.Position.x).First();
                var go=JobMaker.MakeJob(JobDefOf.Goto,Cell(10,12));
                Check(runner.jobs.TryTakeOrderedJob(go),"accepted a move immediately after landing");
            }
            if(f==117)
            {
                if(count==2) Check(team.Any(p=>p.Position==Cell(10,12)),"machine moved out of its landing seal");
                else Check(Now-sigilStart==SanyuanGate.OpenTicks+95*3,"nine markers tested at 3x speed");
            }
            if (f==117 || f==184)
            {
                var entries=(List<SanyuanGate>)AccessTools.Field(typeof(MapComponent_SanyuanGates),"gates").GetValue(gates);
                Check(f==117 ? entries.Count==1 && entries[0].landed : entries.Count==0,
                    f==117 ? "marks survive a rush" : "marks expired");
            }
            Messages.Clear();
            if(f<188 && f%2==0 && GenCommandLine.CommandLineArgPassed("YJZSigilFilm"))
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder,$"seal{count}-{f/2:D3}.png"));
            if(f<190)return false;
            Reload(phase+1);return false;
        }
    }
}
