using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static int tideWave, tideRecoil, tideOcean;
        static bool TideAudit()
        {
            var pool=map.listerThings.ThingsOfDef(Def("YJZ_Building_SpiritConvergencePool"))
                .OfType<Building>().Single(t=>t.Position==Cell(1,-7));
            var spring=pool.GetComp<CompJadeSpring>();
            var fuel=pool.GetComp<CompPoolFuel>();
            if(phase==68 && frame==13) spring.reserve=780;
            if(FrameWait(pool,"tide-pool",68))return false;
            if(phase==68 && frame<47)
            {
                if(frame==33)Find.WindowStack.Add(new CourtyardWindow(spring));
                if(frame==42)UnityEngine.ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Folder,"tide-court.png"));
                return false;
            }
            if(phase==68)Find.WindowStack.WindowOfType<CourtyardWindow>()?.Close();
            var water=map.GetComponent<WaterMap>();
            List<WaterTrack> Tracks()=>(List<WaterTrack>)AccessTools.Field(typeof(WaterMap),"tracks").GetValue(water);
            int Ready(string name)=>(int)AccessTools.Field(typeof(CompYunjianziCultivation),name).GetValue(c);
            int Limit()=>(int)AccessTools.Property(typeof(CompYunjianziCultivation),"ShenjiLimit").GetValue(c);
            bool Rest(Pawn p)=>p.health.hediffSet.HasHediff(WaterDefs.YJZ_BoatRest);
            bool Boat(Pawn p)=>p.health.hediffSet.HasHediff(WaterDefs.YJZ_WaterBoat);
            if(phase==69)
            {
                if(frame<48)
                {
                    if(frame==13 || frame==31)
                    {
                        Find.WindowStack.WindowOfType<Window_YunjianziCultivationTree>()?.Close();
                        var win=new Window_YunjianziCultivationTree(c);
                        AccessTools.Field(win.GetType(),"selectedBranch").SetValue(win,frame==13?6:2);
                        Find.WindowStack.Add(win);Messages.Clear();
                    }
                    if(frame==25 || frame==42)UnityEngine.ScreenCapture.CaptureScreenshot(
                        System.IO.Path.Combine(Folder,frame==25?"tide-water.png":"tide-shenji.png"));
                    return false;
                }
                Check(Ready("nextRecoil")==tideRecoil && Ready("nextOcean")==tideOcean && Ready("nextWave")==tideWave &&
                    Rest(mech),"independent timers survive reload");
                Check(Tracks().Any(t=>t.escortId==mech.thingIDNumber && t.owner==pawn && t.RadiusAt(t.start+60)==4.5f),
                    "borrowed water radius survives reload");
                Check(c.HasSkill(YunjianziSkills.ShenjiPairControl) && c.BoundShenjiCount==2 && Limit()==9,
                    "old four and nine machine tiers restore the foundation unlock");
                Check(spring.reserve==780 && fuel.Fuel==320 && fuel.TargetFuelLevel==375 && !fuel.allowAutoRefuel,"two independent reservoirs persist");
                return true;
            }
            var commands=pool.GetGizmos().ToList();
            Check(commands.OfType<Gizmo_SetFuelLevel>().Single() is Gizmo_PoolStores &&
                !commands.OfType<Command>().Any(g=>g.defaultLabel?.StartsWith("池灵")==true) &&
                fuel.Fuel==320 && fuel.TargetFuelLevel==375 && !fuel.allowAutoRefuel,"one native fuel and spirit panel");
            spring.OpenRites();
            var menu=Find.WindowStack.WindowOfType<FloatMenu>();
            Check(menu!=null,"pool rite menu opens");
            menu.Close();Find.Selector.ClearSelection();
            Note($"Initial realm={c.Realm} energy={c.Energy} bound={c.BoundShenjiCount} cap={Limit()}");
            Perk(YunjianziSkills.ShenjiSummon);
            Check(!c.CanAcceptShenji && Limit()==1 && c.SkillLockReason(YunjianziSkills.Get(YunjianziSkills.ShenjiPairControl))!=null,"one machine before foundation");
            void Realm(int n){WardRealm(n);c.AddCultivation(c.Missing,false);c.Energy=c.EnergyMax;}
            Realm(2);
            Perk(YunjianziSkills.ShenjiPairControl);
            Check(c.CanAcceptShenji && Limit()==2,"foundation adds one slot");
            var other=PawnGenerator.GeneratePawn(mech.kindDef,Faction.OfPlayer);
            GenSpawn.Spawn(other,Cell(-11,15),map);
            while(!other.IsHashIntervalTick(60))At(Now+1);
            other.GetComp<CompYunjianziShenji>().CompTick();
            Check(ActiveGuard(other) && ActiveGuard(mech) && c.BoundShenjiCount==2 && !c.CanAcceptShenji,"second mech actually binds and fills both slots");
            Realm(3);Perk(YunjianziSkills.ShenjiDualControl);
            Check(Limit()==4,"purple palace controls four");
            Realm(4);
            foreach(var id in new[]{YunjianziSkills.Tread,YunjianziSkills.Wave,YunjianziSkills.Boat,YunjianziSkills.Recoil,
                YunjianziSkills.HighTide,YunjianziSkills.EscortTide})Perk(id);
            Move(pawn,Cell(0,15));Move(mech,Cell(24,15));Move(other,Cell(-25,15));
            pawn.drafter.Drafted=false;
            void Pulse()
            {
                At(Now+30);
                while(!pawn.IsHashIntervalTick(30))At(Now+1);
                c.TickWater();water.MapComponentTick();
            }
            Pulse();
            Check(Tracks().Count==0,"no passive waves outside combat");
            var foe=WardAttacker(12,15);
            Pulse();
            var wake=Tracks().Single(t=>t.escortId==mech.thingIDNumber);
            Check(wake.owner==pawn && wake.RadiusAt(Now+60)==3.75f && Tracks().Any(t=>t.cell==pawn.Position && t.RadiusAt(Now+60)==5.25f)
                && Boat(mech) && !Boat(other) && !Boat(foe),"24 cells inclusive with two realms penalty and real boat buff");
            Move(other,Cell(-12,15));Pulse();
            Check(Tracks().Count(t=>t.escortId==mech.thingIDNumber)==1 && Boat(other),"stationary wake deduplication and second ally");
            Realm(5);Perk(YunjianziSkills.ShenjiQuadControl);Perk(YunjianziSkills.Ocean);
            Check(Limit()==9 && wake.RadiusAt(Now+60)==4.5f,"nine slots and purple palace ally radius");
            c.Energy=c.EnergyMax;
            float before=c.Energy;
            Pulse();
            Check(c.Energy==before && Ready("nextOcean")==0,"no automatic spend out of reach");
            var labels=c.WaterCommands().OfType<Command>().Select(x=>x.defaultLabel).ToArray();
            Check(labels.Any(x=>x.Contains("排浪")) && !labels.Any(x=>x.Contains("回澜")||x.Contains("护舟")||x.Contains("沧海")),
                "three passives have no command");
            c.ReleaseWave();
            tideWave=Ready("nextWave");
            Check(tideWave==Now+c.ElementDelay(720) && Ready("nextOcean")==0 && before-c.Energy==c.ElementCost(YunjianziSkills.Wave),
                "manual wave never triggers ocean");
            Move(foe,Cell(22,15));
            c.Energy=0;Pulse();
            Check(Ready("nextOcean")==0,"no ocean cooldown on insufficient energy");
            Move(mech,Cell(18,15));water.MapComponentTick();
            Check(!Boat(mech),"ally out of old wake before fresh cast");
            c.Energy=c.EnergyMax;before=c.Energy;
            Pulse();
            tideOcean=Ready("nextOcean");
            Note($"Ocean ready={tideOcean} now={Now} mech boat={Boat(mech)} energy={before}->{c.Energy} foe={foe.Position}");
            Check(tideWave==Ready("nextWave") && tideOcean==Now+c.ElementDelay(3600) &&
                before-c.Energy==c.ElementCost(YunjianziSkills.Ocean) && (!foe.Spawned || foe.Position!=Cell(22,15)),
                "undrafted ally wave hits while base wave is cooling");
            void Strike(Pawn victim,int x)
            {
                var enemy=WardAttacker(x,15);
                victim.TakeDamage(new DamageInfo(DamageDefOf.Blunt,1f,0f,-1,enemy,weapon:Def("MeleeWeapon_Club")));
            }
            Strike(pawn,1);
            tideRecoil=Ready("nextRecoil");
            Check(tideRecoil==Now+c.ElementDelay(480) && !Rest(pawn),"personal recoil without duplicate escort");
            Strike(mech,17);Check(Rest(mech) && !Rest(other),"first ally starts its own timer");
            Strike(other,-11);Check(Rest(mech) && Rest(other),"second ally independently retaliates");
            At(Now+1);Strike(pawn,1);
            Check(tideRecoil==Ready("nextRecoil") && Ready("nextWave")==tideWave && Ready("nextOcean")==tideOcean,"no shared reset on repeat strike");
            // Simulate the pre-foundation skill list of an existing save.
            ((List<string>)AccessTools.Field(c.GetType(),"learnedSkills").GetValue(c)).Remove(YunjianziSkills.ShenjiPairControl);
            GameDataSaveLoader.SaveGame("PracticeTide");Reload(69,"PracticeTide");return false;
        }
    }
}
