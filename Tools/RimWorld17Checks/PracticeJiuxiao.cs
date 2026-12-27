using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using MilianModification;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziShenji
    {
        internal WindFormation AuditWind=>wind;
        internal StarFormation AuditStars=>stars;
        internal CommandWard AuditWard=>ward;
        internal void AuditShield(float value){shield=value;shieldBrokenUntil=0;}
        internal void AuditRun()
        {
            TickRelics(GenTicks.TicksGame);
            Field.TickGates(GenTicks.TicksGame);
        }
    }
    public sealed partial class JiuxiaoField
    {
        internal int NewThrusts(JiuxiaoGate g,int tick)=>flashes.Count(f=>f.kind==SkyFx.Thrust &&
            f.tick==tick && f.b.ToIntVec3()==g.center);
        internal int AuditFx(SkyFx kind)=>flashes.Count(f=>f.kind==kind && GenTicks.TicksGame<f.tick+f.life)+
            (kind==SkyFx.WindEdge?units.Sum(u=>u.AuditWind?.flights?.Count??0):0);
        internal bool AuditSplit(Vector3 origin)
        {
            var beams=flashes.Where(f=>f.kind==SkyFx.Split && (f.a-origin).sqrMagnitude<.0001f).ToArray();
            return beams.Length==2 && beams[0].focus!=beams[1].focus;
        }
    }
    internal static partial class PracticeRuntime
    {
        static CompYunjianziShenji filmedUnit,filmedCommander;
        static Pawn closeFoe,farFoe;
        static Material filmedReflection;
        static int filmIndex,echoAt,segments;
        static bool Film=>GenCommandLine.CommandLineArgPassed("YJZChipFilm");
        static void ChipFrame(string label)
        {
            Messages.Clear();
            ScreenCapture.CaptureScreenshot(Path.Combine(Folder,label+"-"+filmIndex.ToString("D3")+".png"));
        }
        static bool RecordChip()
        {
            // Let the camera settle after each jump before advancing the paused fight.
            if(frame<60)return false;
            var field=map.GetComponent<JiuxiaoField>();
            if(phase==5130)
            {
                if(filmIndex==0)ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"jiuxiao-shadow.png"));
                if(filmIndex++<8)return false;
                filmedUnit=General("Windstep",10,12);
                closeFoe=ChipFoe(11,12);
                farFoe=ChipFoe(20,13);
                BladeHit(filmedUnit,closeFoe);
                Find.CameraDriver.SetRootPosAndSize(Cell(15,13).ToVector3Shifted(),5);
                phase=5131;frame=filmIndex=0;
                return false;
            }
            if(phase==5131)
            {
                int n=filmIndex;
                if(n==1 || n==11 || n==21)Receive(filmedUnit,farFoe);
                if(n==34)
                {
                    Check(filmedUnit.AuditWind.shooters.Count==3,"藏锋炉蓄积三枚风刃");
                    BladeHit(filmedUnit,closeFoe);
                }
                At(Now+2);filmedUnit.AuditRun();
                if(n==35)Check(field.AuditFx(SkyFx.WindEdge)==3 && farFoe.stances.stunner.Stunned &&
                    filmedUnit.AuditWind.shooters.Count==0,"三枚风刃追击原射手并打断");
                if(n==39 || n==40 || n==45 || n==46)
                    Check(filmedUnit.AuditWind.flights.Count==(n<40?2:n<46?1:0),"风刃已结算队列，释放后 "+(n-34)*2+" 刻");
                if(n<60)ChipFrame("wind");
                if(++filmIndex<68)return false;
                Check(field.AuditFx(SkyFx.WindEdge)==0,"风刃命中后消散");
                // A fresh recipient, outside the flag radius, receives actual hostile hits.
                // Let the previous clip's wounded front line leave combat first.
                // Otherwise it can legitimately take the new commander's first dispatch.
                At(Now+CompYunjianziShenji.DisengageTicks+1);
                filmedCommander=General("CloudCommandChip",-17,14);
                filmedUnit=General("Starseer",-14,14);
                farFoe=ChipFoe(-9,14);
                filmedUnit.contactUntil=Now+300;
                filmedCommander.CommandTick(Now,field);
                Check(filmedCommander.AuditWard.dispatch<=Now,"辅助演示开场时点将台可用");
                Check(filmedUnit.AuditWard.lit && field.AuditFx(SkyFx.Lamp)==0,"获得宫灯时友机不显示常驻灯效");
                Find.CameraDriver.SetRootPosAndSize(Cell(-13,14).ToVector3Shifted(),5);
                phase=5133;frame=filmIndex=0;
                return false;
            }
            if(phase==5133)
            {
                int n=filmIndex;
                if(n==8)
                {
                    filmedUnit.AuditShield(190);
                    Receive(filmedUnit,farFoe);
                    Check(field.AuditFx(SkyFx.Lamp)==1 && filmedUnit.AuditWard.blocks==2,"实际拦截只显一盏宫灯");
                }
                if(n==25)Receive(filmedUnit,farFoe,true);
                if(n==35)
                {
                    filmedUnit.AuditShield(40);
                    Receive(filmedUnit,farFoe);
                    Check(field.AuditFx(SkyFx.Bell)==1 && filmedUnit.ShieldEnergy==190,"触发回天钟并恢复护盾峰值");
                }
                if(n==66)
                {
                    filmedCommander.CommandTick(Now,field);
                    Note($"点将台 受援={filmedUnit.Pawn.LabelShort} 护盾={filmedUnit.ShieldEnergy}/{filmedUnit.ShieldMax} 守剑={filmedUnit.AuditWard.guard} 攻剑={filmedUnit.AuditWard.copy} 飞剑数={field.AuditFx(SkyFx.Blade)} 冷却={filmedCommander.AuditWard.dispatch-Now}");
                    Check(filmedUnit.AuditWard.guard && filmedUnit.AuditWard.copy &&
                        field.AuditFx(SkyFx.Blade)==1,"点将台派剑反击，未使用的剑影不常驻");
                }
                if(n==79)
                {
                    Receive(filmedUnit,farFoe);
                    Check(!filmedUnit.AuditWard.guard && field.AuditFx(SkyFx.TwinBlade)==1,"守剑受击时显形");
                }
                if(n==93)
                {
                    BladeHit(filmedUnit,farFoe);
                    filmedUnit.AuditRun();
                    Check(!filmedUnit.AuditWard.copy && field.AuditFx(SkyFx.Blade)==1,"攻剑随普攻追加一次");
                }
                if(n==108)
                {
                    var emp=new DamageInfo(DamageDefOf.EMP,25f,0,-1,farFoe);
                    filmedCommander.PostPreApplyDamage(ref emp,out _);
                    Check(field.AuditFx(SkyFx.Rebuild)==1 && filmedCommander.ShieldEnergy==filmedCommander.ShieldMax,
                        "重建屏障只生成一次碎片回聚");
                }
                At(Now+2);
                for(int i=0;i<2;i++)map.flecks.FleckManagerTick();
                if(n<135)ChipFrame("ward");
                if(++filmIndex<140)return false;
                Check(field.AuditFx(SkyFx.Bell)==0 && field.AuditFx(SkyFx.Lamp)==0,"友机宫灯和回天钟按时消散");
                Find.ScreenshotModeHandler.Active=false;
                filmedUnit=filmedCommander=null;closeFoe=farFoe=null;
                Reload(5112,"PracticeJiuxiao");
                return false;
            }
            if(filmIndex<150)
            {
                Find.TickManager.DoSingleTick();Find.TickManager.DoSingleTick();
                if(filmIndex<33)
                {
                    var current=filmedUnit.AuditStars;
                    if(current!=null && current.rays.Count>0)
                    {
                        segments=Math.Max(segments,current.rays[0].points.Count/2);
                        echoAt=current.echo;
                    }
                    if(filmIndex==32)
                    {
                        filmedReflection=current?.reflection;
                        Check(filmedReflection?.mainTexture is Texture2D { width:192, height:192 },"水镜使用施放者的实机渲染倒影");
                        Check(filmedUnit.chipVolley==1 && segments>=2 && echoAt>Now,"实机齐射记录主束及折射，光段数 "+segments);
                    }
                }
                else if(Now==echoAt || Now==echoAt+1)
                {
                    Check(field.AuditFx(SkyFx.Echo)>=2 && field.AuditFx(SkyFx.Fusion)==1,"返照镜逆扫实际折射、主束并镜光追击");
                    Note("逆扫起始帧 "+filmIndex);
                }
                ChipFrame("mirror");
                filmIndex++;return false;
            }
            if(filmIndex++<159)return false;
            Check(filmedReflection!=null && filmedUnit.AuditStars?.reflection==filmedReflection,"同一水镜复用倒影，不逐帧重绘神机");
            filmedReflection=null;
            Check(filmedUnit.AuditStars?.remaining==0,"单镜完成三轮自动分射");
            Check(field.AuditFx(SkyFx.Echo)==0 && field.AuditFx(SkyFx.Fusion)==0,"逆扫和镜光光束消散");
            Find.ScreenshotModeHandler.Active=false;
            filmedUnit=null;
            return LoadOldChipSave();
        }
        static CompYunjianziShenji General(string chip,int x,int z)
        {
            var p=PawnGenerator.GeneratePawn(YJZDefOf.YJZ_Shenji_Tianjiang,Faction.OfPlayer);
            GenSpawn.Spawn(p,Cell(x,z),map);
            var unit=p.GetComp<CompYunjianziShenji>();
            unit.BindTo(pawn);
            p.apparel.Wear((Apparel)ThingMaker.MakeThing(Def(chip=="Windstep"?"YJZ_Apparel_ShenjiMeleeArmor_Tianjiang":"YJZ_Apparel_ShenjiArmor_Final")),true);
            p.apparel.Wear((Apparel)ThingMaker.MakeThing(Def("YJZ_Apparel_ShenjiVisor")),true);
            var fitting=(MilianComponentDef)Def("YJZ_MilianFitting_"+chip);
            var slots=p.GetComp<CompModification>();
            MilianModificationUtility.AddSlotToInstallRecipe(p,ComponentSlot.Head,fitting);
            MilianModificationUtility.InstallComponent(p,fitting);
            var install=p.health.hediffSet.GetFirstHediffOfDef(fitting.milianComponent.installHediff);
            Check(install?.TryGetComp<HediffComp_MilianComponent>()?.componentDef==fitting &&
                slots.componentSlotInstalled[ComponentSlot.Head]==fitting,"原生配件安装 "+chip);
            var weapon=Def(chip=="Windstep"?"YJZ_Weapon_ShenjiSpear_Tianjiang":"YJZ_Weapon_Shenji_Legendary");
            if(p.equipment.Primary?.def!=weapon)
            {
                p.equipment.DestroyAllEquipment();
                p.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(weapon));
            }
            Note("装配 "+p.LabelShort+" "+fitting.label+" "+p.equipment.Primary.Label+" "+unit.ShieldMax+" "+unit.CompInspectStringExtra());
            return unit;
        }
        static Pawn ChipFoe(int x,int z)
        {
            var enemy=PawnGenerator.GeneratePawn(PawnKindDef.Named("Mech_CentipedeGunner"),Faction.OfMechanoids);
            GenSpawn.Spawn(enemy,Cell(x,z),map);
            return enemy;
        }
        static void BladeHit(CompYunjianziShenji u,Pawn target,int shots=1)
        {
            var weapon=u.Pawn.equipment.Primary.def;
            for(int i=0;i<shots;i++)
                target.TakeDamage(new DamageInfo(weapon.IsMeleeWeapon?DamageDefOf.Stab:DamageDefOf.Bullet,4f,5f,-1,u.Pawn,null,weapon));
        }
        static void Receive(CompYunjianziShenji u,Pawn enemy,bool melee=false)
        {
            var hit=new DamageInfo(melee?DamageDefOf.Stab:DamageDefOf.Bullet,12f,.5f,-1,enemy,null,
                melee?Def("YJZ_Weapon_ShenjiSpear_Tianjiang"):Def("YJZ_Weapon_Shenji_Legendary"));
            u.PostPreApplyDamage(ref hit,out bool absorb);
            Check(absorb && hit.Amount==0,"敌袭被拦截 "+u.ShieldEnergy);
        }
        static bool JiuxiaoAudit()
        {
            if(GenCommandLine.CommandLineArgPassed("YJZChipStress"))return StressTest();
            if(phase>=5130 && phase<=5133)return RecordChip();
            if(phase==0)
            {
                Setup();
                WardRealm(4);c.AddCultivation(c.Missing,false);
                Perk(YunjianziSkills.ShenjiSummon);Perk(YunjianziSkills.ShenjiShield);
                Perk(YunjianziSkills.ShenjiGatling);Perk(YunjianziSkills.ShenjiGauss);Perk(YunjianziSkills.ShenjiRicochetLaser);
                bool wide=GenCommandLine.CommandLineArgPassed("YJZWideGate");
                var w=wide?General("Windstep",-2,-8):General("Windstep",-3,-7);
                var r=General("Starseer",-6,-10);
                var a=General("CloudCommandChip",-9,-6);
                var extras=Enumerable.Range(0,5).Select(i=>General("Starseer",16+i,17)).ToArray();
                var solo=ChipFoe(22,20);
                Pawn f=ChipFoe(-2,-7), second=wide?ChipFoe(-5,-7):ChipFoe(-2,-4), third=ChipFoe(2,-8);
                var beforePull=second.Position;
                ChipFoe(2,-4);
                var grid=map.GetComponent<JiuxiaoField>();
                w.contactUntil=Now+300;
                a.CommandTick(Now,grid);
                Check(DefDatabase<AbilityDef>.GetNamedSilentFail("YJZ_Ability_ReleaseCloudCommandSoldiers")==null &&
                    DefDatabase<ThingDef>.GetNamedSilentFail("YJZ_BeanSoldierRace_CloudCommand")==null &&
                    DefDatabase<PawnKindDef>.GetNamedSilentFail("YJZ_BeanSoldier_CloudCommand")==null,"无撒豆成兵技能及符兵单位");
                var fixture=new System.Xml.XmlDocument();
                fixture.LoadXml("<things><thing><yjz_shadowOwner>Thing_YJZ_BeanSoldierRace_CloudCommand42</yjz_shadowOwner></thing>"+
                    "<thing><yjz_shadowOwner>Thing_Milira_Race123</yjz_shadowOwner></thing></things>");
                RetiredSoldiers.Clean(fixture.DocumentElement);
                Check(fixture.DocumentElement.ChildNodes.Count==1 && fixture.DocumentElement.InnerText=="Thing_Milira_Race123",
                    "混合剑影存档只移除旧符兵所持剑影");
                a.CommandTick(Now,grid);
                Check(grid.units.Count==9 && grid.units.All(u=>u.AuditWard?.lit==true),"单辅助覆盖同图 9 台");
                var single=extras[0];
                BladeHit(single,solo,3);single.AuditRun();
                Check(single.AuditStars?.marks.Count==1 && single.AuditStars.b!=single.AuditStars.c &&
                    single.AuditStars.remaining==2,"单体悬星补足，单镜追击");
                foreach(var extra in extras)extra.Pawn.Destroy();
                if(solo.Spawned)solo.Destroy();
                Check(grid.units.Count==4,"撤出机体后不留失效索引");
                w.AuditShield(140);
                BladeHit(w,f);
                Check(w.AuditWind?.flagEnd>Now && w.AuditWind.gateEnd>Now,"近战实伤立旗开门");
                Receive(w,f);Receive(w,f,true);
                Check(w.AuditWind.cuts==1 && w.AuditWind.shooters.Count==1 && w.AuditWard.lit && w.ShieldEnergy>140,"云罡优先抵挡、回盾，分别记录远近反击");
                BladeHit(w,f);
                At(Now+1);w.AuditRun();
                Check(w.AuditWind.cuts==0 && w.AuditWind.shooters.Count==0 && w.AuditWind.portal.pulled.Count>=2 &&
                    second.Position!=beforePull,"虚矛合击、牵引、藏锋释放");
                Check(second.stances.stunner.Stunned && f.stances.stunner.Stunned &&
                    w.ShieldEnergy>=140+w.ShieldMax*.139f,"牵引两名敌人，眩晕并回补护盾");
                Check(w.AuditWind.image!=null,"留影旗按当前天将装束生成战影");
                BladeHit(r,third,3);
                Check(r.AuditStars!=null && r.AuditStars.marks.Count>=2 && r.AuditStars.sweep,"三次主武器实伤触发星印");
                r.AuditRun();
                Check(r.AuditStars.remaining==2 && !r.AuditStars.sweep && r.AuditStars.snared.Count>0,"星线截击、首次单镜分射");
                Check(grid.AuditSplit(r.AuditStars.MirrorCenter(r.Pawn.DrawPos,Now)),"两束镜光共用一个镜心，分别出射");
                r.BeginChipRay(233,12,r.Pawn.DrawPos,second.DrawPos);r.EndChipRay();
                r.BranchRay(233,second.DrawPos,f.DrawPos);
                r.BeginChipRay(234,12,r.Pawn.DrawPos,f.DrawPos);r.EndChipRay();
                Check(r.AuditStars.rays.Count==2 && r.AuditStars.rays[1].points.Count==4,"记录实际折射，单轮只记录一束");
                r.AuditShield(190);Receive(r,f);
                Check(!r.AuditWard.lit && r.AuditWard.blocks==2 && r.ShieldEnergy==190,"先扣灯再判破盾，按实际偏射消耗判定");
                Receive(r,f);Receive(r,f);
                Check(r.AuditWard.blocks==0 && r.ShieldEnergy==190,"护灯再拦截两发");
                r.AuditShield(40);Receive(r,f);
                Check(r.ShieldEnergy==190 && r.AuditWard.bellLock>Now && a.AuditWard.bell>Now,"回天钟还原峰值");
                At(Now+29);
                for(int i=0;i<32;i++)map.flecks.FleckManagerTick();
                Move(w.Pawn,Cell(-6,-4));
                Move(a.Pawn,Cell(-8,-6));
                Move(f,Cell(-1,-8));
                Move(second,Cell(0,-6));
                Messages.Clear();
                foreach(var window in Find.WindowStack.Windows.Where(w=>w.GetType().Name=="EditWindow_Log").ToList())
                    Find.WindowStack.TryRemove(window,false);
                Find.ScreenshotModeHandler.Active=true;
                Find.Selector.ClearSelection();Find.CameraDriver.SetRootPosAndSize(Cell(-3,-7).ToVector3Shifted(),5);
                phase=5110;frame=0;return false;
            }
            if(phase==5110)
            {
                if(frame<14)return false;
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"jiuxiao.png"));
                phase=5111;frame=0;return false;
            }
            if(phase==5111)
            {
                if(frame<12)return false;
                var test=map.GetComponent<JiuxiaoField>();
                var front=test.units.First(u=>u.AuditWind!=null);
                var marks=test.units.First(u=>u.AuditStars!=null);
                var main=marks.AuditStars.main;
                Receive(front,main);
                marks.chipVolley++;
                BladeHit(marks,main);
                At(Now+1);
                marks.AuditRun();front.AuditRun();
                At(Now+5);
                phase=5113;frame=0;return false;
            }
            if(phase==5113)
            {
                if(frame<10)return false;
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"jiuxiao-pulse.png"));
                phase=5114;frame=0;return false;
            }
            if(phase==5114)
            {
                if(frame<10)return false;
                At(Now+60);
                var front=map.GetComponent<JiuxiaoField>().units.First(u=>u.AuditWind!=null);
                front.AuditRun();
                At(Now+9);
                frame=0;phase=5115;return false;
            }
            if(phase==5115)
            {
                if(frame<10)return false;
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"jiuxiao-sustain.png"));
                phase=5116;frame=0;return false;
            }
            if(phase==5116)
            {
                if(frame<10)return false;
                GameDataSaveLoader.SaveGame("PracticeJiuxiao");
                var group=map.GetComponent<JiuxiaoField>().units;
                var protectedUnit=group.First(u=>u.CanCommand);
                Move(protectedUnit.Pawn,Cell(-5,-8));
                Receive(protectedUnit,group.First(u=>u.AuditStars!=null).AuditStars.main);
                Check(group.First(u=>u.AuditWind!=null).AuditWind.blockAt==Now,"留影举盾响应友机受击");
                At(Now+13);phase=5118;frame=0;return false;
            }
            if(phase==5118)
            {
                if(frame<10)return false;
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"jiuxiao-cover.png"));
                phase=5119;frame=0;return false;
            }
            if(phase==5119)
            {
                if(frame<10)return false;
                if(Film)
                {
                    var group=map.GetComponent<JiuxiaoField>().units;
                    var unit=group.First(u=>u.AuditWind!=null);
                    At(unit.AuditWind.gateEnd+42);
                    unit.AuditRun();
                    group.First(u=>u.AuditStars!=null).AuditRun();
                    Check(unit.AuditWind.gateEnd==0 && unit.AuditWind.flagEnd>Now && unit.AuditWind.image!=null,
                        "关门后留影独立显示");
                    phase=5130;filmIndex=frame=0;return false;
                }
                Find.ScreenshotModeHandler.Active=false;
                Reload(5112,"PracticeJiuxiao");return false;
            }
            Bind();
            var field=map.GetComponent<JiuxiaoField>();
            if(phase==5120)
            {
                Check(field.units.Count==4 && field.units.Count(u=>u.CanCommand)==1 &&
                    field.units.Any(u=>u.AuditWind!=null) && field.units.Any(u=>u.AuditStars!=null),
                    "旧档保留四台神机、灵术演算芯片及旗门和星网状态");
                GameDataSaveLoader.SaveGame("AfterChipCleanup");
                var clean=File.ReadAllText(Path.Combine(Folder,"Saves","AfterChipCleanup.rws"));
                Check(!clean.Contains("YJZ_BeanSoldier") && !clean.Contains("YJZ_Ability_ReleaseCloudCommandSoldiers"),
                    "含四具符兵的旧档重存后无符兵、召唤技能及其引用");
                return true;
            }
            Note($"地图登记 {field.units.Count} 时间 {Now}");
            foreach(var u in field.units)
                Note($"已载入 {u.Pawn.Label} wind={u.AuditWind!=null} stars={u.AuditStars!=null} command={u.CanCommand} ward={u.AuditWard!=null} awake={u.Pawn.Awake()}\n{u.CompInspectStringExtra()}");
            var wind=field.units.First(u=>u.AuditWind!=null);
            var stars=field.units.First(u=>u.AuditStars!=null);
            var support=field.units.First(u=>u.Pawn.health.hediffSet.HasHediff(YJZDefOf.YJZ_Hediff_CloudCommandChip));
            field.MapComponentUpdate();
            Check(wind.AuditWind.image!=null,"暂停读档恢复战影");
            Check(stars.AuditStars.rays.Count==2 && wind.AuditWind.flagEnd>Now && support.AuditWard.bell>Now,"读档保留旗门、镜光与辅助冷却");
            Check(support.CanCommand && field.units.Count==4,"读档后辅助芯片正常在位");
            var foe=ChipFoe(7,-11);
            wind.AuditShield(wind.ShieldMax);
            Receive(wind,foe);
            Check(Mathf.Abs(wind.ShieldMax-wind.ShieldEnergy-25)<.01f,"云罡耗尽后开门期间远程偏射消耗 25");
            Receive(wind,foe,true);
            Check(Mathf.Abs(wind.ShieldMax-wind.ShieldEnergy-175)<.01f,"开门期间近战偏射消耗 150");
            var home=support.Pawn.Position;
            Move(support.Pawn,Cell(-4,-6));
            support.AuditShield(support.ShieldMax);
            Receive(support,foe);
            Check(support.ShieldEnergy==support.ShieldMax && support.AuditWard.lit &&
                wind.AuditWind.coverReady==Now+120,"战影替附近友机拦截，保留宫灯和护盾");
            Receive(support,foe);
            Check(support.ShieldEnergy==support.ShieldMax-50,"留影旗冷却期间不重复挡伤");
            Move(support.Pawn,home);
            var two=General("CloudCommandChip",-22,-12);
            var low=mech.GetComp<CompYunjianziShenji>();
            low.AuditShield(20);Receive(low,foe);Receive(low,foe,true);Receive(low,foe);
            Check(two.AuditWard.bell>Now && low.AuditWard.bellLock>Now,"第二台跨距离保护另一目标");
            two.CommandTick(Now,field);
            Check(low.AuditWard.guard && low.AuditWard.copy,"点将台自动分派双剑影");
            Receive(low,foe);
            Check(!low.AuditWard.guard && low.ShieldEnergy>0,"守剑挡伤");
            BladeHit(low,foe);
            Check(!low.AuditWard.copy && low.AuditWard.pending==foe,"攻剑记录下一次普攻");
            low.AuditRun();
            Check(low.AuditWard.pending==null,"投影只追加一次攻击");
            At(Now+180);stars.AuditRun();
            Check(stars.AuditStars.echo==0 && stars.AuditStars.rays.Count==0,"返照逆扫后清空光路");
            At(Now+80);wind.AuditRun();support.CommandTick(Now,field);
            Check(wind.AuditWind.shooters.Count==0 && field.units.Count(u=>u.AuditWard.lit)>=3,"云罡到期化刃，辅助补灯");
            At(Now+110);wind.AuditRun();stars.AuditRun();
            Check(wind.AuditWind.gateEnd==0 && stars.AuditStars==null,"天门合击与星网收束后结束");
            wind.AuditShield(wind.ShieldMax);
            if(wind.AuditWard.guard && wind.AuditWard.shadowEnd>Now)
            {
                Receive(wind,foe);
                Check(!wind.AuditWard.guard && wind.ShieldEnergy==wind.ShieldMax,"多敌锁定触发的守剑先于常态偏射消耗");
            }
            Receive(wind,foe);
            Check(Mathf.Abs(wind.ShieldMax-wind.ShieldEnergy-37.5f)<.01f,"关门后远程偏射消耗 37.5");
            var emp=new DamageInfo(DamageDefOf.EMP,25f,0,-1,foe);
            support.PostPreApplyDamage(ref emp,out _);
            Check(support.ShieldEnergy==support.ShieldMax && support.ShieldBrokenTicksRemaining==0 &&
                support.AuditWard.lit,"原有破盾震退与满盾重建保留，电磁脉冲不耗灯");
            var peak=new CommandWard();
            peak.Record(Now,600);peak.Record(Now+60,500);
            Check(peak.Record(Now+181,150)==500 && peak.Record(Now+241,90)==150,"回溯窗口淘汰超过三秒的峰值");
            if(Film && foe.Spawned)foe.Destroy();
            var probe=General("Starseer",10,-12);
            var target=ChipFoe(17,-12);
            var outer=ChipFoe(20,-11);var upper=ChipFoe(19,-9);
            if(Film)
            {
                foreach(var dummy in new[]{target,outer,upper})dummy.stances.stunner.StunFor(420,pawn,false,false);
                if(probe.Pawn.drafter!=null)
                {
                    probe.Pawn.drafter.Drafted=true;
                    probe.Pawn.drafter.FireAtWill=false;
                }
            }
            var verb=probe.Pawn.equipment.PrimaryEq.PrimaryVerb;
            Check(verb.TryStartCastOn(target),"九霄神光仪实机开火");
            if(Film)
            {
                filmedUnit=probe;
                Find.ScreenshotModeHandler.Active=true;
                Find.Selector.ClearSelection();
                Find.CameraDriver.SetRootPosAndSize(Cell(15,-11).ToVector3Shifted(),5);
                phase=5132;frame=filmIndex=segments=echoAt=0;return false;
            }
            int path=0;
            for(int i=0;i<55;i++)
            {
                Find.TickManager.DoSingleTick();
                var current=probe.AuditStars;
                if(current!=null && current.rays.Count>0)path=Math.Max(path,current.rays[0].points.Count);
            }
            Note($"实际齐射序号 {probe.chipVolley}，实测主束与折射段数 {path/2}");
            Check(probe.chipVolley==1 && path>=4,"八发一轮，自然叠印并记录主束与折射");
            return LoadOldChipSave();
        }
        static bool LoadOldChipSave()
        {
            if(File.Exists(Path.Combine(Folder,"Saves","BeforeChipCleanup.rws")))
            {
                Reload(5120,"BeforeChipCleanup");
                return false;
            }
            return true;
        }
    }
}
