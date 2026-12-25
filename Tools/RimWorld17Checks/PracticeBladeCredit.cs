using System;
using System.Linq;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static int savedKills,savedMerit;
        static int[] savedOffers;

        // -YJZBladeCredit uses the same isolated PracticeStart as the pressure tests.
        static void BladeCredit()
        {
            var z=c.Blade;
            if(phase==81)
            {
                Check(z.merit==savedMerit && z.kills==savedKills && z.Hand(0).SequenceEqual(savedOffers) &&
                    z.slots[0]==-2 && z.CanLearn,"reload shared sword and seal");
                int before=z.merit;
                Defeat(0,mech);
                Check(z.merit==before+225 && z.kills==savedKills+1,"bound credit survives reload");
                Reload(24);return;
            }
            c.RealmHediff.Severity=4;c.AddCultivation(1990,false);c.Energy=100;
            Check(!c.HoldingZhuxie && z.kills==0 && mech.TryGetComp<CompYunjianziShenji>().IsBoundTo(pawn),"clean owner and binding");
            Defeat(0,mech);
            Check(z.kills==0 && z.merit==0 && c.insightTicks==15000 && c.EnergyMax==2100,"unarmed mech preserves cultivation and insight only");
            pawn.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(YJZDefOf.YJZ_Weapon_Zhuxie));
            Check(c.HoldingZhuxie && c.Blade==z,"equipped sword");
            z.slots[2]=10;
            float energy=c.Energy;
            Defeat(0,mech);
            Check(z.kills==1 && z.evilKills==1 && z.merit==225 && z.path.Level==2 && z.grades.Count==2 &&
                c.Energy==energy && c.EnergyMax==2200,"mech +225 two levels, no personal energy proc");
            Defeat(0,pawn);
            Check(z.kills==2 && z.evilKills==2 && z.merit==450 && c.Energy>energy,"owner same +225 with personal energy proc");
            z.slots[2]=-1;
            Pawn Spawn(string id,Faction faction,int dx)
            {
                var t=PawnGenerator.GeneratePawn(PawnKindDef.Named(id),faction);
                GenSpawn.Spawn(t,Cell(dx,10),map);return t;
            }
            void Finish(Pawn target,Pawn killer)
            {
                target.Kill(new DamageInfo(DamageDefOf.Cut,600,2,-1,killer));
                if(!target.Dead)throw new Exception("target not dead "+target.kindDef.defName);
            }
            var ally=Spawn("Colonist",Faction.OfPlayer,2);
            Finish(Spawn("YJZ_Entity_Blade",Faction.OfEntities,3),ally);
            Check(z.kills==2,"ordinary ally excluded");
            var other=Spawn("YJZ_Shenji",Faction.OfPlayer,4);
            Check(!other.TryGetComp<CompYunjianziShenji>().IsBoundTo(pawn),"other unit unbound");
            Finish(Spawn("YJZ_Entity_Blade",Faction.OfEntities,5),other);
            Check(z.kills==2,"unbound mech excluded");
            Finish(ally,mech);
            Check(z.kills==2,"friendly excluded");
            var faction=Find.FactionManager.AllFactionsListForReading.First(x=>x.def.humanlikeFaction && x.HostileTo(Faction.OfPlayer));
            var pirate=Spawn("Pirate",faction,7);
            float previous=c.EnergyMax;
            Finish(pirate,mech);
            Check(z.kills==3 && z.evilKills==2 && z.merit>450 && c.EnergyMax==previous,"pirate sword credit only "+z.lastGain);
            int n=z.kills;
            var boss=Spawn("YJZ_Entity_Tomb",Faction.OfEntities,8);
            Finish(boss,mech);
            Check(z.kills==n+1 && z.slots[0]==-2 && z.Hand(0).Distinct().Count()==3,"guardian counted once with one hand");
            var first=z.Hand(0);
            Finish(Spawn("YJZ_Entity_Tomb",Faction.OfEntities,9),mech);
            Check(z.kills==n+2 && z.Hand(0).SequenceEqual(first),"same guardian offers preserved");
            var used=Spawn("YJZ_Entity_Blade",Faction.OfEntities,10);
            used.TryGetComp<CompYunjianziEntity>().rewardClaimed=true;Finish(used,mech);
            Check(z.kills==n+2,"claimed entity excluded");
            savedOffers=first;savedKills=z.kills;savedMerit=z.merit;
            other.DeSpawn();
            Save(81,"PracticeBladeCredit");
        }
    }
}
