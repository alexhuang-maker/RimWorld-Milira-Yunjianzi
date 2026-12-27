using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using HarmonyLib;
using Verse;
using Verse.AI;
using RimWorld;
using UnityEngine;

namespace Yunjianzi
{
    internal static partial class RobeAudit
    {
        static Building_AlchemyFurnace stove;
        static void PrepareAlchemy()
        {
            // These dose and practice fixtures use the pre-slider base rates.
            YunjianziStrength.Settings.SetAll(100);
            pawn.drafter.Drafted=false;
            stove=Place<Building_AlchemyFurnace>(D("YJZ_AlchemyFurnace"),91,97);
            var recipes=stove.def.AllRecipes;
            Req(recipes.Count==6,"recipes "+recipes.Count);
            var hours=new Dictionary<string,int>{{"灵气丹",10},{"道源丹",30},{"归元丹",6},{"续脉丹",8},{"凝神丹",12},{"坐忘丹",18}};
            var scanner=(WorkGiver_DoBill)DefDatabase<WorkGiverDef>.GetNamed("YJZ_FillAlchemyFurnace").Worker;
            foreach(var recipe in recipes){
                var target=recipe.ProducedThingDef;
                Req(target.uiIcon!=null && target.uiIcon!=BaseContent.BadTex && RobeOffering.School(target)==3 && RobeOffering.Permitted(target),"icon + class "+target);
                Req(recipe.formingTicks==hours[target.label]*2500,"time "+recipe);
                var b=recipe.MakeNewBill();
                Req(b is Bill_Autonomous,"not autonomous "+b.GetType());
                var bill=(Bill_Autonomous)b;
                stove.BillStack.AddBill(bill);
                var ingredients=new List<Thing>();
                foreach(var i in recipe.ingredients){
                    Req(!i.filter.Allows(D("Jade")),"jade still allowed "+target);
                    var d=i.IsFixedIngredient ? i.FixedIngredient : D("RawRice");
                    var input=ThingMaker.MakeThing(d);
                    input.stackCount=i.CountRequiredOfFor(d,recipe,bill);
                    if (d.defName=="Gold") Req(input.stackCount==10,"gold count");
                    GenSpawn.Spawn(input,WorkCell(86+ingredients.Count,93),map);
                    input.SetForbidden(false,false);
                    ingredients.Add(input);
                }
                Req(!recipe.fixedIngredientFilter.Allows(D("Jade")),"jade filter "+target);
                Say(target.label+" "+string.Join(" ",ingredients.Select(t=>t.def.defName+"x"+t.stackCount)));
                var (herb,need)=target.defName switch {
                    AlchemyPillEffect.Lingqi => ("YJZ_CloudGrain",6),
                    AlchemyPillEffect.Guiyuan => ("YJZ_CloudGrain",10),
                    AlchemyPillEffect.Xumai => ("YJZ_MoonBloom",1),
                    AlchemyPillEffect.Ningshen => ("YJZ_MoonBloom",2),
                    AlchemyPillEffect.Zuowang => ("YJZ_Lingzhi",1),
                    AlchemyPillEffect.Daoyuan => ("YJZ_Lingzhi",3),
                    _ => throw new Exception("unexpected recipe "+recipe)
                };
                var crop=ingredients.Single(t=>t.def==D(herb));
                Req(crop.stackCount==need && recipe.fixedIngredientFilter.Allows(crop.def),"crop quantity "+recipe);
                Req(!recipe.fixedIngredientFilter.Allows(D("RawRice")) && recipe.ingredients.All(i=>i.IsFixedIngredient),"generic "+recipe);
                if(target.defName==AlchemyPillEffect.Ningshen)
                    Req(ingredients.Single(t=>t.def==D("Milira_SunLightFruit")).stackCount==8 &&
                        !recipe.fixedIngredientFilter.Allows(D("PsychiteTea")), "Ningshen fruit cost");
                if(target.defName==AlchemyPillEffect.Xumai)
                    Req(ingredients.Single(t=>t.def==D("MedicineHerbal")).stackCount==3,"herbal cost");
                var rice=Place<Thing>(D("RawRice"),90,93);
                rice.stackCount=20;rice.SetForbidden(false,false);
                if(need==1)crop.DeSpawn();else crop.stackCount--;
                Req(scanner.JobOnThing(pawn,stove,true)==null,"accepted short crop "+recipe);
                if(need==1){GenSpawn.Spawn(crop,WorkCell(87,94),map);crop.SetForbidden(false,false);}
                else crop.stackCount++;
                // The failed vanilla scan above throttles even forced jobs until the next search.
                bill.nextTickToSearchForIngredients=0;
                var ask=scanner.JobOnThing(pawn,stove,true);
                Req(ask?.bill==bill,"no recipe job "+recipe+" "+JobFailReason.Reason);
                Req(ask.targetQueueB.Count==ingredients.Count && ask.targetQueueB.Any(x=>x.Thing==crop) &&
                    ask.targetQueueB.All(x=>ingredients.Contains(x.Thing)),"extra/substituted item "+recipe);
                rice.Destroy();
                Say($"PASS {target.label} {herb} x{need} required, no rice substitute, inputs {ingredients.Sum(t=>t.def.BaseMarketValue*t.stackCount):0.0}");
                for(int j=0;j<ask.targetQueueB.Count;j++)
                    Req(ask.countQueue[j]==ask.targetQueueB[j].Thing.stackCount,"haul amount "+ask.targetQueueB[j]);
                bill.Notify_DoBillStarted(pawn);
                foreach(var i in ingredients){i.DeSpawn();Req(stove.innerContainer.TryAdd(i),"add "+i);}
                bill.Notify_BillWorkFinished(pawn);
                Req(stove.ActiveBill==bill && bill.formingTicks==recipe.formingTicks,"forming");
                for(int j=1;j<recipe.formingTicks;j++)bill.BillTick();
                Req(stove.ActiveBill==bill && bill.formingTicks==1,"early");
                bill.BillTick();
                var product=map.listerThings.ThingsOfDef(target).Single(t=>t.Spawned);
                Req(product.stackCount==1 && stove.ActiveBill==null && stove.innerContainer.Count==0,"yield "+target);
                product.Destroy();stove.BillStack.Delete(bill);
                Say("PASS "+recipe.label+" "+recipe.formingTicks+" ticks, job and yield");
            }
            CheckPillBalance();
            CheckPills();
            CheckCuts();
            FireTests();
        }

