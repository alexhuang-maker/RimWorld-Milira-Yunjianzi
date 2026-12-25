using System;
using System.Linq;
using System.IO;
using System.Xml;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static bool Live()
        {
            if(phase==20)
            {
                // Make a disposable pre-itinerary save. Keep a partially cleared
                // legacy site and exercise the missing-key path in the actual loader.
                story.earlyExpedition=false;
                c.RealmHediff.Severity=4;c.AddCultivation(1990,false);c.Energy=c.EnergyMax;
                var node=new YunjianziNodeState{index=0,site=map.Parent,hitPoints=3000,battleStage=YunjianziNodeBattleStage.Exposed};
                story.nodes.Add(node);
                Place<Building_YunjianziNode>(GameComponent_YunjianziPursuit.NodeDefNames[0],-10,-10);
                GameDataSaveLoader.SaveGame("PracticeLegacy");
                string file=GenFilePaths.FilePathForSavedGame("PracticeLegacy");
                var xml=new XmlDocument{PreserveWhitespace=true};xml.Load(file);
                var marker=xml.SelectSingleNode("//yjz_earlyExpedition");
                Check(marker!=null,"write itinerary tag");
                marker.ParentNode.RemoveChild(marker);
                xml.Save(file);
                Reload(21,"PracticeLegacy");return false;
            }
            if(phase==21)
            {
                var n=story.nodes.Single();
                Check(!story.earlyExpedition && story.NextDestination()==0 && story.IsSurface(0) && !story.IsSurface(2)
                    && n.index==0 && n.hitPoints==3000 && n.battleStage==YunjianziNodeBattleStage.Exposed,"legacy save with first wave cleared");
                Check(GameComponent_YunjianziPursuit.QuestTitle(0).Contains("曲理圣所") &&
                    GameComponent_YunjianziPursuit.QuestBody(0).Contains("地表遗址") &&
                    !GameComponent_YunjianziPursuit.CanStrikeGuardian(0),"legacy realm hint");
                Reload(22);return false;
            }
            if(phase==22)
            {
                c.RealmHediff.Severity=4;c.AddCultivation(1990,false);c.Energy=c.EnergyMax;
                At(60250);story.GameComponentTick();
                Check(story.nodes.Count==1 && story.nodes[0].index==1 && story.nodes[0].site is YunjianziSurfaceNodeSite &&
                    story.nodes[0].quest.name.ToString().Contains("葬星碑庭"),"live first site on world map");
                Defeat(0,pawn);int ready=c.nextInsight;int ticks=c.insightTicks;
                Check(ticks==15000 && ready==Now+60000,"six hours banked, one day cooldown");
                var seat=platform.TryGetComp<CompYunjianziMeditationSeat>();
                c.Energy=0;c.MeditateForTicks(60,seat);
                Check(c.insightTicks==ticks,"no spend during recovery");
                c.Energy=c.EnergyMax;
                c.MeditateForTicks(2500,seat);
                Defeat(0,mech);
                Check(c.insightTicks==12500 && ready==c.nextInsight,"no stacking on second kill");
                Dose(AlchemyPillEffect.Zuowang);
                c.Energy=c.EnergyMax;
                float before=c.EnergyMax;
                c.PlayZitherForTicks(2500,seat);
                float normal=c.PracticeRate(seat.TotalRecoveryFactor);
                Check(Math.Abs(c.EnergyMax-before-normal-c.BoostRate(normal)-CompYunjianziCultivation.InsightPerHour)<.01,
                    "zither with sitting pill and insight, independent bonuses");
                Save(23,"PracticeBank");return false;
            }
            if(phase==23)
            {
                Check(c.insightTicks==10000 && c.zuowangTicks==12500 && c.nextInsight>Now,"save active timers");
                var seat=cushion.TryGetComp<CompYunjianziMeditationSeat>();
                c.Energy=c.EnergyMax;c.MeditateForTicks(10000,seat);
                Defeat(0,mech);Check(c.insightTicks==0,"cooldown after using all");
                At(c.nextInsight);Defeat(0,mech);Check(c.insightTicks==15000,"bound shenji earns after reset");
                Check(story.nodes.Single().index==1 && story.earlyExpedition,"new save kept route");
                Reload(24);return false;
            }
            if (phase==24 || phase==25)
            {
                bool solo=phase==24;
                c.RealmHediff.Severity=4;c.AddCultivation(1990,false);c.Energy=c.EnergyMax;
                c.Shield=c.ShieldMax;
                var fighter=solo?pawn:mech;
                if (!solo)
                {
                    foreach(string id in new[]{YunjianziSkills.ShenjiSummon,YunjianziSkills.ShenjiGatling,
                        YunjianziSkills.ShenjiShield,YunjianziSkills.ShenjiDarkShield})
                    {
                        c.Energy=c.EnergyMax;c.TryLearnSkill(YunjianziSkills.Get(id));
                        Check(c.HasLearned(id),"combat skill "+id);
                    }
                    c.Energy=c.EnergyMax;
                    Perk(YunjianziSkills.ShenjiPairControl);
                    c.Energy=c.EnergyMax;
                    c.TryLearnSkill(YunjianziSkills.Get(YunjianziSkills.ShenjiDualControl));
                    Check(c.HasLearned(YunjianziSkills.ShenjiDualControl),"formation slots");
                    Note("Shenji ward "+mech.TryGetComp<CompYunjianziShenji>().ShieldMax);
                }
                pawn.drafter.Drafted=true;mech.drafter.Drafted=true;
                if(solo || GenCommandLine.CommandLineArgPassed("YJZBladeCredit"))pawn.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(YJZDefOf.YJZ_Weapon_Zhuxie));
                Move(pawn,Cell(0,-3));Move(mech,Cell(solo?26:2,-3));
                var units=new System.Collections.Generic.List<Pawn>{fighter};
                if(!solo)
                {
                    Move(pawn,Cell(-8,-3));
                    foreach(int z in new[]{-9,3})
                    {
                        new ScenPart_YunjianziStartingShenji().GrantAt(pawn,Cell(1,z));
                        var wing=map.mapPawns.AllPawnsSpawned.Single(p=>!units.Contains(p) && p.TryGetComp<CompYunjianziShenji>()!=null);
                        wing.drafter.Drafted=true;
                        Move(wing,Cell(1,z));units.Add(wing);
                        Check(wing.TryGetComp<CompYunjianziShenji>().IsBoundTo(pawn),"wing bound "+z);
                    }
                }
                var enemy=PawnGenerator.GeneratePawn(PawnKindDef.Named("YJZ_Entity_Blade"),Faction.OfEntities);
                GenSpawn.Spawn(enemy,Cell(solo?1:17,-3),map);
                float before=c.EnergyMax;
                int begin=Now;
                for(int i=0;i<5400 && !enemy.Dead && units.Any(p=>p.Spawned&&!p.Downed&&!p.Dead);i++)
                {
                    foreach(var member in units)
                    if(i%60==0 && member.Spawned && !member.Downed && !member.Dead &&
                        member.CurJobDef!=JobDefOf.AttackMelee && member.CurJobDef!=JobDefOf.AttackStatic)
                    {
                        var order=JobMaker.MakeJob(solo || member.Position.AdjacentTo8WayOrInside(enemy.Position)?JobDefOf.AttackMelee:JobDefOf.AttackStatic,enemy);
                        order.playerForced=true;order.maxNumStaticAttacks=999;order.killIncappedTarget=true;
                        order.expiryInterval=4800;order.endIfCantShootInMelee=false;
                        member.jobs.StartJob(order,JobCondition.InterruptForced);
                    }
                    Find.TickManager.DoSingleTick();
                }
                Note($"LIVE solo={solo} ticks={Now-begin} fighterDown={fighter.Downed} hp={fighter.health.summaryHealth.SummaryHealthPercent:0.000} enemyDead={enemy.Dead} enemyDown={enemy.Downed} gain={c.EnergyMax-before:0.00} insight={c.insightTicks}");
                Check(enemy.Dead && Math.Abs(c.EnergyMax-before-100)<.01 && c.insightTicks>0,"live combat settlement "+phase);
                if(GenCommandLine.CommandLineArgPassed("YJZBladeCredit"))
                    Check(c.Blade.kills==1 && c.Blade.merit==225,"live sword gain "+c.Blade.merit+" solo="+solo);
                Reload(solo?25:26);return false;
            }
            if(phase==26){ExerciseRaid();return false;}
            if(phase==27){RestoreRaid();return false;}
            if(phase==28){Workshop();return true;}
            return true;
        }
    }
}
