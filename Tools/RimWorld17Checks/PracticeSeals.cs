using System;
using System.Linq;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        // A full-health boss, depleted shield and the third strike ready.
        internal void CheckSealCombinations(Pawn boss,Action<string> note)
        {
            var z=Blade;
            RealmHediff.Severity=5;
            cultivatedEnergyMax=RealmEnergyCap;
            z.path.picks.Clear();
            int now=Find.TickManager.TicksGame;
            for(int n=0;n<243;n++)
            {
                int key=n;
                z.slots=Enumerable.Repeat(-2,5).ToList();
                for(int i=0;i<5;i++){
                    var hand=z.Hand(i);
                    if(!z.Choose(i,hand[key%3]) || hand.Count(z.Has)!=1)throw new Exception("seal choice "+n+"/"+i);
                    key/=3;
                }
                z.emberUntil=now+720;
                z.path.chain=2;Shield=0;Energy=EnergyMax;
                pureSuppressedUntil=0;
                blinkEarliest=rainEarliest=0;
                blinkReadyTick=swordRainNextChargeTick=now+1200;
                swordRainCharges=0;
                var s=z.slots;
                float factor=1+(s[1]==9?.75f:0)+(s[4]==24?1.4f:0);
                float blade=140f*factor;
                float direct=1+(s[0]==3?.8f:0)+(s[1]==5?2.1f:0)+(s[2]==12?1.2f:0)+(s[4]==20?2.7f:0);
                if(Math.Abs(SwordDamage*RobeHitFactor(boss)-blade*direct)>.01f ||
                   Math.Abs(ShadowDamage-blade*.55f*(s[1]==8?1.85f:1))>.01f ||
                   Math.Abs(RainShadowDamage-blade*.70f*(s[1]==8?1.85f:1))>.01f ||
                   Math.Abs(BlinkDamage-blade*(s[2]==11?4.8f:3f))>.01f ||
                   SwordRainDamage!=UnityEngine.Mathf.RoundToInt(84*factor*(s[4]==23?2.1f:1)))
                    throw new Exception("damage stacking "+n);
                RobeStrike();
                float ward=(s[0]==3?.25f:0)+(s[3]==16?.12f:0);
                if(Math.Abs(Shield-ShieldMax*ward)>.01f || blinkReadyTick!=now+1200-(s[3]==16?120:0) ||
                   swordRainNextChargeTick!=now+1200-(s[2]==10?180:0))throw new Exception("recovery stacking "+n);
            }
            note("PASS 243 five-seal combinations at realm 5: melee, shadow, blink, rain, ward and two cooldowns");
        }
    }

    internal static partial class PracticeRuntime
    {
        // -YJZPracticeAudit -YJZSealAudit on an isolated colony only.
        static RobeWindow sealWindow;
        static bool SealAudit()
        {
            Pawn Spawn(string kind,int x,Faction faction=null)
            {
                var target=PawnGenerator.GeneratePawn(PawnKindDef.Named(kind),faction??Faction.OfEntities);
                GenSpawn.Spawn(target,Cell(x,12),map);
                return target;
            }
            Pawn Lord(int index)=>Spawn("YJZ_Entity_"+YunjianziEntities.Ids[CompZhuxie.Roles[index]],3*index-8);
            void Kill(Pawn target,Pawn killer)
            {
                var end=target.TryGetComp<CompWorldEnd>();
                if(end!=null)end.exposedUntil=Now+1000;
                target.Kill(new DamageInfo(DamageDefOf.Cut,400,2,-1,killer));
                if(!target.Dead)throw new Exception("live target "+target);
            }
            void Show(int index,int next)
            {
                foreach(var w in Find.WindowStack.Windows.Where(w=>w.forcePause).ToList())Find.WindowStack.TryRemove(w,false);
                Messages.Clear();
                sealWindow=new RobeWindow(c,c.WornRobe){swordPage=true,sealPage=index};
                Find.WindowStack.Add(sealWindow);
                phase=next;frame=0;
            }
            GameCondition Night()=>map.gameConditionManager.ActiveConditions.SingleOrDefault(x=>x.def.defName=="YJZ_CrowNight");
            if(phase==0)
            {
                Setup();c.RealmHediff.Severity=5;
                Kill(Lord(0),pawn);
                var blade=c.Blade;
                Check(!c.HoldingZhuxie && blade.slots.All(s=>s==-1),"no unlock without sword");
                pawn.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(YJZDefOf.YJZ_Weapon_Zhuxie));
                Kill(Spawn("YJZ_Entity_Blade",7),pawn);
                var counts=new BookChoices(c,c.WornRobe);
                Check(!counts.HasSeals && !counts.SwordTip.Contains("剑印") && !counts.SwordTip.Contains("首领") &&
                    Enumerable.Range(0,5).All(i=>blade.Hand(i).Length==0 && !blade.Choose(i,i*5)),"no preview, tooltip, unlock or hidden choice");
                Show(2,1);return false;
            }
            if(phase==1)
            {
                Check(sealWindow.sealPage==-1,"stale selection hidden");
                ScreenshotTaker.TakeNonSteamShot("sword-before");phase=2;frame=0;return false;
            }
            if(phase==2)
            {
                sealWindow.Close();
                var crow=Lord(2);
                Check(Night()?.Permanent==true && !Find.World.gameConditionManager.ActiveConditions.Contains(Night()),"local night on spawn");
                At(Now+210);
                Check(Night().SkyTargetLerpFactor(map)==1f && Night().SkyTarget(map).Value.glow==0f,"daylight reduced to zero");
                var other=Spawn("YJZ_Entity_Crow",9);
                var night=Night();
                other.DeSpawn();
                Check(Night()==night,"single condition, second departure does not end night");
                crow.DeSpawn();
                Check(Night()==null,"last departure ends night");
                var eclipse=GameConditionMaker.MakeCondition(GameConditionDefOf.Eclipse,12000);
                map.gameConditionManager.RegisterCondition(eclipse);
                Lord(2);
                At(Now+240);
                Save(3,"SealsDuringNight");return false;
            }
            if(phase==3)
            {
                Bind();
                Check(Night()?.SkyTargetLerpFactor(map)==1f,"one active night after reload");
                var crow=map.mapPawns.AllPawnsSpawned.Single(p=>p.TryGetComp<CompCrow>()!=null);
                Kill(crow,pawn);
                Check(Night()==null && map.gameConditionManager.ConditionIsActive(GameConditionDefOf.Eclipse),"death lifts night, unrelated eclipse preserved");
                var blade=c.Blade;
                Check(blade.slots.Count(s=>s!=-1)==1 && blade.slots[2]==-2 &&
                    blade.Hand(2).SequenceEqual(new[]{10,11,12}) && !blade.Choose(2,13) && !blade.Choose(2,0),"one unlocked row with exactly three legal choices");
                Show(2,4);return false;
            }
            if(phase==4)
            {
                ScreenshotTaker.TakeNonSteamShot("sword-open");phase=5;frame=0;return false;
            }
            if(phase==5)
            {
                sealWindow.Close();
                var blade=c.Blade;
                foreach(int i in new[]{0,1,3,4})Kill(Lord(i),i==0?mech:pawn);
                Check(blade.slots.All(s=>s==-2) && new BookChoices(c,c.WornRobe).Seals==5 &&
                    Enumerable.Range(0,5).SelectMany(blade.Hand).Distinct().Count()==15,"all five kills, 15 distinct cards, five decisions");
                var sword=pawn.equipment.Primary;
                pawn.equipment.Remove(sword);
                Check(!blade.Choose(1,5),"no selection without equipped sword");
                pawn.equipment.AddEquipment(sword);
                for(int i=0;i<5;i++){
                    Check(blade.Choose(i,blade.Hand(i)[0]) && !blade.Choose(i,blade.Hand(i)[1]),"choose once "+i);
                }
                Kill(Lord(0),pawn);
                Check(blade.slots.All(id=>id>=0 && blade.Has(id)),"five together, no duplicate roll");
                Show(0,6);return false;
            }
            if(phase==6)
            {
                ScreenshotTaker.TakeNonSteamShot("sword-selected");phase=7;frame=0;return false;
            }
            if(phase==7)
            {
                sealWindow.Close();
                c.Blade.slots=new System.Collections.Generic.List<int>{4,6,-2,17,22};
                Save(8,"SealsLegacy");return false;
            }
            Bind();
            var z=c.Blade;
            Check(z.slots.SequenceEqual(new[]{0,8,-2,15,23}) && z.Hand(2).Length==3 && z.Choose(2,12),"old choices map to stronger seals, pending pick retained");
            Check(Enumerable.Range(0,25).All(id=>z.Hand(id/5).Contains(CompZhuxie.SealFor(id).Id)),"all 25 legacy effects covered");
            var boss=Lord(0);
            c.CheckSwordPowers(Spawn("Mech_CentipedeGunner",-11,Faction.OfMechanoids),boss,Check,Note);
            c.CheckSealCombinations(boss,Note);
            return true;
        }
    }
}