        static int savedWashCount;
        static void CheckPillBalance()
        {
            var growth=AccessTools.Field(c.GetType(),"cultivatedEnergyMax");
            float original=c.EnergyMax,originalEnergy=c.Energy;
            int realm=c.Realm;
            var sword=c.Blade;
            var slots=sword.slots.ToArray();
            var bladePicks=sword.path.picks.ToArray();
            int merit=sword.merit,kills=sword.kills;
            var clothes=(Apparel)r.parent;
            int previousWashes=r.washes;
            pawn.apparel.Remove(clothes);
            Req(c.WornRobe==null,"remove robe");
            c.Energy=0;
            foreach(var id in new[]{AlchemyPillEffect.Ningshen,AlchemyPillEffect.Guiyuan}){
                var dose=Place<Thing>(D(id),94,103);dose.stackCount=2;dose.SetForbidden(false,false);
                dose.TryGetComp<CompUsable>().UsedBy(pawn);
                Req(dose.stackCount==(id==AlchemyPillEffect.Guiyuan?1:2) && r.washes==previousWashes,"unworn "+id);
                dose.Destroy();
            }
            pawn.apparel.Wear(clothes,true);
            Req(c.WornRobe==r && Math.Abs(c.Energy-original*.4f)<.01f,"unworn energy");
            var low=Place<Building>(D("YJZ_Building_MeditationCushion"),99,103,D("Cloth"));
            var high=Place<Building>(D("YJZ_Building_WhiteJadePlatform"),99,96);
            var rows=new List<string>{"realm\tstart\tcap\tlingqi\tdoses\tguiyuan\tmultiplier\tbase6h\tboost6h"};
            void Reset(float amount){
                growth.SetValue(c,amount);c.Energy=amount;c.zuowangTicks=0;
                r.focus=r.washes=0;
            }
            void Take(string id,bool consumes=true){
                var thing=Place<Thing>(D(id),94,103);thing.stackCount=2;thing.SetForbidden(false,false);
                var usable=thing.TryGetComp<CompUsable>();
                Req(usable!=null && usable.Props.useDuration==90,"use "+id);
                int beforeWash=r.washes;
                usable.UsedBy(pawn);
                int gain=consumes && id==AlchemyPillEffect.Ningshen && beforeWash<3 ? 1 : 0;
                Req(r.washes==beforeWash+gain,"wash count "+id);
                Req(!thing.Destroyed && thing.stackCount==(consumes?1:2),c.RealmLabel+" "+id+" consumes="+consumes);
                thing.Destroy();
            }
            int[] start={0,10,100,400,2000,8000},caps={0,100,400,2000,8000,32000},gains={0,10,40,80,160,640};
            for(int level=1;level<=5;level++){
                c.RealmHediff.Severity=level;
                Reset(start[level]);
                var label=c.RealmLabel;
                float cap=c.RealmEnergyCap;
                Req(cap==caps[level] && c.Realm==level,"realm "+label);
                Take(AlchemyPillEffect.Lingqi);
                float gain=c.EnergyMax-start[level];
                Req(gain==gains[level],label+" growth "+gain);
                int doses=1;
                while(c.EnergyMax<cap && doses<100){Take(AlchemyPillEffect.Lingqi);doses++;}
                Req(c.EnergyMax==cap && doses==Math.Ceiling((cap-start[level])/gain) && c.Realm==level,"no breakthrough");
                Take(AlchemyPillEffect.Lingqi,false);Take(AlchemyPillEffect.Zuowang,false);
                c.Energy=0;Take(AlchemyPillEffect.Guiyuan);
                float refill=c.Energy;
                Req(Math.Abs(refill-.4f*cap)<.01f,"refill");
                Take(AlchemyPillEffect.Guiyuan);Take(AlchemyPillEffect.Guiyuan);
                Req(c.Energy==cap && c.EnergyMax==cap,"refill cap");
                Take(AlchemyPillEffect.Guiyuan,false);
                var seat=(level<3?low:high).TryGetComp<CompYunjianziMeditationSeat>();
                float Measure(bool boosted,bool song){
                    Reset(start[level]);
                    if(boosted){
                        Take(AlchemyPillEffect.Zuowang);
                        Take(AlchemyPillEffect.Zuowang,false);
                        c.Energy=0;c.MeditateForTicks(60,seat);
                        Req(c.zuowangTicks==15000,"inactive charge");c.Energy=c.EnergyMax;
                    }
                    for(int t=0;t<15000;t+=60){
                        if(song)c.PlayZitherForTicks(60,seat);else c.MeditateForTicks(60,seat);
                    }
                    Req(c.zuowangTicks==0 && c.EnergyMax<=cap && c.Energy==c.EnergyMax,"practice "+label);
                    return c.EnergyMax-start[level];
                }
                var natural=Measure(false,false);
                var enhanced=Measure(true,false);
                float expected=6f*seat.TotalRecoveryFactor*(level<3?2:level==4?6:4);
                Req(Math.Abs(expected-natural)<.25f && Math.Abs(enhanced-1.5f*expected-.036f*cap)<.25f &&
                   Math.Abs(Measure(true,true)-enhanced)<.01f,"practice gain "+label+" "+natural+"/"+enhanced);
                Reset(cap-1);
                Take(AlchemyPillEffect.Zuowang);
                c.MeditateForTicks(2500,seat);
                int saved=c.zuowangTicks;c.MeditateForTicks(2500,seat);
                Req(saved>0 && saved==c.zuowangTicks && c.EnergyMax==cap,"pause at cap");
                Reset(start[level]);Take(AlchemyPillEffect.Ningshen);Take(AlchemyPillEffect.Ningshen);
                Take(AlchemyPillEffect.Ningshen);Take(AlchemyPillEffect.Ningshen,false);
                Req(r.washes==3 && r.focus==45000,"charge limit");
                Take(AlchemyPillEffect.Xumai,false);
                var wound=HediffMaker.MakeHediff(DefDatabase<HediffDef>.GetNamed("Cut"),pawn,pawn.RaceProps.body.corePart);
                wound.Severity=15;pawn.health.AddHediff(wound);Take(AlchemyPillEffect.Xumai);
                Req(Math.Abs(wound.Severity-3)<.01f,"wounds");pawn.health.RemoveHediff(wound);
                if(level==5){
                    var cut=HediffMaker.MakeHediff(DefDatabase<HediffDef>.GetNamed("Cut"),pawn,pawn.RaceProps.body.corePart);
                    var bruise=HediffMaker.MakeHediff(DefDatabase<HediffDef>.GetNamed("Bruise"),pawn,pawn.RaceProps.body.corePart);
                    cut.Severity=6;bruise.Severity=9;
                    pawn.health.AddHediff(bruise);pawn.health.AddHediff(cut);
                    Take(AlchemyPillEffect.Xumai);
                    Req(cut.Severity<.01f && Math.Abs(bruise.Severity-3)<.01f,"bleeding priority");
                    pawn.health.RemoveHediff(bruise);
                    if(pawn.health.hediffSet.hediffs.Contains(cut))pawn.health.RemoveHediff(cut);
                }
                Take(AlchemyPillEffect.Daoyuan,false);
                c.TryLearnSkill(YunjianziSkills.Get(YunjianziSkills.Prayer));
                Req(c.HasDaoChoice,"first path "+label);
                c.Energy=0;Take(AlchemyPillEffect.Daoyuan);
                Req(!c.HasDaoChoice && !c.HasLearned(YunjianziSkills.Prayer) && c.Energy==start[level] &&
                    c.EnergyMax==start[level] && c.Realm==level,"reset "+label);
                var row=FormattableString.Invariant($"{label}\t{start[level]}\t{cap}\t{gain}\t{doses}\t{refill}\t{seat.TotalRecoveryFactor}\t{natural:0.00}\t{enhanced:0.00}");
                rows.Add(row);Say("PASS BALANCE "+row);
            }
            Req(sword.merit==merit && sword.kills==kills && sword.slots.SequenceEqual(slots) &&
                sword.path.picks.SequenceEqual(bladePicks),"pill gave sword credit");
            Say("PASS unrobed recovery, unrobed focus rejection, no sword credit or boss unlocks");
            File.WriteAllLines(Path.Combine(dir,"pill-balance.tsv"),rows);
            low.Destroy();high.Destroy();
            c.RealmHediff.Severity=realm;Reset(original);c.Energy=originalEnergy;
        }

