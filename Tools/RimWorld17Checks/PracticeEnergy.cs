using System;
using System.Linq;
using RimWorld;
using Verse;
using S = Yunjianzi.YunjianziSkills;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static void EnergyAudit()
        {
            if(phase==60)
            {
                Check(c.Blade.swallowSunReady>Now && c.Seal(10),"swallow sun lock survives save/load");
                float before=c.Energy;
                At(c.Blade.swallowSunReady-1);
                c.OnSwordKill(map,pawn.Position,false);
                Check(c.Energy==before,"no extra refund inside 20 seconds");
                At(Now+1);
                c.OnSwordKill(map,pawn.Position,false);
                Check(Math.Abs(c.Energy-before-3840)<.01,"seal ready after 20 seconds");
                Reload(61);return;
            }
            WardRealm(2);c.AddCultivation(c.Missing,false);
            foreach(var id in new[]{S.BlinkStrike,S.SwordRain,S.ArrayCore,S.ArrayTeleport}) Perk(id);
            Check(c.EnergyMax==400 && c.ElementCost(S.BlinkStrike)==20 && c.ElementCost(S.SwordRain)==80 &&
                c.ElementCost(S.ArrayTeleport)==100,"early prices preserved");
            c.CheckEarlyReserve(Check);
            WardRealm(4);
            Check(c.ElementCost(S.SwordRain)==80,"breakthrough without cultivation does not raise price");
            c.AddCultivation(c.Missing,false);
            Check(c.ElementCost(S.BlinkStrike)==200 && c.ElementCost(S.SwordRain)==640 &&
                c.ElementCost(S.ArrayTeleport)==240 && c.ElementCost(S.ArrayStorm)==560,"golden core prices");
            WardRealm(5);c.AddCultivation(c.Missing,false);
            foreach(var id in new[]{S.SwordRainGolden,S.SwordRainSpirit,S.ArrayStorm})Perk(id);
            pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(YJZDefOf.YJZ_Apparel_CloudSwordArray),true);
            pawn.drafter.Drafted=true;
            Check(c.WornRobe!=null && c.WearingCloudSwordArray && c.EnergyMax==32000,"endgame gear and pool");
            Move(pawn,Cell(0,15));
            c.AuditSpiritCosts(Check,Note,WardAttacker(8,15));
            Save(60,"PracticeEnergy");
        }
    }

    public sealed partial class CompYunjianziCultivation
    {
        internal void CheckEarlyReserve(Action<bool,string> ok)
        {
            Energy=169;
            ok(FollowUpReserve==150 && !CanAffordFollowUp(S.BlinkStrike),"early reserve includes opening a dormant field");
            Energy=170;
            ok(CanAffordFollowUp(S.BlinkStrike),"exact reserve boundary");
            domainEndTick=HolyLight.Now+3600;
            ok(FollowUpReserve==100,"already open field not reserved twice");
            domainEndTick=0;
        }

        internal void AuditSpiritCosts(Action<bool,string> ok,Action<string> note,Pawn target)
        {
            var path=WornRobe.Active;
            path.xp=RobePath.Cost(50);
            void Equip(params Stitch[] traits)
            {
                path.picks=traits.Select(s=>4*(int)s+2).ToList();
                path.casts=path.dew=0;
                Shield=0; Energy=EnergyMax;
            }
            Equip();
            ok(ElementCost(S.BlinkStrike)==800 && ElementCost(S.SwordRain)==2560 && BlinkCost==1010 &&
                SpearCost==2290 && FollowUpReserve==3200,"endgame prices and combined field fee");
            var labels=CompGetGizmosExtra().OfType<Command>().ToList();
            bool Tip(string name,string price)=>labels.Any(g=>g.defaultLabel?.Contains(name)==true &&
                g.defaultDesc?.Contains(price)==true);
            ok(Tip("缩地御剑","800") && Tip("天剑雨","2560") && Tip("雷遁","960") &&
                Tip("万钧天狱","2240"),"gizmo prices match actual skills");
            Energy=2559;
            ok(!PaySwordRain() && Energy==2559,"failed rain costs nothing");
            Energy=2560;
            ok(PaySwordRain() && Energy==0,"manual rain can spend last energy");
            Energy=3999;
            ok(!TryBlink(target,false) && Energy==3999,"automatic strike protects reserve");
            Energy=800;
            ok(TryBlink(target,true) && Energy==0,"manual strike can spend reserve");
            Equip(Stitch.Spring,Stitch.Low,Stitch.Tide);
            ok(ThreadPower(Stitch.Spring)==8 && Math.Abs(PassivePerSecond-.00108*1.8)<.000001,
                "spring doubles only its bonus");
            Energy=EnergyMax*.29f;
            ok(Math.Abs(PassivePerSecond-.00108*3.72)<.000001,"low-energy bonus below 30 percent");
            Shield=ShieldMax;
            ok(Math.Abs(PassivePerSecond-.00108*(2*2.36*1.32-1))<.000001,"full shield bonus stacks once");
            Pawn.drafter.Drafted=false;
            lastDamageTick=HolyLight.Now-1800;
            ok(Math.Abs(PassivePerSecond-.0012*2.25*2.36*1.32)<.000001,"idle rate unchanged");
            Pawn.drafter.Drafted=true;
            // Price and cooldown stress test. Refill one second at a time. Stagger skills,
            // no kills, potion, cooldown procs or extra opening charges. Count missed slots.
            orbitStars=5;
            learnedSkills.Add(S.HighTide);
            (int count,int heavy,float minute) Fight(string route,bool legacy=false,params Stitch[] perks)
            {
                Equip(perks);
                int count=0,heavy=0,first=-1,miss=0,fieldEnd=0;
                float shortFight=0,minute=0;
                for(int t=0;t<120;t++)
                {
                    void Use(string id,int offset,int interval,int previous=0)
                    {
                        if(t<offset || (t-offset)*60%interval!=0)return;
                        int cost=legacy && previous>0 ? previous : ElementCost(id);
                        bool open=(id==S.ArrayStorm || id==S.ArrayTeleport) && t>=fieldEnd;
                        if(open) cost+=ElementCost(S.ArrayCore);
                        bool reserve=route.Contains("auto") && id==S.BlinkStrike && !CanAffordFollowUp(id);
                        bool cast=!reserve && (!legacy && id==S.SwordRain ? Energy>=cost && PaySwordRain() : CastWithRobe(cost,false));
                        if(cast)
                        {
                            if(open)fieldEnd=t+60;
                            count++;
                            if(id==S.ArrayStorm || id==S.SwordRain)heavy++;
                        }
                        else {miss++;if(first<0)first=t;}
                    }
                    if(route.Contains("thunder"))
                    {
                        Use(S.ArrayStorm,0,RobeCooldown(600),500);
                        Use(S.ArrayTeleport,4,RobeCooldown(1200),100);
                    }
                    if(route.Contains("sword"))
                    {
                        Use(S.BlinkStrike,2,BlinkDelay,20);
                        Use(S.SwordRain,6,SwordRainCooldownTicks,80);
                    }
                    if(route.Contains("water"))
                    {
                        Use(S.Wave,0,ElementDelay(720));
                        Use(S.Ocean,4,ElementDelay(3600));
                    }
                    if(route.Contains("fire"))
                    {
                        Use(S.FireVolley,3,5*ElementDelay(120));
                        Use(S.MeteorRain,5,ElementDelay(1200));
                        Use(S.FlameEcho,8,ElementDelay(1800));
                    }
                    Energy+=EnergyMax*PassivePerSecond;
                    if(t==19)shortFight=Energy/EnergyMax;
                    if(t==59)minute=Energy/EnergyMax;
                }
                note($"{route} {(legacy?"old":"new")} [{string.Join(",",perks)}] 20s={shortFight:P1} 60s={minute:P1} 120s={Energy/EnergyMax:P1} casts={count}/{count+miss} heavy={heavy} firstMiss={first}");
                return (count,heavy,minute);
            }
            const string both="sword+thunder";
            var old=Fight(both,true);
            foreach(string route in new[]{"sword","thunder","water","fire"})
            {
                var solo=Fight(route);
                ok(solo.minute>.43f && solo.minute<.62f,route+" sustainable first minute");
            }
            var plain=Fight(both);
            var waterFire=Fight("water+fire");
            var natural=Fight(both,false,Stitch.Spring,Stitch.Low);
            var mixed=Fight(both,false,Stitch.Spring,Stitch.Low,Stitch.Rebate,Stitch.Cycle);
            Fight("water+fire",false,Stitch.Spring,Stitch.Low,Stitch.Rebate,Stitch.Cycle);
            foreach(var route in new[]{"auto-sword+thunder+fire","auto-sword+water+fire"})
            {
                var baseBuild=Fight(route);
                var recoveryBuild=Fight(route,false,Stitch.Spring,Stitch.Low,Stitch.Rebate,Stitch.Cycle);
                ok(recoveryBuild.count>baseBuild.count && recoveryBuild.minute>baseBuild.minute,
                    route+" extra casts with the same automatic reserve");
            }
            ok(old.minute>.9f && Math.Abs(plain.minute-waterFire.minute)<.10f,"comparable dual paths");
            ok(natural.count>plain.count && natural.heavy>plain.heavy && mixed.count>natural.count,
                "recovery buys additional casts including a major skill");
            Equip();
            Blade.slots[2]=10;
            OnSwordKill(Pawn.Map,Pawn.Position,false);
            ok(Blade.swallowSunReady==0,"full energy does not waste kill refund");
            Energy=0;
            for(int i=0;i<10;i++)OnSwordKill(Pawn.Map,Pawn.Position,false);
            ok(Math.Abs(Energy-3840)<.01 && Blade.swallowSunReady==HolyLight.Now+1200,"ten simultaneous kills give one refund");
        }
    }
}
