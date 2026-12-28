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
        internal int AuditBurst=>cloudCommandBurstReadyTick;
        internal void AuditDisrupt()=>Disrupt(Field,GenTicks.TicksGame);
        internal void AuditRun()=>TickRelics(GenTicks.TicksGame);
        internal void AuditReady(int ticks)=>Battery.remaining=ticks;
    }
    internal static partial class PracticeRuntime
    {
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
        static void PrepareChips()
        {
            Setup();
            WardRealm(4);
            c.AddCultivation(c.Missing,false);
            Perk(YunjianziSkills.ShenjiSummon);
            Perk(YunjianziSkills.ShenjiShield);
            Perk(YunjianziSkills.ShenjiGatling);
            Perk(YunjianziSkills.ShenjiGauss);
            Perk(YunjianziSkills.ShenjiRicochetLaser);
        }

        static void ChipAim(Pawn attacker,Pawn target) =>
            attacker.stances.SetStance(new Stance_Warmup(240,target,attacker.equipment.PrimaryEq.PrimaryVerb));

        static void CheckWind(CompYunjianziShenji w)
        {
            var unit=w.Pawn;
            int start=Now;
            var main=ChipFoe(-5,-10);
            var near=ChipFoe(-6,-8);
            var outside=ChipFoe(-6,-7);
            var far=ChipFoe(-6,-6);
            var initial=near.Position;
            var cool=new Stance_Cooldown(45,main,unit.equipment.PrimaryEq.PrimaryVerb);
            unit.stances.SetStance(cool);
            ChipAim(main,unit);
            ChipAim(near,unit);
            w.AuditShield(w.ShieldMax*.45f);
            Check(unit.GetComp<CompYunjianziShenji>().CompGetGizmosExtra().OfType<Command_Target>()
                .Any(g=>g.defaultLabel=="踏云冲阵" && !g.Disabled),"手动冲阵指令");
            Check(!w.TryCharge(Cell(-14,-10)) && !w.TryCharge(Cell(-4,-10)),"拒绝不足四格或超过十二格");
            var wall=Place<Building>("Wall",-12,-10,ThingDefOf.Steel);
            Check(!w.TryCharge(main.Position,main),"不穿墙");
            wall.Destroy();
            map.fogGrid.Refog(CellRect.CenteredOn(Cell(-12,-10),0));
            Check(!w.TryCharge(main.Position,main),"拒绝雾中路径");
            map.fogGrid.ClearAllFog();
            Check(!w.TryCharge(main.Position) && w.TryCharge(main.Position,main),"拒绝占位，十二格主目标可冲阵");
            for(int i=0;i<15 && w.AuditWind.Moving;i++){At(Now+1);w.AuditRun();}
            Check(unit.Position==Cell(-6,-10) && w.AuditWind.ready==start+720 && !w.TryCharge(Cell(-10,-10)),"安全落点与十二秒冷却");
            Check(unit.stances.curStance==cool && cool.ticksLeft==45,"冲阵不覆盖近战收招");
            Check(main.stances.stunner.StunTicksLeft==90 && near.stances.stunner.StunTicksLeft==48 &&
                outside.stances.stunner.StunTicksLeft==0 && near.Position==initial &&
                main.stances.curStance is not Stance_Warmup && near.stances.curStance is not Stance_Warmup,
                "震荡主次时长、断预热、无牵引");
            Check(Math.Abs(w.ShieldEnergy/w.ShieldMax-.57f)<.001f,"冲阵恢复12%盾");
            var weight=YJZDefOf.YJZ_Hediff_JiuxiaoGateWeight;
            Check(outside.health.hediffSet.HasHediff(weight) && !far.health.hediffSet.HasHediff(weight) &&
                w.AuditWind.gateEnd==Now+300,"天门半径三格、持续五秒");
            Check(Math.Abs(outside.GetStatValue(StatDefOf.MeleeCooldownFactor)/far.GetStatValue(StatDefOf.MeleeCooldownFactor)-1.2f)<.001f &&
                Math.Abs(outside.GetStatValue(StatDefOf.MoveSpeed)/far.GetStatValue(StatDefOf.MoveSpeed)-.7f)<.001f,"天门实际近战冷却与移速");
            float before=w.ShieldEnergy;
            Receive(w,main);
            Receive(w,main,true);
            Check(Math.Abs(before-w.ShieldEnergy-262.5f)<.01f,"门内本机远近减耗25%");
            Move(unit,Cell(-10,-10));
            before=w.ShieldEnergy;
            Receive(w,main);
            Check(Math.Abs(before-w.ShieldEnergy-50)<.01,"离开门域后无减耗");
            Move(unit,Cell(-6,-10));
            At(Now+60);
            BladeHit(w,main,3);
            Check(w.AuditWind.gateEnd==Now+300 && w.AuditWind.hits==0 && near.Position==initial &&
                outside.stances.stunner.StunTicksLeft==0,"冷却中三击开单门，无二次眩晕或拉回");
            var emp=new DamageInfo(DamageDefOf.EMP,20,0,-1,main);
            w.PostPreApplyDamage(ref emp,out var blocked);
            Check(!blocked && w.ShieldEnergy==0,"天门不能阻止EMP");
            w.AuditShield(w.ShieldMax);
        }

        static void CheckStars(CompYunjianziShenji r)
        {
            var foe=ChipFoe(16,-11);
            var other=ChipFoe(19,-13);
            var third=ChipFoe(20,-12);
            var seal=YJZDefOf.YJZ_Hediff_JiuxiaoStarSeal;
            var wall=Place<Building>("Sandbags",15,-11,ThingDefOf.Cloth);
            Check(CoverUtility.CalculateOverallBlockChance(foe,r.Pawn.Position,map)>0,"原版沙袋提供掩护");
            BladeHit(r,foe,2);
            BladeHit(r,other);
            Check(r.AuditStars.hits==1 && r.AuditStars.remaining==408 &&
                !foe.health.hediffSet.HasHediff(seal),"换目标清连击，每次命中减24刻");
            BladeHit(r,foe,3);
            Check(foe.health.hediffSet.HasHediff(seal) && r.AuditStars.remaining==336 &&
                r.AuditStars.nextSeal==Now+240 && CoverUtility.CalculateOverallBlockChance(foe,r.Pawn.Position,map)==0,
                "连击挂印，六秒标记，掩护失效");
            var shot=new DamageInfo(DamageDefOf.Bullet,20f,1,-1,r.Pawn);
            var cut=new DamageInfo(DamageDefOf.Cut,20f,1,-1,r.Pawn);
            foe.PreApplyDamage(ref shot,out _);
            foe.PreApplyDamage(ref cut,out _);
            Check(Math.Abs(shot.Amount-25)<.01f && Math.Abs(cut.Amount-20)<.01f,"仅远程增伤25%");
            int start=Now;
            At(start+239);
            r.Mark(other,Now);
            Check(!other.health.hediffSet.HasHediff(seal),"挂印保护239刻");
            At(start+240);
            r.Mark(other,Now);
            Check(other.health.hediffSet.HasHediff(seal),"挂印第240刻开放");
            foe.Kill(null);
            Check(r.AuditStars.nextReturn==Now+360 && r.AuditStars.remaining==218,"死亡返还剩余35%并进入六秒保护");
            other.Kill(null);
            Check(r.AuditStars.remaining==218,"同刻第二名死亡不返冷");
            wall.Destroy();
            At(start+480);
            r.Mark(third,Now);
            Check(r.AuditStars.marks.Count==1 && r.AuditStars.nextSeal==Now+240,"双冷却分离");
            r.contactUntil=Now+1200;
            r.AuditRun();
            Check(r.AuditStars.remaining==217,"独立充能");
        }

        static int oldWarmId, oldWarmUntil, oldRefund, oldReady;
        static void CheckSupport(CompYunjianziShenji a, CompYunjianziShenji w, CompYunjianziShenji r)
        {
            var field=map.GetComponent<JiuxiaoField>();
            var disrupt=YJZDefOf.YJZ_Hediff_CloudDisrupt;
            var warm=ChipFoe(15,10);
            var rush=ChipFoe(-10,10);
            var idle=ChipFoe(-8,12);
            var near=General("Starseer",-12,10);
            float aim=warm.GetStatValue(StatDefOf.ShootingAccuracyPawn);
            float hit=warm.GetStatValue(StatDefOf.MeleeHitChance);
            float speed=warm.GetStatValue(StatDefOf.MoveSpeed);
            ChipAim(warm,w.Pawn);
            a.contactUntil=Now+1800;
            a.CommandTick(Now,field);
            Check(field.units.All(u=>u.AuditWard?.lit==true),"开战全图同契含本机点灯");
            w.AuditShield(51);
            Receive(w,warm);
            Check(w.ShieldEnergy==1 && w.AuditWard.lit,"不提前耗灯");
            a.Pawn.stances.stunner.StunFor(60,warm,false,false);
            Receive(w,warm);
            Check(Math.Abs(w.ShieldEnergy-w.ShieldMax*.4f)<.01 && !w.AuditWard.lit &&
                w.AuditWard.barrierEnd==Now+120,"施援者受控仍可亮灯，回盾40%");
            float energy=w.ShieldEnergy;
            for(int i=0;i<3;i++)Receive(w,warm);
            Check(w.ShieldEnergy==energy,"两秒内连续拦截直射弹");
            Receive(w,warm,true);
            Check(w.ShieldEnergy==energy-300,"钟影不拦近战");
            a.Pawn.stances.stunner.StopStun();
            r.AuditShield(1);
            Receive(r,warm);
            w.AuditShield(60);
            At(Now+120);
            Receive(w,warm);
            Check(w.ShieldEnergy==10,"第120刻拦截结束");
            var emp=new DamageInfo(DamageDefOf.EMP,20,0,-1,warm);
            a.PostPreApplyDamage(ref emp,out bool absorbed);
            Check(!absorbed && a.ShieldEnergy==0 && a.AuditWard.lit && a.AuditBurst<=Now,"EMP不耗灯、不触发重建");
            a.AuditShield(1);
            var push=ChipFoe(-20,15);
            var unchanged=ChipFoe(-26,10);
            var initial=unchanged.Position;
            Receive(a,warm);
            Check(a.ShieldEnergy==a.ShieldMax && a.AuditBurst==Now+60000 && !a.AuditWard.lit &&
                push.Position==Cell(-20,19) && unchanged.Position==initial,"施援者重建与五格边界");
            push.Destroy();
            a.CommandTick(Now,field); // Keep the encounter alive across the simulated tick jump.
            At(Now+239);
            a.CommandTick(Now,field);
            Check(!w.AuditWard.lit && !r.AuditWard.lit && warm.stances.curStance is Stance_Warmup,"六秒前不补灯不打断");
            At(Now+1);
            var stance=a.Pawn.stances.curStance;
            a.CommandTick(Now,field);
            Check(w.AuditWard.lit && !r.AuditWard.lit,"只补最低护盾比例一盏");
            Check(a.Pawn.stances.curStance==stance && warm.stances.curStance is not Stance_Warmup &&
                warm.health.hediffSet.HasHediff(disrupt) && rush.health.hediffSet.HasHediff(disrupt) &&
                !idle.health.hediffSet.HasHediff(disrupt) && rush.Position==Cell(-8,10),
                "打断重火力、后排拆火两格、每轮至多两名");
            Check(Math.Abs(warm.GetStatValue(StatDefOf.ShootingAccuracyPawn)/aim-.6f)<.001 &&
                Math.Abs(warm.GetStatValue(StatDefOf.MeleeHitChance)/hit-.75f)<.001 &&
                Math.Abs(warm.GetStatValue(StatDefOf.MoveSpeed)/speed-.75f)<.001 &&
                warm.health.hediffSet.GetFirstHediffOfDef(disrupt).TryGetComp<HediffComp_Disappears>().ticksToDisappear==240,
                "心神失准四秒，实际射击、近战和移速倍率");
            ChipAim(warm,r.Pawn);
            a.AuditDisrupt();
            Check(warm.stances.curStance is Stance_Warmup,"同一敌人重复打断拦截");
            oldWarmId=warm.thingIDNumber;
            oldWarmUntil=Now+600;
            oldRefund=r.AuditStars.nextReturn;
            oldReady=a.AuditBurst;
        }

        static bool JiuxiaoAudit()
        {
            if (GenCommandLine.CommandLineArgPassed("YJZChipStress")) return StressTest();
            if (phase==0)
            {
                PrepareChips();
                var w=General("Windstep",-17,-10);
                var r=General("Starseer",10,-11);
                var a=General("CloudCommandChip",-20,10);
                Check(DefDatabase<AbilityDef>.GetNamedSilentFail("YJZ_Ability_ReleaseCloudCommandSoldiers")==null &&
                    DefDatabase<ThingDef>.GetNamedSilentFail("YJZ_BeanSoldierRace_CloudCommand")==null &&
                    DefDatabase<PawnKindDef>.GetNamedSilentFail("YJZ_BeanSoldier_CloudCommand")==null,"无撒豆成兵及符兵单位");
                var fixture=new System.Xml.XmlDocument();
                fixture.LoadXml("<things><thing><yjz_shadowOwner>Thing_YJZ_BeanSoldierRace_CloudCommand42</yjz_shadowOwner></thing>"+
                    "<thing><yjz_shadowOwner>Thing_Milira_Race123</yjz_shadowOwner></thing></things>");
                RetiredSoldiers.Clean(fixture.DocumentElement);
                Check(fixture.DocumentElement.ChildNodes.Count==1 && fixture.DocumentElement.InnerText=="Thing_Milira_Race123",
                    "混合存档只移除旧符兵所持剑影");
                CheckWind(w);
                CheckStars(r);
                CheckSupport(a,w,r);
                Check(w.TryCharge(Cell(-14,-10)),"手动指定空地");
                var victim=ChipFoe(22,-17);
                r.Mark(victim,Now);
                victim.Kill(null);
                oldRefund=r.AuditStars.nextReturn;
                Check(oldRefund==Now+360 && r.AuditStars.remaining==141,"保护到期可再次返还");
                GameDataSaveLoader.SaveGame("PracticeJiuxiao");
                Reload(5112,"PracticeJiuxiao");
                return false;
            }

            Bind();
            var field=map.GetComponent<JiuxiaoField>();
            if (phase==5112)
            {
                var w=field.units.Single(u=>u.AuditWind!=null);
                var r=field.units.Single(u=>u.AuditStars!=null);
                var a=field.units.Single(u=>u.HasCommander);
                var warm=map.mapPawns.AllPawnsSpawned.Single(p=>p.thingIDNumber==oldWarmId);
                Note($"读档 tick={Now} 冲阵={w.AuditWind.destination},余{w.AuditWind.ready-Now} 宫灯={w.AuditWard?.lit} 重建={a.AuditBurst}/{oldReady} 扰阵={a.AuditWard?.dispatch}/{oldWarmUntil-240} 充能={r.AuditStars.remaining}");
                Check(w.AuditWind.Moving && w.AuditWind.ready==Now+720 && w.AuditWard.lit &&
                    a.AuditBurst==oldReady && a.AuditWard.dispatch==oldWarmUntil-240,"冲阵途中、宫灯及一天冷却存读");
                Check(r.AuditStars.nextReturn==oldRefund && r.AuditStars.nextSeal==oldRefund-120 &&
                    r.AuditStars.remaining==141,"挂印、返冷及蓄能存读");
                for(int i=0;i<12 && w.AuditWind.Moving;i++){At(Now+1);w.AuditRun();}
                Check(w.Pawn.Position==Cell(-14,-10) && w.AuditWind.gateEnd==Now+300,"读档冲阵正常落地开门");
                var another=General("CloudCommandChip",6,12);
                ChipAim(warm,w.Pawn);
                At(oldWarmUntil-1);
                another.AuditDisrupt();
                Check(field.Protected(warm,Now) && warm.stances.curStance is Stance_Warmup,"跨机读档第599刻保护");
                At(oldWarmUntil);
                another.AuditDisrupt();
                Check(warm.stances.curStance is not Stance_Warmup && field.Protected(warm,Now),"第600刻允许再次打断");
                a.AuditShield(1);
                Receive(a,warm);
                Check(Math.Abs(a.ShieldEnergy-a.ShieldMax*.4f)<.01f && a.AuditBurst==oldReady,
                    "新遭遇的宫灯恢复四成，一天内不重复回满");
                Receive(a,warm,true);
                Check(a.ShieldEnergy==0 && a.AuditBurst==oldReady,"无灯且重建未就绪时照常破盾");
                GameDataSaveLoader.SaveGame("AfterCharge");
                Reload(5113,"AfterCharge");
                return false;
            }
            if (phase==5113)
            {
                Check(field.units.Count(u=>u.HasCommander)==2,"重复读档不复制神机");
                if(File.Exists(Path.Combine(Folder,"Saves","BeforeRework.rws")))
                {
                    Reload(5114,"BeforeRework");
                    return false;
                }
                Note("SKIP BeforeRework.rws");
            }
            if (phase==5114 || phase==5115)
            {
                var name=phase==5114?"BeforeRework":"BeforeChipCleanup";
                var xml=new System.Xml.XmlDocument();
                xml.Load(Path.Combine(Folder,"Saves",name+".rws"));
                foreach(var suffix in new[]{"Windstep","Starseer","CloudCommandChip"})
                {
                    var fitting=(MilianComponentDef)Def("YJZ_MilianFitting_"+suffix);
                    // Both fixtures retain five dead dummies in worldPawns.
                    // Match each live map pawn by ID, not the total implant count.
                    var prior=xml.SelectNodes("//maps/li/things/thing[healthTracker/hediffSet/hediffs/li/componentDef='"+
                        fitting.defName+"']/id").Cast<System.Xml.XmlNode>().Select(n=>n.InnerText).OrderBy(x=>x).ToArray();
                    var kept=field.units.Where(u=>u.Pawn.TryGetComp<CompModification>()?.componentSlotInstalled
                        .TryGetValue(ComponentSlot.Head,out var chip)==true && chip==fitting &&
                        u.Pawn.health.hediffSet.HasHediff(fitting.milianComponent.installHediff))
                        .Select(u=>u.Pawn.ThingID).OrderBy(x=>x).ToArray();
                    Check(prior.Length>0 && prior.SequenceEqual(kept),name+" 旧档原机体、头槽和植入物 "+suffix+" "+string.Join(",",kept));
                }
                Check(field.units.Any(u=>u.HasCommander),"旧档灵术演算可用");
                GameDataSaveLoader.SaveGame("After"+name);
                var clean=File.ReadAllText(Path.Combine(Folder,"Saves","After"+name+".rws"));
                Check(!clean.Contains("YJZ_BeanSoldier") && !clean.Contains("YJZ_Ability_ReleaseCloudCommandSoldiers") &&
                    !clean.Contains("yjzWindFormation") && !clean.Contains("yjzStarFormation"),"旧档重存无符兵、留影旗及星网");
                if(phase==5115)return true;
            }
            if(File.Exists(Path.Combine(Folder,"Saves","BeforeChipCleanup.rws")))
            {
                Reload(5115,"BeforeChipCleanup");
                return false;
            }
            Note("SKIP BeforeChipCleanup.rws");
            return true;
        }
    }
}