        static void CheckPills()
        {
            var other=Enemy("Colonist",Faction.OfPlayer);
            AlchemyPillEffect Pill(string id)
            {
                var thing=ThingMaker.MakeThing(D(id));thing.stackCount=2;
                var effect=thing.TryGetComp<AlchemyPillEffect>();
                Req(!effect.CanBeUsedBy(other),"use by other "+id);
                return effect;
            }
            var energy=Pill(AlchemyPillEffect.Guiyuan);c.Energy=0;float max=c.EnergyMax;
            energy.DoEffect(pawn);
            Req(energy.parent.stackCount==1 && Math.Abs(c.Energy-.4f*max)<.01f && c.EnergyMax==max,"energy");
            c.Energy=c.EnergyMax;energy.DoEffect(pawn);Req(!energy.parent.Destroyed,"wasted energy");
            var wound=HediffMaker.MakeHediff(DefDatabase<HediffDef>.GetNamed("Cut"),pawn,pawn.RaceProps.body.corePart);
            wound.Severity=15;pawn.health.AddHediff(wound);
            var heal=Pill(AlchemyPillEffect.Xumai);heal.DoEffect(pawn);
            Req(heal.parent.stackCount==1 && Math.Abs(wound.Severity-3)<.01f,"healing "+wound.Severity);
            pawn.health.RemoveHediff(wound);Req(!heal.CanBeUsedBy(pawn),"unhurt");
            var refresh=Pill(AlchemyPillEffect.Ningshen);
            r.focus=530;r.Active.finePicks=1;refresh.DoEffect(pawn);
            Req(r.focus==15530 && r.Active.finePicks==1,"focus");
            Req(r.washes==1,"one wash");
            r.focus=30001;refresh.DoEffect(pawn);Req(refresh.parent.Destroyed && r.focus==30001 && r.washes==2,"focus overflow");
            var both=Pill(AlchemyPillEffect.Ningshen);r.washes=3;
            both.DoEffect(pawn);Req(both.parent.stackCount==2 && r.washes==3 && r.focus==30001,"both full");
            r.focus=0;both.DoEffect(pawn);Req(both.parent.stackCount==1 && r.washes==3 && r.focus==15000,"wash overflow");
            var growth=Pill(AlchemyPillEffect.Lingqi);growth.DoEffect(pawn);
            Req(c.EnergyMax==max+160 && growth.parent.stackCount==1,"growth");
            var reset=Pill(AlchemyPillEffect.Daoyuan);Req(!reset.CanBeUsedBy(pawn),"empty dao");
            c.Energy=c.EnergyMax;c.TryLearnSkill(YunjianziSkills.Get(YunjianziSkills.Prayer));
            c.TryLearnSkill(YunjianziSkills.Get(YunjianziSkills.CloudBrocade));reset.DoEffect(pawn);
            Req(reset.parent.stackCount==1 && !c.HasDaoChoice && c.HasLearned(YunjianziSkills.CloudBrocade) && c.Energy==c.EnergyMax,"reset");
            var sit=Pill(AlchemyPillEffect.Zuowang);c.Energy=0;sit.DoEffect(pawn);sit.DoEffect(pawn);
            c.PlayZitherForTicks(60);
            Req(c.zuowangTicks==15000 && sit.parent.stackCount==1,"recharge or stacking");
            c.Energy=c.EnergyMax;max=c.EnergyMax;c.PlayZitherForTicks(2500);
            Req(c.zuowangTicks==12500 && Math.Abs(c.EnergyMax-max-52.5f)<.01f,"zither boost "+(c.EnergyMax-max));
            c.zuowangTicks=1250;max=c.EnergyMax;c.PlayZitherForTicks(2500);
            Req(c.zuowangTicks==0 && Math.Abs(c.EnergyMax-max-27.75f)<.01f,"partial boost");
            c.zuowangTicks=6120;
            other.Destroy();
            Say("PASS six effects, gating, partial boost, focus and Dao retention");
        }

