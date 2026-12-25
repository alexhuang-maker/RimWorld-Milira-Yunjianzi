using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        // Read actual engagements, keeping "incapacitated" distinct from "dead".
        // A bounded time trial replays their occupation of the same 8-hour activity
        // window as Routes. During closed retreats report exposure independently.
        sealed class BurdenSample
        {
            internal int seed,route,realm,mode,role,ticks,threats,down,dead,repair;
            internal float reward;
            internal BurdenSample(string row)
            {
                string[] s=row.Split(',');
                int I(int i)=>int.Parse(s[i]);
                seed=I(0);route=I(1);realm=I(2);mode=I(3);role=I(5);ticks=I(9);
                threats=I(11);down=I(12);dead=I(13);repair=I(14);
                reward=float.Parse(s[22],System.Globalization.CultureInfo.InvariantCulture);
            }
        }
        static bool costHeader;
        static void CostRoute(int seed,int route,int variant,int delay)
        {
            string ledger=Path.Combine(Folder,"costs.csv");
            if(!costHeader)
            {
                File.WriteAllText(ledger,"seed,route,variant,delay,realm,days,cumulative,practice,build,repairs,field,missed,waves,home,homeGain,entryDay,exposed,rested,closing,wearRisk\n");
                costHeader=true;
            }
            var samples=File.ReadAllLines(Path.Combine(Folder,"before-defense.csv")).Skip(1)
                .Concat(File.ReadAllLines(Ledger).Skip(1)).Select(s=>new BurdenSample(s)).ToList();
            var defended=File.ReadAllLines(Path.Combine(Folder,"after-defense.csv")).Skip(1)
                .Select(s=>new BurdenSample(s)).ToList();
            Check(c.Realm==1 && c.EnergyMax==10,"cost replay inheritance");
            int start=Now;
            int next=YunjianziPursuitRules.LockTick(start,false);
            var random=new System.Random(seed);
            int raidIndex=seed-717;
            if(route==1)pawn.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(YJZDefOf.YJZ_Weapon_Zhuxie));
            Perk(route==2?YunjianziSkills.ShenjiSummon:route==1?YunjianziSkills.ArrayCore:YunjianziSkills.Tread);
            int repairTicks=(int)Math.Round(120f/pawn.GetStatValue(StatDefOf.MechRepairSpeed));
            int kitWork=(int)new[]{"YJZ_Gestate_Qingyu","YJZ_Make_ShenjiArmor_Base","YJZ_Make_Shenji_Assault"}.Sum(id=>DefDatabase<RecipeDef>.GetNamed(id).workAmount);
            Rand.PushState(3200+seed-717);
            try
            {
                for(int realm=1;realm<=4;realm++)
                {
                    int enter=Now,day=0,practice=0,build=0,repairs=0,field=0,missed=0,waves=0,home=0;
                    float credit=0;
                    if(realm==3){Flags();At(Now+delay*60000);}
                    var b=realm<=2?cushion:platform;
                    var seat=b.TryGetComp<CompYunjianziMeditationSeat>();
                    // Charge a measured fight and repair before allowing more practice.
                    // For a raid in the 16-hour gap the duty is deducted the next morning.
                    int debt=0;
                    void HomeDefense()
                    {
                        var row=samples.Single(x=>x.mode==2 && x.route==route && x.seed==717+raidIndex%5);
                        if(row.dead!=0 || row.threats!=0)throw new Exception("cannot price an unresolved active defense");
                        raidIndex++;waves++;home+=row.ticks;repairs+=row.repair*repairTicks;
                        debt+=row.ticks+row.repair*repairTicks;
                        if(row.reward>0)
                        {
                            float amount=c.ResidenceReward(row.reward);
                            c.AddCultivation(amount,false);credit+=amount;c.EarnInsight();
                        }
                        next=Now+GameComponent_YunjianziPursuit.Settings.raidInterval;
                    }
                    while(!c.CanBreakthrough && day<90)
                    {
                        int dawn=Now;
                        bool away=realm==4 && (day==1 || day==4);
                        int role=random.Next(5);
                        bool available=random.Next(100)<80;
                        if(!away && next<=Now)HomeDefense();
                        if(route==2 && realm==3 && (day==0||day==2))
                        {
                            debt+=kitWork;build+=kitWork;
                        }
                        if(realm>=2 && available && route==0 && !c.CanBreakthrough)
                            Dose(day%2==1 && c.zuowangTicks==0 ? AlchemyPillEffect.Zuowang : AlchemyPillEffect.Lingqi);
                        if(realm>=2 && available && route!=0 && !c.CanBreakthrough)
                        {
                            // One early escort until the new units finish gestating.
                            bool early=realm==2 || (realm==3 && day<4);
                            int fieldMode=route==2 && variant==1 && early ? 4 : 0;
                            int sampleRealm=route==1 || early?2:3;
                            var row=samples.Single(x=>x.mode==fieldMode && x.route==route && x.realm==sampleRealm && x.role==role);
                            int time=Math.Max((route==1?2:1)*2500,row.ticks);
                            debt+=time+row.repair*repairTicks;field+=time;repairs+=row.repair*repairTicks;
                            if(row.threats!=0)missed++;
                            else Defeat(role,route==1 || fieldMode==4?pawn:mech);
                        }
                        if(away)
                        {
                            foreach(int id in new[]{role,(role+2)%5,day==1?7:10})Defeat(id,route==2?mech:pawn);
                            story.nodes.Add(new YunjianziNodeState{index=day==1?1:2,complete=true});
                            if(day==1)next=Math.Max(next,dawn+120000);
                            // Visits replace the day's whole activity block, as in Routes.
                            debt=Math.Max(0,debt-20000);
                            At(dawn+60000);day++;continue;
                        }
                        int used=0;
                        while(used<20000)
                        {
                            At(dawn+used);
                            if(next<=Now)HomeDefense();
                            if(debt>0)
                            {
                                int busy=Math.Min(20000-used,debt);
                                used+=busy;debt-=busy;continue;
                            }
                            if(c.CanBreakthrough || used+60>20000)break;
                            c.MeditateForTicks(60,seat);practice+=60;used+=60;
                        }
                        At(dawn+used);
                        if(!c.CanBreakthrough)
                        {
                            while(next<dawn+60000)
                            {
                                At(Math.Max(Now,next));HomeDefense();
                                if(c.CanBreakthrough){At(Now+debt);debt=0;break;}
                            }
                            if(!c.CanBreakthrough)At(dawn+60000);
                        }
                        day++;
                    }
                    if(!c.CanBreakthrough)throw new Exception("90 days without promotion");
                    At(Now+debt);
                    int end=Now;
                    story.locked=Now>=YunjianziPursuitRules.LockTick(start,false);
                    story.nextRaid=next;
                    bool use=realm==4 && story.CanRest;
                    int exposed=story.RetreatWaves(c.RetreatHours(seat),use);
                    int risk=0;
                    Retreat(b,use,false);
                    if(use)Check(!story.CanRest && story.quietUntil>=Now,"actual 96h respite covered retreat");
                    // If a wave meets a closing job, flag remaining threats and replacements.
                    // Never book a clean victory, XP or free reconstruction for a loss.
                    for(int j=0;j<exposed;j++)
                    {
                        var row=defended.Single(x=>x.mode==1 && x.route==route && x.realm==realm && x.seed==717+raidIndex%5);
                        raidIndex++;
                        if(row.dead+row.threats+row.down>0)risk++;
                        At(Now+row.repair*repairTicks);repairs+=row.repair*repairTicks;
                        next=Math.Max(next,end)+GameComponent_YunjianziPursuit.Settings.raidInterval;
                    }
                    string line=FormattableString.Invariant($"{seed},{route},{variant},{delay},{realm},{(Now-enter)/60000d:F4},{(Now-start)/60000d:F4},{practice/2500d:F3},{build/2500d:F3},{repairs/2500d:F3},{field/2500d:F3},{missed},{waves},{home/2500d:F3},{credit:F2},{(end-start)/60000d:F4},{exposed},{(use?1:0)},{(Now-end)/2500d:F3},{risk}");
                    File.AppendAllText(ledger,line+"\n");
                }
                Check(c.Realm==5,"real job reached Huashen "+seed+"/"+route+"/"+variant);
            }
            finally{Rand.PopState();}
        }
    }
}
