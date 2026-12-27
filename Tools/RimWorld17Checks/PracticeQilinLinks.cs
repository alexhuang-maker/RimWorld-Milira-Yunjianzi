using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        // Disposable -YJZPracticeAudit -YJZQilinLinks map only.
        static bool LinkCombatRoll(ref float __result) { __result=1f; return false; }
        static int bulletRolls;
        static float bulletChance;
        static bool ForceBulletRoll(ref float __result)
        {
            bulletRolls++;
            __result=bulletChance;
            return false;
        }

        static void VerifyQilinLinksLoad()
        {
            Bind();
            var q=CompYunjianziSkyWyvern.ForMaster(pawn);
            Check(q!=null && q.Exhaling && ((List<Pawn>)AccessTools.Field(q.GetType(),"marks").GetValue(q))
                .Single()?.Spawned==true,"reload: active breath with one live target");
            Check((int)AccessTools.Field(q.GetType(),"blades").GetValue(q)==2,"reload: remaining projectile guards");
            Check(c.WornRobe.Active.Pulse(Stitch.ParryCircle)?.ready>Now &&
                c.WornRobe.Active.picks.Contains(AffixCard(Stitch.ParryCircle)),"reload: dodge pick and cooldown");
            Check(map.mapPawns.AllPawnsSpawned.Any(p=>p.GetComp<CompThunderBeast>()?.poolExtra==true),
                "reload: bonus beast still outside the ordinary limit");
        }

        static void QilinLinksAudit()
        {
            var failed=new List<string>();
            void Check(bool ok,string label)
            {
                if(!ok)failed.Add(label);
                Note((ok?"PASS ":"CHECK ")+label);
            }
            // Keep ambient pawns and combat-log participants in the save.
            foreach(var p in map.mapPawns.AllPawnsSpawned.Where(map.GetComponent<JadeCourtyards>().Intruder).ToList())
                if(p.Position.InHorDistOf(map.Center,28))Move(p,Cell(-33,-1));
            WardRealm(4);
            c.AddCultivation(c.Missing,false);
            Perk(YunjianziSkills.SummonZhuxie);
            Perk(YunjianziSkills.SwordWard);
            Perk(YunjianziSkills.ShenjiSummon);
            Perk(YunjianziSkills.ShenjiShield);
            pawn.equipment.DestroyAllEquipment();
            pawn.equipment.AddEquipment(ShareGear("YJZ_Weapon_Zhuxie"));
            var robe=c.WornRobe;
            void Style(int i)=>AccessTools.Field(typeof(CompCloudWardrobe),"cut").SetValue(robe,i);
            var mount=PawnGenerator.GeneratePawn(YJZDefOf.YJZ_SkyWyvern_Golden,Faction.OfPlayer);
            GenSpawn.Spawn(mount,Cell(-1,0),map);
            var q=mount.GetComp<CompYunjianziSkyWyvern>();
            Check(q.BindTo(pawn) && CompYunjianziSkyWyvern.ForMaster(pawn)==q,"bound pair on one map");
            void Call(string name,params object[] args)=>AccessTools.Method(q.GetType(),name).Invoke(q,args);
            T Read<T>(string name)=>(T)AccessTools.Field(q.GetType(),name).GetValue(q);
            void Write(string name,object value)=>AccessTools.Field(q.GetType(),name).SetValue(q,value);
            void Tick(){do{At(Now+1);}while(!mount.IsHashIntervalTick(5));Call("TickLinks");}
            bool Has(Pawn p,HediffDef d)=>p.health.hediffSet.HasHediff(d);
            void Wear(string id)
            {
                var def=ThingDef.Named(id);
                if(def.GetModExtension<YunjianziDaoArtifactExtension>() is {} dao)
                {
                    foreach(var item in pawn.apparel.WornApparel.Where(a=>a.def.GetModExtension<YunjianziDaoArtifactExtension>()!=null).ToArray())
                        pawn.apparel.Remove(item);
                    ChooseWards(dao.daoPath);
                    var learned=(List<string>)AccessTools.Field(c.GetType(),"learnedSkills").GetValue(c);
                    string skill=YunjianziSkills.Get(dao.Art).Prerequisites[0];
                    if(!learned.Contains(skill))learned.Add(skill);
                }
                pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(def),true);
                if(!c.LinkItem(id))throw new Exception("wear "+id+" "+YunjianziDaoArtifacts.WearBlock(pawn,def));
            }
            void Hit(float amount)=>pawn.TakeDamage(new DamageInfo(DamageDefOf.Cut,amount,1));
            Projectile Shot(Pawn enemy,Pawn victim)
            {
                var bullet=(Projectile)GenSpawn.Spawn(ThingDef.Named("Bullet_Autopistol"),enemy.Position,map);
                bullet.Launch(enemy,victim,victim,ProjectileHitFlags.IntendedTarget,true);
                return bullet;
            }
            Style(1);
            Call("BeginLinkRush",Now);
            var enemy=WardAttacker(4,0);
            // A severed part can replace the entire injury on a freshly generated target.
            bool injured(Pawn p)=>p.Dead || p.health.hediffSet.hediffs.Any(h=>
                h is Hediff_Injury wound && wound.Severity>0 || h is Hediff_MissingPart missing && missing.IsFresh);
            Wear("YJZ_Apparel_WishNecklace");
            float start=q.WardFraction;
            float natural=YJZBulletDodge.Chance(pawn);
            Check(natural>0 && natural==pawn.GetStatValue(StatDefOf.MeleeDodgeChance),"bullet chance uses displayed stat "+natural);
            var testDodge=new Harmony("local.yjz.practice.dodge");
            var rollBullet=AccessTools.Method(typeof(YJZBulletDodge),nameof(YJZBulletDodge.Chance));
            testDodge.Patch(rollBullet,prefix:new HarmonyMethod(typeof(PracticeRuntime),nameof(ForceBulletRoll)));
            var impact=AccessTools.Method(typeof(Bullet),"Impact");
            void Impact(Projectile b,Thing hit,bool blocked=false) => impact.Invoke(b,new object[]{hit,blocked});
            var tick=AccessTools.Method(typeof(Projectile),"Tick");
            var flight=AccessTools.Method(typeof(Projectile),"TickInterval");
            void Fly(Projectile b)
            {
                for(int i=0;b.Spawned && i<80;i++)
                {
                    tick.Invoke(b,null);
                    if(b.Spawned)flight.Invoke(b,new object[]{1});
                }
            }
            bulletRolls=0;bulletChance=1;
            var firstShot=Shot(enemy,pawn);
            Fly(firstShot);
            Check(firstShot.Destroyed && bulletRolls==1 && q.WardFraction==start &&
                CompYunjianziCultivation.Stacks(pawn)==0,"dodge precedes qilin drain, no false praise");
            Write("shield",0f);
            c.Shield=500;
            bulletRolls=0;
            Fly(Shot(enemy,pawn));
            Check(c.Shield==500 && bulletRolls==1,"unintercepted flying bullet: dodge before sword ward exactly once");
            bulletChance=0; bulletRolls=0;
            Fly(Shot(enemy,pawn));
            Check(c.Shield<500 && c.Shield>0 && bulletRolls==1,"failed dodge: normal sword ward cost, one roll across flight");
            bulletChance=1; bulletRolls=0;
            Impact(Shot(enemy,pawn),null);
            Impact(Shot(enemy,pawn),null,true);
            Impact(Shot(mech,pawn),pawn);
            Impact(Shot(enemy,mech),mech);
            Check(bulletRolls==0,"miss, existing block, friendly shot and non-owner excluded");
            var miss=(Projectile)GenSpawn.Spawn(ThingDef.Named("Bullet_Autopistol"),enemy.Position,map);
            miss.Launch(enemy,Cell(0,-4),pawn,ProjectileHitFlags.NonTargetWorld,true);
            Check(!YJZBulletDodge.BeforeInterception(miss) && bulletRolls==0,"intended pawn without a hit trajectory excluded");
            miss.Destroy();
            LinkEffects.Grant(pawn,LinkDefs.YJZ_LinkGuard);
            HolyLight.SetTimed(pawn,LinkDefs.YJZ_LinkPouch,150,600);
            Fly(Shot(enemy,pawn));
            Check(Has(pawn,LinkDefs.YJZ_LinkGuard) && pawn.health.hediffSet.GetFirstHediffOfDef(LinkDefs.YJZ_LinkPouch).Severity==150,
                "dodge preserves one-hit guard and temporary shield");
            foreach(var def in new[]{LinkDefs.YJZ_LinkGuard,LinkDefs.YJZ_LinkPouch})
                if(pawn.health.hediffSet.GetFirstHediffOfDef(def) is {} guard)pawn.health.RemoveHediff(guard);
            Write("shield",8000f);
            bulletChance=0;bulletRolls=0;
            Check(q.TryInterceptProjectile(Shot(enemy,pawn)) && q.WardFraction<start ,"ordinary interception still costs shield");
            Check(bulletRolls==1,"failed dodge: single roll before qilin intercept");
            q.TryInterceptProjectile(Shot(enemy,pawn));
            Check(CompYunjianziCultivation.Stacks(pawn)==1,"84 one praise per volley");
            Wear("YJZ_Apparel_WindBell");
            var sniper=WardAttacker(3,3);
            var verb=sniper.meleeVerbs.TryGetMeleeVerb(pawn);
            sniper.stances.SetStance(new Stance_Warmup(80,pawn,verb));
            Call("LinkedRoar");
            Check(Has(sniper,WindDefs.YJZ_WindBind),"85 wind bind preserved");
            foreach(var e in new[]{enemy,sniper})if(e.Spawned)Move(e,Cell(21,21));
            var flagTarget=WardAttacker(-4,-2);
            At(Now+361);Tick();
            Check(injured(flagTarget),"75 flag extra strike");
            var h=new Harmony("local.yjz.qilin.links");
            var home=AccessTools.PropertyGetter(typeof(Map),"IsPlayerHome");
            h.Patch(home,prefix:new HarmonyMethod(typeof(PracticeRuntime),nameof(QilinFieldMap)));
            try
            {
                Tick();
                c.Shield=c.ShieldMax*.31f; Hit(c.ShieldMax*.03f);
                float low=c.Shield;Hit(150);
                Check(low==c.Shield && !Read<bool>("pouch") && !Has(pawn,LinkDefs.YJZ_LinkPouch),"76 150 additional ward absorbed");
            }
            finally {h.Unpatch(home,HarmonyPatchType.Prefix,h.Id);}
            Tick();Check(!Read<bool>("away"),"76 home reset");
            Style(4);Call("BeginLinkRush",Now);
            Check(Has(pawn,LinkDefs.YJZ_LinkHoof),"77 hoof for low shield ally");
            var push=WardAttacker(2,0);
            c.Shield=1;Hit(1);
            Check(Read<bool>("pairedUsed") && push.Position!=Cell(2,0),"78 twin pulse");
            Style(7);Tick();Move(pawn,Cell(-12,0));Tick();
            Check(Has(pawn,LinkDefs.YJZ_LinkSeal),"79 exit grants seal");
            c.Shield=c.ShieldMax*.31f;Hit(c.ShieldMax*.03f);
            float prev=c.Shield;Hit(50);
            Check(c.Shield==prev && !Has(pawn,LinkDefs.YJZ_LinkGuard) && !Has(pawn,LinkDefs.YJZ_LinkSeal),"79 seal blocks next hit");
            Move(pawn,Cell(0,0));
            var spring=SetNode(WardPoolId,4,-4);
            var gland=mount.GetComp<CompQilinSaliva>();
            for(int i=0;i<30 && !spring.qilinDew;i++){gland.RestoreFullness(1);gland.Gathered(pawn);}
            Check(spring.qilinDew && SpringLink.At(pawn).pool==spring,"80 harvested saliva + dew");
            c.Shield=1;Hit(1);
            Check(!spring.qilinDew && Has(pawn,LinkDefs.YJZ_LinkDew),"80 stored dew spent on shield break");
            var flank=WardAttacker(-2,0);
            Call("LinkedClaw",flank,true,IntVec3.Invalid);
            Check(injured(flank) && Has(flank,WindDefs.YJZ_WindBind),"81 cut and retreat bind");
            Wear("YJZ_Apparel_FireGourd");
            var fireTarget=WardAttacker(-7,-1);
            int bolts=map.listerThings.AllThings.OfType<SuimingBolt>().Count();
            Call("LinkedClaw",null,false,Cell(-6,-1));
            Check(map.listerThings.AllThings.OfType<SuimingBolt>().Count()>bolts,"86 extra fire bolts");
            Wear("YJZ_Apparel_WaterJade");
            mount.Rotation=Rot4.North;
            var wave=WardAttacker(-1,3);
            Check(q.RideWave(new WaterTrack{owner=pawn,cell=mount.Position,start=Now},Now) && wave.Position.z>Cell(-1,3).z,"83 forward wave pushes");
            Wear("YJZ_Apparel_JiuxiaoXianxu");
            var poolEnemy=WardAttacker(-11,1);
            Check(q.TryCastBreath(Cell(-11,0)),"original breath");
            q.MarkShadow(wave);q.MarkShadow(wave);
            Check(Read<List<Pawn>>("marks").Count==1,"82 one mark per target");
            At(Now+240);Tick();
            Check(Read<List<Pawn>>("marks").Count==0 && map.mapPawns.AllPawnsSpawned.Any(p=>p.GetComp<CompThunderBeast>()?.poolExtra==true),
                "82 marks resolved + 87 bonus pool beast");
            Wear("YJZ_Apparel_CloudSwordArray");
            Write("shield",1f);
            q.TryInterceptProjectile(Shot(fireTarget,pawn));
            int shadows=c.ShadowCount;
            Check(Read<int>("blades")==3 && q.WardFraction==0,"88 three independent blades");
            bulletChance=1;bulletRolls=0;
            Check(CompYunjianziSkyWyvern.TryInterceptOnMap(Shot(WardAttacker(-2,-1),pawn)) &&
                Read<int>("blades")==3 && bulletRolls==1,"successful dodge preserves all orbit blades");
            bulletChance=0;
            for(int i=0;i<3;i++)Check(CompYunjianziSkyWyvern.TryInterceptOnMap(Shot(WardAttacker(-2,-1),pawn)),"88 intercept "+i);
            Check(Read<int>("blades")==0 && c.ShadowCount==shadows,"88 regular sword count unchanged");
            Check(Insight.All.Count(i=>i.at==Omen.Dodge)==8 && CompCloudWardrobe.Titles.Distinct().Count()==RobePath.TraitCount,"eight indexed dodge entries");
            var force=new HarmonyMethod(typeof(PracticeRuntime),nameof(LinkCombatRoll));
            var rolls=new[]{"GetNonMissChance","GetDodgeChance"}.Select(s=>AccessTools.Method(typeof(Verb_MeleeAttack),s)).ToList();
            foreach(var method in rolls)h.Patch(method,prefix:force);
            foreach(var x in Insight.All.Where(x=>x.at==Omen.Dodge))
            {
                var path=x.school==4?c.Blade.path:robe.Active;
                path.picks.Clear();
                path.picks.Add(AffixCard(x.id));
                var attacker=WardAttacker(1,-1);
                var v=attacker.meleeVerbs.TryGetMeleeVerb(pawn);
                AccessTools.Method(typeof(Verb_MeleeAttack),"SoundMiss").Invoke(v,null);
                Check(path.Pulse(x.id)==null,"miss excluded "+x.name);
                AccessTools.Field(typeof(Verb),"currentTarget").SetValue(v,new LocalTargetInfo(pawn));
                AccessTools.Method(typeof(Verb_MeleeAttack),"TryCastShot").Invoke(v,null);
                Check(path.Pulse(x.id)?.ready==Now+x.seconds*60,"dodge and cooldown "+x.name);
                path.ForgetPulse(x.id);
                bulletChance=1;bulletRolls=0;
                float shield=c.Shield;
                var shooter=WardAttacker(16,-8);
                Pawn[] sides=Array.Empty<Pawn>();
                if(x.id==Stitch.ParrySplit)
                {
                    foreach(var p in map.mapPawns.AllPawnsSpawned.Where(p=>p!=shooter && p.HostileTo(pawn) &&
                        p.Position.InHorDistOf(shooter.Position,5)).ToArray())Move(p,Cell(20,19));
                    sides=new[]{WardAttacker(16,-9),WardAttacker(16,-7),WardAttacker(17,-8),WardAttacker(18,-8)};
                }
                var near=x.id==Stitch.ParryCircle ? WardAttacker(0,-2) : null;
                var waiting=map.mapPawns.AllPawnsSpawned.Where(p=>Has(p,LinkDefs.YJZ_LinkCover)).ToArray();
                int Remaining(Pawn p,HediffDef def)=>p.health.hediffSet.GetFirstHediffOfDef(def)?
                    .TryGetComp<HediffComp_Disappears>()?.ticksToDisappear??0;
                var bullet=Shot(shooter,pawn);
                Impact(bullet,pawn);
                Check(path.Pulse(x.id)?.ready==Now+x.seconds*60 && bulletRolls==1 && bullet.Destroyed &&
                    c.Shield==shield,"ranged dodge and cooldown "+x.name);
                switch(x.id)
                {
                    case Stitch.ParryReturn:
                    case Stitch.ParryEscort:
                        Check(injured(shooter),x.name+" injured the actual distant shooter");break;
                    case Stitch.ParrySplit:
                        Check(sides.Count(injured)==3 && !injured(shooter),"分月 struck three secondary targets only");break;
                    case Stitch.ParryTrap:
                        Check(Remaining(shooter,WindDefs.YJZ_WindBind)==120,"绊影 bound the shooter for 120 ticks");break;
                    case Stitch.ParryBreeze:
                        Check(Remaining(pawn,LinkDefs.YJZ_LinkBreeze)==180 && Remaining(mount,LinkDefs.YJZ_LinkBreeze)==180 &&
                            !Has(shooter,LinkDefs.YJZ_LinkBreeze),"乘岚 hastened owner and nearby ally for 180 ticks");break;
                    case Stitch.ParryCover:
                        var protectedPawn=map.mapPawns.AllPawnsSpawned.SingleOrDefault(p=>!waiting.Contains(p) && Has(p,LinkDefs.YJZ_LinkCover));
                        Check(protectedPawn!=null && protectedPawn!=pawn && Remaining(protectedPawn,LinkDefs.YJZ_LinkCover)==360,
                            "借伞 protected an additional ally for 360 ticks");
                        if(protectedPawn!=null)
                        {
                            var source=WardAttacker(-10,-1);Move(source,protectedPawn.Position+IntVec3.West);
                            Check(LinkEffects.InterceptPersonal(Shot(source,protectedPawn)) && !Has(protectedPawn,LinkDefs.YJZ_LinkCover),
                                "借伞 spent exactly one charge on a real bullet");
                        }
                        break;
                    case Stitch.ParryVeil:
                        Check(Remaining(pawn,LinkDefs.YJZ_LinkVeil)==180,"蜕蝉 holds a 180 tick guard");
                        Hit(20);
                        Check(!Has(pawn,LinkDefs.YJZ_LinkVeil) && c.Shield==shield,"蜕蝉 only spent on following damage");break;
                    case Stitch.ParryCircle:
                        Check(near.Position==Cell(0,-5) && shooter.Position==Cell(16,-8),"散花 pushed a nearby enemy three cells, not the shooter");break;
                }
                if(x.id==Stitch.ParryReturn)
                {
                    var second=WardAttacker(8,-1);
                    Impact(Shot(second,pawn),pawn);
                    Check(!injured(second) && bulletRolls==2 && c.Shield==shield,"cooldown blocks counter, not dodge");
                }
                if(x.id!=Stitch.ParryCircle)path.picks.Clear();
            }
            foreach(var method in rolls)h.Unpatch(method,HarmonyPatchType.Prefix,h.Id);
            testDodge.Unpatch(rollBullet,HarmonyPatchType.Prefix,testDodge.Id);
            var learnedBlade=c.Blade.path;
            learnedBlade.picks.Add(AffixCard(Stitch.ParryReturn));
            learnedBlade.ForgetPulse(Stitch.ParryReturn);
            pawn.equipment.DestroyAllEquipment();
            c.AfterDodge(WardAttacker(0,1));
            Check(learnedBlade.Pulse(Stitch.ParryReturn)?.ready>Now,"learned dodge sword art also works after unequipping");
            pawn.equipment.AddEquipment(ShareGear("YJZ_Weapon_Zhuxie"));
            Write("breathCharges",1);
            Check(q.TryCastBreath(Cell(-11,0)),"second breath");
            q.MarkShadow(WardAttacker(-10,-2));
            Write("blades",2);
            if(failed.Count>0)throw new Exception(string.Join(", ",failed));
        }
    }
}