        static int[] cutWash,cutRoll;
        // The legacy fragment below may contain grade 1, but a new wash must
        // start at the current grade or Attune will migrate it on reload.
        static int SiphonCard => (int)Stitch.Siphon*4+Insight.Grade((int)Stitch.Siphon);
        static void CheckCuts()
        {
            // A version-less four-group fragment, including an unfinished third-style wash.
            string file=Path.Combine(dir,"legacy-groups.xml");
            var old=Enumerable.Range(0,4).Select(g=>new RobePath{xp=RobePath.Cost(g+1),
                picks=new List<int>{(int)Stitch.Siphon*4+1}}).ToList();
            old[2].washSlot=0;old[2].washOld=old[2].picks[0];
            old[2].washCards=old[2].Hand(2,718,replacing:old[2].washOld).ToList();
            int cut=6;
            Scribe.saver.InitSaving(file,"legacy");
            Scribe_Values.Look(ref cut,"yjzRobeCut",0);
            Scribe_Collections.Look(ref old,"yjzRobePaths",LookMode.Deep);
            Scribe.saver.FinalizeSaving();
            var loaded=new CompCloudWardrobe{parent=r.parent};
            Scribe.loader.InitLoading(file);
            loaded.PostExposeData();
            Scribe.loader.FinalizeLoading();
            Req(loaded.Cut==6 && loaded.Active.Washing && loaded.Active.washCards.SequenceEqual(old[2].washCards)
                && loaded.Active.Level==3 && loaded.PathAt(0).Level==1 && loaded.PathAt(1).Level==2 &&
                loaded.PathAt(7).Level==4 && Enumerable.Range(0,10).Sum(i=>loaded.PathAt(i).Level)==10 &&
                loaded.Cards.SequenceEqual(old[2].Hand(2,r.parent.thingIDNumber,limit:loaded.Limit)),"old group migration");
            Say("PASS legacy 4 -> 10 no cloning, worn 6, inactive 1/7, pending wash + same offer");
            for(int k=1;k<10;k++)
            {
                r.ready=0;
                Req(r.Shift(pawn,k) && !r.Shift(pawn,(k+1)%10) && r.Remaining==600000,"ten-day lock "+k);
                Req(r.Active.Level==0 && r.Active.picks.Count==0 && c.ThreadPower(Stitch.Siphon)==0,"passive leak "+k);
                r.Active.xp=RobePath.Cost(k);
                r.Active.picks.Add(SiphonCard);
                r.Active.finePicks=k;
                if(k==4){
                    Req(r.BeginWash(pawn,4,0,r.Active.picks[0]),"wash form 4");
                    cutWash=r.Active.washCards.ToArray();cutRoll=r.Cards;
                }
                if(k==5){
                    Req(!r.FinishWash(pawn,4,1,cutWash[0]) && !r.Active.Washing &&
                        !RobeOffering.Consume(pawn,r,4,D("Steel"),1),"same school wash/consume leak");
                    var check=new RobeWindow(c,r);
                    AccessTools.Method(typeof(RobeWindow),"PreviewCut").Invoke(check,new object[]{4});
                    Req(!(bool)AccessTools.Property(typeof(RobeWindow),"Active").GetValue(check),"same-school preview editable");
                }
            }
            Req(Enumerable.Range(0,10).Select(r.PathAt).Distinct().Count()==10,"alias");
            r.ready=0;
            Req(r.Shift(pawn,4) && r.Active.Washing && r.Active.washCards.SequenceEqual(cutWash) &&
                r.Cards.SequenceEqual(cutRoll) && new BookChoices(c,r).Threads==4,"resume wash");
            Req(!r.PathAt(4).Hand(2,32).SequenceEqual(r.PathAt(5).Hand(2,32)),"salt");
            Say("PASS ten independent paths, same group lockout, cooldown, wash and preview");
            var skills=(List<string>)AccessTools.Field(c.GetType(),"learnedSkills").GetValue(c);
            if(!skills.Contains(YunjianziSkills.ShenjiShield))skills.Add(YunjianziSkills.ShenjiShield);
            var mechs=Enumerable.Range(0,2).Select(_=>Enemy("YJZ_Shenji",Faction.OfPlayer)).ToArray();
            var gear=mechs.Select(a=>a.TryGetComp<CompYunjianziShenji>()).ToArray();
            foreach(var m in gear){
                m.BindTo(pawn);
                AccessTools.Field(m.GetType(),"shield").SetValue(m,0f);
            }
            float before=c.Shield;
            var target=Enemy("Colonist",Faction.OfAncientsHostile);
            var dealt=target.TakeDamage(new DamageInfo(DamageDefOf.Blunt,3f,10f,instigator:mechs[0]));
            float expectedShield=2f*Mathf.Sqrt(SiphonCard%4);
            Req(Mathf.Approximately(gear[0].ShieldEnergy,expectedShield) && gear[1].ShieldEnergy==0 && c.Shield==before,$"siphon source dmg={dealt.totalDamageDealt}, enemy={target.HostileTo(pawn)} {gear[0].ShieldEnergy}/{gear[0].ShieldMax} {gear[1].ShieldEnergy} {c.Shield}/{before}");
            gear[0].WeaveHit(4);gear[1].WeaveHit(4);
            Req(gear.All(m=>Mathf.Approximately(m.ShieldEnergy,expectedShield)) && c.Shield==before,"per mech proc lockout");
            target.Destroy();foreach(var m in mechs)m.Destroy();
            Say($"PASS real damage -> attacker shield only +{expectedShield}, second machine independent");
        }

