using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using RimWorld;
using Verse;
using UnityEngine;

namespace Yunjianzi
{
    // Test-only partial class. Requires a throwaway map and the two audit markers.
    public sealed partial class CompYunjianziCultivation
    {
        internal void RunRobeBalance(string dir)
        {
            string tag=File.ReadAllText(Path.Combine(dir,"robe-balance.flag")).Trim();
            string report=Path.Combine(dir,"results.txt");
            void LogRow(string s)=>File.AppendAllText(report,s+"\n");
            void Check(bool condition,string label){if(!condition)throw new Exception(label);}
            var file=Path.Combine(dir,tag+".tsv");
            File.WriteAllText(file,"realm\tbuild\tbaseHit\tthirdHit\tinterval\tshield\tcut100\tlowBurn100\tcd600\tcd720\trefund\trecover\tzither\tshift\n");
            var r=WornRobe;
            int now=Find.TickManager.TicksGame;
            void Advance(int n){now+=n;Find.TickManager.DebugSetTicksGame(now);}
            learnedSkills.Clear();
            if(!HoldingZhuxie) SummonZhuxie();
            Check(HoldingZhuxie,"missing sword");
            var sword=Pawn.equipment.PrimaryEq.AllVerbs.First(v=>v.verbProps.IsMeleeAttack);
            int Interval()=>sword.verbProps.AdjustedCooldownTicks(sword,Pawn);
            var seat=ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("YJZ_Building_MeditationCushion"),ThingDefOf.Cloth).TryGetComp<CompYunjianziMeditationSeat>();
            var dummy=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("Muffalo"));
            GenSpawn.Spawn(dummy,new IntVec3(102,0,104),Pawn.Map);
            LogRow($"verb {sword.GetType()} base={sword.tool?.power} array={WearingCloudSwordArray} awake={Pawn.Awake()}");
            Check(!WearingCloudSwordArray && !WearingJiuxiaoXianxu,"extra artifact");
            void Form(int g)
            {
                if(g==1)g=0;
                if(r.Group!=g){r.ready=0;Check(r.Shift(Pawn,g==0?0:3*g-2),"shift");}
            }
            int level=0;
            void Build(int group,params Stitch[] pattern)
            {
                Form(group);
                var path=group==1?Blade.path:r.Active;
                if(group!=1){Blade.path.picks.Clear();Blade.path.hone=0;}
                else r.Active.picks.Clear();
                path.picks.Clear();path.xp=pattern.Length==0?0:RobePath.Cost(level);
                path.hone=path.dew=path.chain=path.casts=path.healing=0;
                if(pattern.Length!=0)for(int i=0;i<level;i++){
                    Stitch id=pattern[i%pattern.Length];
                    Check(group==0 || RobePath.School((int)id)==(group==1?4:group),"wrong pool");
                    path.picks.Add((int)id*4+3);
                }
                Shield=ShieldMax;Energy=EnergyMax;
            }
            float Incoming(bool low)
            {
                Shield=ShieldMax*(low?.22f:1f);
                var d=new DamageInfo(low?DamageDefOf.Burn:DamageDefOf.Cut,100f,0,-1f,dummy);
                RobeDefense(ref d);
                Check(d.Amount>0 && d.Amount<=100,"invalid damage");
                return d.Amount;
            }
            float Dps()
            {
                Blade.path.chain=0; float hit=SwordDamage*RobeHitFactor(dummy);
                Blade.path.chain=2; float triple=SwordDamage*RobeHitFactor(dummy);
                Blade.path.chain=0;
                return (2*hit+triple)*20/Interval();
            }
            void Measure(string label)
            {
                float cut=Incoming(false),burn=Incoming(true);
                var a=r.Active;
                Shield=label=="burst"?0:ShieldMax;
                Energy=EnergyMax;
                Blade.path.chain=0;
                float hit=SwordDamage*RobeHitFactor(dummy);
                Blade.path.chain=2;
                float third=SwordDamage*RobeHitFactor(dummy);
                int cooldown=RobeCooldown(600),element=ElementDelay(720),interval=Interval();
                float full=ShieldMax;
                a.casts=2;
                float energy0=Energy;
                Check(CastWithRobe(40,false),"cast");
                float refund=100f*(1-(energy0-Energy)/40f);
                Check(refund<=100.001f && refund>=-.1f,"refund");
                Energy=0;
                float recover=.4f*RobeEnergyRecoveryFactor;
                float oldMax=cultivatedEnergyMax;
                cultivatedEnergyMax=10; Energy=EnergyMax; r.focus=0;
                PlayZitherForTicks(60,seat);
                float perHour=(EnergyMax-10)*2500f/60f;
                cultivatedEnergyMax=oldMax;Energy=EnergyMax;
                File.AppendAllText(file,string.Join("\t",new object[]{Realm,label,hit,third,interval,full,cut,burn,cooldown,element,refund,recover,perHour,r.focus}.Select(x=>Convert.ToString(x,CultureInfo.InvariantCulture)))+"\n");
                a.chain=0;
            }
            // Isolate hit resolution. The vanilla verb still rolls damage, armor
            // and hit location. No target AI, walking, dodge, miss or ally fire.
            var apply=HarmonyLib.AccessTools.Method(sword.GetType(),"ApplyMeleeDamageToTarget",new[]{typeof(LocalTargetInfo)});
            Check(apply!=null,"melee verb changed");
            void Centipedes(string mode)
            {
                var blows=new List<int>();
                int unfinished=0;
                for(int j=0;j<20;j++)
                {
                    Rand.PushState(90000+j);
                    try
                    {
                        var bot=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("Mech_CentipedeGunner"),Faction.OfMechanoids);
                        GenSpawn.Spawn(bot,Pawn.Position+IntVec3.East,Pawn.Map);
                        Blade.path.chain=0;Blade.path.hone=mode=="stored"||mode=="combined"?15000:0;
                        Shield=ShieldMax;Energy=EnergyMax;
                        int hits=0;
                        while(hits<120 && !bot.Dead && !bot.Downed && bot.Spawned)
                        {
                            apply.Invoke(sword,new object[]{new LocalTargetInfo(bot)});
                            hits++;
                        }
                        if(!bot.Dead && !bot.Downed)unfinished++;
                        blows.Add(hits);
                        var corpse=bot.Corpse;
                        if(corpse!=null&&!corpse.Destroyed)corpse.Destroy();
                        if(!bot.Destroyed && bot.Spawned) bot.Destroy(DestroyMode.Vanish);
                    }
                    finally{Rand.PopState();}
                }
                blows.Sort();
                LogRow($"centipede r{Realm} {mode} median={(blows[9]+blows[10])/2f} avg={blows.Average():0.00} min={blows.Min()} max={blows.Max()} unfinished={unfinished}");
                Check(unfinished==0,"unresolved robot battle");
            }
            for(int realm=1;realm<=5;realm++)
            {
                RealmHediff.Severity=realm;
                Check(Realm==realm,"realm "+Realm);level=realm*10;
                cultivatedEnergyMax=RealmEnergyCap;
                Blade.merit=CompZhuxie.Cost(level); // fixed equipment during target tests
                Build(0);Measure("bare");float baseDps=Dps(),baseShield=ShieldMax;
                Centipedes("bare");
                for(int g=1;g<=3;g++)
                {
                    Form(g);
                    var a=g==1?Blade.path:r.Active;
                    if(g!=1)Blade.path.picks.Clear();
                    if(g==1)r.Active.picks.Clear();
                    var trials=new List<(float score,List<int> cards)>();
                    for(int seed=1;seed<=128;seed++){
                        a.picks=new List<int>();a.xp=RobePath.Cost(level);a.chain=a.casts=a.hone=a.dew=a.rerolls=0;
                        int Weight(int card)
                        {
                            switch((Stitch)(card/4)){
                                case Stitch.Clarity:case Stitch.Edge:case Stitch.Third:case Stitch.Haste:
                                case Stitch.Guard:case Stitch.Mountain:case Stitch.Far:case Stitch.Wall:
                                case Stitch.Overflow:case Stitch.Tempo:case Stitch.Shell:case Stitch.Element:
                                    return 10+card%4;
                                default:return card%4;
                            }
                        }
                        for(int k=0;k<level;k++)a.picks.Add(a.Hand(g==1?4:g,seed,g==1?30:-1).OrderByDescending(Weight).First());
                        Energy=EnergyMax;Shield=ShieldMax;
                        float score=g==1?Dps()/baseDps:g==2?ShieldMax/baseShield*100/Incoming(false):720f/ElementDelay(720);
                        trials.Add((score,a.picks));
                    }
                    trials.Sort((a,b)=>a.score.CompareTo(b.score));
                    LogRow($"r{realm} g{g} median={trials[63].score:0.000} p95={trials[121].score:0.000} best={trials.Last().score:0.000}");
                    a.picks=trials[63].cards;Measure("mid"+g);
                    if(g==1)Centipedes("mid");
                    a.picks=trials[121].cards;Measure("p95-"+g);
                }
                Build(1,Stitch.Clarity,Stitch.Third,Stitch.Risk);
                Measure("burst");
                Build(1,Stitch.Hone,Stitch.Clarity);Blade.path.hone=15000;
                Measure("stored");Centipedes("stored");
                Build(1,Stitch.Haste);Measure("speed");
                Build(1,Stitch.Risk);Shield=0;
                LogRow($"r{realm} no-shield risk {Interval()} ticks");
                Build(2,Stitch.Guard,Stitch.Mountain,Stitch.Far,Stitch.Wall);Measure("plate");
                float shieldBefore=Shield=ShieldMax;
                Pawn.TakeDamage(new DamageInfo(DamageDefOf.Cut,100,0,-1,dummy));
                LogRow($"r{realm} actual hit on armor -{shieldBefore-Shield:0.00000} shield");
                Build(2,Stitch.Guard,Stitch.Mountain,Stitch.Far,Stitch.Ash,Stitch.Last);Measure("burn");
                Build(2,Stitch.Wall);Measure("wall");
                Build(3,Stitch.Overflow);Measure("fast");
                Build(3,Stitch.Song,Stitch.Practice);Measure("cultivate");
                Build(3,Stitch.Low);Measure("restore");
                Build(3,Stitch.Rebate,Stitch.Cycle,Stitch.Dew);r.Active.dew=15000;Measure("refund");
                Build(0,Stitch.Wall,Stitch.Pure,Stitch.Guard,Stitch.Mountain,Stitch.Far);Measure("hybrid");
                Advance(600);Shield=ShieldMax;Energy=EnergyMax;
                int strikes=0;
                for(int i=0;i<30;i++){
                    var hit=new DamageInfo(DamageDefOf.Cut,.15f*baseShield,0,-1,dummy);
                    PostPreApplyDamage(ref hit,out bool absorbed);
                    if(!absorbed)break;strikes++;
                    for(int j=0;j<60;j++){Advance(1);CompTick();}
                }
                LogRow($"r{realm} hybrid {strikes}/30, shield remaining {Shield/ShieldMax:P2}");
                Build(3,Stitch.Pure);
                Energy=EnergyMax;Shield=0;lastDamageTick=now;
                for(int i=0;i<60;i++){Advance(1);CompTick();}
                LogRow($"r{realm} Pure restores {Shield/ShieldMax:P2} per second");
            }
            Check(!Pawn.Dead,"unexpected death");
            Build(3,Stitch.Overflow);
            learnedSkills.Add(YunjianziSkills.ArrayCore);
            learnedSkills.Add(YunjianziSkills.ArrayStorm);
            domainEndTick=now+3600;
            var cell=Pawn.Position+new IntVec3(3,0,0);
            TryStartArrayStormBarrage(cell);
            int cd=arrayStormReadyTick-now;
            int windup=thunderSpearChargeEndTick-now;
            Check(windup==120,"storm not started");
            float beforeRepeat=Energy;
            if(windup>1){
                Advance(Math.Min(cd,windup-1));
                TryStartArrayStormBarrage(cell+IntVec3.North);
            }
            LogRow($"storm ready={cd} charge={windup}, repeat cost={beforeRepeat-Energy}, target overwritten={thunderSpearChargeTarget!=cell}");
            Check(cd>=150 && beforeRepeat==Energy && thunderSpearChargeTarget==cell,"overlapping spear cast");
            Advance(1);TickArrayStormBarrage();
            Check(thunderSpearChargeEndTick==0 && Pawn.Map.listerThings.ThingsOfDef(YJZDefOf.YJZ_Projectile_ThunderSpear).Count==1,"spear launch");
            LogRow("PASS one thunder spear after the 120 tick cast");domainEndTick=0;
            learnedSkills.Add(YunjianziSkills.SwordRain);
            learnedSkills.Add(YunjianziSkills.SwordRainGolden);
            learnedSkills.Add(YunjianziSkills.SwordRainSpirit);
            Build(3,Stitch.Overflow);Blade.path.xp=RobePath.Cost(level);Blade.path.picks=new List<int>{(int)Stitch.Resonance*4+3};
            swordRainCharges=1;StartRainCharge(now);
            int loops=0;
            for(int i=0;i<20;i++){
                if(swordRainCharges<=0 || !PaySwordRain())break;
                swordRainCharges--;loops++;
                if(swordRainCharges<SwordRainMaxCharges && swordRainNextChargeTick<=0)
                    StartRainCharge(now);
            }
            LogRow($"rain own-cast refund: {loops}/20 from 1 charge, zero elapsed, cd={SwordRainCooldownTicks}");
            Check(loops==1 && swordRainCharges==0,"self-refilling rain");
            for(int n=0;n<40;n++)CastWithRobe(20,false);
            Check(swordRainNextChargeTick-now>=150 && swordRainCharges==0,"other casts bypass floor");
            Advance(149);UpdateSwordRainCharges();Check(swordRainCharges==0,"early rain");
            Advance(1);UpdateSwordRainCharges();Check(swordRainCharges==1,"charge at floor");
            LogRow("PASS 40 simultaneous spell procs, earliest charge at 150 ticks");
            Build(3,Stitch.Rebate,Stitch.Cycle,Stitch.Mirror,Stitch.Dew);
            r.Active.dew=15000;r.Active.casts=2;Shield=0;
            float startEnergy=Energy;
            Check(CastWithRobe(500,true),"mirror");
            float net=startEnergy-Energy;
            Check(net>=99.99f && Shield<=net+.01f,"free shielding");
            LogRow($"PASS 500 cast net={net:0.00}, shield={Shield:0.00}");
            // Isolate the robe from the case's own 100-point per-hit limit.
            Build(0,Stitch.Wall,Stitch.Pure,Stitch.Guard,Stitch.Mountain,Stitch.Far);
            learnedSkills.Add(YunjianziSkills.SwordWard);
            var arr=(Apparel)ThingMaker.MakeThing(YJZDefOf.YJZ_Apparel_CloudSwordArray);
            Pawn.apparel.Wear(arr,true);
            Check(WearingCloudSwordArray && WornRobe==r,"case and robe cannot coexist");
            foreach(int hits in new[]{1,10,30})
            {
                Advance(600);
                Shield=ShieldMax;Energy=EnergyMax;
                int endured=0;
                for(int second=0;second<30;second++)
                {
                    for(int i=0;i<hits && Shield>100;i++)
                    {
                        Pawn.TakeDamage(new DamageInfo(DamageDefOf.Cut,750f,0,-1,dummy));endured++;
                    }
                    if(Shield<=100) break;
                    for(int j=0;j<60;j++){Advance(1);CompTick();}
                }
                LogRow($"case {hits}/s, endured={endured}, remaining={Shield:0.00}/{ShieldMax:0.00}");
                Check(Shield<ShieldMax,"infinite shield");
            }
            Pawn.apparel.Remove(arr);arr.Destroy();
            learnedSkills.Remove(YunjianziSkills.SwordWard);
            Build(1,Stitch.Clarity,Stitch.Hone,Stitch.Third);
            r.focus=0;Blade.path.hone=0;
            Check(NeedsRobePractice,"robe practice at max");
            for(int j=0;j<400;j++) MeditateForTicks(60,seat);
            Check(!NeedsRobePractice && Blade.path.hone==0 && r.focus==45000,"full realm practice no longer charges the blade");
            LogRow("PASS full-realm cushion charging and stop");
            Blade.path.hone=15000;Blade.path.chain=2;
            // Force a legal five-seal combination and a full defensive robe at the same time.
            Blade.slots=new List<int>{1,5,11,16,20};
            Form(2);r.Active.xp=RobePath.Cost(50);r.Active.picks=Enumerable.Range(0,50).Select(i=>
                (int)new[]{Stitch.Guard,Stitch.Wall,Stitch.Mountain,Stitch.Far}[i%4]*4+3).ToList();
            Shield=ShieldMax;Energy=EnergyMax;
            Check(Blade.slots.All(Seal)&&Blade.path.picks.Count==50&&r.Active.picks.Count==50,"combined build");
            LogRow($"stack-five shield={ShieldMax:0.00} damage={SwordDamage*RobeHitFactor(dummy):0.00} interval={Interval()} incoming={Incoming(false):0.000}");
            Centipedes("combined");
            Blade.path.hone=15000;Blade.path.chain=2;
            var real=new DamageInfo(DamageDefOf.Cut,25,2,-1,Pawn,null,YJZDefOf.YJZ_Weapon_Zhuxie);
            float pred=SwordDamage*RobeHitFactor(dummy);
            var result=dummy.TakeDamage(real);
            LogRow($"TakeDamage via Zhuxie predicted={pred}, dealt={result.totalDamageDealt}, dead={dummy.Dead}, hone={Blade.path.hone}, chain={Blade.path.chain}");
        }
    }
}
