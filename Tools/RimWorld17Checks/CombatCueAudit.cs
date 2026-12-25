using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using RimWorld;
using HarmonyLib;
using Verse;
using UnityEngine;

namespace Yunjianzi
{
    public sealed partial class MedicineTraces
    {
        internal void ResetDisplay()
        {
            marks.Clear();Array.Clear(nextCue,0,nextCue.Length);
            clock=nextMinor=nextAccent=nextSpark=nextStrong=0;
        }
        internal bool Lit(Stitch kind) => marks.Any(m=>m.rank>0 && m.kind==kind && m.seal<0);
        internal bool LitSeal(int id) => marks.Any(m=>m.seal==id);
        internal int CueCount => marks.Count(m=>m.rank>0);
        internal void At(float value){clock=value;MapComponentUpdate();}
        internal void Stress(Pawn[] actors,Action<bool,string> check,Action<string> log)
        {
            ResetDisplay();
            Proc(actors[0],Stitch.Drink);
            check(Lit(Stitch.Drink),"minor");
            At(.5f);check(CueCount==0,"short lifetime");
            At(4.49f);Proc(actors[2],Stitch.Drink);check(CueCount==0,"same proc across pawns");
            At(4.50f);Proc(actors[2],Stitch.Drink);check(CueCount==1,"reuse");
            Proc(actors[2],Stitch.Shatter);SealProc(actors[2],24);Proc(actors[2],Stitch.Rescue);
            check(CueCount==1 && Lit(Stitch.Rescue),"rescue priority");
            ResetDisplay();
            var set=new[]{Stitch.Drink,Stitch.Riposte,Stitch.Rain,Stitch.Rebate,Stitch.Mirror,Stitch.Dew,
                Stitch.Salvo,Stitch.Relay,Stitch.Siphon,Stitch.Spirit,Stitch.LightningStep,Stitch.Return,
                Stitch.Hone,Stitch.Cycle,Stitch.Reboot,Stitch.Recoil,Stitch.Rescue,Stitch.Shatter};
            int peak=0,seen=0;
            for(int i=0;i<600;i++)
            {
                float t=i/60f;
                At(t);
                for(int j=0;j<12;j++)Proc(actors[(i+j)%actors.Length],set[(i*7+j)%set.Length]);
                peak=Math.Max(peak,CueCount);
                seen+=marks.Count(m=>m.start==t);
                check(CueCount<=3 && marks.GroupBy(m=>m.target).All(g=>g.Count()==1),"density");
            }
            check(typeof(MedicineTraces).GetMethod(nameof(MapComponentOnGUI)).DeclaringType==typeof(MapComponent),"floating labels");
            log($"PASS 7200 events/10s, visible starts={seen}, peak={peak}, no GUI overlay");
            ResetDisplay();
        }
    }

