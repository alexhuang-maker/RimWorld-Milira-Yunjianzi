using System;
using System.Linq;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static string growthSnapshot;

        static void CheckGrowthCurve(InsightGrowth curve, Func<int,int> previous, int extra, string name)
        {
            int total=0;
            for(int level=0;level<=50;level++){
                int late=Math.Max(0,level-10);
                total=previous(level)+extra*late*(late+1)*(2*late+1)/6;
                if(curve.Cost(level)!=total || curve.LevelAt(total)!=level ||
                   level>0 && curve.LevelAt(total-1)!=level-1)
                    throw new Exception(name+" boundary "+level);
            }
            int prior=-1;
            for(int xp=0;xp<=previous(50);xp++){
                int next=curve.Migrate(xp,out int before,out int after);
                int level=curve.LevelAt(next);
                if(next<=prior || xp<previous(level) || level<50 && xp>=previous(level+1) ||
                   before!=xp-previous(level) || after!=next-curve.Cost(level) ||
                   level<10 && next!=xp)
                    throw new Exception(name+" migration "+xp);
                if(level<50){
                    int a=previous(level+1)-previous(level), b=curve.Cost(level+1)-curve.Cost(level);
                    if(Math.Abs(before*b-after*a)*2>a)throw new Exception(name+" fraction "+xp);
                }
                prior=next;
            }
            Check(prior==total,name+" 50 thresholds and "+(previous(50)+1)+" legacy point totals");
        }

        static string GrowthSnapshot(CompZhuxie z,CompCloudWardrobe robe)
        {
            string PathState(RobePath p)=>$"{p.Level}/{p.xp}/{p.finePicks}/{p.Returned}/{string.Join(",",p.picks)}";
            return $"{z.merit}/{z.weight}/{z.kills}/{PathState(z.path)}/{string.Join(",",z.grades)}/{string.Join(",",z.slots)}/"+
                string.Join("|",Enumerable.Range(0,10).Select(i=>PathState(robe.PathAt(i))));
        }

        static bool GrowthAudit()
        {
            const string roundtrip="PracticeGrowthRoundtrip";
            if(phase==0){
                CheckGrowthCurve(InsightGrowth.Sword,n=>75*n+6*n*n,2,"sword");
                CheckGrowthCurve(InsightGrowth.Robe,n=>100*n*n,4,"robe");
                Reload(5100,"PracticeBladeLoadout");return false;
            }
            Bind();
            var z=c.Blade;var r=c.WornRobe;
            if(phase==5100){
                Check(z.CanLearn && z.path.Level==z.grades.Count,"equipped sword matches earned ranks");
                Note($"LOAD sword level={z.path.Level} merit={z.merit} weight={z.weight} pending={BookChoices.Left(z.path,r.Limit)} robe level={r.Active.Level} xp={r.Active.xp} pending={BookChoices.Left(r.Active,r.Limit)}");
                growthSnapshot=GrowthSnapshot(z,r);
                GameDataSaveLoader.SaveGame(roundtrip);
                Reload(5101,roundtrip);return false;
            }
            Check(GrowthSnapshot(z,r)==growthSnapshot,"sword and all ten robe cuts stable on resave/reload");

            void StartAt(int n){
                z.merit=CompZhuxie.Cost(n);z.weight=0;
                z.grades=Enumerable.Repeat(50,n).ToList();
                z.path=new RobePath{xp=RobePath.Cost(n)};
            }
            void Slay(Pawn killer,int gain){
                int kills=z.kills;
                var victim=PawnGenerator.GeneratePawn(PawnKindDef.Named("YJZ_Entity_Blade"),Faction.OfEntities);
                GenSpawn.Spawn(victim,Cell(-12,-11),map);
                victim.Kill(new DamageInfo(DamageDefOf.Cut,100,1,-1,killer));
                if(z.kills!=kills+1 || z.lastGain!=gain)
                    throw new Exception($"unexpected credit {z.kills-kills} kills, {z.lastGain} merit, expected {gain}");
            }
            c.RealmHediff.Severity=4;
            StartAt(0);Slay(mech,225);
            Check(z.path.Level==2 && z.grades.Count==2 && z.merit==225,"bound mech still earns two early ranks on +225");
            StartAt(24);
            for(int i=0;i<24;i++)
                if(!z.Learn(z.Cards[0],40))throw new Exception("sword draft "+i);
            for(int i=0;i<3;i++)Slay(i==1?mech:pawn,225);
            Check(z.path.Level==24 && z.grades.Count==24 && !z.Learn(z.Cards[0],40),"three +225 kills stay at rank 24");
            Slay(mech,225);
            int score=CompZhuxie.Score(z.lastValue,true);
            Check(z.path.Level==25 && z.grades.Count==25 && z.grades[24]==score &&
                  z.merit==CompZhuxie.Cost(25)+81 && z.weight==81*score,"fourth +225 promotes once, keeps 81 merit and quality");
            Check(BookChoices.Left(z.path,40)==1 && z.Learn(z.Cards[0],40) &&
                !z.Learn(z.Cards[0],40),"one new sword choice at rank 25");
            StartAt(39);z.merit=CompZhuxie.Cost(40)-1;
            Slay(pawn,1);Slay(mech,0);
            Check(z.path.Level==40 && z.merit==CompZhuxie.Cost(40) && z.weight==0,"realm cap discards overshoot");

            var zone=new Zone_Stockpile((StorageSettingsPreset)0,map.zoneManager);
            map.zoneManager.RegisterZone(zone);zone.settings.filter.SetAllowAll(null);zone.AddCell(Cell(-3,-6));
            var stack=Place<Thing>("Steel",-3,-6);stack.stackCount=3;stack.SetForbidden(false,false);
            int value=RobeOffering.Value(ThingDefOf.Steel,r.Group,r.Limit);
            r.Active.xp=RobePath.Cost(25)-value-1;
            int pending=BookChoices.Left(r.Active,r.Limit);
            Check(InsightGrowth.Robe.LevelAt(r.Active.xp+value)==24 &&
                RobeOffering.Consume(pawn,r,r.Cut,ThingDefOf.Steel,1) && r.Active.Level==24 &&
                BookChoices.Left(r.Active,r.Limit)==pending && RobeOffering.Consume(pawn,r,r.Cut,ThingDefOf.Steel,1) && r.Active.Level==25 &&
                BookChoices.Left(r.Active,r.Limit)==pending+1,"robe offering agrees with rank preview and grants one choice");
            r.Active.xp=RobePath.Cost(40)-1;
            Check(RobeOffering.Capacity(r,ThingDefOf.Steel)==1 && RobeOffering.Consume(pawn,r,r.Cut,ThingDefOf.Steel,1)
                && r.Active.xp==RobePath.Cost(40) && RobeOffering.Capacity(r,ThingDefOf.Steel)==0,"robe material cap");
            return true;
        }
    }
}
