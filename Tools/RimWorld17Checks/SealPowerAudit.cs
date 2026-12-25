using HarmonyLib;
using RimWorld;
using Verse;
using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;

namespace Yunjianzi
{
    // Isolated scripted probes, only compiled into audit builds. Test one power
    // at a time to catch a tooltip whose actual effect was never connected.
    public sealed partial class CompYunjianziCultivation
    {
        internal void CheckSwordPowers(Pawn foe,Pawn boss,Action<bool,string> check,Action<string> say)
        {
            var z=Blade;var path=z.path;int now=Find.TickManager.TicksGame;
            learnedSkills.Clear();learnedSkills.Add(YunjianziSkills.SwordRain);
            WornRobe.Active.picks.Clear();path.xp=RobePath.Cost(1);
            RealmHediff.Severity=3;cultivatedEnergyMax=RealmEnergyCap;
            void Reset(int seal=-1, Stitch? pick=null)
            {
                z.slots=Enumerable.Repeat(-1,5).ToList();
                if(seal>=0)z.slots[seal/5]=CompZhuxie.SealFor(seal).Id;
                z.swallowSunReady=0;
                path.picks.Clear();if(pick.HasValue)path.picks.Add((int)pick.Value*4+1);
                path.hone=path.chain=0;z.emberUntil=pureSuppressedUntil=0;
                blinkEarliest=rainEarliest=0;swordRainCharges=0;
                blinkReadyTick=swordRainNextChargeTick=now+1200;
                Shield=ShieldMax;Energy=EnergyMax;
            }
            void Eq(float value,float expected,string label)=>check(Math.Abs(value-expected)<.02f,label+" "+value+" vs "+expected);
            void Kill(bool evil=false)=>OnSwordKill(Pawn.Map,Pawn.Position,evil);
            var wall=ThingMaker.MakeThing(ThingDefOf.Wall,ThingDefOf.Steel);
            void Health(float fraction){
                _=foe.health.summaryHealth.SummaryHealthPercent;
                AccessTools.Field(typeof(SummaryHealthHandler),"cachedSummaryHealthPercent").SetValue(foe.health.summaryHealth,fraction);
            }
            Reset();float hit=SwordDamage,shadow=ShadowDamage,cd=SwordCooldown,shieldBase=ShieldMax,pen=SwordArmorPenetration;
            int blink=BlinkDelay,chargeTicks=SwordRainCooldownTicks,rain=SwordRainMaxCharges,rainHit=SwordRainDamage,companions=ShadowCount;
            Reset(0);Eq(RobeHitFactor(wall),3.5f,"0 siege");
            Reset(1);Pawn.pather.StopDead();var incoming=new DamageInfo(DamageDefOf.Cut,100);RobeDefense(ref incoming);Eq(incoming.Amount,65,"1 immobile");
            Reset(2);Eq(ShieldMax,shieldBase*1.55f,"2 ward");
            Reset(3);Shield=0;Eq(RobeHitFactor(foe),1.8f,"3 exposed");RobeStrike();Eq(Shield,ShieldMax*.25f,"3 refill");
            Reset(4);Health(.38f);Eq(RobeHitFactor(foe),2.2f,"4 low");
            Reset(5);Health(1);
            for(int i=0;i<3;i++){
                path.chain=i;
                object[] args={foe,new DamageInfo(DamageDefOf.Cut,25,0,-1,Pawn,null,YJZDefOf.YJZ_Weapon_Zhuxie)};
                AccessTools.Method(typeof(Patch_Thing_TakeDamage_ZhuxieScaling),"Prefix").Invoke(null,args);
                check(((DamageInfo)args[1]).IgnoreArmor==(i==2),"5 ignore armor");
            }
            Reset(6);Eq(SwordArmorPenetration,pen+1.2f,"6 penetration");
            Reset(7);path.chain=2;Eq(RobeHitFactor(foe),3.1f,"7 third");
            Reset(8);Eq(ShadowDamage,shadow*1.85f,"8 shadows");
            Reset(9);Eq(SwordDamage,hit*1.75f,"9 full");Energy=0;Eq(SwordDamage,hit,"9 empty");
            say("PASS 0..9 siege, still, ward, refill, low health, armor, penetration, third, shadow, spirit");
            Reset(10);Energy=0;Kill();Eq(Energy,EnergyMax*.12f,"10 energy");
            Reset(11);Eq(BlinkDelay,Mathf.RoundToInt(.5f*blink),"11 blink");Eq(BlinkDamage,4.8f*hit,"11 damage");
            Reset(12);Eq(ShadowCount,companions+4,"12 shadows");
            Reset(13);Eq(RobeHitFactor(foe),2.2f,"13 high");
            Reset(14);RobeStrike();Eq(swordRainNextChargeTick,now+1020,"14 advance");
            Reset(15);
            var wound=HediffMaker.MakeHediff(DefDatabase<HediffDef>.GetNamed("Cut"),Pawn,Pawn.RaceProps.body.corePart);
            wound.Severity=20;Pawn.health.AddHediff(wound);Kill();Eq(wound.Severity,2f,"15 heal");
            Reset(16);Shield=0;path.chain=2;RobeStrike();Eq(Shield,ShieldMax*.12f,"16 third");
            Reset(17);Shield=0;Kill();Eq(Shield,ShieldMax*.20f,"17 ward");
            Reset(18);path.chain=2;RobeStrike();Eq(blinkReadyTick,now+1080,"18 blink");
            Reset(19);Eq(SwordRainMaxCharges,rain+2,"19 charges");Eq(SwordRainCooldownTicks,Mathf.RoundToInt(.75f*chargeTicks),"19 faster");
            say("PASS 10..19 energy, cooldown, companions, opener, rain, healing, ward, blink, storage");
            Reset(20);Eq(RobeHitFactor(boss),3.7f,"20 evil");Eq(RobeHitFactor(foe),1,"20 normal");
            Reset(21);Eq(RobeHitFactor(boss),3.7f,"21 boss");Eq(RobeHitFactor(foe),1,"21 normal");
            Reset(22);Kill();Eq(swordRainNextChargeTick,now+1200,"22 normal");Kill(true);Eq(swordRainNextChargeTick,now+720,"22 evil");
            Reset(23);Eq(SwordRainDamage,Mathf.RoundToInt(rainHit*2.1f),"23 rain");
            Reset(24);Shield=20;incoming=new DamageInfo(DamageDefOf.Cut,20);PostPreApplyDamage(ref incoming,out _);
            Eq(SwordDamage,hit*2.4f,"24 break");Eq(z.emberUntil,now+720,"24 timer");
            say("PASS 20..24 evil, boss, evil refund, rain damage, exact shield break and buff");
            void Pick(Stitch skill)=>Reset(-1,skill);
            Pick(Stitch.Edge);Eq(SwordDamage,hit*1.03f,"edge");
            Pick(Stitch.Haste);Eq(SwordCooldown,cd/1.02f,"haste");
            Pick(Stitch.Execution);Health(.45f);Eq(RobeHitFactor(foe),1.08f,"execution");Health(1);
            Pick(Stitch.Clarity);Eq(SwordDamage,hit*1.04f,"clarity");
            Pick(Stitch.Rain);RobeStrike();Eq(swordRainNextChargeTick,now+1188,"rain");
            Pick(Stitch.Riposte);Shield=0;RobeStrike();Eq(Shield,ShieldMax*.005f,"riposte");
            Pick(Stitch.Shadows);Eq(ShadowDamage,shadow*1.06f,"shadows");
            Pick(Stitch.Siege);Eq(RobeHitFactor(wall),1.12f,"siege");
            Pick(Stitch.First);Eq(RobeHitFactor(foe),1.09f,"first");
            Pick(Stitch.Third);path.chain=2;Eq(RobeHitFactor(foe),1.15f,"third");
            Pick(Stitch.Drink);Energy=0;RobeStrike();Eq(Energy,2,"drink");
            Pick(Stitch.Risk);Shield=0;Eq(SwordCooldown,cd/1.06f,"risk");
            Pick(Stitch.Hone);path.hone=2500;Eq(RobeHitFactor(foe),1.18f,"hone");RobeStrike();Eq(path.hone,0,"consume");
            Pick(Stitch.RainStore);Eq(SwordRainMaxCharges,rain+1,"store");
            Pick(Stitch.LightningStep);OnShadowProjectileHit(foe,0);Eq(blinkReadyTick,now+1194,"lightning");
            Pick(Stitch.Resonance);PaySpellCost(1,false,false);Eq(swordRainNextChargeTick,now+1200,"own spell");
            CastWithRobe(1,false);Eq(swordRainNextChargeTick,now+1182,"resonance");
            say("PASS 16 original sword traits in isolation");
        }
    }
}
