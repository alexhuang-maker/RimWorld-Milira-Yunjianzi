using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        internal Command_Action AuditCondense() => GetShenjiGizmos().OfType<Command_Action>().FirstOrDefault();
    }

    internal static partial class PracticeRuntime
    {
        static int refitId, refitBond;
        static bool AdvanceAudit()
        {
            var unit=story.companion;
            var link=unit.GetComp<CompYunjianziShenji>();
            const string mid="YJZ_ShenjiCore_Lingwei",top="YJZ_ShenjiCore_Tianjiang",basic="YJZ_ShenjiCore_Qingyu";
            void Realm(int r){WardRealm(r);c.AddCultivation(c.Missing,false);c.Energy=c.EnergyMax;}
            void Tick(int count){for(int i=0;i<count;i++)Find.TickManager.DoSingleTick();}
            FloatMenuOption Menu(Thing t)
            {
                var options=FloatMenuMakerMap.GetOptions(new List<Pawn>{unit},t.DrawPos,out _);
                Note("MENU "+string.Join(" | ",options.Select(o=>o.Label)));
                return options.SingleOrDefault(o=>o.Label.Contains("改装为"));
            }
            void State(PawnKindDef kind)
            {
                Check(unit.kindDef==kind && unit.def==kind.race && unit.Name.ToStringShort=="青鸾" &&
                    unit.thingIDNumber==refitId && link.BoundTick==refitBond && link.Owner==pawn && unit.GetOverseer()==pawn &&
                    MechanitorUtility.GetMechControlGroup(unit)!=null && link.ReactorPerDay==25 &&
                    unit.needs.energy.CurLevel>32 && unit.needs.energy.CurLevel<38 &&
                    unit.health.hediffSet.HasHediff(HediffDefOf.Cut),"identity, control, reactor, wound and battery "+kind);
                Check(map.listerThings.ThingsOfDef(kind.race).Count(p=>p==unit)==1 &&
                    unit.GetRegion().ListerThings.ThingsOfDef(kind.race).Contains(unit),"new race indexed");
            }
            if(phase==4202)
            {
                var second=map.mapPawns.AllPawnsSpawned.Single(p=>p!=unit && p.GetComp<CompYunjianziShenji>()!=null);
                var target=map.listerThings.ThingsOfDef(Def(mid)).Single();
                Check(second.CurJob?.def==ShenjiRefitDefOf.YJZ_RefitShenji && second.CurJob.targetA.Thing==target,
                    "right-click order persists mid-refit");
                Tick(250);
                Check(second.kindDef==YJZDefOf.YJZ_Shenji_Lingwei && target.Destroyed &&
                    c.BoundShenjiCount==2,"second non-starter upgrades in full team after load");
                if(GenCommandLine.CommandLineArgPassed("YJZCoreAudit")){Reload(4100);return false;}
                return true;
            }
            if(phase==4201)
            {
                State(YJZDefOf.YJZ_Shenji_Tianjiang);
                Check(c.BoundShenjiCount==2 && c.AuditCondense()!=null,"full team with an upgradable unit after reload");
                var another=map.mapPawns.AllPawnsSpawned.Single(p=>p!=unit && p.GetComp<CompYunjianziShenji>()!=null);
                another.Position=Cell(7,5);another.Notify_Teleported();
                var core=Place<Thing>(mid,8,5);
                var option=FloatMenuMakerMap.GetOptions(new List<Pawn>{another},core.DrawPos,out _).Single(o=>o.Label.Contains("改装为"));
                option.action();Tick(36);
                Check(!core.Destroyed && another.CurJob?.def==ShenjiRefitDefOf.YJZ_RefitShenji,"mid-refit before save");
                Save(4202,"PracticeAdvanceInProgress");return false;
            }
            Realm(3);Perk(YunjianziSkills.ShenjiSummon);
            link.EnsureStarterReactor();
            Check(link.ReactorPerDay==25,"damaged reactor installed before refit");
            Tick(5);
            refitId=unit.thingIDNumber;refitBond=link.BoundTick;
            unit.Name=new NameSingle("青鸾");
            unit.needs.energy.CurLevel=35;
            var cut=HediffMaker.MakeHediff(HediffDefOf.Cut,unit,unit.RaceProps.body.corePart);
            cut.Severity=3;unit.health.AddHediff(cut);
            var group=MechanitorUtility.GetMechControlGroup(unit);
            Note($"start {unit.Position}, owner {pawn.Position}, reactor {link.ReactorPerDay}, group {group}, overseer {unit.GetOverseer()}");
            var gest=Place<Building_MechGestator>("Milian_Gestator",-11,8);
            var forge=Place<Building>("YJZ_Building_TrueJadeForge",-7,8);
            Check(c.AuditCondense()==null,"original full team quota before learning");
            var locked=Place<Thing>(mid,5,-2);
            Check(Menu(locked)?.Disabled==true,"requires skill");
            locked.Destroy();
            Perk(YunjianziSkills.ShenjiGatling);
            Perk(YunjianziSkills.ShenjiGauss);
            var make=c.AuditCondense();
            Check(make?.defaultLabel=="凝成青羽神机核心","existing core order available at full roster");
            make.action();make.action();
            var baseCore=map.listerThings.ThingsOfDef(Def(basic)).Single();
            Check(c.AuditCondense()==null && DefDatabase<RecipeDef>.GetNamed("YJZ_UpgradeCore_Lingwei").AvailableOnNow(forge) &&
                !DefDatabase<RecipeDef>.GetNamed("YJZ_Gestate_Lingwei").AvailableOnNow(gest),"full team allows forging only, no duplicate");
            baseCore.Destroy();
            var a=Place<Thing>(mid,5,-2);
            var b=Place<Thing>(top,6,-4);
            var other=Place<Thing>(mid,2,-3);
            Check(Menu(b)?.Disabled==true,"no tier skip");
            a.SetForbidden(true,false);
            Check(Menu(a)?.Disabled==true,"forbidden");
            a.SetForbidden(false,false);
            var armor=unit.apparel.WornApparel.FirstOrDefault(t=>t.def.defName=="YJZ_Apparel_ShenjiArmor_Base");
            if(armor==null){armor=(Apparel)ShareGear("YJZ_Apparel_ShenjiArmor_Base");unit.apparel.Wear(armor,false);}
            if(unit.equipment.Primary==null)unit.equipment.AddEquipment(ShareGear("YJZ_Weapon_Shenji_Assault"));
            var gun=unit.equipment.Primary;
            float speed=unit.GetStatValue(StatDefOf.MoveSpeed),work=unit.GetStatValue(StatDefOf.WorkSpeedGlobal);
            var conflict=Menu(a);
            var competitor=PawnGenerator.GeneratePawn(YJZDefOf.YJZ_Shenji,Faction.OfPlayer);
            Perk(YunjianziSkills.ShenjiPairControl);
            GenSpawn.Spawn(competitor,Cell(6,-2),map);
            competitor.GetComp<CompYunjianziShenji>().BindTo(pawn);
            var theirOption=FloatMenuMakerMap.GetOptions(new List<Pawn>{competitor},a.DrawPos,out _).Single(o=>o.Label.Contains("改装为"));
            theirOption.action();
            Tick(2);
            conflict.action();
            Check(Menu(a)?.Disabled==true && unit.CurJob?.def!=ShenjiRefitDefOf.YJZ_RefitShenji && !a.Destroyed,
                "second order cannot take another unit's reservation, even with stale menu");
            competitor.jobs.EndCurrentJob(JobCondition.InterruptForced);
            Check(c.BoundShenjiCount==2,"both service units stay on the map");
            var discarded=Place<Thing>(mid,6,-3);
            Menu(discarded).action();Tick(2);
            discarded.DeSpawn();Tick(3);
            Check(unit.kindDef==YJZDefOf.YJZ_Shenji && !discarded.Destroyed && !a.Destroyed && !other.Destroyed,
                "removed target neither spent nor replaced by another core");
            discarded.Destroy();
            var opt=Menu(a);
            opt.action();Tick(3);
            Check(unit.CurJob?.def==ShenjiRefitDefOf.YJZ_RefitShenji,"job started");
            unit.jobs.EndCurrentJob(JobCondition.InterruptForced);
            Check(!a.Destroyed && unit.kindDef==YJZDefOf.YJZ_Shenji,"cancel leaves core & chassis");
            Menu(a).action();Tick(500);
            Note($"tier 2 {unit.kindDef} {unit.Position} {unit.CurJob} {unit.needs.energy.CurLevel} {unit.Name} {link.BoundTick} {unit.GetOverseer()}");
            State(YJZDefOf.YJZ_Shenji_Lingwei);
            Check(a.Destroyed && !other.Destroyed && !b.Destroyed && unit.equipment.Primary==gun && armor.Spawned &&
                MechanitorUtility.GetMechControlGroup(unit)==group && !map.listerThings.ThingsOfDef(YJZDefOf.YJZ_Shenji.race).Contains(unit),
                "selected core only, old armor off, gun and group retained");
            float midSpeed=unit.GetStatValue(StatDefOf.MoveSpeed),midWork=unit.GetStatValue(StatDefOf.WorkSpeedGlobal);
            Check(Menu(b)?.Disabled==true,"Jindan required");
            other.Destroy();
            Realm(4);
            Check(Menu(b)?.Disabled==true && Menu(b).Label.Contains("天工曜世"),"Jindan alone cannot refit a general");
            Perk(YunjianziSkills.ShenjiLegendaryFirepower);
            Check(c.AuditCondense()!=null,"pair control permits one more core");
            unit.equipment.TryDropEquipment(gun,out _,unit.Position,false);
            var spear=ShareGear("YJZ_Weapon_ShenjiSpear_Lingwei");
            unit.equipment.AddEquipment(spear);
            unit.drafter.Drafted=true;
            Menu(b).action();Tick(320);
            State(YJZDefOf.YJZ_Shenji_Tianjiang);
            float topSpeed=unit.GetStatValue(StatDefOf.MoveSpeed),topWork=unit.GetStatValue(StatDefOf.WorkSpeedGlobal);
            Check(work<midWork && midWork<topWork && !unit.WorkTypeIsDisabled(WorkTypeDefOf.Research),
                $"work speed {work}/{midWork}/{topWork} and research enabled");
            Check(b.Destroyed && spear.Spawned && Menu(Place<Thing>(mid,4,3))==null,"exclusive weapon removed, no max-tier menu");
            map.listerThings.ThingsOfDef(Def(mid)).Single().Destroy();
            Check(YunjianziShenjiResearch.CanResearch(unit) && unit.RaceProps.mechFixedSkillLevel==14 &&
                speed<midSpeed && midSpeed<topSpeed,$"research, skill and speed {speed}/{midSpeed}/{topSpeed}");
            Save(4201,"PracticeAdvance");return false;
        }
    }
}
