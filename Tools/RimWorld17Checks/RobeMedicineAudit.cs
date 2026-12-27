using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal static partial class RobeAudit
    {
        static int[] medicineHand;
        static readonly Stitch[] medicinal = Enumerable.Range((int)Stitch.GoldThread,9).Select(x=>(Stitch)x).ToArray();
        static void Dose(string id, bool ok=true)
        {
            var pill=Place<Thing>(D(id),85,105);
            pill.stackCount=2;pill.SetForbidden(false,false);
            pill.TryGetComp<CompUsable>().UsedBy(pawn);
            Req(pill.stackCount==(ok?1:2),"wrong use "+id);
            pill.Destroy();
        }

        static MedicineTraces Effects => map.GetComponent<MedicineTraces>();
        static System.Collections.IList Marks => (System.Collections.IList)AccessTools.Field(typeof(MedicineTraces),"marks").GetValue(Effects);
        static void SetEffectTime(float time)=>AccessTools.Field(typeof(MedicineTraces),"clock").SetValue(Effects,time);
        static int Pulses(Stitch kind,Thing target=null)
        {
            int n=0;
            foreach(var mark in Marks)
            {
                var type=mark.GetType();
                if ((Stitch)AccessTools.Field(type,"kind").GetValue(mark)!=kind) continue;
                if (target!=null && AccessTools.Field(type,"target").GetValue(mark)!=target) continue;
                n++;
            }
            return n;
        }

        // A separate, posed comparison after the real combat and save/load checks.
        static Pawn[] display;
        static void SetUpTraces()
        {
            var actors=map.mapPawns.AllPawnsSpawned.Where(a=>a!=pawn && a.Faction==Faction.OfPlayer &&
                !a.Downed && !a.Dead && a.stances?.stunner?.Stunned!=true).OrderBy(a=>a.TryGetComp<CompYunjianziShenji>()!=null?0:1).ToList();
            while(actors.Count<8)actors.Add(Enemy("Colonist",Faction.OfPlayer));
            actors.Insert(6,pawn);
            display=actors.Take(9).ToArray();
            foreach(var extra in map.mapPawns.AllPawnsSpawned.Where(a=>!display.Contains(a)).ToList())
            {extra.Position=WorkCell(105,107);extra.Notify_Teleported();}
            for(int i=0;i<9;i++)
            {
                var a=display[i];a.stances?.stunner?.StopStun();
                a.Position=WorkCell(90+5*(i%3),98-3*(i/3));a.Notify_Teleported();a.Rotation=Rot4.South;
            }
            foreach(var w in Find.WindowStack.Windows.Where(w=>w.forcePause).ToList()){w.forcePause=false;Find.WindowStack.TryRemove(w,false);}
            Find.Selector.ClearSelection();Messages.Clear();
            Find.CameraDriver.SetRootPosAndSize(new Vector3(95.5f,0,95.65f),5.7f);
        }

        static void TraceFrames()
        {
            Messages.Clear();
            if(frame==12)
            {
                SetEffectTime(0);
                for(int i=0;i<9;i++) MedicineTraces.Show(display[i],medicinal[i]);
                Req(Marks.Count==9,"visible comparison");
            }
            if(frame>=12 && frame<=54){
                SetEffectTime(Math.Max(0,(frame-14)/30f));
                if(frame>=14 && frame<=53)
                {
                    AccessTools.Field(typeof(ScreenshotTaker),"suppressMessage").SetValue(null,true);
                    ScreenshotTaker.TakeNonSteamShot("danfx-"+(frame-14).ToString("D3"));
                }
            }
            if(frame==56)
            {
                Req(Marks.Count==0,"expired traces");
                MedicineTraces.Show(display[0],Stitch.GoldThread);
                MedicineTraces.Show(display[0],Stitch.GoldThread);
                Req(Marks.Count==1,"duplicate flash");
                for(int i=0;i<9;i++)for(int j=0;j<9;j++)MedicineTraces.Show(display[i],medicinal[j]);
                Req(Marks.Count==24,"burst limit");
                Say("PASS all nine traces, no floating names, expiry, dedup and burst limit");
                Say("PASS MEDICINE");done=true;Application.Quit();
            }
        }

        static void PrepareMedicine()
        {
            new Harmony("yjz.medicine.shot").Patch(AccessTools.Method(typeof(LearningReadout),"LearningReadoutOnGUI"),
                prefix:new HarmonyMethod(typeof(RobeAudit),nameof(HideLessonsForWeaveShot)));
            Find.CameraDriver.SetRootPosAndSize(new Vector3(94,0,100),13);
            pawn.drafter.Drafted=false;
            c.RealmHediff.Severity=5;
            var p=r.Active;
            p.xp=RobePath.Cost(50);
            p.picks=medicinal.Select(s=>4*(int)s+3).ToList();
            for(int i=0;i<9;i++)
            {
                var id=(int)medicinal[i];
                Req(RobePath.School(id)==1+i/3 && !RobePath.Pools[4].Contains(id) &&
                    BookInk.TraitIcon(id,false)>0 && CompCloudWardrobe.Detail(p,id,1).Length>22,"new trait "+id);
            }
            Req(RobePath.Pools[4].Length==28 && RobePath.Pools[0].Length==63,"catalogue");
            var skills=(List<string>)AccessTools.Field(c.GetType(),"learnedSkills").GetValue(c);
            skills.Add(YunjianziSkills.ShenjiShield);
            Pawn At(string id,Faction faction,int x,int z)
            {
                var a=Enemy(id,faction);a.Position=WorkCell(x,z);a.Notify_Teleported();return a;
            }
            Hediff_Injury Wound(Pawn a,float amount)
            {
                var h=(Hediff_Injury)HediffMaker.MakeHediff(DefDatabase<HediffDef>.GetNamed("Cut"),a,a.RaceProps.body.corePart);
                h.Severity=amount;a.health.AddHediff(h);return h;
            }
            var first=At("YJZ_Shenji",Faction.OfPlayer,92,104);
            var second=At("YJZ_Shenji",Faction.OfPlayer,93,104);
            var far=At("YJZ_Shenji",Faction.OfPlayer,105,104);
            var patient=At("Colonist",Faction.OfPlayer,90,101);
            var other=At("Colonist",Faction.OfPlayer,91,101);
            var foe=At("Colonist",Faction.OfAncientsHostile,89,104);
            var away=At("Colonist",Faction.OfAncientsHostile,100,104);
            var a=first.TryGetComp<CompYunjianziShenji>();
            var b=second.TryGetComp<CompYunjianziShenji>();
            a.BindTo(pawn);b.BindTo(pawn);far.TryGetComp<CompYunjianziShenji>().BindTo(pawn);
            var w1=Wound(first,12);var w2=Wound(second,3);var w3=Wound(far,14);
            var w4=Wound(patient,11);var w5=Wound(other,4);
            AccessTools.Field(a.GetType(),"shield").SetValue(a,10f);
            int now=Find.TickManager.TicksGame;
            AccessTools.Field(b.GetType(),"shieldBrokenUntil").SetValue(b,now+1200);
            AccessTools.Field(b.GetType(),"shield").SetValue(b,0f);
            AccessTools.Field(c.GetType(),"cultivatedEnergyMax").SetValue(c,8000f);
            r.focus=r.washes=0;c.Energy=c.EnergyMax;
            Dose(AlchemyPillEffect.Guiyuan,false);
            Req(Marks.Count==0,"failed pill displayed");
            Req(p.tasted==0 && p.pillReady==0 && r.focus==0 && r.washes==0 && w1.Severity==12,"failed pill proc");
            c.Energy=0;Dose(AlchemyPillEffect.Guiyuan);
            Req(Math.Abs(w1.Severity-2)<.01 && w2.Severity==3 && w3.Severity==14,"repair "+w1.Severity);
            Req(Math.Abs(w4.Severity-3)<.01 && w5.Severity==4,"ally priority "+w4.Severity);
            Req(Math.Abs(a.ShieldEnergy-10-.12f*a.ShieldMax)<.01 && b.ShieldEnergy==0 &&
                b.ShieldBrokenTicksRemaining==1200-Remedy.Restart(c.ThreadPower(Stitch.Rekindle)),"shields "+a.ShieldEnergy+"/"+b.ShieldBrokenTicksRemaining);
            int aroma=Remedy.Focus(c.ThreadPower(Stitch.Lingering))*GenDate.TicksPerHour/60;
            Req(p.pillReady==now+600 && p.tasted==PillFlavor.Grain && r.focus==aroma && r.washes==0,"first dose");
            Req(Pulses(Stitch.GoldThread,first)==1 && Pulses(Stitch.Rekindle)==2 &&
                Pulses(Stitch.ShareScent,patient)==1 && Marks.Count==5,"actual recipients "+Marks.Count);
            Say("PASS 金缕 分香 借火: target order, distance, broken vs active, failed dose");
            var hit=new DamageInfo(DamageDefOf.Bullet,20,0,-1,first);
            float Shot(Pawn source)=>c.WeaveFire(source,foe,new DamageInfo(DamageDefOf.Bullet,20,0,-1,source));
            Req(Shot(first)==1 && Shot(first)==1 && Math.Abs(Shot(second)-1.6f)<.001 && Shot(first)==1,"volley");
            var action=AccessTools.Method(c.GetType(),"CastWithRobe");
            bool Spend(float n)=>(bool)action.Invoke(c,new object[]{n,false});
            Req(!Spend(9000) && p.Armed(Stitch.Aftertaste),"failed spell");
            float before=c.Energy;
            float back=RobePath.Refund(Remedy.Sweet(c.ThreadPower(Stitch.Aftertaste)));
            Req(Spend(100) && Spend(100) && Math.Abs(c.Energy-before+200-100*back)<.002f,"aftertaste");
            Req(Pulses(Stitch.Torch,foe)==1 && Pulses(Stitch.Aftertaste,pawn)==1 && Marks.Count==7,"attack/cast marks");
            Say("PASS 传炬 回甘: different shooters, same target, one charge, no free cast");
            c.Shield=100;c.Energy=0;
            hit=new DamageInfo(DamageDefOf.Bullet,20,0,-1,other);
            c.PostPreApplyDamage(ref hit,out _);
            Req(p.Armed(Stitch.Salve) && c.Shield==80,"friendly hit");
            hit=new DamageInfo(DamageDefOf.Bullet,20,0,-1,foe);
            c.PostPreApplyDamage(ref hit,out _);
            float prevented=20f*Remedy.Cushion(c.ThreadPower(Stitch.Salve))/100;
            Req(Math.Abs(c.Shield-60-prevented)<.01f && Math.Abs(c.Energy-prevented)<.01f && !p.Armed(Stitch.Salve),"salve "+c.Shield+"/"+c.Energy);
            c.Shield=1;
            hit=new DamageInfo(DamageDefOf.Bullet,20,0,-1,foe);
            c.PostPreApplyDamage(ref hit,out var absorbed);
            Req(!absorbed && hit.Amount==19 && foe.stances.stunner.Stunned && !away.stances.stunner.Stunned &&
                !first.stances.stunner.Stunned && !p.Armed(Stitch.ThunderSeed),"break seed");
            Req(Pulses(Stitch.ThunderSeed,foe)==1 && Pulses(Stitch.Salve,pawn)==1 && Marks.Count==9,"defense marks");
            Say("PASS 化瘀 伏雷: hostile, shield, stun range, overflow");
            Dose(AlchemyPillEffect.Guiyuan);
            Req(p.tasted==PillFlavor.Grain && r.focus==2*aroma && !p.Armed(Stitch.Torch) && w2.Severity==3,
                $"repeat cooldown {p.tasted}, focus={r.focus}, torch={p.Armed(Stitch.Torch)}, wound={w2.Severity}");
            Dose(AlchemyPillEffect.Ningshen); Dose(AlchemyPillEffect.Zuowang);
            Req(r.washes==1 && r.focus==15000+4*aroma && p.BlendCount(50)==3 && p.pillReady==now+600,"flavors");
            Req(Pulses(Stitch.Lingering,pawn)==1 && Pulses(Stitch.Blend,pawn)==1 && Marks.Count==10,"taste marks "+Marks.Count);
            Req(c.RecentCueTip.Contains("金缕") || c.RecentCueTip.Contains("伏雷"),"medicine in hovered history");
            Say("PASS event-driven visuals for nine traits, no marks on priming");
            SetEffectTime(2f);Effects.MapComponentUpdate();
            Req(Marks.Count==0,"old marks");
            int priorFocus=r.focus;r.focus=3*CompCloudWardrobe.FocusCost;c.Energy=0;
            Dose(AlchemyPillEffect.Guiyuan);
            Req(Marks.Count==0,"full focus or cooldown flashed");
            r.focus=priorFocus;
            Say("PASS full focus and cooldown stay quiet");
            Req(r.Refresh() && r.focus==4*aroma && p.BlendCount(50)==3 && r.Cards.All(v=>v%4>1),"refresh");
            p.finePicks=1;
            Req(r.Cards.All(v=>v%4==3) && r.Pick(r.Cards[0]) && p.BlendCount(50)==3,"fine consumed blend");
            Req(r.BeginWash(pawn,0,1,p.picks[1]) && r.FinishWash(pawn,0,p.washRoll,0) && p.BlendCount(50)==3,"wash consumed blend");
            r.seed=Enumerable.Range(1,2000).First(seed=>p.Hand(0,seed,applyBlend:false).All(x=>x%4>=2));
            Req(!r.UsesBlend && r.Pick(r.Cards[1]) && p.tasted==RobePath.ThreeFlavors,"natural rare kept");
            r.seed=Enumerable.Range(1,2000).First(seed=>p.Hand(0,seed,applyBlend:false).All(x=>x%4==1));
            Req(r.UsesBlend && r.Cards.All(x=>x%4==2) && r.Pick(r.Cards[1]) && p.tasted==PillFlavor.None,"blend consumed");
            Say("PASS natural all-rare preserved + three ordinary promoted without gold");
            Say("PASS 余馥 合香: distinct herbs, focus, wash, reroll, priority of fine picks");
            for(int i=1;i<=5;i++)
            {
                c.RealmHediff.Severity=i;
                var path=new RobePath{xp=RobePath.Cost(i*10),tasted=RobePath.ThreeFlavors};
                path.picks.AddRange(medicinal.Select(s=>4*(int)s+1));
                int n=path.BlendCount(i*10);
                int upgraded=0;
                for(int seed=0;seed<160;seed++)
                {
                    path.tasted=0;
                    var raw=path.Hand(i%4,seed);
                    path.tasted=RobePath.ThreeFlavors;
                    var guided=path.Hand(i%4,seed);
                    int delta=0;
                    for(int j=0;j<3;j++)if(raw[j]!=guided[j])
                    {
                        Req(raw[j]%4==1 && guided[j]==raw[j]+1,"grade leak");
                        delta++;
                    }
                    Req(delta==Math.Min(n,raw.Count(v=>v%4==1)),"upgrade count");
                    upgraded+=delta;
                }
                Say("PASS "+c.RealmLabel+" blend floor "+n+" upgrades="+upgraded);
            }
            var full=new RobePath{xp=RobePath.Cost(50)};
            foreach(var id in medicinal){
                full.picks=Enumerable.Repeat(4*(int)id+3,50).ToList();
                Req(!full.CanImprove(id),"max "+id);
            }
            Req(RobePath.Pools[4].All(id=>id<82),"sword");
            Find.TickManager.DebugSetTicksGame(now+1900);
            p.picks=medicinal.Select(s=>4*(int)s+1).ToList();
            p.xp=RobePath.Cost(12);
            c.Energy=0;Dose(AlchemyPillEffect.Guiyuan);
            Req(p.Armed(Stitch.Aftertaste) && p.tasted==PillFlavor.Grain,"re-arm");
            r.washes=1;
            Req(r.BeginWash(pawn,0,6,p.picks[6]) && r.FinishWash(pawn,0,p.washRoll,p.washCards[0]) &&
               !p.Armed(Stitch.Aftertaste),"wash removed charge");
            p.picks=medicinal.Select(s=>4*(int)s+1).ToList();
            Req(!p.Armed(Stitch.Aftertaste),"reactivated stale charge");
            r.washes=1;
            Req(r.BeginWash(pawn,0,8,p.picks[8]) && r.FinishWash(pawn,0,p.washRoll,p.washCards[0]) &&
                p.tasted==0,"wash flavors");
            p.picks=medicinal.Select(s=>4*(int)s+1).ToList();
            Find.TickManager.DebugSetTicksGame(now+2500);
            c.Energy=0;Dose(AlchemyPillEffect.Guiyuan);
            Req(p.Armed(Stitch.Aftertaste) && p.tasted==PillFlavor.Grain,"save preparation");
            Req(r.Shift(pawn,4) && !r.Active.Armed(Stitch.Aftertaste) && r.Active.tasted==0,"form");
            r.ready=0;Req(r.Shift(pawn,0) && p.Armed(Stitch.Aftertaste),"return");
            r.focus=0;r.washes=0;Dose(AlchemyPillEffect.Ningshen);c.zuowangTicks=0;Dose(AlchemyPillEffect.Zuowang);
            Req(p.tasted==RobePath.ThreeFlavors && c.MedicineTip.Contains("回甘") && c.MedicineTip.Contains("合香已成"),"status");
            // Use a real generated hand featuring the three schools' new medicine traits.
            for(int seed=1;seed<20000;seed++)
            {
                var offer=p.Hand(0,seed);
                if(offer.All(card=>card/4>=82) && p.Hand(0,seed,applyBlend:false).Any(x=>x%4==1) && offer.Select(card=>RobePath.School(card/4)).Distinct().Count()==3)
                {r.seed=seed;break;}
            }
            medicineHand=r.Cards;
            Req(medicineHand.All(v=>v/4>=82),"no sample hand");
            Say("PASS wash cleanup + cut isolation + saturated choices");
            Find.Selector.ClearSelection();Messages.Clear();
            win=new RobeWindow(c,r);Find.WindowStack.Add(win);
        }

        static void MedicineFrames()
        {
            frame++;
            if(stage==73){TraceFrames();return;}
            if(stage==71){
                if(frame==12)ScreenshotTaker.TakeNonSteamShot("pill-threads");
                if(frame==18){
                    win.Close();
                    GameDataSaveLoader.SaveGame("PillThreads");stage=72;frame=0;
                    GameDataSaveLoader.LoadGame("PillThreads");
                }
            }else if(frame>16){
                map=Find.CurrentMap;pawn=map.mapPawns.AllPawnsSpawned.Single(p=>p.thingIDNumber==tid);
                c=pawn.TryGetComp<CompYunjianziCultivation>();r=c.WornRobe;
                Req(r.Active.tasted==RobePath.ThreeFlavors && r.Active.Armed(Stitch.Aftertaste) && r.Cards.SequenceEqual(medicineHand),"save");
                Find.TickManager.DebugSetTicksGame(r.Active.pillUntil);
                Req(!r.Active.Armed(Stitch.Aftertaste) && !r.Active.Armed(Stitch.ThunderSeed),"expiry");
                Req(Marks.Count==0,"cosmetic replay after loading");
                Say("PASS save/load and expiry");
                if (File.Exists(Path.Combine(dir,"trace-film.flag"))){SetUpTraces();stage=73;frame=0;return;}
                Say("PASS MEDICINE");done=true;Application.Quit();
            }
        }
    }
}
