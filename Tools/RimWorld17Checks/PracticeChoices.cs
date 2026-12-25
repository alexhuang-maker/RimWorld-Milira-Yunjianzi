using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static bool ChoicesAudit()
        {
            if(phase==63)
            {
                c.ResumeChoices(mech,Check);
                return true;
            }
            WardRealm(5);c.AddCultivation(c.Missing,false);
            Move(pawn,Cell(0,15));Move(mech,Cell(-2,15));
            var enemy=WardAttacker(11,15);
            if(phase==61)
            {
                foreach(var id in new[]{YunjianziSkills.ArrayCore,YunjianziSkills.ArrayTeleport,YunjianziSkills.ArrayStorm,
                    YunjianziSkills.EmberBody,YunjianziSkills.FireVolley,YunjianziSkills.HeatWard,YunjianziSkills.FlameRenewal,
                    YunjianziSkills.ScarletMantle,YunjianziSkills.MeteorRain,YunjianziSkills.FlameEcho})Perk(id);
                c.CheckOffensiveChoices(Check,()=>WardAttacker(12,16));
                Reload(62);return false;
            }
            foreach(var id in new[]{YunjianziSkills.Prayer,YunjianziSkills.Bless,YunjianziSkills.Praise,YunjianziSkills.Reward,
                YunjianziSkills.Resonance,YunjianziSkills.Guard,YunjianziSkills.Wish,YunjianziSkills.WindSign,
                YunjianziSkills.TraceWound,YunjianziSkills.WindOrder,YunjianziSkills.EastWind,YunjianziSkills.WindSleeve,
                YunjianziSkills.ClearCover,YunjianziSkills.WindChorus})Perk(id);
            c.CheckSupportChoices(mech,enemy,Check);
            GameDataSaveLoader.SaveGame("PracticeChoices");Reload(63,"PracticeChoices");return false;
        }
    }

    public sealed partial class CompYunjianziCultivation
    {
        private void ChoiceTick(int delta=30)
        {
            int now=HolyLight.Now;
            Find.TickManager.DebugSetTicksGame(now+delta);
            while(!Pawn.IsHashIntervalTick(30))Find.TickManager.DebugSetTicksGame(HolyLight.Now+1);
            TickFollowUps();TickHoly();TickWind();TickThunderDomain();TickSuiming();
        }
        private Command_ElementCycle Choice(string label)=>CompGetGizmosExtra().OfType<Command_ElementCycle>()
            .Single(g=>g.defaultLabel.StartsWith(label,StringComparison.Ordinal));
        internal void CheckOffensiveChoices(Action<bool,string> ok,Func<Pawn> reinforce)
        {
            var map=Pawn.Map;
            var home=Pawn.Position;
            Energy=EnergyMax;
            for(int i=0;i<15;i++)ChoiceTick();
            ok(!DomainActive && thunderSpearChargeEndTick==0 && rainReady==0 && echoReady==0 && Energy==EnergyMax,
                "enemies alone never start offensive spells");
            ok(GetThunderDomainGizmos().OfType<Command>().Count()==3 && !linkEcho && !autoFireVolley,
                "manual field blink and spear available before field");
            TryArrayBlink(home+IntVec3.East*40);
            TryStartArrayStormBarrage(home+IntVec3.East*40);
            ok(!DomainActive && Energy==EnergyMax && arrayBlinkReadyTick==0 && arrayStormReadyTick==0,"invalid aim costs nothing");
            Energy=2289;TryStartArrayStormBarrage(home+IntVec3.East*7);
            ok(Energy==2289 && !DomainActive && arrayStormReadyTick==0,"insufficient combined cost never partially opens");
            Energy=EnergyMax;TryStartArrayStormBarrage(home+IntVec3.East*7);
            ok(DomainActive && Energy==EnergyMax-2290 && thunderSpearChargeEndTick==HolyLight.Now+120 &&
                arrayStormReadyTick==HolyLight.Now+RobeCooldown(600),"manual spear opens field and charges once");
            TryArrayBlink(home+IntVec3.North);
            ok(Pawn.Position==home+IntVec3.North && Energy==EnergyMax-3250,"blink reuses field");
            domainEndTick=HolyLight.Now+1;ChoiceTick(120);
            ok(!DomainActive && map.listerThings.ThingsOfDef(YJZDefOf.YJZ_Projectile_ThunderSpear).Count==1,
                "field expiring during paid spear still launches");
            ChoiceTick(1200);TryArrayBlink(home);
            ok(DomainActive && Pawn.Position==home && Energy==EnergyMax-4260,"manual blink opens dormant field for 1010");
            CastMeteorRain();
            ok(rainReady>HolyLight.Now && echoAfterRain==0,"manual rain stays standalone by default");
            var bolts=map.listerThings.ThingsOfDef(SuimingDefs.YJZ_SuimingBolt);
            foreach(var b in bolts.ToList())b.Destroy();
            ChoiceTick(1300);
            Choice("分焰化身").Toggle();
            ChoiceTick();
            ok(linkEcho && echoAfterRain==0 && echoReady==0,"enabling a link never starts a cast");
            CastMeteorRain();
            int rain=rainReady;float remaining=Energy;
            ok(bolts.Count==9 && echoAfterRain==HolyLight.Now+95,"manual rain schedules one follow-up");
            var step=AccessTools.Method(typeof(SuimingBolt),"TickInterval");
            for(int i=0;i<94;i++)
            {
                Find.TickManager.DebugSetTicksGame(HolyLight.Now+1);
                foreach(var b in bolts.ToList())step.Invoke(b,new object[]{1});
                TickFollowUps();
            }
            ok(echoReady==0 && Energy==remaining && bolts.Count==0,"no premature cast during three waves");
            var extra=reinforce();
            Find.TickManager.DebugSetTicksGame(HolyLight.Now+1);TickFollowUps();
            ok(fireEchoes.Count>0 && echoAfterRain==0 && echoReady>HolyLight.Now && rainReady==rain &&
                remaining-Energy==ElementCost(YunjianziSkills.FlameEcho),"actual meteor flame produces one paid echo cast");
            ChoiceTick(2200);
            ok(rainReady==rain && remaining-Energy==ElementCost(YunjianziSkills.FlameEcho),"no loop after linked echoes");
            Energy=ElementCost(YunjianziSkills.MeteorRain)+ElementCost(YunjianziSkills.FlameEcho);
            CastMeteorRain();int cooldown=echoReady;
            var f=SuimingFire.Kindle(map,extra.Position,Pawn);f.meteorTick=HolyLight.Now;
            ChoiceTick(95);
            ok(echoAfterRain==0 && echoReady==cooldown && Energy==ElementCost(YunjianziSkills.FlameEcho),"reserve prevents unrequested depletion");
            foreach(var b in bolts.ToList())b.Destroy();
            ChoiceTick(1300);Energy=EnergyMax;
            CastMeteorRain();remaining=Energy;
            foreach(var b in bolts.ToList())b.Destroy();
            ChoiceTick(95);
            ok(echoReady==cooldown && echoAfterRain==0 && Energy==remaining,"old fire or extinguished rain cannot start a linked summon");
            ChoiceTick(1300);CastMeteorRain();
            Choice("分焰化身").Toggle();
            ok(echoAfterRain==0 && !linkEcho,"turning off the link cancels an in-flight follow-up");
        }

        internal void CheckSupportChoices(Pawn mech,Pawn foe,Action<bool,string> ok)
        {
            Energy=EnergyMax;ChoiceTick();
            ok(!renewGuard && !repeatOrder && !releasePrayer && guardReady==0 && wishReady==0 && orderReady==0 && chorusReady==0,
                "support defaults and manual ultimates preserved");
            Choice("静心祝").Toggle();
            Pray();int start=HolyLight.Now;
            ok(prayerStart==start && Pawn.CurJobDef==HolyDefs.YJZ_HolyPrayer,"player begins prayer");
            Find.TickManager.DebugSetTicksGame(start+179);TickHoly();
            ok(prayerStart==start,"no early prayer release");
            Find.TickManager.DebugSetTicksGame(start+180);TickHoly();
            ok(prayerStart<0 && Pawn.CurJobDef!=HolyDefs.YJZ_HolyPrayer && mech.health.hediffSet.HasHediff(HolyDefs.YJZ_HolyWard),
                "prayer releases with ward after three seconds");
            Choice("圣卫侍机").Toggle();Choice("巽令").Toggle();ChoiceTick();
            ok(guardReady==0 && orderReady==0 && repeatTarget==null && guardContactUntil==0,"options wait for the first manual order");
            GiveWindOrder(foe);CallGuard();
            ok(repeatTarget==foe && guardContactUntil>HolyLight.Now && guardReady>HolyLight.Now && orderReady>HolyLight.Now,
                "player arms wind and guard independently");
        }

        internal void ResumeChoices(Pawn mech,Action<bool,string> ok)
        {
            var foe=repeatTarget;
            ok(renewGuard && repeatOrder && releasePrayer && foe?.Spawned==true && guardContactUntil>HolyLight.Now,"preferences and active orders persist");
            var map=Pawn.Map;
            var first=map.mapPawns.AllPawnsSpawned.OfType<MingshengGuardian>().Single(g=>g.Ward==mech);
            float before=Energy;int order=orderReady,guard=guardReady;
            for(int i=0;i<41;i++) ChoiceTick();
            ok(orderReady==order && guardReady==guard && wishReady==0 && chorusReady==0 && Energy==before,"independent cooldowns and no automatic ultimates");
            first.Destroy();
            for(int i=0;i<10;i++)ChoiceTick();
            ok(orderReady>order && WindTarget==foe && guardReady==guard && Energy==before,"only the manually specified target is marked again");
            for(int i=0;i<31;i++)ChoiceTick();
            ok(guardReady>guard && before-Energy==ElementCost(YunjianziSkills.Guard) &&
                map.mapPawns.AllPawnsSpawned.OfType<MingshengGuardian>().Count(g=>g.Ward==mech)==1,"threatened machine receives one replacement guard");
            order=orderReady;guard=guardReady;before=Energy;
            foe.Position=Pawn.Position+IntVec3.East*40;foe.Notify_Teleported();
            for(int i=0;i<15;i++)ChoiceTick();
            ok(repeatTarget==null && guardContactUntil==0,"loss of contact ends both repeats");
            foe.Position=Pawn.Position+IntVec3.East*8;foe.Notify_Teleported();
            ChoiceTick(2500);
            ok(orderReady==order && guardReady==guard && before==Energy && wishReady==0 && chorusReady==0,"re-entry needs a new manual decision");
            GiveWindOrder(foe);Choice("巽令").Toggle();
            ok(repeatTarget==null && !repeatOrder,"right-click during cooldown cancels renewal");
            ChoiceTick(1500);
            Choice("巽令").Toggle();GiveWindOrder(foe);
            var next=PawnGenerator.GeneratePawn(PawnKindDef.Named("YJZ_Entity_Blade"),Faction.OfEntities);
            GenSpawn.Spawn(next,foe.Position+IntVec3.North,map);
            order=orderReady;
            foe.Kill(null);
            ok(repeatTarget==null && WindTarget==next,"death relays the remaining sign but never the repeat order");
            ChoiceTick(1600);
            ok(orderReady==order && !UnderOrder(next),"new foe never inherits a paid or repeated cast");
            Choice("静心祝").Toggle();Pray();
            ChoiceTick(240);
            ok(prayerStart>=0 && Pawn.CurJobDef==HolyDefs.YJZ_HolyPrayer,"long manual prayer remains available");
            Pray();
            ok(prayerStart<0,"manual prayer release preserved");
        }
    }
}
