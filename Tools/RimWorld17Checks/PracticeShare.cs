using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;
using UnityEngine;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        internal int ShareLimit => ShenjiLimit;
        internal void ShareBlink() => autoBlink=true;
        internal bool ShareJump(IntVec3 at)
        {
            int before=swordRainCharges;
            TryCastSwordRain(at);
            return swordRainCharges==before-1;
        }
    }

    internal static partial class PracticeRuntime
    {
        static List<Pawn> shareTargets;
        static Pawn[] shareTeam;
        static float ownerDamage,teamDamage,linkDamage,untracked;
        static int firstOwner,firstMachine,shareStart;
        static void ShareBefore(Thing __instance,out bool __state)
        {
            __state=shareTargets!=null && __instance is Pawn p && shareTargets.Contains(p) && Standing(p);
        }
        static void ShareAfter(bool __state,DamageInfo dinfo,DamageWorker.DamageResult __result)
        {
            if(!__state || __result==null || __result.totalDamageDealt<=0)return;
            float d=__result.totalDamageDealt;
            if(dinfo.Instigator==pawn)
            {
                if(SanyuanDamage.InsideEffect>0)linkDamage+=d;
                else {ownerDamage+=d;if(firstOwner<0)firstOwner=Now-shareStart;}
            }
            else if(dinfo.Instigator is Pawn p && shareTeam.Contains(p))
            {
                teamDamage+=d;if(firstMachine<0)firstMachine=Now-shareStart;
            }
            else untracked+=d;
        }
        static ThingWithComps ShareGear(string id, ThingDef stuff=null)
        {
            var t=(ThingWithComps)ThingMaker.MakeThing(Def(id),stuff);
            t.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Normal,ArtGenerationContext.Colony);
            return t;
        }
        const int SeedsPerShare=6;
        static bool ShareAssault=>GenCommandLine.CommandLineArgPassed("YJZShareAssault");
        static bool ShareVerify=>GenCommandLine.CommandLineArgPassed("YJZShareVerify");
        static string ShareSheet=>Path.Combine(Folder,ShareVerify?"share-verify.csv":ShareAssault?"assault.csv":"share.csv");
        static int shareVariant;
        static void CompareVolley(int r,int mode,int seed,int variant)
        {
            // Run only inside the isolated audit process. Compare the same two
            // machines with their starter gun, stock coil and shorter aim cycle.
            shareVariant=variant;
            var gun=Def("YJZ_Weapon_Shenji_Gatling");
            var verb=gun.Verbs.First();
            var cooldown=StatDefOf.RangedWeapon_Cooldown;
            var normalAim=verb.warmupTime;
            var normalCd=gun.statBases.First(x=>x.stat==cooldown).value;
            try
            {
                if(r==2 && ShareAssault)
                {
                    verb.warmupTime=variant==2?1.25f:2.5f;
                    gun.SetStatBaseValue(cooldown,variant==2?158f/60f:83f/60f);
                }
                FightShare(r,mode,seed);
            }
            finally
            {
                verb.warmupTime=normalAim;
                gun.SetStatBaseValue(cooldown,normalCd);
            }
        }
        static void FightShare(int r,int mode,int seed)
        {
            Rand.PushState(19001+seed+100*r);
            try
            {
                EquipShare(r);
                int range=new[]{11,17,22,11,17,22}[seed];
                int budget=new[]{0,250,1150,3100,5600,9900}[r];
                var squad=r==1?new List<Pawn>{PawnGenerator.GeneratePawn(PawnKindDef.Named("YJZ_Entity_"+(seed%2==0?"Blade":"Hunter")),Faction.OfEntities)}
                    :YunjianziEntities.Generate(budget);
                if(squad.Count==0)throw new Exception("no enemies");
                int w=seed<3?5:7;
                for(int i=0;i<squad.Count;i++)
                {
                    var e=squad[i];
                    var comp=e.TryGetComp<CompYunjianziEntity>();
                    if(comp!=null)comp.residenceRaider=true;
                    int row=i%w;
                    int z=(row+1)/2*(row%2==0?1:-1)*(seed<3?2:3);
                    GenSpawn.Spawn(e,Cell(-10+range+(i/w)*2,-9+z),map);
                }
                if(ShareAssault || (ShareVerify && mode>=3))LordMaker.MakeNewLord(Faction.OfEntities,new LordJob_AssaultColony(Faction.OfEntities,
                    canKidnap:false,canTimeoutOrFlee:false,canSteal:false),map,squad);
                shareStart=Now;firstOwner=firstMachine=-1;
                ownerDamage=teamDamage=linkDamage=untracked=0;
                shareTargets=squad;
                if((mode==1 || mode==4) && !c.ShareJump(Cell(-11+range,-9)))throw new Exception("no jump");
                if(mode==2 && c.Rally(c.Sanyuan)!=shareTeam.Length)throw new Exception("rally incomplete");
                for(int t=0;t<1800 && squad.Any(Standing);t++)
                {
                    if(t%12==0 && (mode!=2 || t>=12))
                    {
                        if(Standing(pawn) && pawn.Drafted && pawn.stances.curStance is not Stance_Warmup)Aim(pawn,squad);
                        foreach(var g in shareTeam)if(Standing(g) && g.stances.curStance is not Stance_Warmup)Aim(g,squad);
                    }
                    Find.TickManager.DoSingleTick();
                }
                int sampleMode=mode+10*shareVariant;
                var rowData=FormattableString.Invariant($"{r},{sampleMode},{seed},{range},{shareTeam.Length},{c.ShadowCount},{budget},{squad.Count},{squad.Count(Standing)},{Now-shareStart},{firstOwner},{firstMachine},{ownerDamage:F3},{teamDamage:F3},{linkDamage:F3},{untracked:F3},{shareTeam.Count(Standing)},{(Standing(pawn)?1:0)},{string.Join("+",squad.Select(e=>e.kindDef.defName.Replace("YJZ_Entity_","")))}");
                Note("SHARE "+rowData);
                File.AppendAllText(ShareSheet,rowData+"\n");
                if(ownerDamage+teamDamage<=0)throw new Exception("no outgoing damage");
            }
            finally {shareTargets=null;Rand.PopState();}
        }
        static bool ShareAudit()
        {
            if(phase==3000)
            {
                new Harmony("local.yjz.practice.share").Patch(AccessTools.Method(typeof(Thing),"TakeDamage"),
                    prefix:new HarmonyMethod(typeof(PracticeRuntime),nameof(ShareBefore)),
                    postfix:new HarmonyMethod(typeof(PracticeRuntime),nameof(ShareAfter)));
                File.WriteAllText(ShareSheet,"realm,mode,seed,distance,count,blades,budget,enemies,left,ticks,firstOwner,firstTeam,owner,team,link,other,standing,alive,types\n");
            }
            int trial=phase-3000;
            if(ShareVerify)
            {
                // Recheck the XML actually loaded from the release, with no test overrides.
                int opening=trial%4;
                FightShare(2,opening<2?opening:opening+1,trial/4);
                if(trial+1==4*SeedsPerShare)return true;
                Reload(phase+1);return false;
            }
            if(ShareAssault)
            {
                int index=trial%10,seed=trial/10;
                if(index<5)CompareVolley(index+1,0,seed,0);
                else if(index==5)CompareVolley(2,1,seed,0);
                else CompareVolley(2,index%2,seed,index<8?1:2);
                if(trial+1==10*SeedsPerShare)return true;
                Reload(phase+1);return false;
            }
            int slot=trial%12;
            FightShare(slot<5?slot+1:slot<9?slot-3:slot-6,slot<5?0:slot<9?1:2,trial/12);
            if(trial+1==12*SeedsPerShare)return true;
            Reload(phase+1);return false;
        }

        static void EquipShare(int r)
        {
            WardRealm(r);c.AddCultivation(c.Missing,false);
            story.nextSiteTry=Now+600000;
            Perk(YunjianziSkills.SummonZhuxie);Perk(YunjianziSkills.ShenjiSummon);
            if(r>=2)
            {
                Perk(YunjianziSkills.ShenjiPairControl);Perk(YunjianziSkills.ShenjiShield);
                Perk(YunjianziSkills.ShenjiGatling);Perk(YunjianziSkills.SwordWard);
                Perk(YunjianziSkills.BlinkStrike);Perk(YunjianziSkills.SwordRain);c.ShareBlink();
            }
            if(r>=3)
            {
                Perk(YunjianziSkills.ShenjiDualControl);Perk(YunjianziSkills.ShenjiGauss);
                Perk(YunjianziSkills.SwordShadowsI);Perk(YunjianziSkills.BlinkChain);
                Perk(YunjianziSkills.SwordRainGolden);
                pawn.apparel.Wear((Apparel)ShareGear("YJZ_Apparel_CloudSwordArray"),true);
                pawn.apparel.Wear((Apparel)ShareGear("YJZ_Apparel_SanyuanMiyi"),true);
                if(!c.WearingCloudSwordArray || c.Sanyuan?.Active!=true)throw new Exception("missing artifacts");
            }
            if(r>=4)
            {
                Perk(YunjianziSkills.ShenjiDarkShield);Perk(YunjianziSkills.ShenjiRecallRepair);
                Perk(YunjianziSkills.ShenjiLegendaryFirepower);Perk(YunjianziSkills.ShenjiRicochetLaser);
                Perk(YunjianziSkills.SwordShadowsII);Perk(YunjianziSkills.SwordHealing);
            }
            if(r>=5)
            {
                Perk(YunjianziSkills.ShenjiQuadControl);Perk(YunjianziSkills.SwordShadowsIII);
                Perk(YunjianziSkills.ArmorIgnore);Perk(YunjianziSkills.SwordRainSpirit);
            }
            pawn.equipment.DestroyAllEquipment();
            pawn.equipment.AddEquipment(ShareGear("YJZ_Weapon_Zhuxie"));
            Move(pawn,Cell(-10,-9));pawn.drafter.Drafted=true;
            mech.DeSpawn();
            int n=new[]{0,1,2,4,4,9}[r];
            if(c.ShareLimit!=n)throw new Exception("roster mismatch");
            shareTeam=new Pawn[n];
            string weapon=new[]{"","Assault","Gatling","Gauss","Legendary","Legendary"}[r];
            if(shareVariant==1)weapon="Assault";
            var kind=PawnKindDef.Named(r<=2?"YJZ_Shenji":r==3?"YJZ_Shenji_Lingwei":"YJZ_Shenji_Tianjiang");
            for(int i=0;i<n;i++)
            {
                var g=shareTeam[i]=PawnGenerator.GeneratePawn(kind,Faction.OfPlayer);
                g.equipment.DestroyAllEquipment();
                g.apparel.DestroyAll();
                g.apparel.Wear((Apparel)ShareGear("Milian_Lining",YJZDefOf.Milira_FeatherThread),false);
                g.apparel.Wear((Apparel)ShareGear("YJZ_Apparel_ShenjiArmor_"+(r<=2?"Base":r==3?"Intermediate":"Final")),false);
                if(r>=3)g.apparel.Wear((Apparel)ShareGear(r==3?"YJZ_Apparel_ShenjiVisor":"YJZ_Apparel_JiuxiaoImmortalCrown"),false);
                g.equipment.AddEquipment(ShareGear("YJZ_Weapon_Shenji_"+weapon));
                GenSpawn.Spawn(g,Cell(-11,-9+new[]{-1,1,-2,2,-3,3,-4,4,0}[i]),map);
                g.GetComp<CompYunjianziShenji>().BindTo(pawn);
                g.drafter.Drafted=true;
            }
            for(int k=0;k<65;k++)Find.TickManager.DoSingleTick();
            if(shareTeam.Any(g=>!g.Drafted||!ActiveGuard(g)||g.equipment.Primary?.def.defName!="YJZ_Weapon_Shenji_"+weapon))throw new Exception("inactive machine");
            if(weapon=="Gatling")
            {
                var gun=shareTeam[0].equipment.Primary;
                var actual=gun.GetStatValue(StatDefOf.RangedWeapon_Cooldown);
                var aim=gun.def.Verbs.First().warmupTime;
                if(Math.Abs(aim+actual-233f/60f)>.002f)throw new Exception($"unexpected cycle {aim} + {actual}");
                if(ShareVerify && Math.Abs(aim-1.25f)>.001f)throw new Exception("release aim mismatch");
                Note($"VOLLEY aim={aim:F3} cd={actual:F3}");
            }
            c.Energy=c.EnergyMax;c.Shield=c.ShieldMax;
        }
    }
}