        static void VerifyCuts()
        {
            r=c.WornRobe;
            Req(r.Cut==4 && r.Active.Washing && r.Active.washCards.SequenceEqual(cutWash) &&
                r.Cards.SequenceEqual(cutRoll),"ten cuts save/wash");
            for(int k=1;k<10;k++)
                Req(r.PathAt(k).Level==k && r.PathAt(k).finePicks==k && r.PathAt(k).picks.Count==1,"save cut "+k);
            Req(r.FinishWash(pawn,4,r.Active.washRoll,cutWash[0]) && r.PathAt(5).picks[0]==SiphonCard,"save resume");
            Say("PASS 10 cuts after save/load, locks and filter restored");
        }

        static void AutoFeedTest(WorkGiver_FuelAlchemy feed)
        {
            var raider=Enemy("Colonist",Faction.OfAncientsHostile);
            raider.Kill(null);
            var body=raider.Corpse;
            body.DeSpawn(); GenSpawn.Spawn(body,stove.InteractionCell,map);
            body.SetForbidden(false,false);
            int power=Building_AlchemyFurnace.Fuel(body);
            var animal=Enemy("Muffalo",null);animal.Kill(null);
            var meat=animal.Corpse;
            meat.SetForbidden(false,false);
            var loot=ThingMaker.MakeThing(D("Plasteel"));Req(raider.inventory.innerContainer.TryAdd(loot),"seed loot");
            stove.fireTicks=0;
            stove.autoFeed=true;
            Req(!stove.Accepts(meat,true) && stove.Accepts(body,true),"auto default filter");
            stove.FuelFilter.SetAllow(meat.def,true);
            Req(stove.Accepts(meat,true),"wild animal opt in");
            meat.SetForbidden(true,false);
            stove.takeForbiddenEnemies=true;
            Req(!stove.CanFetch(meat,pawn,true),"forbidden wildlife");
            stove.takeForbiddenEnemies=false;
            stove.stoke=false; Req(feed.JobOnThing(pawn,stove)==null,"sealed auto");stove.stoke=true;
            stove.fireTicks=Building_AlchemyFurnace.FireCapacity-power+1;
            Req(feed.JobOnThing(pawn,stove)==null,"extra corpse when almost full");
            stove.fireTicks=0;
            body.SetForbidden(true,false);Req(feed.JobOnThing(pawn,stove)==null,"forbidden auto");body.SetForbidden(false,false);
            stove.FuelFilter.SetAllow(body.def,false);Req(feed.JobOnThing(pawn,stove)==null,"filter");
            stove.FuelFilter.SetAllow(body.def,true);
            meat.SetForbidden(false,false);
            Req(stove.Queue(meat) && feed.JobOnThing(pawn,stove)?.targetA.Thing==meat,"manual priority");
            stove.Cancel();
            meat.Destroy();
            var job=feed.JobOnThing(pawn,stove);
            Req(job?.def.defName=="YJZ_AutoFuelAlchemy" && job.targetA.Thing==body && stove.Offering==null,"read-only auto scan");
            pawn.jobs.StartJob(job,JobCondition.InterruptForced);
            Req(pawn.carryTracker.CarriedThing==body,"auto carry "+pawn.CurJob);
            stove.autoFeed=false;
            for(int j=0;j<5 && pawn.CurJob==job;j++) pawn.jobs.curDriver.DriverTick();
            Req(stove.fireTicks==0 && body.Spawned && !body.Destroyed && !loot.Destroyed,"auto cancel while carrying");
            body.SetForbidden(false,false);
            stove.autoFeed=true;
            job=feed.JobOnThing(pawn,stove);
            Req(job?.targetA.Thing==body,"auto restart");
            pawn.jobs.StartJob(job,JobCondition.InterruptForced);
            for(int j=0;j<150 && pawn.CurJob==job;j++) pawn.jobs.curDriver.DriverTick();
            Req(stove.fireTicks==power && body.Destroyed && loot.Spawned && stove.Offering==null,$"auto finish {pawn.CurJob} fuel={stove.fireTicks}/{power} destroyed={body.Destroyed} dropped={loot.Spawned} active={stove.autoFeed} at={body.Position}");
            Say("PASS automated pickup, filters, reserve room, manual priority, cancel in transit, delivery and loot");
        }

