using System.IO;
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
            if(f==10)
            {
                sigilStart=Now;
                Check(c.Rally(c.Sanyuan)==count && c.Rally(c.Sanyuan)==0,"single pre-cast per owner");
            }
            if(f!=10) Find.TickManager.DoSingleTick();
            var team=RallyTeam();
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
            Messages.Clear();
            if(f<76 && GenCommandLine.CommandLineArgPassed("YJZSigilFilm"))
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder,$"seal{count}-{f:D3}.png"));
            if(f<78)return false;
            Reload(phase+1);return false;
        }
    }
}