    public sealed partial class CompYunjianziCultivation
    {
        internal void VerifyCues(Pawn enemy,Action<bool,string> check,Action<string> log)
        {
            var fx=Pawn.Map.GetComponent<MedicineTraces>();
            var robe=WornRobe;var z=Blade;
            RealmHediff.Severity=5;cultivatedEnergyMax=8000;
            if(!learnedSkills.Contains(YunjianziSkills.SwordRain))learnedSkills.Add(YunjianziSkills.SwordRain);
            if(!learnedSkills.Contains(YunjianziSkills.ShenjiShield))learnedSkills.Add(YunjianziSkills.ShenjiShield);
            int now=Find.TickManager.TicksGame;
            void Reset(Stitch? kind=null,int seal=-1)
            {
                fx.ResetDisplay();
                var path=robe.Active;
                path.xp=z.path.xp=100;path.picks.Clear();z.path.picks.Clear();
                path.casts=path.dew=z.path.chain=z.path.hone=0;
                z.slots=Enumerable.Repeat(-1,5).ToList();z.emberUntil=0;
                if(seal>=0)z.slots[seal/5]=CompZhuxie.SealFor(seal).Id;
                z.swallowSunReady=0;
                if(kind.HasValue)(RobePath.Blade((int)kind.Value)?z.path:path).picks.Add((int)kind.Value*4+1);
                robe.recoilReady=robe.rescueReady=robe.shatterReady=pureSuppressedUntil=0;
                blinkEarliest=rainEarliest=0;swordRainCharges=0;
                blinkReadyTick=swordRainNextChargeTick=now+1200;
                Shield=ShieldMax;Energy=EnergyMax;
            }
            void Hurt(bool broken=false)
            {
                if(broken)Shield=1;
                var hit=new DamageInfo(DamageDefOf.Bullet,8,0,-1,enemy);
                PostPreApplyDamage(ref hit,out _);
            }
            foreach(var s in new[]{Stitch.Drink,Stitch.Riposte,Stitch.Rain,Stitch.Hone,Stitch.Spirit,Stitch.Resonance,
                Stitch.Mirror,Stitch.Rebate,Stitch.Cycle,Stitch.Dew,Stitch.Recoil,Stitch.Return,Stitch.Rescue})
            {
                Reset(s);
                switch(s)
                {
                    case Stitch.Drink:case Stitch.Riposte:
                        RobeStrike();check(fx.CueCount==0,"full "+s);Energy=0;Shield=0;RobeStrike();break;
                    case Stitch.Rain:
                        rainEarliest=swordRainNextChargeTick;RobeStrike();check(fx.CueCount==0,"capped rain");
                        rainEarliest=0;RobeStrike();break;
                    case Stitch.Hone:z.path.hone=2500;RobeStrike();break;
                    case Stitch.Spirit:Energy=0;FollowLanded(Stitch.Twin,enemy);break;
                    case Stitch.Return:Energy=0;Hurt();break;
                    case Stitch.Rescue:Hurt(true);break;
                    case Stitch.Recoil:Hurt();break;
                    default:
                        if(s==Stitch.Mirror)Shield=0;
                        if(s==Stitch.Dew)robe.Active.dew=2500;
                        if(s==Stitch.Cycle){
                            CastWithRobe(2,false);CastWithRobe(2,false);check(!fx.Lit(s),"early cycle");
                        }
                        CastWithRobe(5,false);
                        break;
                }
                check(fx.Lit(s),"missing "+s);
            }
            log("PASS 13 live hit, shield, refund, charge and cooldown cues including zero gain");
            foreach(int id in new[]{3,5,10,14,16,17,18,22,24})
            {
                Reset(null,id);
                if(id==24)Hurt(true);
                else if(id==5){z.path.chain=2;OnSwordTouch(enemy);}
                else if(id==10||id==17||id==22){Energy=0;Shield=0;OnSwordKill(Pawn.Map,enemy.Position,true);}
                else{Shield=id==18?ShieldMax:0;z.path.chain=2;RobeStrike();}
                check(fx.LitSeal(id),"missing seal "+id);
            }
            log("PASS on-hit, third strike, kill and broken shield seals");
            Reset(Stitch.Drink);
            Energy=0;
            for(int i=0;i<200;i++)RobeStrike();
            check(Energy==400 && fx.CueCount==1,"display altered energy "+Energy);
            recentCues=null;
            TraceWeave(Pawn,Stitch.Drink);
            TraceWeave(Pawn,Stitch.Rain);
            check(!fx.Lit(Stitch.Rain) && RecentCueTip.Contains("饮露") && RecentCueTip.Contains("骤雨"),"hidden cue history");
            Find.TickManager.DebugSetTicksGame(now+600);
            check(RecentCueTip=="","history expiry");
            log("PASS 200 sword recovery procs, +400 energy, one trace, history expiry");
            Reset();
        }
    }