        static void CheckFireSettings()
        {
            var file=Path.Combine(dir,"legacy-fire.xml");
            Building_AlchemyFurnace ReadSettings()
            {
                var other=new Building_AlchemyFurnace{def=stove.def,autoFeed=false};
                Scribe.loader.InitLoading(file);
                other.ExposeFeedOptions();
                Scribe.loader.FinalizeLoading();
                return other;
            }
            Scribe.saver.InitSaving(file,"fire");
            ThingFilter untouched=null;
            Scribe_Deep.Look(ref untouched,"yjzFuelFilter");
            Scribe.saver.FinalizeSaving();
            var old=ReadSettings();
            Req(old.autoFeed && !old.takeForbiddenEnemies,"legacy untouched furnace");
            old.autoFeed=false;
            Scribe.saver.InitSaving(file,"fire");
            old.ExposeFeedOptions();
            Scribe.saver.FinalizeSaving();
            Req(!ReadSettings().autoFeed,"auto off did not persist");
            var filter=old.FuelFilter;
            filter.SetAllow(D("Muffalo").race.corpseDef,true);
            Scribe.saver.InitSaving(file,"fire");
            Scribe_Deep.Look(ref filter,"yjzFuelFilter");
            Scribe.saver.FinalizeSaving();
            var configured=ReadSettings();
            Req(!configured.autoFeed && configured.FuelFilter.Allows(D("Muffalo").race.corpseDef),"old filter");
            Say("PASS untouched old furnace auto-on, explicit off saved, old custom filter and opt-out retained");
        }

        static void FireTests()
        {
            CheckFireSettings();
            var feed=DefDatabase<WorkGiverDef>.GetNamed("YJZ_HaulAlchemyFuel").Worker as WorkGiver_FuelAlchemy;
            var enemy=Enemy("Colonist",Faction.OfAncientsHostile);enemy.Kill(null);
            var body=enemy.Corpse;
            body.SetForbidden(false,false);
            int power=Building_AlchemyFurnace.Fuel(body);
            Req(power>0 && stove.autoFeed && feed.JobOnThing(pawn,stove)?.targetA.Thing==body,"auto default");
            stove.autoFeed=false;
            Req(feed.JobOnThing(pawn,stove)==null,"disabled "+power);
            stove.fireTicks=Building_AlchemyFurnace.FireCapacity;
            Req(!stove.Queue(body),"full");
            stove.fireTicks=0;
            var rot=body.TryGetComp<CompRottable>();
            rot.RotProgress=rot.PropsRot.TicksToRotStart+5;
            Req(Math.Abs(2*Building_AlchemyFurnace.Fuel(body)-power)<=1,"rot");
            rot.RotProgress=rot.PropsRot.TicksToDessicated+5;
            Req(!stove.Queue(body),"dry");
            body.SetForbidden(true,false);
            Req(stove.ManualFuelProblem(body)?.Contains("白骨")==true,"a dry body cannot be fixed by unforbidding");
            stove.autoFeed=true;
            Req(stove.FeedStatus().Contains("白骨")&&!stove.HasCandidate(),"report dry remains before forbidden marks");
            stove.autoFeed=false;
            rot.RotProgress=0;
            Req(stove.ManualFuelProblem(body)?.Contains("禁用")==true,"recoverable forbidden mark on fresh remains");
            body.SetForbidden(false,false);
            Req(stove.ManualFuelProblem(body)==null,"fresh unmarked corpse has no manual rejection");
            Say("PASS fuel explanations for dry, forbidden, and available remains");
            var owned=Enemy("Colonist",Faction.OfPlayer);owned.Kill(null);
            Req(owned.Corpse!=null && Building_AlchemyFurnace.Fuel(owned.Corpse)==0,"own corpse");
            owned.Corpse.Destroy();
            var machine=Enemy("Mech_Scyther",Faction.OfAncientsHostile);machine.Kill(null);
            Req(Building_AlchemyFurnace.Fuel(machine.Corpse)==0,"machine");
            machine.Corpse?.Destroy();
            var animal=Enemy("Muffalo",null);animal.Kill(null);
            Req(Building_AlchemyFurnace.Fuel(animal.Corpse)>0,"animal");
            animal.Corpse.Destroy();
            Say("PASS full, rot, dry, own faction, mech and animal");
            body.SetForbidden(true,false);Req(!stove.Queue(body),"forbidden");body.SetForbidden(false,false);
            Req(stove.Queue(body),"queue");stove.Cancel();Req(feed.JobOnThing(pawn,stove)==null,"cancel");
            body.DeSpawn();GenSpawn.Spawn(body,stove.InteractionCell,map);
            body.SetForbidden(false,false);
            pawn.Position=stove.InteractionCell;pawn.Notify_Teleported();
            var loot=ThingMaker.MakeThing(D("Gold"));loot.stackCount=7;enemy.inventory.innerContainer.TryAdd(loot);
            Req(stove.Queue(body),"requeue");
            var job=feed.JobOnThing(pawn,stove);
            Req(job!=null && job.targetA.Thing==body,"haul job");
            pawn.jobs.StartJob(job,JobCondition.InterruptForced);
            Req(pawn.carryTracker.CarriedThing==body,"pickup");
            stove.Cancel();
            for(int j=0;j<5 && pawn.CurJob==job;j++) pawn.jobs.curDriver.DriverTick();
            Req(stove.fireTicks==0 && body.Spawned && !body.Destroyed && !loot.Destroyed,"interrupt");
            body.SetForbidden(false,false);
            Req(stove.Queue(body),"restart after interrupt");
            job=feed.JobOnThing(pawn,stove);
            Req(job!=null,"new job after interrupt");
            pawn.jobs.StartJob(job,JobCondition.InterruptForced);
            for(int j=0;j<150 && pawn.CurJob==job;j++) pawn.jobs.curDriver.DriverTick();
            Req(stove.fireTicks==power && body.Destroyed && loot.Spawned,"feed "+stove.fireTicks+" "+body.Destroyed+" "+loot.Spawned+" "+pawn.CurJob);
            Say("PASS manual corpse job and inventory "+power);
            AutoFeedTest(feed);
            stove.fireTicks=power;
            var tick=(Action)AccessTools.Method(typeof(Building_AlchemyFurnace),"Tick").CreateDelegate(typeof(Action),stove);
            tick();Req(stove.fireTicks==power,"idle fuel");
            var recipe=stove.def.AllRecipes.Single(v=>v.defName=="YJZ_RefineLingqi");
            var bill=(Bill_Autonomous)recipe.MakeNewBill();stove.BillStack.AddBill(bill);
            bill.Notify_DoBillStarted(pawn);bill.Notify_BillWorkFinished(pawn);
            bill.suspended=true;tick();Req(bill.formingTicks==25000 && stove.fireTicks==power,"suspended");
            bill.suspended=false;stove.stoke=false;tick();Req(bill.formingTicks==24999 && stove.fireTicks==power,"off");
            stove.stoke=true;tick();Req(bill.formingTicks==24997 && stove.fireTicks==power-1,"double "+bill.formingTicks);
            stove.fireTicks=15000;
            Req(stove.TimeLeft==12499,"ETA");
            var next=Enemy("Colonist",Faction.OfAncientsHostile);next.Kill(null);
            next.Corpse.SetForbidden(false,false);Req(stove.Queue(next.Corpse),"pending");
            stove.takeForbiddenEnemies=true;
            Say("PASS automatic/paused/empty/boost, ETA "+stove.GetInspectString());
            Find.Selector.ClearSelection();Find.Selector.Select(stove);
            Find.CameraDriver.SetRootPosAndSize(stove.DrawPos,11);
        }

