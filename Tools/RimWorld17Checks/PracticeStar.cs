using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using RimWorld;
using Verse;
using UnityEngine;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static ThingDef fallingRock;
        static int filmStart;
        static SpringMeteor filmedStar;
        static bool StarAudit()
        {
            const string poolId="YJZ_Building_SpiritConvergencePool";
            var court=map.GetComponent<JadeCourtyards>();
            var landing=Cell(5,-12);
            var field=Cell(-5,-12);
            if(phase==92)
            {
                var spring=Place<Building>(poolId,0,-12);
                var pool=spring.GetComp<CompJadeSpring>();
                spring.GetComp<CompPowerPlant>().UpdateDesiredPowerOutput();
                int[] bag=new int[6];
                string[] ores={"Steel","Milira_SunPlateSteel","Jade","Gold","Silver","Plasteel"};
                for(int i=0;i<100;i++)
                {
                    var ore=JadeCourtyards.StarOre(i);
                    bag[Array.IndexOf(ores,ore.building.mineableThing.defName)]++;
                }
                Check(bag.SequenceEqual(new[]{30,20,15,5,15,15}),"six resources "+string.Join(",",bag));
                for(int i=0;i<24;i++)
                {
                    var cells=JadeCourtyards.Vein(landing,i);
                    Check(cells.Distinct().Count()==4+i%6 && cells.All(x=>x.InHorDistOf(landing,1.5f)) &&
                        cells.Skip(1).Select((x,k)=>cells.Take(k+1).Any(v=>v.AdjacentToCardinal(x))).All(ok=>ok),"pattern "+i);
                }
                var mark=JadeCourtyards.Vein(landing,5);
                Note($"SITE {landing} {landing.GetTerrain(map)} {landing.GetTerrain(map).layerable} valid={court.SafeVein(mark)}");
                pool.reserve=599;court.starPattern=5;
                Check(court.CallStar(pool,landing,5)==null && pool.reserve==599,"no partial charge");
                pool.reserve=CompJadeSpring.ReserveMax;
                int retained=CompJadeSpring.ReserveMax-JadeCourtyards.StarCost;
                map.roofGrid.SetRoof(landing,RoofDefOf.RoofConstructed);
                Check(!court.SafeVein(mark),"roof excluded");map.roofGrid.SetRoof(landing,null);
                var item=Place<Thing>("Jade",6,-12);
                Check(!court.SafeVein(mark),"items excluded");item.Destroy();
                Check(court.CallStar(pool,spring.Position,5)==null && pool.reserve==CompJadeSpring.ReserveMax,"building excluded");
                var star=court.CallStar(pool,landing,5);
                Check(star?.Spawned==true && pool.reserve==retained && court.StarBlock()!=null,"paid summon");
                pool.GatherSpirit();Check(pool.reserve==retained && pool.FillLimit==retained,"refund cannot overflow");
                Move(pawn,landing);
                for(int i=0;i<155 && star.Spawned;i++)star.DoTick();
                Check(star.Destroyed && pool.reserve==CompJadeSpring.ReserveMax && court.StarBlock()==null && pawn.Spawned && pawn.Position==landing && !pawn.Downed && pool.FillLimit==CompJadeSpring.ReserveMax,"interruption refunds and preserves pawn");
                Move(pawn,Cell(-2,-12));
                for(int i=0;i<6;i++)
                {
                    court.starPattern=i;
                    var rock=Def(JadeCourtyards.StarOres[i]);
                    var test=court.CallStar(pool,landing,i);
                    test.rock=rock;
                    for(int j=0;j<155 && test.Spawned;j++)test.DoTick();
                    var expected=JadeCourtyards.Vein(landing,i);
                    var outcrops=expected.Select(p=>p.GetEdifice(map)).ToList();
                    Check(test.Destroyed && outcrops.All(t=>t is Mineable && t.def==rock),"mineable "+ores[i]+" x"+outcrops.Count);
                    foreach(var t in outcrops)t.Destroy();
                    pool.reserve=1000;court.starReady=0;
                }
                court.starPattern=8;
                var saved=court.CallStar(pool,Cell(12,-12),8);
                for(int i=0;i<50;i++)saved.DoTick();
                fallingRock=saved.rock;
                GameDataSaveLoader.SaveGame("PracticeStar");
                Reload(93,"PracticeStar");return false;
            }
            if(phase==93)
            {
                var loaded=map.listerThings.AllThings.OfType<SpringMeteor>().Single();
                var spring=map.listerThings.ThingsOfDef(Def(poolId)).Single();
                var pool=spring.TryGetComp<CompJadeSpring>();
                Note($"LOAD {loaded.source} spring={spring} ticks={loaded.ticksToImpact} rock={loaded.rock}/{fallingRock} shape={loaded.pattern} reserve={pool.reserve} ready={court.starReady} now={Now}");
                Check(pool.fallingStar==loaded && loaded.source==spring && loaded.ticksToImpact>80 && loaded.ticksToImpact<=100 && loaded.rock==fallingRock && loaded.pattern==8 && pool.reserve==400 && court.StarBlock()!=null,"in-flight reload");
                while(loaded.Spawned && loaded.ticksToImpact>0)loaded.DoTick();
                Check(JadeCourtyards.Vein(Cell(12,-12),8).All(x=>x.GetEdifice(map)?.def==fallingRock) && pool.reserve==400,"single impact and charge after load");
                pool.reserve=1000;court.starReady=0;court.starPattern=4;court.rites.Clear();
                int hour=GenLocalDate.HourOfDay(map);At(Now+((12-hour+24)%24)*2500);
                var zone=new Zone_Growing(map.zoneManager);map.zoneManager.RegisterZone(zone);
                for(int x=-8;x<=-2;x++)for(int z=-14;z<=-10;z++)
                {
                    var crop=Place<Plant>("Plant_Rice",x,z);
                    crop.sown=true;crop.Growth=.19f;zone.AddCell(crop.Position);
                }
                Move(pawn,Cell(0,-14));Move(mech,Cell(2,-14));
                var plans=court.FieldTargets(field,true);
                Check(plans.Count==35 && !court.SafeVein(JadeCourtyards.Vein(field,2)),"sown field protected");
                Find.Selector.ClearSelection();Find.ScreenshotModeHandler.Active=true;
                Find.CameraDriver.SetRootPosAndSize(Cell(0,-12).ToVector3Shifted(),6.15f);
                Check(Def("YJZ_SpringCanopy").graphicData.shaderType.defName=="RitualSmokeNoMask","native rain canopy");
                Messages.Clear();filmStart=Now;phase=94;frame=0;return false;
            }
            int n=frame-26;
            if(n<0)return false;
            if(n>140)return true;
            var source=map.listerThings.ThingsOfDef(Def(poolId)).Single().TryGetComp<CompJadeSpring>();
            At(filmStart+3*n);
            if(n==6)
            {
                var targets=court.FieldTargets(field,true);
                Check(court.ApplyField(source,field,true,targets) && targets.Cast<Plant>().All(t=>t.Growth==1f) && source.reserve==670,"ripe entire field once");
                Check(court.rites.Any(x=>x.kind==SpringArt.Harvest && x.cells.Count==35),"all 35 crops in visual sweep");
            }
            if(n==60)
            {
                filmedStar=court.CallStar(source,landing,4);
                Check(filmedStar?.Spawned==true,"filmed star");
            }
            for(int i=0;i<3;i++)
            {
                if(filmedStar?.Spawned==true)filmedStar.DoTick();
                map.effecterMaintainer.EffecterMaintainerTick();
            }
            if(n==116)Check(JadeCourtyards.Vein(landing,4).All(p=>p.GetEdifice(map) is Mineable),"filmed ore");
            Messages.Clear();
            if(n<135)ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"jade-"+n.ToString("D3")+".png"));
            return false;
        }
    }
}
