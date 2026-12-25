using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // -YJZPracticeAudit -YJZAffixAudit, isolated save folder only.
    internal static partial class PracticeRuntime
    {
        private static int AffixCard(Stitch s)=>4*(int)s+Insight.Grade((int)s);
        private static int[] pendingSword,pendingRobe;
        private static void AuditDraft()
        {
            int draws=0;
            var old=Text.Font;
            for(int i=0;i<RobePath.TraitCount;i++)
            {
                var x=Insight.For(i);
                if(x!=null && (int)x.id!=i)throw new Exception("index "+i);
                BookInk.TraitIcon(i,false);
                foreach(int power in new[]{1,3,16,96})
                {
                    Text.Font=GameFont.Small;
                    string line=RobeWindow.EffectLines(CompCloudWardrobe.Explain(i,power),170);
                    Text.Font=GameFont.Tiny;
                    if(string.IsNullOrEmpty(line) || Text.CalcHeight(line,170)>63)
                        throw new Exception("fit "+i+" "+line+" "+Text.CalcHeight(line,170));
                    CompCloudWardrobe.Detail(new RobePath(),i,power);
                }
            }
            Text.Font=old;
            Check(CompCloudWardrobe.Titles.Distinct().Count()==RobePath.TraitCount,"unique titles and compact cards "+RobePath.TraitCount+" x 4");
            var dist=new int[4];
            for(int group=0;group<=4;group++)
            for(int k=0;k<48;k++)
            {
                var p=new RobePath{xp=250000,finePicks=group<4 && (k%2)==0?50:0};
                p.Bind(k%3==0 ? 0 : k%3==1 ? 2 : 31,group);
                void Valid(int[] h,int min)
                {
                    draws++;
                    if(h.Length!=3 || h.Select(v=>v/4).Distinct().Count()!=3 ||
                       h.Any(v=>!p.Eligible(v) || v%4<min || RobePath.Blade(v/4)!=(group==4)))
                        throw new Exception("bad hand "+group+" "+k+" "+p.picks.Count+" "+string.Join(",",h));
                }
                for(int j=0;j<50;j++)
                {
                    int seed=k*739+99;
                    int[] h=p.Hand(group,seed,group==4?k*2:-1);
                    Valid(h,p.finePicks>0?3:1);
                    if(group<4)
                    {
                        var guided=CompCloudWardrobe.GuideCards(p,h,(Infusion)(1<<(j%3)));
                        Valid(guided,p.finePicks>0?3:1);
                        for(int i=0;i<3;i++)
                            if(h[i]%4!=guided[i]%4 || RobePath.School(h[i]/4)!=RobePath.School(guided[i]/4))throw new Exception("guide");
                    }
                    if(!p.Acquire(h[j%3]) || p.Acquire(h[j%3]))throw new Exception("acquire");
                    if(group<4 && j%10==9)
                    {
                        int original=p.picks.Last();
                        var wash=p.Hand(group,seed,replacing:original);
                        Valid(wash,original%4);
                        Valid(CompCloudWardrobe.GuideCards(p,wash,Infusion.Bloom,original),original%4);
                    }
                }
            }
            var fresh=new RobePath();
            for(int i=1;i<=2000;i++)foreach(int v in fresh.Hand(2,i))dist[RobePath.School(v/4)]++;
            Check(dist[2]>4600 && dist[2]<5000,"80:10:10 "+string.Join("/",dist));
            Check(draws>20000,"fixed tiers, no repeats, full brocade, infusion, wash, 50 levels, all paths "+draws);
            for(int cap=10;cap<=50;cap+=10)
            {
                var cut=new RobePath{xp=250000};
                cut.Bind(31,0);
                for(int i=0;i<50;i++)cut.Acquire(cut.Hand(1,cap)[1]);
                if(BookChoices.Left(cut,cap)!=0 || cut.picks.Count!=50 ||
                   cut.picks.Count(v=>cut.Power((Stitch)(v/4),cap)>0)!=cap)throw new Exception("realm "+cap);
            }
            Check(true,"all five realm cutoffs validated");
            var legacy=new RobePath{xp=900,picks=new List<int>{25,27,25}};
            legacy.Bind(0,0);
            Check(legacy.picks.SequenceEqual(new[]{27}) && legacy.Returned==2 && legacy.Level==3,"legacy best kept + two refunds");
        }

        static bool AffixAudit()
        {
            if(phase==0)
            {
                Setup();c.RealmHediff.Severity=5;
                pawn.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(YJZDefOf.YJZ_Weapon_Zhuxie));
                AuditDraft();
                c.ProbeInsights(mech);
                Note("PASS 50+50 stress, 81 effect records, physical thunder cast, five path synergies, shield stacking, blink, pity and mech");
                c.ClearDaoChoices();
                c.LearnFixture(YunjianziSkills.ArrayCore,YunjianziSkills.FireVolley);
                var r=c.WornRobe;var z=c.Blade;
                Check(c.OwnedPaths==3,"selected paths only");
                z.path=new RobePath{xp=RobePath.Cost(6)};
                z.grades=Enumerable.Repeat(90,6).ToList();z.merit=CompZhuxie.Cost(6);
                z.path.picks.AddRange(new[]{Stitch.SkyHook,Stitch.CloudGate,Stitch.AshFall}.Select(AffixCard));
                z.slots[0]=0;
                z.path.Pulse(Stitch.SkyHook,true).misses=2;
                for(int i=0;i<10;i++)
                {
                    var p=r.PathAt(i);p.picks.Clear();p.returns.Clear();p.xp=RobePath.Cost(8);p.finePicks=2;
                    p.picks.AddRange(new[]{Stitch.ThunderDrum,Stitch.Wall,Stitch.Charcoal}.Select(AffixCard));
                }
                r.washes=2;
                var spare=r.PathAt(9);
                spare.washSlot=0;spare.washOld=spare.picks[0];
                spare.washCards=spare.Hand(3,122,replacing:spare.washOld).ToList();
                Check(r.BeginWash(pawn,r.Cut,1,AffixCard(Stitch.Wall)),"pending paid wash");
                r.Active.washCards[0]=AffixCard(Stitch.SpringWind);
                Dose(AlchemyPillEffect.Daoyuan);
                Check(c.OwnedPaths==0 && z.path.Returned==2 && z.path.picks.Count==1 && z.slots[0]==0,"pill removes both sword links, preserves seal");
                Check(Enumerable.Range(0,10).All(i=>r.PathAt(i).Returned==2 && r.PathAt(i).picks.SequenceEqual(new[]{AffixCard(Stitch.Wall)})),"pill refunds all ten cuts");
                Check(r.Active.Washing && r.Active.washSlot==0 && r.Active.washCards.All(v=>r.Active.Eligible(v)) && r.washes==2 && !spare.Washing,"invalidated hand refreshed, lost target returns paid wash");
                Check(r.FinishWash(pawn,r.Cut,r.Active.washRoll,0),"retain original");
                pendingSword=z.Cards;pendingRobe=r.Cards;
                Check(pendingSword.Concat(pendingRobe).All(v=>v%4==3 && Insight.For(v/4)?.dao==null),"fresh gold choices without stale path");
                Save(1,"Affix");return false;
            }
            if(phase==1)
            {
                Bind();var r=c.WornRobe;var z=c.Blade;
                Check(z.path.Returned==2 && z.Cards.SequenceEqual(pendingSword) && r.Cards.SequenceEqual(pendingRobe) && r.Active.Returned==2,"reloaded offers and free picks");
                Check(z.path.Odds(Insight.For((int)Stitch.SkyHook))==75,"75% pity persisted");
                var weapon=pawn.equipment.Primary;pawn.equipment.Remove(weapon);
                Check(!z.Learn(z.Cards[0],50) && z.path.Returned==2,"unarmed cannot claim");
                pawn.equipment.AddEquipment(weapon);
                Check(z.Learn(pendingSword[0],50) && !z.Learn(pendingSword[0],50) && z.path.Returned==1,"equipped, refund claimed once");
                Check(r.Pick(pendingRobe[0]) && !r.Pick(pendingRobe[0]) && r.Active.finePicks==2 && r.Active.Returned==1,"free robe reclaim preserves brocade");
                c.LearnFixture(YunjianziSkills.FireVolley);
                var garment=(Apparel)r.parent;
                r.Active.picks.Add(AffixCard(Stitch.Charcoal));
                pawn.apparel.Remove(garment);Dose(AlchemyPillEffect.Daoyuan);
                c.LearnFixture(YunjianziSkills.FireVolley);
                pawn.apparel.Wear(garment,true);
                Check(!c.WornRobe.Active.picks.Contains(AffixCard(Stitch.Charcoal)) && r.Active.Returned==2,"removed before wash, same path relearned before re-equip");
                foreach(var w in Find.WindowStack.Windows.Where(w=>w.forcePause).ToList())Find.WindowStack.TryRemove(w,false);
                z.slots[0]=-1;
                z.seed=Enumerable.Range(1,30000).First(i=>z.path.Hand(4,i,z.NextGrade).Contains(AffixCard(Stitch.AshFall)));
                ShowBook(2,true);return false;
            }
            if(phase==2){ScreenshotTaker.TakeNonSteamShot("affix-sword");phase=3;frame=0;return false;}
            if(phase==3){sampleBook.Close();ShowBook(4,false);return false;}
            if(phase==4){ScreenshotTaker.TakeNonSteamShot("affix-robe");phase=5;frame=0;return false;}
            return true;
        }
    }

    public sealed partial class CompYunjianziShenji
    {
        internal void TestCell(bool broken){shield=0;shieldBrokenUntil=broken?HolyLight.Now+600:0;}
    }

    public sealed partial class CompYunjianziCultivation
    {
        // Exercise each record through the real dispatcher. Supply legal
        // preconditions, then force only the last roll of its pity sequence.
        internal void ProbeRecords(Pawn unit,Pawn ally,Pawn enemy,Pawn second)
        {
            var r=WornRobe;var z=Blade;int now=HolyLight.Now;
            var fails=new List<string>();
            float oldEnergy=cultivatedEnergyMax;
            cultivatedEnergyMax=100;
            var gear=unit.TryGetComp<CompYunjianziShenji>();
            var peer=BoundShenji().First(p=>p!=unit).TryGetComp<CompYunjianziShenji>();
            var flights=Pawn.Map.GetComponent<MapComponent_BladeFlight>().flights;
            void Wound(Pawn p)
            {
                if(!Injuries(p).Any())p.health.AddHediff(HediffDefOf.Cut,p.RaceProps.body.corePart).Severity=4;
            }
            foreach(var x in Insight.All)
            {
                var path=x.school==4?z.path:r.Active;
                z.path.picks.Clear();r.Active.picks.Clear();
                path.picks.Add(4*(int)x.id+x.grade);
                path.ForgetPulse(x.id);path.chain=2;path.cadence=2;
                path.BeginMedicine(now);
                var pulse=path.Pulse(x.id,true);
                pulse.misses=99/x.chance+1;
                Energy=x.condition==When.FullMana ? 100 : 10;
                Shield=x.condition==When.FullWard ? ShieldMax : 0;
                blinkReadyTick=nextWave=swordRainNextChargeTick=now+600;
                rainEarliest=blinkEarliest=now+30;
                swordRainCharges=0;
                bool broken=x.effect is Gift.Restart or Gift.GroupBoot or Gift.Pull;
                gear.TestCell(broken);peer.TestCell(broken);
                Wound(Pawn);Wound(unit);Wound(ally);
                z.mark=enemy;z.brandUntil=now+300;
                enemy.Position=Pawn.Position+IntVec3.East*(x.condition==When.Far?9:1);
                second.Position=Pawn.Position+IntVec3.East*(x.condition==When.Alone?11:2);
                var target=x.at==Omen.Machine?unit:enemy;
                if(x.condition==When.Moving)Pawn.pather.StartPath(Pawn.Position+IntVec3.North*4,Verse.AI.PathEndMode.OnCell);
                else Pawn.pather.StopDead();
                if(x.condition==When.Finish)
                {
                    // Health is a read-only game aggregate. Check this record
                    // directly here rather than maiming the enemy fixture.
                    var ev=new Moment{at=x.at,target=target};float ratio=1;
                    if(!Manifest(ev,x,path,pulse,ref ratio))fails.Add(x.name);
                }
                else
                {
                    InvokeTraits(x.at,target,value:x.at==Omen.Fire?3:60,room:35,evil:true,wave:new[]{enemy},shooter:unit);
                    if(pulse.misses!=0)fails.Add(x.name);
                }
                if(flights.Any(f=>f.damage<=0 || f.owner!=Pawn))fails.Add(x.name+" flight");
                flights.Clear();
                path.ForgetPulse(x.id);
            }
            Pawn.pather.StopDead();cultivatedEnergyMax=oldEnergy;
            z.path.picks.Clear();r.Active.picks.Clear();z.mark=null;
            if(fails.Count>0)throw new Exception("unfired "+string.Join(",",fails));
        }

        internal void LearnFixture(params string[] skills)
        {
            foreach(var id in skills){
                if(!learnedSkills.Contains(id))learnedSkills.Add(id);
                SelectNodePath(YunjianziSkills.Get(id));
            }
            SyncInsights();
        }
        internal void ProbeInsights(Pawn unit)
        {
            LearnFixture(YunjianziSkills.ArrayCore,YunjianziSkills.FireVolley,YunjianziSkills.Wave,YunjianziSkills.WindOrder,YunjianziSkills.Resonance,YunjianziSkills.ShenjiShield);
            var r=WornRobe;var z=Blade;
            var f=Pawn.Map.GetComponent<MapComponent_BladeFlight>().flights;
            void Assert(bool ok,string what){if(!ok)throw new Exception("combat "+what);}
            void Equip(params Stitch[] ids)
            {
                z.path.picks.Clear();r.Active.picks.Clear();
                z.path.xp=r.Active.xp=250000;
                foreach(var id in ids)
                    (RobePath.Blade((int)id)?z.path:r.Active).picks.Add(4*(int)id+Insight.Grade((int)id));
            }
            Assert(OwnedPaths==31,"mask");
            Equip(Stitch.CloudGate,Stitch.ThunderDrum);
            int now=HolyLight.Now;
            arrayBlinkReadyTick=now+600;
            OpenThunderDomain();
            Assert(f.Count==4 && arrayBlinkReadyTick==now+240 && domainEndTick==now+4200,"actual thunder domain");
            Equip(Stitch.AshFall,Stitch.Charcoal);
            orbitStars=0;
            InvokeTraits(Omen.Fire,point:Pawn.DrawPos,value:4);
            Assert(f.Count==8 && orbitStars==2,"fire");
            var enemy=PawnGenerator.GeneratePawn(PawnKindDef.Named("YJZ_Entity_"+YunjianziEntities.Ids[0]),Faction.OfEntities);
            GenSpawn.Spawn(enemy,Pawn.Position+IntVec3.East*2,Pawn.Map);
            Equip(Stitch.StormEye,Stitch.SpringWind);
            InvokeTraits(Omen.Wind,enemy);
            Assert(f.Count==11,"wind");
            Equip(Stitch.PrayerBell,Stitch.GoldenChoir);
            InvokeTraits(Omen.Holy);
            Assert(f.Count>11 && enemy.stances.stunner.Stunned,"holy");
            int n=f.Count;
            Equip(Stitch.TideBlades,Stitch.TideShell);
            InvokeTraits(Omen.Water,wave:new[]{enemy});
            Assert(f.Count==n+1,"water");
            Equip(Stitch.SkyHook);
            var state=z.path.Pulse(Stitch.SkyHook,true);state.misses=3;
            OnSwordTouch(enemy);
            Assert(state.ready==now+300 && state.misses==0,"pity guaranteed");
            OnSwordTouch(enemy);
            Assert(state.misses==0,"cooldown");
            Equip(Stitch.Grace,Stitch.StillLake,Stitch.Moss);
            RobePractice(2500,1);
            r.Active.Pulse(Stitch.Moss,true).misses=4;
            float ratio=InvokeTraits(Omen.Hurt,enemy,value:90);
            Assert(Math.Abs(ratio-.595f)<.001f,"charge and chance stack "+ratio);
            Assert(Math.Abs(InvokeTraits(Omen.Hurt,enemy,value:90)-1)<.001f,"no retrigger");
            Equip(Stitch.Fuel);
            Energy=0;
            r.Active.Pulse(Stitch.Fuel,true).misses=3;
            unit.TryGetComp<CompYunjianziShenji>().WeaveHit(15);
            Assert(Energy>0,"mech damage restores master");
            Equip(Stitch.Doorway,Stitch.WindWheel);
            n=f.Count;
            z.path.Pulse(Stitch.WindWheel,true).misses=1;
            RiftFollow(Pawn.DrawPos,enemy.DrawPos);
            Assert(f.Count==n+2,"blink x2");
            f.Clear();
            LearnFixture(YunjianziSkills.ShenjiPairControl,YunjianziSkills.ShenjiDualControl);
            new ScenPart_YunjianziStartingShenji().GrantAt(Pawn,Pawn.Position+IntVec3.North*2);
            unit.Position=Pawn.Position+IntVec3.North;
            var ally=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
            GenSpawn.Spawn(ally,Pawn.Position+IntVec3.West,Pawn.Map);
            var second=PawnGenerator.GeneratePawn(enemy.kindDef,Faction.OfEntities);
            GenSpawn.Spawn(second,Pawn.Position+IntVec3.South,Pawn.Map);
            ProbeRecords(unit,ally,enemy,second);
            Equip(Stitch.Doorway,Stitch.WindWheel,Stitch.SwordTomb,Stitch.CloudGate,Stitch.SkyWell);
            foreach(var artifact in Insight.All.Where(i=>i.school==4 && !z.path.picks.Any(card=>card/4==(int)i.id)))
                z.path.picks.Add(4*(int)artifact.id+artifact.grade);
            foreach(var artifact in Insight.All.Where(i=>i.school!=4))r.Active.picks.Add(4*(int)artifact.id+artifact.grade);
            while(z.path.picks.Count<50)z.path.Acquire(z.Cards[0]);
            while(r.Active.picks.Count<50)r.Active.Acquire(r.Cards[0]);
            int before=HolyLight.Now;
            for(int i=0;i<120;i++)
            {
                Find.TickManager.DebugSetTicksGame(before+i*5);
                OnSwordTouch(enemy);ShadowFollow(enemy);RainFollow(enemy.DrawPos);
                RiftFollow(Pawn.DrawPos,enemy.DrawPos);
                float fraction=InvokeTraits(Omen.Hurt,enemy,value:80);
                InvokeTraits(Omen.Cast,value:35,room:28);
                if(fraction<.399f || fraction>1 || Energy<0 || Energy>EnergyMax || Shield<0 || Shield>ShieldMax ||
                    f.Count>MapComponent_BladeFlight.MaxFlights)throw new Exception("late-game cap");
                f.RemoveAll(v=>v.end<=HolyLight.Now);
            }
            f.Clear();
            second.Destroy();enemy.Destroy();
            Equip();
        }
    }
}