        static void CheckNaturalHauling(Corpse body)
        {
            // No designated corpse, ordered job or direct driver calls. Watch normal work selection and travel.
            body.SetForbidden(false,false);
            var haul=DefDatabase<WorkTypeDef>.GetNamed("Hauling");
            pawn.workSettings?.SetPriority(haul,0);
            pawn.Position=WorkCell(90,104);pawn.Notify_Teleported();
            Pawn worker=null;
            for(int k=0;k<10;k++){
                worker=Enemy("Colonist",Faction.OfPlayer);
                if(!worker.WorkTypeIsDisabled(haul) && !worker.Downed)break;
                worker.Destroy();worker=null;
            }
            Req(worker!=null && body.Position.DistanceToSquared(stove.InteractionCell)>16,"haul test map");
            worker.Position=WorkCell(86,96);worker.Notify_Teleported();
            worker.workSettings.EnableAndInitialize();
            foreach(var w in DefDatabase<WorkTypeDef>.AllDefsListForReading)
                if(!worker.WorkTypeIsDisabled(w))worker.workSettings.SetPriority(w,w==haul?1:0);
            for(int h=0;h<24;h++)worker.timetable.SetAssignment(h,TimeAssignmentDefOf.Work);
            foreach(var cell in GenAdj.AdjacentCells.Select(d=>stove.InteractionCell+d).Append(stove.InteractionCell))
                if(cell.GetItemCount(map)==0 && cell.GetEdifice(map)==null)
                    GenSpawn.Spawn(ThingMaker.MakeThing(D("Steel")),cell,map);
            var inspector=new JobGiver_Work().TryIssueJobPackage(worker,default).Job;
            Req(inspector?.def.defName=="YJZ_AutoFuelAlchemy" && !inspector.playerForced && inspector.targetA.Thing==body,
                "work order "+inspector+" active="+stove.NeedsFuel);
            if(worker.CurJob!=null) worker.jobs.EndCurrentJob(JobCondition.InterruptForced,false);
            bool took=false,walked=false;
            var start=body.Position;
            for(int j=0;j<1500 && !body.Destroyed;j++){
                Find.TickManager.DoSingleTick();
                if(worker.carryTracker.CarriedThing!=body)continue;
                took|=worker.CurJobDef?.defName=="YJZ_AutoFuelAlchemy" && !worker.CurJob.playerForced;
                walked|=worker.Position.DistanceToSquared(start)>9;
            }
            Req(took && walked && body.Destroyed && stove.fireTicks>0,
                $"natural delivery picked={took} walked={walked} worker={worker.CurJob} remaining={stove.fireTicks} position={worker.Position}");
            Say("PASS crowded hearth: normal hauler selected stove autonomously, retrieved distant body, walked and stoked "+stove.fireTicks);
            // Competing jobs and a colonist with hauling set below other work.
            var urgent=DefDatabase<WorkGiverDef>.GetNamed("YJZ_PriorityAlchemyFuel").Worker;
            stove.ActiveBill.suspended=false;
            stove.fireTicks=6*GenDate.TicksPerHour;
            Req(urgent.ShouldSkip(worker),"too early to rush");
            stove.fireTicks--;
            Req(stove.Urgent,"low fire priority");
            foreach(var w in DefDatabase<WorkTypeDef>.AllDefsListForReading)
                if(!worker.WorkTypeIsDisabled(w))worker.workSettings.SetPriority(w,w==haul?4:1);
            var raider=Enemy("Colonist",Faction.OfAncientsHostile);
            raider.Kill(null);var marked=raider.Corpse;marked.SetForbidden(true,false);
            stove.takeForbiddenEnemies=false;
            Req(!stove.CanFetch(marked,worker,true) && !stove.Accepts(marked,true),"forbidden opt out");
            stove.takeForbiddenEnemies=true;
            Req(!urgent.ShouldSkip(worker),"missed marked enemy");
            var priorityJob=new JobGiver_Work().TryIssueJobPackage(worker,default).Job;
            Req(priorityJob?.targetA.Thing==marked && priorityJob.workGiverDef==urgent.def &&
                marked.IsForbidden(Faction.OfPlayer),"priority over other work "+priorityJob?.workGiverDef);
            Req(!pawn.workSettings.WorkGiversInOrderNormal.Contains(urgent),"disabled Hauling override");
            Say("PASS urgent below six hours despite low hauling rank, disabled haulers skipped, mark unchanged");
            if(worker.CurJob!=null)worker.jobs.EndCurrentJob(JobCondition.InterruptForced,false);
            Req(stove.DispatchNow() && !stove.DispatchNow(),"one-click dispatch / dedup: "+worker.CurJob+" "+stove.FeedStatus());
            for(int j=0;j<1500 && !marked.Destroyed;j++) Find.TickManager.DoSingleTick();
            Req(marked.Destroyed,"immediate delivery "+worker.CurJob);
            Say("PASS one-click dispatch selected carrier and forbidden enemy, no duplicates");
            worker.Destroy();stove.takeForbiddenEnemies=false;stove.fireTicks=0;
            var machine=Enemy("YJZ_Shenji",Faction.OfPlayer);
            machine.Position=WorkCell(86,96);machine.Notify_Teleported();
            machine.TryGetComp<CompYunjianziShenji>().BindTo(pawn);
            var insect=Enemy("Megaspider",Faction.OfInsects);insect.Kill(null);
            var target=insect.Corpse;
            target.SetForbidden(false,false);
            Req(stove.Accepts(target,true),"default insect selection "+target);
            Say($"SHENJI control={machine.IsColonyMech} mode={machine.GetMechWorkMode()} priority={machine.workSettings?.GetPriority(haul)} job={machine.CurJob}");
            if(machine.CurJob!=null)machine.jobs.EndCurrentJob(JobCondition.InterruptForced,false);
            bool machineDelivered=false;
            for(int j=0;j<1900 && !target.Destroyed;j++){
                Find.TickManager.DoSingleTick();
                if(machine.carryTracker.CarriedThing==target && machine.CurJob?.playerForced==false)machineDelivered=true;
            }
            Req(target.Destroyed && machineDelivered && stove.fireTicks>0,
                $"mech job={machine.CurJob} bill={stove.ActiveBill?.State} priority={machine.workSettings?.GetPriority(haul)} driver={stove.FeedStatus()}");
            Say("PASS Shenji picked up insect and refueled automatically "+stove.fireTicks);
        }

