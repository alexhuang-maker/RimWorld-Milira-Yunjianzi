using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        internal void AuditManualWind(){autoBlink=false;repeatOrder=false;}
        internal WindVortex AuditStorm=>vortex;
        internal Command_ElementCycle AuditGuide=>WindCommands().OfType<Command_ElementCycle>().Single(g=>g.defaultLabel=="引风");
    }

    internal static partial class PracticeRuntime
    {
        static Pawn eye,leftWing,rightWing;
        static readonly List<Pawn> windCuts=new List<Pawn>();
        static readonly List<(int tick,Pawn victim,float raw)> vortexHits=new();
        static bool observingWind;
        static float paidByStorm;
        static bool CoreFight=>TwinFight || GenCommandLine.CommandLineArgPassed("YJZWindCore");
        static float GustAt(int tick,Pawn victim)=>vortexHits.Where(h=>h.tick==tick && h.victim==victim).Sum(h=>h.raw);
        static void ObserveWind(Thing __instance,ref DamageInfo __0)
        {
            if(__instance is not Pawn victim || __0.Instigator!=pawn)return;
            if(__0.Def==WindDefs.YJZ_WindCut)windCuts.Add(victim);
            if(__0.Def!=WindDefs.YJZ_WindVortex)return;
            vortexHits.Add((Now,victim,__0.Amount));
            // The fixed-clock movement and save/load fixtures require living targets.
            // Preserve the real damage in the live encounters and on the adult thrumbo.
            if((phase!=6001 || GenCommandLine.CommandLineArgPassed("YJZWindCarry")) && victim.def.defName!="Thrumbo")
                __0.SetAmount(0f);
        }
        static void PaidWind(Thing __instance,DamageInfo __0,DamageWorker.DamageResult __result)
        {
            if(__0.Def==WindDefs.YJZ_WindVortex && __0.Instigator==pawn && __instance is Pawn)
                paidByStorm+=__result?.totalDamageDealt??0f;
        }
        static void WindContact(Pawn source)
        {
            windCuts.Clear();
            eye.TakeDamage(new DamageInfo(DamageDefOf.Blunt,3f,5f,-1,source));
        }
        // Exercise a copied loadout against active raiders in normal turn order, one game tick per frame.
        static readonly List<Pawn> windRaid=new List<Pawn>();
        static int lastRaider;
        static Vector3 windCamera;
        // Same assault AI, but remove competing water knockback, allied fire and enemy
        // armour. Check every living pawn on every tick, even if the vortex lets go early.
        static IntVec3[] landingCells;
        static bool SuppressSwordSortie()=>false;
        static readonly bool PeakFight=GenCommandLine.CommandLineArgPassed("YJZWindPeak");
        static readonly bool TwinFight=PeakFight || GenCommandLine.CommandLineArgPassed("YJZWindTwins");
        static bool WindCarryFight()
        {
            if(frame==2)
            {
                Bind();
                DaoSetup(48);
                c.AuditManualWind();
                if(PeakFight)
                {
                    WardRealm(5);c.AddCultivation(c.Missing,false);Perk(YunjianziSkills.WindChorus);
                    // Supply one eligible shooter for the manual volley in this isolated fixture.
                    pawn.equipment.DestroyAllEquipment();
                    pawn.equipment.AddEquipment(ShareGear("Gun_AssaultRifle"));
                }
                if(TwinFight)
                {
                    pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(Def("YJZ_Apparel_WindBell")),false);
                    Check(c.Bell!=null && !c.Bell.Open,"live bell equipped without activating the ward");
                }
                paidByStorm=0;
                vortexHits.Clear();
                // Isolate the wind order from automatic sword attacks.
                new Harmony("local.yjz.wind.carry").Patch(AccessTools.Method(typeof(ThingYunjianziSwordShadow),"Deploy"),
                    prefix:new HarmonyMethod(typeof(PracticeRuntime),nameof(SuppressSwordSortie)));
                Move(pawn,Cell(PeakFight?-11:-7,-10));
                pawn.drafter.Drafted=true;
                pawn.drafter.FireAtWill=false;
                pawn.Rotation=Rot4.East;
                var faction=Find.FactionManager.AllFactionsListForReading.First(f=>f.def.defName=="AncientsHostile" && f.HostileTo(Faction.OfPlayer));
                Rand.PushState(17863);
                try
                {
                    var formation=PeakFight
                        ? new[]{(-5,0),(-4,3),(-3,-4),(-8,-1),(-6,-4),(-3,1),(-7,2),(-7,-3),
                            (5,0),(7,2),(6,-4),(9,-1),(7,-2),(6,3),(10,3),(12,-4)}
                        : TwinFight
                        ? new[]{(-3,0),(-4,1),(-1,-1),(-3,-2),(-2,2),(3,0),(5,-1),(5,2),(4,-2),(4,1)}
                        : new[]{(1,0),(2,1),(3,-1),(1,-2),(1,2),(-1,0)};
                    foreach(var (x,z) in formation)
                    {
                        var foe=PawnGenerator.GeneratePawn(PawnKindDef.Named(windRaid.Count%2==0?"Tribal_Warrior":"Tribal_Archer"),faction);
                        foe.apparel.DestroyAll();
                        GenSpawn.Spawn(foe,Cell(x,-10+z),map);
                        foe.Rotation=Rot4.West;
                        windRaid.Add(foe);
                    }
                    LordMaker.MakeNewLord(faction,new LordJob_AssaultColony(faction,canKidnap:false,canTimeoutOrFlee:false,canSteal:false),map,windRaid);
                }
                finally{Rand.PopState();}
                Find.Selector.ClearSelection();
                Find.ScreenshotModeHandler.Active=true;
                Note("CARRY "+string.Join(", ",windRaid.Select(p=>$"{p.kindDef.defName} {p.BodySize} {p.equipment.Primary?.def.defName}")));
            }
            Find.CameraDriver.SetRootPosAndSize(Cell(0,-10).ToVector3Shifted(),PeakFight?10.6f:7.85f);
            if(frame<24)return false;
            int f=frame-24;
            int lifetime=PeakFight?720:600;
            if(f==0)
            {
                c.GiveWindOrder(windRaid[0]);
                if(PeakFight)
                {
                    c.WindVolley();
                    Check(c.Realm==5 && c.AuditStorm.chorusEnd==Now+lifetime &&
                        c.AuditStorm.bellEye.until==Now+lifetime && c.AuditStorm.Radius(Now)==9,
                        "Huashen chorus creates two nine-cell vortices lasting twelve seconds");
                }
            }
            if(f==120)Check(c.SteerWind(Cell(PeakFight?-2:TwinFight?0:5,-8)),"live steering east");
            if(f==243)Check(c.SteerWind(Cell(TwinFight?-4:-2,-12)),"live steering west");
            if(f==373)Check(c.SteerWind(Cell(PeakFight?-5:TwinFight?-2:1,-10)),"live steering back to center");
            Find.TickManager.DoSingleTick();
            Find.TickManager.CurTimeSpeed=TimeSpeed.Normal;
            var storm=c.AuditStorm;
            if(f>=23 && f<lifetime-1)
            {
                foreach(var p in windRaid)
                {
                    if(CoreFight && !Standing(p))continue;
                    heldTicks++;
                    bool caught=storm?.caught.Contains(p)==true || storm?.bellEye?.caught.Contains(p)==true;
                    if(Standing(p) && caught && p.stances?.stunner?.Stunned==true && p.stances.FullBodyBusy)continue;
                    if(holdGaps++<4)Note($"GAP {f} {p} pos={p.Position} alive={Standing(p)} captured={storm?.caught.Contains(p)} stun={p.stances?.stunner?.StunTicksLeft}");
                }
            }
            if(f==23 && TwinFight)Check(storm.caught.Count>0 && storm.bellEye.caught.Count>0 &&
                !storm.caught.Intersect(storm.bellEye.caught).Any(),"both live eyes catch separate raiders");
            if(f%30==0)Note($"CARRY {f} held {storm?.caught.Count} + {storm?.bellEye?.caught.Count??0} busy {windRaid.Count(p=>p.stances?.stunner?.Stunned==true)} gaps {holdGaps}");
            if(f==lifetime-1)landingCells=windRaid.Select(p=>p.Position).ToArray();
            Messages.Clear();
            if(f%2==0 && f<lifetime+120)ScreenCapture.CaptureScreenshot(Path.Combine(Folder,$"carry-{f/2:D3}.png"));
            if(f<lifetime+125)return false;
            if(CoreFight)
            {
                Check(vortexHits.GroupBy(h=>(h.tick,h.victim)).All(g=>g.Count()==1),
                    "live combat, one damage event per victim per beat");
                Check(heldTicks>0 && holdGaps==0 && paidByStorm>0 &&
                    windRaid.All(p=>vortexHits.Any(h=>h.victim==p)),$"live vortex damage {paidByStorm:F1}, {vortexHits.Count} hits, {heldTicks} held ticks, {holdGaps} gaps, {windRaid.Count(Standing)} left");
                return true;
            }
            Check(heldTicks==3456 && holdGaps==0,$"six unarmoured attackers, {heldTicks} pawn-ticks, {holdGaps} gaps");
            Check(windRaid.All(p=>Standing(p) && !p.stances.stunner.Stunned) && windRaid.Where((p,i)=>p.Position!=landingCells[i]).Any(),
                "all released and assault resumes after wind");
            return true;
        }
        static bool WindFight()
        {
            if(phase==0){Reload(6001,"PracticeBladeLoadout");return false;}
            if(CoreFight || GenCommandLine.CommandLineArgPassed("YJZWindCarry"))return WindCarryFight();
            if(frame==2)
            {
                Bind();
                Check(c.Realm==4 && c.Bell==null && c.AuditSavedDaoMask()==24,"saved Jindan water + wind loadout, no bell");
                DaoSetup(440);
                Move(pawn,Cell(-6,-10));Move(mech,Cell(-4,-12));
                pawn.drafter.Drafted=true;pawn.Rotation=Rot4.East;mech.Rotation=Rot4.East;
                c.Energy=c.EnergyMax;c.Shield=c.ShieldMax;
                var faction=Find.FactionManager.AllFactionsListForReading.First(f=>f.def.defName=="AncientsHostile" && f.HostileTo(Faction.OfPlayer));
                Rand.PushState(17863);
                try
                {
                    for(int i=0;i<6;i++)
                    {
                        var foe=PawnGenerator.GeneratePawn(PawnKindDef.Named(i%2==0?"Tribal_Warrior":"Tribal_Archer"),faction);
                        GenSpawn.Spawn(foe,Cell(4+i%2*2,-12+i/2*2),map);
                        foe.Rotation=Rot4.West;
                        windRaid.Add(foe);
                    }
                    LordMaker.MakeNewLord(faction,new LordJob_AssaultColony(faction,canKidnap:false,canTimeoutOrFlee:false,canSteal:false),map,windRaid);
                }
                finally{Rand.PopState();}
                Find.Selector.ClearSelection();Find.ScreenshotModeHandler.Active=true;
                windCamera=Cell(0,-10).ToVector3Shifted();
                Note("RAID "+c.AuditBladeProfile);
            }
            if(frame>50)
            {
                var look=c.WindTarget ?? windRaid.FirstOrDefault(Standing);
                var focus=look==null?pawn.DrawPos:Vector3.Lerp(pawn.DrawPos,look.DrawPos,.52f);
                focus.y=0f;
                windCamera=Vector3.Lerp(windCamera,focus,.043f);
            }
            Find.CameraDriver.SetRootPosAndSize(windCamera,7.85f);
            if(frame<24)return false;
            int f=frame-24;
            if(Standing(pawn) && pawn.Drafted && f%12==0 && !pawn.stances.FullBodyBusy)Aim(pawn,windRaid);
            Find.TickManager.DoSingleTick();
            Find.TickManager.CurTimeSpeed=TimeSpeed.Normal;
            if(c.AuditStorm is WindVortex active)
            {
                foreach(var held in active.caught.Where(p=>Standing(p) && p.BodySize<=1.5f))
                {
                    heldTicks++;
                    if(!held.stances.stunner.Stunned || !held.stances.FullBodyBusy)
                    {
                        holdGaps++;
                        Note($"GAP f={f} remaining={active.until-HolyLight.Now} stun={held.stances.stunner.StunTicksLeft}");
                    }
                }
                if(f%30==0)Note($"CAUGHT {active.caught.Count} held ticks {heldTicks} gaps {holdGaps}");
            }
            if(f%30==0)Note($"tick {f} standing {windRaid.Count(Standing)} ordered {c.WindOrderActive} target {c.WindTarget?.Position} storm {c.AuditStorm?.position} shield {c.Shield:F0}");
            if(windRaid.Any(Standing))lastRaider=f;
            Messages.Clear();
            if(f%2==0 && f<540 && f<=lastRaider+44)
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder,$"raid-{f/2:D3}.png"));
            if(f<546 && f<=lastRaider+50)return false;
            Check(heldTicks>0 && holdGaps==0,$"live assault: {heldTicks} held pawn-ticks, {holdGaps} gaps");
            return true;
        }
        // Reproducible contacts on a fixed clock. Record actual draw calls without advancing enemy AI.
        static bool WindAudit()
        {
            if(!observingWind)
            {
                observingWind=true;
                new Harmony("local.yjz.wind.audit").Patch(AccessTools.Method(typeof(Thing),nameof(Thing.TakeDamage)),
                    prefix:new HarmonyMethod(typeof(PracticeRuntime),nameof(ObserveWind)),
                    postfix:new HarmonyMethod(typeof(PracticeRuntime),nameof(PaidWind)));
            }
            if(phase==6002)return WindAfterLoad();
            if(phase==6003)return WindAfterCapture();
            if(phase==6004)return BellWindAfterLoad();
            if(phase==5999)return WindStormAudit();
            if(phase==6001 || (GenCommandLine.CommandLineArgPassed("YJZWindFight") && !GenCommandLine.CommandLineArgPassed("YJZWindFilm")))return WindFight();
            if(frame==13)
            {
                Setup();
                WardRealm(4);c.AddCultivation(4017,false);c.AuditDaoBuild(16);c.Energy=c.EnergyMax;
                Move(pawn,Cell(-4,-10));Move(mech,Cell(-2,-12));
                pawn.Rotation=Rot4.East;mech.Rotation=Rot4.East;
                pawn.drafter.Drafted=true;
                eye=ChipFoe(1,-10);leftWing=ChipFoe(3,-8);rightWing=ChipFoe(4,-12);
                foreach(var p in new[]{eye,leftWing,rightWing})p.Rotation=Rot4.West;
                Find.Selector.ClearSelection();Find.ScreenshotModeHandler.Active=true;
                Check(c.WindActive && c.Bell==null,"Jindan wind without bell");
                Note($"film {Screen.width} x {Screen.height}");
            }
            Find.CameraDriver.SetRootPosAndSize(Cell(0,-10).ToVector3Shifted(),7.85f);
            if(frame<28)return false;
            int f=frame-28;
            At(60000+f);
            if(f==6)
            {
                c.MarkBySword(eye);c.MarkBySword(eye);c.MarkBySword(rightWing);c.MarkBySword(eye);
                Check(windCuts.Count==1 && windCuts[0]==eye && !c.WindOrderActive,"one passive edge per caster, no automatic order");
            }
            if(f==48)Check(c.BorrowOpening(mech,eye) && !c.BorrowOpening(mech,eye),"first ally opening only");
            if(f==84)
            {
                c.GiveWindOrder(eye);
                Check(c.UnderOrder(eye) && !c.WindHasRisen,"wind starts on chosen target");
            }
            if(f==116 || f==206 || f==296)
            {
                WindContact(f==206?mech:pawn);
                Check(windCuts.Count==3 && windCuts.Contains(eye) && windCuts.Contains(leftWing) &&
                    windCuts.Contains(rightWing) && c.WindTarget==eye,"one sweep, two secondaries, no recursion or retarget at "+f);
            }
            if(f==163 || f==252)
            {
                WindContact(pawn);
                Check(windCuts.Count==1 && windCuts[0]==eye,"no sweep during shared cooldown");
            }
            if(f==178)Check(c.Parry(mech,eye) && !c.Parry(pawn,eye),"wind ward on ally shares parry cooldown");
            if(f==263 || f==264)Check(c.WindHasRisen==(f>=264),"three-second rise at "+f);
            if(f==342)
            {
                eye.Kill(null);
                Check(c.UnderOrder(leftWing) && c.WindHasRisen,"death transfers mature eye");
            }
            if(f==382)
            {
                eye=leftWing;
                WindContact(pawn);
                Check(windCuts.Count==1,"relay keeps sweep cooldown");
            }
            if(f==402)WindContact(mech);
            Messages.Clear();
            if(f<450 && f%2==0 && GenCommandLine.CommandLineArgPassed("YJZWindFilm"))
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder,$"wind-{f/2:D3}.png"));
            if(f<453)return false;
            // Two closer candidates behind a wall must not consume either slot.
            var wall=Place<Building>("Wall",4,-8,ThingDefOf.Steel);
            var hidden=ChipFoe(5,-8);
            var near=ChipFoe(2,-8);
            var other=ChipFoe(3,-6);
            var third=ChipFoe(3,-5);
            At(60500);WindContact(pawn);
            Check(windCuts.Count==3 && windCuts.Contains(near) && windCuts.Contains(other) && !windCuts.Contains(hidden)
                && !windCuts.Contains(third),"two nearest visible targets, no friendly fire or through-wall cuts");
            wall.Destroy();
            At(60564);c.TickWind();
            Check(!c.WindOrderActive && c.WindTarget==null,"relay did not extend order");
            windCuts.Clear();c.MarkBySword(near);
            At(60683);c.MarkBySword(other);
            Check(windCuts.Count==1,"passive still cooling down after switching targets");
            At(60684);c.MarkBySword(other);
            Check(windCuts.Count==2 && windCuts.Last()==other,"passive edge ready at exactly two seconds");
            phase=5999;frame=0;
            return false;
        }
        static readonly List<Pawn> windCrowd=new();
        static IntVec3[] startCrowd;
        static Pawn WindRaider(int x,int z)
        {
            var faction=Find.FactionManager.AllFactionsListForReading.First(f=>f.def.defName=="AncientsHostile" && f.HostileTo(Faction.OfPlayer));
            var foe=PawnGenerator.GeneratePawn(PawnKindDef.Named("Tribal_Warrior"),faction);
            GenSpawn.Spawn(foe,Cell(-11+x,10+z),map);
            foe.Rotation=Rot4.West;
            return foe;
        }
        static Vector3 lastEye;
        static float maxDriftStep;
        static int stormPulses, heldTicks, holdGaps, turnGaps;
        static int Gathered()=>windCrowd.Where((p,i)=>p.Position!=startCrowd[i]).Count();
        static bool WindStormAudit()
        {
            var center=Cell(-11,10);
            if(frame==2)
            {
                At(62000);c.TickWind();
                Move(pawn,Cell(-16,10));Move(mech,Cell(-14,8));
                eye=WindRaider(0,0);
                foreach(var v in new[]{(1,2),(3,0),(2,-3),(-2,3),(4,2),(0,-5),(5,-2),(0,7),(8,0)})
                    windCrowd.Add(WindRaider(v.Item1,v.Item2));
                startCrowd=windCrowd.Select(p=>p.Position).ToArray();
            }
            Find.CameraDriver.SetRootPosAndSize(center.ToVector3Shifted(),7.85f);
            if(frame<20)return false;
            int f=frame-20;
            At(62000+f);
            // TickManagerUpdate is held by the harness. Allow vanilla tweening on the fixed clock.
            Find.TickManager.CurTimeSpeed=TimeSpeed.Normal;
            foreach(var raider in windCrowd)raider.stances.stunner.StunHandlerTick();
            eye.stances.stunner.StunHandlerTick();
            if(f==10)c.MarkBySword(eye);
            if(f==77)c.GiveWindOrder(eye);
            if(f==301)
            {
                var cmd=c.AuditGuide;
                cmd.action();
                var choose=Traverse.Create(Find.Targeter).Field("action").GetValue<System.Action<LocalTargetInfo>>();
                Check(!cmd.Disabled && cmd.icon!=null && Find.Targeter.IsTargeting && choose!=null,"guide button starts vanilla cell targeting");
                choose(Cell(-6,12));
                Find.Targeter.StopTargeting();
                Check(c.AuditStorm.guide==Cell(-6,12) && c.WindTarget==eye,"set a destination without changing focus");
            }
            if(f==404)
            {
                Check((c.AuditStorm.position-Cell(-6,12).ToVector3Shifted()).magnitude<1f &&
                    c.AuditStorm.caught.Contains(windCrowd.Last()) && windCrowd.Last().stances.stunner.Stunned,
                    "eye reached east and picked up an outlying enemy");
                c.RelayWind(eye);
                Check(c.WindTarget!=eye && c.AuditStorm.guide==Cell(-6,12),"relay preserves steering");
                Check(c.SteerWind(Cell(-15,8)),"give a second heading");
            }
            if(f==544)
            {
                Check((c.AuditStorm.position-Cell(-15,8).ToVector3Shifted()).magnitude<1.2f &&
                    maxDriftStep<.14f,"steered back west with no teleport even across relay");
                c.AuditGuide.Toggle();
                Check(!c.AuditStorm.guide.IsValid && c.AuditStorm.until==62677,"release restores automatic steering without extending the cast");
            }
            c.TickWind();
            if(c.AuditStorm is WindVortex s)
            {
                if(f>10)maxDriftStep=Mathf.Max(maxDriftStep,(lastEye-s.position).magnitude);
                lastEye=s.position;
                if(s.lastPull==62000+f)
                {
                    stormPulses++;
                    Note($"BEAT {f} eye {s.position-center.ToVector3Shifted()} r={s.lastRadius} moved={Gathered()} caught={s.caught.Count}");
                }
            }
            if(f>=389 && f<=543 && (c.AuditStorm.caught.Count!=10 || c.AuditStorm.caught.Any(p=>!p.stances.stunner.Stunned)))turnGaps++;
            if(f==544)
            {
                Note("TURN "+string.Join(" ",windCrowd.Append(eye).Select(p=>p.Position-center)));
                Check(turnGaps==0 && windCrowd.Append(eye).Select(p=>p.Position).Distinct().Count()==10,
                    $"ten captives on the return path, {turnGaps} gaps, distinct cells");
            }
            if(f==557)
            {
                Check(GustAt(62034,eye)>0 && GustAt(62034,eye)<GustAt(62101,eye) && GustAt(62101,eye)<GustAt(62281,eye),
                    "sign, order and rising winds deal progressively stronger damage");
                Check(!vortexHits.Any(h=>h.victim==pawn || h.victim==mech) &&
                    vortexHits.GroupBy(h=>(h.tick,h.victim)).All(g=>g.Count()==1),
                    "no friendly damage or duplicate storm cuts");
            }
            if(f==557)Check(!c.WindOrderActive && !c.AuditGuide.Disabled && stormPulses==15 &&
                c.AuditStorm.Radius(Now)==7 && c.SteerWind(center),"eight-second order ends while the seven-cell wind remains steerable");
            if(f==676)Check(c.AuditStorm.lastPull==62641 && stormPulses==18 &&
                vortexHits.Any(h=>h.tick==62641) && c.AuditStorm.caught.Any(p=>p.stances.stunner.Stunned),
                "last two seconds still pull and cut after the order ends");
            if(f==677)Check(c.AuditGuide.Disabled && !c.SteerWind(center) && stormPulses==18,
                "ten seconds give sixteen order pulses plus two sign pulses, no steering during fade");
            if(f==748)Check(c.AuditStorm!=null && stormPulses==18,"residual wind fades without crowd control");
            if(f==749)Check(c.AuditStorm==null,"dissipates after 72 ticks");
            if(f==33)Check(Gathered()==0,"wind-up does not move enemies early");
            if(f==34)Check(Gathered()==2 && windCrowd[1].Position==center+new IntVec3(1,0,0) &&
                eye.stances.stunner.Stunned && windCrowd[1].stances.stunner.Stunned,
                "sign catches the eye and two raiders without an order");
            if(f==70)Check(c.AuditStorm.lastPull==62070 && stormPulses==2,"sign gathers every 36 ticks");
            if(f==101)Check(Gathered()==6 && windCrowd[1].Position==center+new IntVec3(1,0,0) &&
                windCrowd[2].Position==center+new IntVec3(1,0,-1),"opening pulls four into available space");
            if(f==119)Check(windCrowd[5].Position==Cell(-11,9) && windCrowd[5].stances.stunner.Stunned,
                "a caught enemy is drawn the rest of the way between intakes");
            if(f==137)Check(c.AuditStorm.lastPull==62137 && stormPulses==4 && c.AuditStorm.caught.Count==7,
                "order gathers every 36 ticks, keeping the previous catches");
            if(f==256 || f==257)Check(c.AuditStorm.Radius(Now)==(f==256?5:7),"order radius changes at exactly three seconds "+f);
            if(f==280)Check(Gathered()==6,"seventh tile awaits the rising storm");
            if(f==281)
            {
                Check(Gathered()==8 && windCrowd.Last().Position==startCrowd.Last() &&
                    GustAt(Now,windCrowd[7])>0 && GustAt(Now,windCrowd.Last())==0 &&
                    Mathf.Abs(GustAt(Now,eye)-YunjianziStrength.Damage(16f))<.001f,
                    "risen wind reaches seven, excludes eight and preserves centre damage");
                Check(c.AuditStorm.caught.Count==9 && c.AuditStorm.caught.All(p=>p.stances.stunner.Stunned) &&
                    !mech.stances.stunner.Stunned && !pawn.stances.stunner.Stunned,"control includes the eye and nearby enemies, never allies");
                Check(eye.Position==center && mech.Position==Cell(-14,8) && pawn.Position==Cell(-16,10) &&
                    windCrowd.Select(p=>p.Position).Distinct().Count()==windCrowd.Count &&
                    windCrowd.All(p=>p.Position!=center),"eye and allies stationary, distinct destinations");
            }
            Messages.Clear();
            if(f<780 && f%2==0 && GenCommandLine.CommandLineArgPassed("YJZWindFilm"))
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder,$"storm-{f/2:D3}.png"));
            if(f<784)return false;
            Check(!eye.stances.stunner.Stunned && windCrowd.All(p=>!p.stances.stunner.Stunned),"no lingering stun during fade");
            foreach(var p in windCrowd)p.DeSpawn();
            Move(eye,center);
            var wall=Place<Building>("Wall",-11,12,ThingDefOf.Steel);
            var hidden=WindRaider(0,3);
            var diagonal=WindRaider(2,2);
            var corner=Place<Building>("Wall",-9,11,ThingDefOf.Steel);
            var blocked=WindRaider(-4,0);
            Move(mech,Cell(-14,10));
            var victim=WindRaider(4,0);
            c.AuditDaoBuild(24);
            At(65000);c.TickWind();c.GiveWindOrder(eye);
            Check(!c.SteerWind(wall.Position) && !c.SteerWind(IntVec3.Invalid),"cannot guide into a wall or off map");
            map.GetComponent<WaterMap>().LeaveUndertow(pawn,true,4);
            At(65024);c.TickWind();
            At(65089);c.TickWind();
            Check(victim.Position==Cell(-7,10),"outgoing wave has ninety ticks of priority");
            At(65090);c.TickWind();
            Check(victim.Position==Cell(-10,10) && hidden.Position==Cell(-11,13) && diagonal.Position==Cell(-9,12) &&
                blocked.Position==Cell(-15,10) && mech.Position==Cell(-14,10),"pull after wave, no walls, diagonal clipping or overlap");
            Check(GustAt(65090,hidden)==0 && GustAt(65090,victim)>0 && GustAt(65024,victim)==0,
                "vortex cuts respect wall and outgoing tide");
            wall.Destroy();corner.Destroy();
            At(65125);c.TickWind();
            Check(c.AuditStorm.nextPull==65126 && victim.Position==Cell(-10,10),"respec one tick before next beat");
            c.ClearDaoChoices();
            At(65205);c.TickWind();WindContact(pawn);
            Check(c.AuditStorm==null && victim.Position==Cell(-10,10),"pending pull cancelled on respec");
            Check(windCuts.Count==0 && !c.WindActive && !c.WindOrderActive,"respec stops wind");
            foreach(var p in new[]{eye,hidden,diagonal,blocked,victim})p.DeSpawn();
            WindSizeAudit();
            At(68000);
            WardRealm(5);c.AddCultivation(c.Missing,false);c.AuditDaoBuild(16);Perk(YunjianziSkills.WindChorus);
            Move(pawn,Cell(-20,10));Move(mech,Cell(-18,9));
            pawn.equipment.DestroyAllEquipment();
            pawn.equipment.AddEquipment(ShareGear("Gun_AssaultRifle"));
            pawn.drafter.Drafted=true;
            eye=ChipFoe(-11,10);
            foreach(var v in new[]{(-4,4),(-4,-4),(4,4),(4,-4),(0,6),(0,-6),(-6,0),(6,0),(9,0),(10,0)})
                WindRaider(v.Item1,v.Item2);
            c.MarkBySword(eye);c.WindVolley();
            At(68015);c.TickWind();
            Check(c.Realm==5 && c.WindTarget==eye,"Huashen chorus targets the mark");
            Check(c.SteerWind(Cell(-6,10)),"chorus can be guided before the first beat");
            GameDataSaveLoader.SaveGame("PracticeWindCall");
            Reload(6002,"PracticeWindCall");return false;
        }
        static void WindSizeAudit()
        {
            At(66550);
            Move(mech,Cell(-14,8)); // Clear the tug lane used by the earlier obstruction check.
            c.AuditDaoBuild(16);
            var marked=WindRaider(0,0);
            var human=WindRaider(0,-4);
            human.apparel.DestroyAll();
            Pawn Beast(string kind,int x)
            {
                var p=PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDef.Named(kind),marked.Faction,fixedBiologicalAge:12f));
                GenSpawn.Spawn(p,Cell(x,10),map);
                return p;
            }
            var heavy=Beast("Muffalo",-7);
            var huge=Beast("Thrumbo",-15);
            Note($"SIZE {human.BodySize} {heavy.BodySize} {huge.BodySize}");
            Check(human.BodySize<=1.5f && heavy.BodySize>1.5f && heavy.BodySize<3 && huge.BodySize>=3 &&
                WindDefs.Enemy(heavy,pawn) && WindDefs.Enemy(huge,pawn),"hostile adult human, muffalo and thrumbo");
            var group=new[]{human,marked,heavy,huge};
            c.GiveWindOrder(marked);
            int held=0;
            paidByStorm=0;
            for(int f=0;f<=600;f++)
            {
                At(66550+f);
                // Exercise both vanilla tick orders. The marked target ticks after the caster.
                human.stances.StanceTrackerTick();
                if(f==170)map.GetComponent<WaterMap>().LeaveUndertow(pawn,true,4);
                c.TickWind();
                marked.stances.StanceTrackerTick();
                if(f==258)Check(c.AuditStorm.lastPull==66718 && marked.stances.stunner.Stunned &&
                    human.stances.stunner.Stunned,"outgoing water delays new pulls without dropping existing captives");
                if(f>=24 && f<600 && human.stances.FullBodyBusy && human.stances.stunner.Stunned && marked.stances.stunner.Stunned)held++;
                if(f==24 || f==60 || f==96 || f==167 || f==168 || f==296 || f==332)
                {
                    Check(heavy.Position==Cell(f<96?-8:f<168?-9:-10,10) && !heavy.stances.stunner.Stunned &&
                        huge.Position==Cell(f<168?-14:f<332?-13:-12,10) && !huge.stances.stunner.Stunned,
                        $"body size tug at {f}: muffalo {heavy.Position}, thrumbo {huge.Position}, no stun");
                }
            }
            Check(paidByStorm>0 && GustAt(66574,marked)>GustAt(66574,huge) && GustAt(66574,huge)>0 &&
                GustAt(66610,huge)>0,$"giant takes {paidByStorm:F1} effective damage even between tugs; eye stronger");
            Check(held==576 && human.Position.AdjacentTo8WayOrInside(marked.Position) &&
                !human.stances.stunner.Stunned && !marked.stances.stunner.Stunned,$"continuous hold {held}/576 ticks in both tick orders, released on expiry");
            foreach(var p in group)p.DeSpawn();
            c.ClearDaoChoices();
        }

        static bool WindAfterLoad()
        {
            Bind();
            Check(c.WindTarget?.Position==Cell(-11,10),"eye restored on load");
            Check(c.AuditStorm.guide==Cell(-6,10) && c.AuditStorm.chorusEnd==68720 && c.AuditStorm.velocity.sqrMagnitude>0,
                "save preserves guidance, velocity and lifetime");
            var center=c.WindTarget.Position;
            int CountNear()=>map.mapPawns.AllPawnsSpawned.Count(p=>WindDefs.Enemy(p,pawn) &&
                p!=c.WindTarget && p.Position.InHorDistOf(center,2.1f));
            At(68023);c.TickWind();
            Check(CountNear()==0,"loading preserves remaining wind-up");
            At(68024);c.TickWind();
            Check(CountNear()==8 && Cell(-2,10).GetFirstPawn(map)!=null,
                "chorus overrules the small gust and pulls only eight after loading");
            Check(Mathf.Abs(GustAt(Now,Cell(-2,10).GetFirstPawn(map))-YunjianziStrength.Damage(22f)*.45f)<.001f &&
                GustAt(Now,Cell(-1,10).GetFirstPawn(map))==0 && vortexHits.Count(h=>h.tick==68024)==10 &&
                Mathf.Abs(GustAt(Now,c.WindTarget)-YunjianziStrength.Damage(22f))<.001f,
                "chorus deals full power in the eye and 45% at nine tiles, excludes ten even at the eight-target pull cap");
            At(68025);c.TickWind();
            Check(Cell(-2,10).GetFirstPawn(map)!=null,"no second pull on next tick");
            GameDataSaveLoader.SaveGame("PracticeHeldWind");
            // Optionally also exercise a pre-bell copy of this exact suspended encounter.
            Reload(6003,GenCommandLine.CommandLineArgPassed("YJZWindLegacy")?"PracticeLegacyWind":"PracticeHeldWind");return false;
        }
        static bool WindAfterCapture()
        {
            Bind();
            var center=c.WindTarget.Position;
            Check(c.AuditStorm.nextGiant==68168 && c.AuditStorm.nextHeavy==68096,"large and giant tug intervals restored");
            Check(c.AuditStorm.caught.Count==8 && c.AuditStorm.caught.All(p=>p.stances.stunner.Stunned) &&
                c.AuditStorm.carriedAt==center,"eight suspended raiders and eye position restored");
            for(int i=26;i<110;i++)
            {
                At(68000+i);
                foreach(var held in c.AuditStorm.caught)held.stances.stunner.StunHandlerTick();
                c.TickWind();
            }
            Check(c.AuditStorm.position.x>center.x+4 && c.AuditStorm.lastPull==68096,
                "loaded storm follows its heading and keeps the beat");
            Check(c.AuditStorm.bellEye==null,"no second eye from learning wind alone");
            bool legacy=GenCommandLine.CommandLineArgPassed("YJZWindLegacy");
            int end=legacy?68360:68720;
            Check(c.AuditStorm.until==end,"save restores the actual expiry of the cast");
            for(int tick=68110;tick<=end;tick++)
            {
                At(tick);
                foreach(var held in c.AuditStorm.caught)held.stances.stunner.StunHandlerTick();
                c.TickWind();
                if(tick==end-1)Check(!c.AuditGuide.Disabled && c.AuditStorm.lastPull==end-12 &&
                    c.AuditStorm.lastRadius==9 && vortexHits.Any(h=>h.tick==end-12) &&
                    c.AuditStorm.caught.Any(p=>p.stances.stunner.Stunned),
                    "chorus still cuts and holds through the final beat "+(end-12));
            }
            Check(c.AuditGuide.Disabled && c.AuditStorm.caught.Count==0 && !vortexHits.Any(h=>h.tick==end),
                legacy?"old wind expires on its original clock":"chorus stops at exactly twelve seconds");
            return BellWindAudit();
        }

        static bool BellWindAudit()
        {
            At(74000);c.TickWind();
            Move(pawn,Cell(4,-16));
            var bell=(Apparel)ThingMaker.MakeThing(Def("YJZ_Apparel_WindBell"));
            pawn.apparel.Wear(bell,false);
            var main=ChipFoe(10,-14);
            var flank=WindRaider(27,-24);
            c.MarkBySword(main);
            var cast=c.AuditStorm;
            var twin=cast?.bellEye;
            Check(c.Bell!=null && !c.Bell.Open && twin!=null && twin.anchor==flank.Position &&
                cast.anchor==main.Position && twin.until==cast.until,"worn bell grants a separate passive eye on the uncovered flank");
            var giant=PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDef.Named("Thrumbo"),flank.Faction,fixedBiologicalAge:12f));
            GenSpawn.Spawn(giant,Cell(13,-14),map);
            At(74024);c.TickWind();
            Check(giant.Position==Cell(12,-14) && !giant.stances.stunner.Stunned && cast.nextGiant==74168,
                $"one shared tug, thrumbo at {giant.Position}, next at {cast.nextGiant}");
            Check(GustAt(Now,main)>0 && GustAt(Now,flank)>0 && twin.caught.Contains(flank),
                "both sign footprints hit on the same beat");
            At(74040);c.GiveWindOrder(main);
            var overlap=WindRaider(26,-24); // edge of main and immediately beside second
            At(74064);c.TickWind();
            Check(c.AuditStorm==cast && twin==cast.bellEye && twin.until==74640 && cast.until==74640,
                "order strengthens the same two eyes without a third");
            Check(giant.Position==Cell(12,-14) && !giant.stances.stunner.Stunned &&
                cast.nextGiant==74168,"upgrading both eyes does not grant another giant tug");
            Check(twin.caught.Contains(overlap) && !cast.caught.Contains(overlap) &&
                Mathf.Abs(GustAt(Now,overlap)-YunjianziStrength.Damage(10f))<.001f &&
                vortexHits.Count(h=>h.tick==Now)==4 && vortexHits.Where(h=>h.tick==Now).Select(h=>h.victim).Distinct().Count()==4,
                $"two overlapping radii, four unique hits, strongest once {GustAt(Now,overlap):F2}");
            Check(c.SteerWind(Cell(10,-13)) && twin.guide.IsValid && cast.guide!=twin.guide && c.WindTarget==main,
                "one steering command sets two destinations without changing focus");
            GameDataSaveLoader.SaveGame("PracticeTwinWind");
            Reload(6004,"PracticeTwinWind");return false;
        }

        static bool BellWindAfterLoad()
        {
            Bind();
            var cast=c.AuditStorm;
            var twin=cast.bellEye;
            Check(c.Bell!=null && twin!=null && twin.caught.Count==2 && twin.guide.IsValid &&
                twin.position.ToIntVec3()==Cell(16,-14) && cast.nextPull==74100 && twin.until==cast.until,
                "both eyes, captives, heading and one damage clock restored");
            for(int tick=74065;tick<=74100;tick++)
            {
                At(tick);c.TickWind();
            }
            Check(!vortexHits.Any(h=>h.tick>74064 && h.tick<74100) &&
                vortexHits.Count(h=>h.tick==74100)==4 && !cast.caught.Intersect(twin.caught).Any(),
                "no extra load-time hit or double capture");
            c.AuditGuide.Toggle();
            Check(!cast.guide.IsValid && !twin.guide.IsValid,"release both headings together");
            var far=twin.caught.First();
            Move(far,Cell(18,-14));
            var bell=(Apparel)c.Bell.parent;
            Check(pawn.apparel.TryDrop(bell,out _,pawn.Position,false),"remove the bell");
            At(74101);c.TickWind();
            Check(c.Bell==null && twin.until<=Now && twin.caught.Count==0 && cast.until==74640,
                "taking off the bell ends only the extra intake");
            At(74136);c.TickWind();
            Check(GustAt(Now,far)==0 && GustAt(Now,c.WindTarget)>0,"no phantom hit from the fading eye");
            pawn.apparel.Wear(bell,false);
            At(74137);c.TickWind();
            Check(c.Bell!=null && cast.nextPull==74172 && cast.until==74640 && cast.bellEye.until==cast.until,
                "re-equipping cannot reset the pulse or extend the cast");
            At(74172);c.TickWind();
            Check(GustAt(Now,far)>0 && vortexHits.Where(h=>h.tick>=74000).GroupBy(h=>(h.tick,h.victim)).All(g=>g.Count()==1),
                "both eyes rejoin the shared beat without duplicate damage");
            // Only the second group remains. Passing the order must not collapse the two eyes.
            var mark=c.WindTarget;
            foreach(var p in map.mapPawns.AllPawnsSpawned.Where(p=>WindDefs.Enemy(p,pawn) &&
                p!=mark && !twin.caught.Contains(p) && p.Position.InHorDistOf(mark.Position,12)).ToList())p.DeSpawn();
            var anchor=cast.anchor;
            c.RelayWind(mark);
            Check(twin.caught.Contains(c.WindTarget) && cast.anchor==anchor && cast.until==74640,
                "relay to a captive of the second eye preserves separation and lifetime");
            // In a confined space both columns can occupy exactly the same cell.
            var center=cast.position.ToIntVec3();
            cast.position=twin.position=center.ToVector3Shifted();
            cast.velocity=twin.velocity=Vector3.zero;
            cast.guide=twin.guide=center;
            At(74208);c.TickWind();
            Check(vortexHits.Count(h=>h.tick==Now && h.victim==mark)==1 &&
                Mathf.Abs(GustAt(Now,mark)-YunjianziStrength.Damage(10f))<.001f,
                "coincident eyes yield one full-strength hit");
            At(74520);c.TickWind();
            Check(!c.WindOrderActive && cast.until==74640 && twin.until==74640 && cast.lastRadius==7 &&
                vortexHits.Count(h=>h.tick==Now && h.victim==mark)==1 &&
                Mathf.Abs(GustAt(Now,mark)-YunjianziStrength.Damage(16f))<.001f,
                "both eyes extend past the command with one seven-cell damage event");
            c.ClearDaoChoices();
            At(74556);c.TickWind();
            Check(c.AuditStorm==null && !vortexHits.Any(h=>h.tick==Now),"respec clears both eyes");
            if(TwinFight || GenCommandLine.CommandLineArgPassed("YJZWindFight")){Reload(6001,"PracticeBladeLoadout");return false;}
            return true;
        }
    }
}
