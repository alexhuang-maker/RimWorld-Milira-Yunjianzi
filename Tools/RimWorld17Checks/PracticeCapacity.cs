using System.Linq;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        // The PracticeGate fixture includes a separate pool with the former maximum of 1000.
        static bool CapacityAudit()
        {
            var net=map.GetComponent<JadeCourtyards>();
            var gate=net.Primary;
            net.RefreshRoutes();
            var a=net.nodes.Single(n=>n.hops==1);
            var b=net.nodes.Single(n=>n.hops==2);
            var remote=net.nodes.Single(n=>!n.IsGate && n.upstream==null);
            Note($"capacity {gate.WardReadout().Trim()} isolated={remote.reserve}");
            if(phase==84)
            {
                Check(a.reserve==1200 && b.reserve==1200 && remote.reserve==1200,"expanded balances persist through reload");
                Check(net.WardReserve(out int limit)==2400 && limit==2400,"linked capacity after reload");
                for(int i=0;i<24;i++)net.PayWard();
                Check(a.reserve==0 && b.reserve==0 && remote.reserve==1200,"two pools pay twelve full double activations");
                return true;
            }
            Check(remote.reserve==1000,"old full pool keeps 1000 without a free top-up");
            Check(net.WardReserve(out int capacity)==0 && capacity==2400,"two linked pools exclude standalone");
            remote.GatherSpirit();
            Check(remote.reserve==1002,"old full pool resumes charging");
            for(int i=0;i<240;i++)a.GatherSpirit();
            Check(a.reserve==480,"daily charge still 480");
            for(int i=0;i<359;i++)a.GatherSpirit();
            Check(a.reserve==1198,"just below new cap");
            a.GatherSpirit();a.GatherSpirit();
            Check(a.reserve==1200 && a.SpiritReadout.Contains("1200 / 1200"),"new cap after 60 hours");
            Move(pawn,Cell(24,-10));
            c.Energy=c.EnergyMax;c.exchangeReady=0;
            b.reserve=1199;
            var before=c.Energy;
            Check(c.TransferSpirit(b,true) && b.reserve==1200 && c.Energy==before-1,"deposit takes only last free point");
            for(int i=0;i<105;i++)remote.GatherSpirit();
            Check(gate.WardReadout().Contains("2400 / 2400"),"combined display");
            var power=b.parent.GetComp<CompPowerTrader>();
            power.PowerOn=false;
            Check(gate.WardReadout().Contains("1200 / 1200") && b.reserve==1200,"offline branch excluded without loss");
            power.PowerOn=true;
            b.parent.GetComp<CompPowerPlant>().UpdateDesiredPowerOutput();
            Check(gate.WardReadout().Contains("2400 / 2400"),"reconnected capacity restored");
            net.starPattern=5;net.starReady=0;
            var landing=Cell(0,-22);
            var star=net.CallStar(a,landing,5);
            a.GatherSpirit();
            Check(star?.Spawned==true && a.reserve==600 && a.FillLimit==600,"reserve meteor refund headroom");
            Move(pawn,landing);
            for(int n=0;n<155 && star.Spawned;n++)star.DoTick();
            Check(star.Destroyed && a.reserve==1200 && a.FillLimit==1200,"interrupted meteor fully refunded to 1200");
            GameDataSaveLoader.SaveGame("PracticeCapacity");
            Reload(84,"PracticeCapacity");
            return false;
        }
    }
}
