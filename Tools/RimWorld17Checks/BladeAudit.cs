using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using Verse;
using RimWorld;
using UnityEngine;

namespace Yunjianzi
{
    internal static partial class RobeAudit
    {
        static int[] bladeHand,sealHand,beforeSlots;
        static int kills,merit;
        static Pawn Enemy(string id,Faction faction)
        {
            var target=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed(id),faction);
            GenSpawn.Spawn(target,new IntVec3(99,0,99),map);
            return target;
        }
        static void Defeat(Pawn target,Pawn killer)
        {
            var end=target.TryGetComp<CompWorldEnd>();
            if(end!=null)end.exposedUntil=Find.TickManager.TicksGame+1000;
            target.Kill(new DamageInfo(DamageDefOf.Cut,400,2,-1,killer,null,YJZDefOf.YJZ_Weapon_Zhuxie));
            Req(target.Dead,"not dead "+target.kindDef.defName);
        }
        static void BladePrepare()
        {
            c.RealmHediff.Severity=5;
            if(!c.HoldingZhuxie)AccessTools.Method(c.GetType(),"SummonZhuxie").Invoke(c,null);
            var z=c.Blade;
            Req(z!=null && z.slots.All(v=>v==-1),"sword not initialized");
            for(int i=0;i<=99;i++)
            {
                Req(CompZhuxie.Rare(i)<=CompZhuxie.Rare(i+1)&&CompZhuxie.Gold(i)<=CompZhuxie.Gold(i+1),"rarity");
                for(int q=0;q<100;q++)Req(CompZhuxie.Quality(q,i)<=3,"ordinary got mythic");
            }
            for(int g=0;g<=4;g++)for(int j=0;j<500;j++)
            {
                var cards=new RobePath().Hand(g,j,g==4?60:-1);
                Req(cards.All(v=>RobePath.Blade(v/4)==(g==4)),"pool leak");
            }
            Say("PASS 2500 split hands, 10000 rarity rolls");
            var original=pawn.equipment.Primary;
            pawn.equipment.Remove(original);
            Defeat(Enemy("YJZ_Entity_Tomb",Faction.OfEntities),pawn);
            Req(z.kills==0&&z.merit==0&&z.slots.All(id=>id==-1),"unarmed boss gave seal");
            pawn.equipment.AddEquipment(original);
            Say("PASS unequipped guardian cannot grant points or unlock seal");
            var ally=Enemy("Colonist",Faction.OfPlayer);
            Defeat(ally,pawn);Req(z.kills==0,"friendly");
            var raiders=Find.FactionManager.AllFactionsListForReading.First(f=>f.def.humanlikeFaction && f.HostileTo(Faction.OfPlayer));
            var human=Enemy("Pirate",raiders);
            Say($"pirate faction={human.Faction?.def.defName} hostile={human.HostileTo(pawn)} studied={c.HasOpenedBoundScroll} held={c.Blade==z} kind={human.kindDef.defName}");
            Defeat(human,pawn);Req(z.kills==1 && z.merit>0 && z.slots.All(v=>v==-1),"human credit "+z.kills);
            Say($"PASS pirate value={z.lastValue} gain={z.lastGain}");
            int old=z.kills;
            var minor=Enemy("YJZ_Entity_Blade",Faction.OfEntities);
            Defeat(minor,pawn);Req(z.kills==old+1&&z.evilKills==1,"entity");
            Say($"PASS entity value={z.lastValue} gain={z.lastGain}");
            for(int i=0;i<5;i++)
            {
                int role=CompZhuxie.Roles[i];
                var boss=Enemy("YJZ_Entity_"+YunjianziEntities.Ids[role],Faction.OfEntities);
                Defeat(boss,pawn);
                Req(z.slots[i]==-2,"boss no seal "+i+" "+z.kills);
                var hand=z.Hand(i);
                Req(hand.Distinct().Count()==3&&hand.All(id=>id/5==i),"bad boss options");
                Say("PASS "+CompZhuxie.Lords[i]+" "+string.Join(",",hand)+" gain="+z.lastGain);
            }
            Req(z.path.Level>=2&&z.Learn(z.Cards[0],50),"ordinary pick");
            Req(z.Choose(0,z.Hand(0)[0])&&!z.Choose(0,z.Hand(0)[1]),"slot lock");
            var first=Enumerable.Range(0,5).SelectMany(z.Hand).ToArray();
            Defeat(Enemy("YJZ_Entity_Tomb",Faction.OfEntities),pawn);
            Req(first.SequenceEqual(Enumerable.Range(0,5).SelectMany(z.Hand))&&z.slots[0]==first[0],"duplicate");
            Req(r.Shift(pawn,1),"switch");
            r.Active.xp=RobePath.Cost(20);
            r.Active.picks.Add((int)Stitch.Edge*4+3);
            r.Active.picks.Add((int)Stitch.Gun*4+2);
            bladeHand=z.Cards;sealHand=Enumerable.Range(0,5).SelectMany(z.Hand).ToArray();beforeSlots=z.slots.ToArray();merit=z.merit;kills=z.kills;
            win=new RobeWindow(c,r){swordPage=true};Find.WindowStack.Add(win);
        }
        static void BladeFrames()
        {
            if(++frame==6||frame==29||frame==50)Messages.Clear();
            if(stage==10){
                if(frame==14)ScreenshotTaker.TakeNonSteamShot("blade");
                if(frame==23)win.sealPage=2;
                if(frame==34)ScreenshotTaker.TakeNonSteamShot("seals");
                if(frame==43){win.swordPage=false;AccessTools.Field(typeof(RobeWindow),"showAll").SetValue(win,true);}
                if(frame==55)ScreenshotTaker.TakeNonSteamShot("shenji");
                if(frame<68)return;
                win.Close();GameDataSaveLoader.SaveGame("BladeAudit");stage=11;frame=0;GameDataSaveLoader.LoadGame("BladeAudit");return;
            }
            if(frame<25)return;
            if(stage==12){
                // Optional 1.7 BladeAudit save made before the switch to pawn-bound growth.
                map=Find.CurrentMap;
                pawn=map.mapPawns.AllPawnsSpawned.Single(p=>p.kindDef.defName=="YJZ_Yunjianzi");
                c=pawn.TryGetComp<CompYunjianziCultivation>();
                var oldBook=c.Blade;
                Req(oldBook.kills==8&&oldBook.merit>0&&oldBook.path.picks.Count==1&&oldBook.slots[0]>=0
                    &&oldBook.slots.Skip(1).All(id=>id==-2)&&Enumerable.Range(0,5).All(i=>oldBook.Hand(i).Length==3),
                    $"legacy migration kills={oldBook.kills}, merit={oldBook.merit}, picks={oldBook.path.picks.Count}");
                Say($"PASS weapon save migration kills={oldBook.kills}, merit={oldBook.merit}, slots={string.Join(",",oldBook.slots)}");
                Say("PASS BLADE");done=true;Application.Quit();return;
            }
            map=Find.CurrentMap;pawn=map.mapPawns.AllPawnsSpawned.Single(p=>p.thingIDNumber==tid);c=pawn.TryGetComp<CompYunjianziCultivation>();r=c.WornRobe;var z=c.Blade;
            Req(z!=null && z.kills==kills && z.merit==merit && bladeHand.SequenceEqual(z.Cards) && sealHand.SequenceEqual(Enumerable.Range(0,5).SelectMany(z.Hand)) && beforeSlots.SequenceEqual(z.slots),"sword save");
            Req(r.Active.picks.Count==1&&r.Active.xp==RobePath.Cost(20)&&r.Active.picks[0]/4==(int)Stitch.Gun,"migration");
            for(int i=1;i<5;i++)Req(z.Choose(i,z.Hand(i)[1]),"select");
            Req(z.slots.All(id=>id>=0&&c.Seal(id)),"5 at once");
            Say("PASS save/load, refund legacy sword points, all 5 simultaneous seals");
            var sword=pawn.equipment.Primary;pawn.equipment.Remove(sword);
            Req(c.Blade==z && !z.CanLearn && z.slots.All(id=>c.Seal(id)) && !z.Learn(z.Cards[0],50),"passives or points while unequipped");
            Defeat(Enemy("YJZ_Entity_Shield",Faction.OfEntities),pawn);
            Req(z.kills==kills && z.merit==merit,"unarmed XP");
            var pistol=(ThingWithComps)ThingMaker.MakeThing(D("Gun_Revolver"));
            pawn.equipment.AddEquipment(pistol);
            Req(!z.CanLearn&&!z.Learn(z.Cards[0],50)&&z.slots.All(id=>c.Seal(id)),"wrong primary");
            Defeat(Enemy("Mech_CentipedeGunner",Faction.OfMechanoids),pawn);
            Req(z.kills==kills && z.merit==merit,"wrong primary credit");
            pawn.equipment.Remove(pistol);pistol.Destroy();
            var spare=(ThingWithComps)ThingMaker.MakeThing(YJZDefOf.YJZ_Weapon_Zhuxie);
            pawn.equipment.AddEquipment(spare);Req(c.Blade==z&&z.CanLearn,"replacement reset");
            pawn.equipment.Remove(spare);spare.Destroy();pawn.equipment.AddEquipment(sword);Req(c.Blade==z&&z.slots.All(id=>c.Seal(id)),"re-equip");
            pawn.apparel.Remove((Apparel)r.parent);Req(c.WornRobe==null&&c.Blade==z&&z.slots.All(id=>c.Seal(id)),"no robe");
            pawn.apparel.Wear((Apparel)r.parent,true);
            Say("PASS equipment independence");
            var skills=(System.Collections.Generic.List<string>)AccessTools.Field(c.GetType(),"learnedSkills").GetValue(c);
            skills.Add(YunjianziSkills.ShenjiShield);
            r.Active.xp=RobePath.Cost(50);r.Active.picks.Clear();
            var mech=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("YJZ_Shenji"),Faction.OfPlayer);
            GenSpawn.Spawn(mech,new IntVec3(93,0,104),map);
            var gear=mech.TryGetComp<CompYunjianziShenji>();gear.BindTo(pawn);
            var foe=Enemy("Mech_CentipedeGunner",Faction.OfMechanoids);
            var info=new DamageInfo(DamageDefOf.Bullet,20,0,-1,foe);
            float b=gear.ShieldMax;
            Req(b>0,"machine baseline");
            r.Active.picks=RobePath.Pools[1].Select(i=>i*4+1).ToList();
            float big=gear.ShieldMax;
            Req(big>b && gear.WeaveDelay(1200,Stitch.Reboot,.04f)<1200,"machine buffs");
            gear.NotifyShieldSkillChanged();gear.PostPreApplyDamage(ref info,out bool absorbed);
            Req(absorbed && big-gear.ShieldEnergy<50 && big>gear.ShieldEnergy,"deflect");
            float fire=c.WeaveFire(mech,foe,info);
            Req(fire>1,"gun");
            info=new DamageInfo(DamageDefOf.EMP,10,0,-1,foe);
            gear.PostPreApplyDamage(ref info,out absorbed);
            Req(!absorbed && gear.ShieldEnergy==0 && gear.ShieldBrokenTicksRemaining<1200,"emp");
            Say($"PASS bound Shenji {b}->{big} gun={fire} emp={gear.ShieldBrokenTicksRemaining}");
            r.ready=0;Req(r.Shift(pawn,4)&&gear.ShieldMax==b&&c.WeaveFire(mech,foe,info)==1,"unequip machine");
            if(File.Exists(Path.Combine(dir,"Saves","LegacyBlade.rws"))){
                stage=12;frame=0;GameDataSaveLoader.LoadGame("LegacyBlade");return;
            }
            Say("PASS BLADE");done=true;Application.Quit();
        }
    }
}