    internal static partial class RobeAudit
    {
        static Pawn cueEnemy;
        static Pawn[] cueMachines;
        static void SetUpCues()
        {
            new Harmony("yjz.cues.shot").Patch(AccessTools.Method(typeof(LearningReadout),"LearningReadoutOnGUI"),
                prefix:new HarmonyMethod(typeof(RobeAudit),nameof(HideLessonsForWeaveShot)));
            pawn.Position=WorkCell(95,96);pawn.Notify_Teleported();pawn.Rotation=Rot4.South;
            cueEnemy=Enemy("Colonist",Faction.OfAncientsHostile);
            cueEnemy.Position=WorkCell(96,96);cueEnemy.Notify_Teleported();
            cueMachines=Enumerable.Range(0,4).Select(i=>{
                var a=Enemy("YJZ_Shenji",Faction.OfPlayer);
                a.Position=WorkCell(89+i*4,94);a.Notify_Teleported();
                return a;
            }).ToArray();
            Find.Selector.ClearSelection();Find.CameraDriver.SetRootPosAndSize(new Vector3(95.5f,0,96.5f),9);
        }
        // Separate comparison reel. Stage spaced subjects after the live damage checks.
        static Pawn cuePreviewTarget;
        static void StageCueFilm()
        {
            foreach(var a in map.mapPawns.AllPawnsSpawned.Where(a=>a!=pawn && a!=cueMachines[0]).ToArray()){
                a.Position=WorkCell(104,107);a.Notify_Teleported();
            }
            cuePreviewTarget=Enemy("Colonist",Faction.OfAncientsHostile);
            cuePreviewTarget.Position=WorkCell(98,90);cuePreviewTarget.Notify_Teleported();
            pawn.Position=WorkCell(95,90);pawn.Notify_Teleported();
            cueMachines[0].Position=WorkCell(92,90);cueMachines[0].Notify_Teleported();
            pawn.Rotation=cueMachines[0].Rotation=cuePreviewTarget.Rotation=Rot4.South;
            Find.Selector.ClearSelection();Find.CameraDriver.SetRootPosAndSize(new Vector3(95.5f,0,90.65f),6);
            Effects.ResetDisplay();
        }
        static void CueFilm()
        {
            // Advance the visual clock only. Combat remains paused for an inspectable recording.
            int n=frame-16;
            Messages.Clear();
            if(n<0)return;
            if(n>=46){Say("PASS CUES");done=true;Application.Quit();return;}
            Effects.At(n/12f);
            switch(n)
            {
                case 0:MedicineTraces.Proc(pawn,Stitch.Hone);break;
                case 8:MedicineTraces.Proc(cueMachines[0],Stitch.Siphon);break;
                case 13:MedicineTraces.Proc(cuePreviewTarget,Stitch.Recoil);break;
                case 20:MedicineTraces.Proc(pawn,Stitch.Dew);break;
                case 25:MedicineTraces.Proc(pawn,Stitch.Rescue);break;
                case 32:MedicineTraces.Proc(cuePreviewTarget,Stitch.Salvo);break;
                case 36:MedicineTraces.SealProc(pawn,24);break;
            }
            if(n>0)
                ScreenCapture.CaptureScreenshot(Path.Combine(GenFilePaths.SaveDataFolderPath,"cue-preview","frame"+(n-1).ToString("D3")+".png"));
        }
        static void CueFrames()
        {
            frame++;
            if(frame>8){CueFilm();return;}
            if(frame==8)
            {
                c.VerifyCues(cueEnemy,Req,Say);
                Effects.Stress(cueMachines.Concat(new[]{pawn,cueEnemy}).ToArray(),Req,Say);
                foreach(var a in cueMachines)a.TryGetComp<CompYunjianziShenji>().BindTo(pawn);
                var path=r.Active;
                path.xp=RobePath.Cost(4);
                path.picks=new List<int>{4*(int)Stitch.Salvo+1,4*(int)Stitch.Siphon+1,4*(int)Stitch.Relay+1};
                var gear=cueMachines[0].TryGetComp<CompYunjianziShenji>();
                var field=AccessTools.Field(gear.GetType(),"shield");
                field.SetValue(gear,0f);
                c.Energy=0;gear.WeaveHit(5);
                Req(Effects.Lit(Stitch.Siphon) && gear.ShieldEnergy==2 && c.Energy==.5f,"siphon/relay");
                Effects.ResetDisplay();
                var target=SpawnAt(99,97,Faction.OfMechanoids);
                for(int i=0;i<2;i++){
                    var hit=new DamageInfo(DamageDefOf.Cut,2,10,-1,cueMachines[i]);hit.SetIgnoreArmor(true);
                    target.TakeDamage(hit);
                }
                Req(Effects.Lit(Stitch.Salvo),"real salvo");
                for(int i=0;i<300;i++){
                    var shooter=cueMachines[i%4];
                    var hit=new DamageInfo(DamageDefOf.Bullet,12,0,-1,shooter);
                    Req(c.WeaveFire(shooter,target,hit)>1f,"salvo dropped");
                }
                Req(Effects.CueCount==1,"salvo density");
                Say("PASS 4 linked machines, real joint hit and 300 alternating attack multipliers");
                Effects.ResetDisplay();
                var flights=map.GetComponent<MapComponent_BladeFlight>();
                for(int i=0;i<80;i++)flights.Add(new BladeFlight{owner=pawn,skill=Stitch.Twin,start=Now,end=Now+12,
                    a=pawn.DrawPos,b=target.DrawPos,damage=1});
                int drawn=flights.DrawFlights(Now+4);
                Req(drawn==7 && flights.flights.Count==80,"render cap "+drawn);
                flights.flights.Clear();
                Say("PASS 80 live flights, 7 rendered, queue intact");
                if(Directory.Exists(Path.Combine(dir,"cue-preview"))){StageCueFilm();return;}
                Say("PASS CUES");done=true;Application.Quit();
            }
        }
    }
}