        static void AlchemyFrames()
        {
            frame++;
            if(stage==51){
                if(frame==7){
                    Messages.Clear();
                    Req(InspectPaneUtility.OpenTab(typeof(ITab_AlchemyFuel))!=null,"fuel table UI");
                }
                if(frame==16)ScreenshotTaker.TakeNonSteamShot("auto-feed");
                if(frame==23){ savedWashCount=c.WornRobe.washes; GameDataSaveLoader.SaveGame("AlchemyAudit");stage=52;frame=0;GameDataSaveLoader.LoadGame("AlchemyAudit"); }
            }else if(frame>15){
                map=Find.CurrentMap;pawn=map.mapPawns.AllPawnsSpawned.Single(p=>p.thingIDNumber==tid);
                c=pawn.TryGetComp<CompYunjianziCultivation>();stove=(Building_AlchemyFurnace)map.listerThings.ThingsOfDef(D("YJZ_AlchemyFurnace")).Single();
                Say($"RELOAD medicine={c.zuowangTicks} fire={stove.fireTicks} offering={stove.Offering} bill={stove.ActiveBill?.formingTicks} t={Find.TickManager.TicksGame}");
                int elapsed=15000-stove.fireTicks;
                Req(stove.takeForbiddenEnemies && stove.autoFeed && stove.FuelFilter.Allows(D("Muffalo").race.corpseDef),"auto save");
                VerifyCuts();
                Req(c.WornRobe.washes==savedWashCount,"wash count after reload");
                Req(c.zuowangTicks==6120 && elapsed>=0 && elapsed==Find.TickManager.TicksGame-60000 && stove.Offering!=null && stove.ActiveBill?.formingTicks==24997-2*elapsed,"save");
                var savedCorpse=stove.Offering;
                stove.Cancel();
                var tick=(Action)AccessTools.Method(typeof(Building_AlchemyFurnace),"Tick").CreateDelegate(typeof(Action),stove);
                for(int i=elapsed;i<12499;i++)tick();
                Req(stove.ActiveBill==null && stove.fireTicks==2502,"completion balance "+stove.fireTicks);
                Say("PASS save/load, exact finish, unspent fire");
                var sample=stove.def.AllRecipes.First();
                var test=(Bill_Autonomous)sample.MakeNewBill();
                stove.BillStack.AddBill(test);
                test.Notify_DoBillStarted(pawn);test.Notify_BillWorkFinished(pawn);
                stove.fireTicks=2;
                int duration=sample.formingTicks;
                Req(stove.TimeLeft==duration-2,"partial ETA");
                tick();tick();tick();Req(test.formingTicks==duration-5 && stove.fireTicks==0,"partial fire");
                Say("PASS partial fire rolls over to normal");
                test.suspended=true;
                CheckNaturalHauling(savedCorpse);
                Say("PASS ALCHEMY");done=true;Application.Quit();
            }
        }
    }
}
