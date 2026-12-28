using System;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;
using UnityEngine;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static int paceEnd;
        static bool PaceEdges()
        {
            var g=mech.GetComp<CompYunjianziShenji>();
            if(phase==37)
            {
                Check(g.contactUntil==paceEnd && g.MarchFactor()==1.2f && !g.quickOpening,"contact survives save, no renewed burst");
                At(paceEnd-1);
                Check(g.MarchFactor()==1.2f,"tail after contact lost");
                At(paceEnd);
                Check(g.MarchFactor()==1,"tail expires at 5 seconds");
                g.SenseBattle();
                Check(g.MarchFactor()==2.5f,"next battle can burst again");
                g.BeginRush();int landing=Now;
                At(landing+179);Check(g.quickOpening && g.MarchFactor()==2.5f,"rally also starts a 3s burst, with quick opening");
                At(landing+180);Check(g.MarchFactor()==1.2f,"rally switches to +20%");
                At(landing+480);Check(g.MarchFactor()==1,"rally ends at 8s without contact");
                Reload(38);return false;
            }
            if(phase==38)return PaceWork();
            WardRealm(5);c.AddCultivation(c.Missing,false);
            March(mech,12);
            pawn.drafter.Drafted=true;Move(pawn,Cell(6,12));
            float BaseSpeed()=>mech.GetStatValue(StatDefOf.MoveSpeed);
            float normal=BaseSpeed();
            var enemy=WardAttacker(14,12);
            enemy.stances.stunner.StunFor(1400,pawn);
            var wall=Place<Building>("Wall",9,12,ThingDefOf.Steel);
            g.SenseBattle();
            Check(g.MarchFactor()==1,"wall blocks detection");
            wall.Destroy();
            int start=Now;
            for(int i=0;i<12 && g.MarchFactor()==1;i++)Find.TickManager.DoSingleTick();
            Note($"CONTACT delay={Now-start} from={mech.Position} job={mech.CurJobDef} speed={normal:F2}->{BaseSpeed():F2} targets={map.attackTargetsCache.TargetsHostileToColony.Count()}");
            Check(g.MarchFactor()==2.5f && Mathf.Abs(BaseSpeed()/normal-2.5f)<.001f && !g.quickOpening,"drafted unit reacts to owner's sight without free opening");
            int end=g.burstUntil, x=mech.Position.x;
            while(Now<end-1)Find.TickManager.DoSingleTick();
            Note($"BURST advance={mech.Position.x-x} cells in 179 ticks speed={BaseSpeed():F2}");
            Check(g.MarchFactor()==2.5f && g.burstUntil==end,"sustained contact does not refresh burst");
            At(end);g.SenseBattle();
            Note($"SUSTAIN speed={BaseSpeed():F2}");
            Check(g.MarchFactor()==1.2f && Mathf.Abs(BaseSpeed()/normal-1.2f)<.001f,"20 percent at 3s");
            enemy.Destroy();
            mech.drafter.Drafted=false;
            var other=WardAttacker(10,12);
            mech.jobs.StartJob(JobMaker.MakeJob(JobDefOf.AttackMelee,other),JobCondition.InterruptForced);
            At(end+90);g.SenseBattle();
            Check(g.contactUntil==Now+300 && g.MarchFactor()==1.2f && g.burstUntil==end,"automatic retarget and sight loss do not reset burst");
            At(g.contactUntil);
            g.SenseBattle();
            Check(!mech.Drafted && !mech.CurJob.playerForced && g.MarchFactor()==2.5f && !g.quickOpening,"automatic combat gets the same burst");
            At(Now+180);g.SenseBattle();
            paceEnd=g.contactUntil;
            Save(37,"PracticePace");return false;
        }

        static bool PaceWork()
        {
            WardRealm(3);c.AddCultivation(c.Missing,false);
            var art=(Apparel)ThingMaker.MakeThing(Def("YJZ_Apparel_SanyuanMiyi"));
            var vanilla=PawnGenerator.GeneratePawn(PawnKindDef.Named("Mech_Constructoid"),Faction.OfPlayer);
            GenSpawn.Spawn(vanilla,Cell(1,13),map);
            pawn.drafter.Drafted=true;
            Move(pawn,Cell(18,14));Move(mech,Cell(0,14));
            var work=DefDatabase<StatDef>.GetNamed("WorkSpeedGlobal");
            float Speed(Pawn p)=>p.GetStatValue(work);
            float basic=Speed(mech),other=Speed(vanilla),human=Speed(pawn);
            pawn.apparel.Wear(art,true);
            Note($"WORK base={basic:F3} at18={Speed(mech):F3} vanilla={other:F3}->{Speed(vanilla):F3} human={human:F3}->{Speed(pawn):F3}");
            Check(Math.Abs(Speed(mech)/basic-1.15f)<.001f && Math.Abs(Speed(vanilla)/other-1.15f)<.001f && human==Speed(pawn),"18 cells affects both mech types only");
            vanilla.DeSpawn();
            Move(pawn,Cell(19,14));Check(Speed(mech)==basic,"19 cells outside");
            var f=Place<Frame>(Def("Wall").frameDef.defName,1,14,ThingDefOf.Steel);Stock(f);
            var job=JobMaker.MakeJob(JobDefOf.FinishFrame,f);
            job.playerForced=true;
            mech.jobs.StartJob(job,JobCondition.InterruptForced);
            for(int i=0;i<150 && f.workDone<=0;i++)Find.TickManager.DoSingleTick();
            Note($"WALL job={mech.CurJob} work={f.workDone:F3}/{f.WorkToBuild:F3}");
            Check(f.workDone>0 && f.Spawned,"construction underway");
            float Measure()
            {
                f.workDone=0;
                for(int i=0;i<60 && f.Spawned;i++)Find.TickManager.DoSingleTick();
                return f.workDone;
            }
            float outside=Measure();
            Move(pawn,Cell(10,14));
            float inside=Measure();
            pawn.apparel.Remove(art);
            Check(Speed(mech)==basic,"unequipping immediately clears WorkSpeedGlobal");
            float removed=Measure();
            Note($"BUILD 60 ticks outside={outside:F3} near={inside:F3} removed={removed:F3} ratio={inside/outside:F3}");
            Check(Speed(mech)==basic && outside>0 && Math.Abs(inside/outside-1.15f)<.001f && Math.Abs(removed-outside)<.01f,"construction benefits only while worn and in range");
            var altar=Place<Building>(ListeningRoomDefs.YJZ_Decor_Crane.defName,6,6);
            Check(CloudFaith.Instance.Found(altar,pawn,CloudFaith.Draft(pawn),"鹤鸣道"),"production doctrine");
            GenSpawn.Spawn(vanilla,Cell(1,13),map);
            Check(Math.Abs(Speed(mech)/basic-1.1f)<.001f && Math.Abs(Speed(vanilla)-other)<.001f,"doctrine only on bonded machine");
            float doctrine=Measure();
            Note($"DOCTRINE work={Speed(mech)} baseline={basic} build={doctrine} ratio={doctrine/outside}");
            Check(Math.Abs(doctrine/outside-1.1f*1.15f)<.005f,"construction combines global and construction stats once");
            pawn.apparel.Wear(art,true);
            float aura=Speed(mech);
            Check(Math.Abs(aura/basic-1.1f*1.15f)<.001f,"Sanyuan stacks with doctrine");
            var partner=PawnGenerator.GeneratePawn(PawnKindDef.Named("YJZ_Yunjianzi"),Faction.OfPlayer);
            GenSpawn.Spawn(partner,Cell(3,14),map);
            partner.apparel.Wear((Apparel)ThingMaker.MakeThing(art.def),true);
            Check(partner.TryGetComp<CompYunjianziCultivation>().Sanyuan.Active && Math.Abs(Speed(mech)-aura)<.001f,"two instruments never stack");
            partner.DeSpawn();
            var drive=mech.health.AddHediff(DefDatabase<HediffDef>.GetNamed("YJZ_ShenjiDrive"));
            Note($"OVERDRIVE before={aura} after={Speed(mech)} drive={drive} "+work.Worker.GetExplanationFull(StatRequest.For(mech),ToStringNumberSense.Absolute,Speed(mech)));
            // Hediff factors precede vanilla StatPart_OverseerStatOffset. The
            // overseer's flat bonus is not multiplied by the overdrive hediff.
            float offset=pawn.GetStatValue(DefDatabase<StatDef>.GetNamed("WorkSpeedGlobalOffsetMech"));
            Check(Math.Abs(Speed(mech)-((basic-offset)*1.5f+offset)*1.15f*1.1f)<.001f,"overdrive stacks once before overseer offset");
            mech.health.RemoveHediff(drive);
            Check(Math.Abs(Speed(mech)-aura)<.001f,"overdrive end");
            if(GenCommandLine.CommandLineArgPassed("YJZSigilAudit")){Reload(45);return false;}
            if(GenCommandLine.CommandLineArgPassed("YJZRallyAudit")){Reload(2000);return false;}
            return true;
        }

        static bool PaceAudit()
        {
            if(phase>=36)return PaceEdges();
            int realm=phase-30;
            WardRealm(realm); c.AddCultivation(c.Missing,false);
            if(realm==5)pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(YJZDefOf.YJZ_Apparel_CloudSwordArray),true);
            March(pawn,14);March(mech,12);
            int start=Now,arrival=-1,follow=-1,gap=0;
            float factor=0;
            for(int i=0;i<850 && (arrival<0||follow<0);i++)
            {
                Find.TickManager.DoSingleTick();
                if(i==20)factor=mech.GetComp<CompYunjianziShenji>().MarchFactor();
                if(pawn.Position==Cell(20,14) && arrival<0){arrival=Now-start;gap=Cell(20,12).x-mech.Position.x;}
                if(mech.Position==Cell(20,12) && follow<0)follow=Now-start;
            }
            Note($"WALK realm={realm} speed={pawn.GetStatValue(StatDefOf.MoveSpeed):F2} capacity={pawn.health.capacities.GetLevel(PawnCapacityDefOf.Moving):F3} hero={arrival} machine={follow} lag={gap} factor={factor:F2}");
            Check(arrival>=300 && arrival<=490 && follow>=570 && follow<=630 && factor==1f,"40 cells completed without permanent boost");
            if(phase<35){Reload(phase+1);return false;}
            Reload(36);return false;
        }
    }
}