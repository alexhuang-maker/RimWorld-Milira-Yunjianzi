using System;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static int raidExpiry;
        static void Defend()
        {
            var wave=new YunjianziWave{id="home-test",points=1200};
            Check(YunjianziEntities.FireQuestWave(map,wave,null) && wave.success && wave.enemies.Count>=3,
                "actual pursuit generator at 1200");
            foreach(var p in wave.enemies)
            {
                if(!p.TryGetComp<CompYunjianziEntity>().residenceRaider) throw new Exception("no origin flag");
                p.Kill(new DamageInfo(DamageDefOf.Cut,100,1,-1,pawn));
            }
        }
        static void ExerciseRaid()
        {
            c.RealmHediff.Severity=4;c.AddCultivation(1990,false);c.Energy=c.EnergyMax;
            float before=c.EnergyMax;
            Defend();
            Check(c.EnergyMax-before==240 && c.RaidRemaining==0,"home raid full allowance");
            At(Now+30000);Defend();
            Check(c.EnergyMax-before==240,"second raid does not exceed allowance");
            raidExpiry=c.raidRewardUntil;
            Check(raidExpiry==Now+30000,"12 hours left before save");
            Save(27,"PracticeRaid");
        }
        static void RestoreRaid()
        {
            Check(c.RaidRemaining==0 && c.raidRewardUntil==raidExpiry,"raid allowance persists "+c.raidRewardUntil+" now "+Now);
            float before=c.EnergyMax;
            Defeat(0,pawn);
            Check(c.EnergyMax-before==100,"outside kill full credit");
            At(c.raidRewardUntil);
            Check(c.RaidRemaining==240,"24h reset");
            Defend();
            Check(c.EnergyMax-before==340,"new raid allowance");
            // Use the normal site generator on an actual world. Boss combat has
            // its own tests on the isolated arena so advance completed flags here.
            story.nodes.Clear();
            foreach(int id in new[]{1,2,0,3,4})
            {
                if(id==0)
                {
                    At(Now/250*250+2750);story.GameComponentTick();
                    Check(story.nodes.Count==2,"no orbit before Huashen");
                    c.RealmHediff.Severity=5;
                }
                At(Now/250*250+2750);
                story.GameComponentTick();
                var node=story.nodes.SingleOrDefault(x=>x.index==id);
                Check(node?.site!=null && node.site.Spawned && node.site.Tile.LayerDef.isSpace==!story.IsSurface(id)
                    && node.site.Label==GameComponent_YunjianziPursuit.Names[id],"live world location "+id+" tick="+Now+" type="+node?.site?.GetType().Name+" label="+node?.site?.Label);
                node.complete=true;
            }
            Reload(28);
        }
        static void Workshop()
        {
            c.RealmHediff.Severity=3;c.AddCultivation(390,false);c.Energy=c.EnergyMax;
            var f=Place<Building_AlchemyFurnace>("YJZ_AlchemyFurnace",2,-7);
            var worker=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
            GenSpawn.Spawn(worker,Cell(5,-5),map);
            var first=(Bill_Autonomous)DefDatabase<RecipeDef>.GetNamed("YJZ_RefineLingqi").MakeNewBill();
            var second=(Bill_Autonomous)DefDatabase<RecipeDef>.GetNamed("YJZ_RefineZuowang").MakeNewBill();
            f.BillStack.AddBill(first);f.BillStack.AddBill(second);
            int i=1;
            foreach(var choice in new[]{first,second})
                foreach(var ingredient in choice.recipe.ingredients)
                {
                    var def=ingredient.FixedIngredient;
                    var t=Place<Thing>(def.defName,-6+i++,-10);
                    t.stackCount=ingredient.CountRequiredOfFor(def,choice.recipe,choice);
                    t.SetForbidden(false,false);
                }
            var giver=(WorkGiver_DoBill)DefDatabase<WorkGiverDef>.GetNamed("YJZ_FillAlchemyFurnace").Worker;
            story.nodes.Add(new YunjianziNodeState{index=2,complete=true});
            story.SelectDisplay(2,bill:second);
            var home=giver.JobOnThing(worker,f,true);
            Check(home?.bill==first,"normal order while home "+home);
            pawn.DeSpawn();story.TrackVoyage();
            var away=giver.JobOnThing(worker,f,true);
            Check(away?.bill==second && f.BillStack[0]==first,"native job priority and stack restored "+away);
            second.Notify_DoBillStarted(worker);
            for(int j=0;j<away.targetQueueB.Count;j++)
            {
                Thing t=away.targetQueueB[j].Thing.SplitOff(away.countQueue[j]);
                if(t.Spawned)t.DeSpawn();
                if(!f.innerContainer.TryAdd(t))throw new Exception("load ingredient");
            }
            second.Notify_BillWorkFinished(worker);
            Check(story.voyageBill==null && f.ActiveBill==second,"priority spent after firing");
            while(f.ActiveBill!=null && i++<50000)second.BillTick();
            Check(f.ActiveBill==null && f.BillStack[0]==first,"completed one recipe");
            GenSpawn.Spawn(pawn,Cell(2,-6),map);
            var dose=map.listerThings.ThingsOfDef(Def(AlchemyPillEffect.Zuowang)).Single();
            int washes=c.WornRobe.washes;
            dose.TryGetComp<CompUsable>().UsedBy(pawn);
            Check(c.zuowangTicks==15000 && c.WornRobe.washes==washes,"furnace to pill without a wash");
            float before=c.EnergyMax;
            var jMeditate=JobMaker.MakeJob(YJZDefOf.YJZ_Meditate,platform.Position,platform);jMeditate.playerForced=true;
            Move(pawn,platform.Position);pawn.jobs.StartJob(jMeditate,JobCondition.InterruptForced);
            int start=Now;
            for(int step=0;step<15060 && pawn.CurJob==jMeditate && c.zuowangTicks>0;step++)
            {
                At(start+step+1);pawn.jobs.curDriver.DriverTick();
            }
            Check(c.zuowangTicks==0 && Math.Abs(c.EnergyMax-before-180)<.08,"real meditation job from crafted pill "+(c.EnergyMax-before));
            Check(c.WornRobe.focus>=15000,"meditation builds reroll");
        }
    }
}
