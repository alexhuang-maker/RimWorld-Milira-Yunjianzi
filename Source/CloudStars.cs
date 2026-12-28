using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Enum names and art keys persist across saves. Keep them stable.
    internal enum Palace { Empty, Reservoir, Sermon, Voyage, Aid, Hasten, Echo, Moon, Rain, Mind, Harmony, Watch, Balance, Heart, Treasure, Home, Road, Companion, Lineage, Post, Freight, Convert }

    internal sealed class StarRule
    {
        internal readonly Palace Id;
        internal readonly string Name, Group, Action;
        internal readonly int Cost, Limit, MinRealm;
        readonly string effect;
        readonly string[] amounts;

        StarRule(Palace id, string name, string group, int limit, int minRealm, int cost, string action, string effect, params string[] amounts)
        {
            Id=id; Name=name; Group=group; Limit=limit; MinRealm=minRealm;
            Cost=cost; Action=action; this.effect=effect; this.amounts=amounts;
        }
        internal int MaxLevel=>amounts.Length;
        internal string Describe(int level) => string.Format(effect, amounts[Math.Clamp(level,1,MaxLevel)-1]);
        internal static readonly StarRule[] All =
        {
            new(Palace.Sermon, "传灯宫", "授法", 1, 3, 12, "传道", "同图本教信众确信度增加 {0} 个百分点，不占普通讲道次数。", "20", "25", "30"),
            new(Palace.Voyage, "引航宫", "授法", 1, 3, 20, "引路", "{0} 日内，游方传道按全额物资回报，香火不变。", "5", "7", "9"),
            new(Palace.Aid, "济世宫", "授法", 1, 3, 8, "救急", "救治至多 {0} 名伤势最重的伤员，每人至多 12 点。", "1", "2", "3"),
            new(Palace.Hasten, "斗转宫", "外派", 1, 3, 0, "回报", "门人每 {0} 日回报，香火和物资同到。未建为 8 日。", "7", "6", "5"),
            new(Palace.Echo, "回响宫", "授法", 1, 3, 10, "再讲", "当日再开放一次普通讲道，基础花费 {0} 点。", "10", "7", "4"),
            new(Palace.Rain, "天医宫", "圣宝阁", 1, 3, 0, "甘霖", "甘霖济伤降至 {0} 香火。", "16", "14", "12"),
            new(Palace.Mind, "文昌宫", "圣宝阁", 1, 3, 0, "明心", "众愿明心降至 {0} 香火。", "9", "8", "7"),
            new(Palace.Harmony, "同心宫", "圣宝阁", 1, 3, 0, "讲道", "普通讲道对本教信众再加 {0} 个百分点。", "10", "15", "20"),
            new(Palace.Watch, "守望殿", "香火", 1, 3, 0, "守望", "有留守虔信者和在外门人时，每日另得 {0} 香火。", "1", "2", "3"),
            new(Palace.Balance, "玉衡宫", "圣宝阁", 1, 3, 0, "借光", "星宫神通少花 {0} 点香火，最低 1 点。", "2", "3", "4"),
            new(Palace.Heart, "紫薇殿", "中枢", 1, 3, 0, "升殿", "{0}", "初开内景。结丹前先升至二级。", "已满足结丹所需的主殿等级。", "已满足化神所需的主殿等级。"),
            new(Palace.Treasure, "奉宝阁", "中枢", 1, 3, 0, "供奉", "供奉一件道途法宝，获{0}级加成。", "1", "2", "3"),
            new(Palace.Home, "聚香殿", "香火", 2, 3, 0, "本地供奉", "一名留守虔信者每日另供 {0} 香火，一人一殿。", "1", "2", "3"),
            new(Palace.Road, "行愿殿", "香火", 2, 3, 0, "外派回报", "一名外派门人每趟另得 {0} 香火，一人一殿。", "1", "2", "3"),
            new(Palace.Companion, "亲传殿", "信众", 1, 3, 0, "亲传", "云间子可亲传 {0} 人。未建时 1 人，外派仍占名额。", "5", "10", "15"),
            new(Palace.Lineage, "万民殿", "信众", 1, 4, 0, "传信", "普通信徒上限 {0} 人。每名虔信徒每日引来 5 人，每满百人日供 1 点。", "1000", "2000"),
            new(Palace.Convert, "摄心殿", "授法", 1, 3, 30, "一念归道", "令一名异信者改信，初始确信 {0}%。不改身份或死忠。", "50", "75", "100"),
        };
        internal static readonly Dictionary<Palace, StarRule> ById=All.ToDictionary(r=>r.Id);
    }

    public sealed class StarSeat : IExposable
    {
        internal Palace id;
        internal int level;
        internal float x=-1,y=-1;
        internal StarRule Rule => StarRule.ById[id];
        public void ExposeData()
        {
            Scribe_Values.Look(ref id,"palace");
            Scribe_Values.Look(ref level,"rank");
            Scribe_Values.Look(ref x,"x",-1f);
            Scribe_Values.Look(ref y,"y",-1f);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)
            {
                // Retired IDs must survive until the owner can refund them once.
                level=id==Palace.Empty?0:Math.Clamp(level,1,3);
            }
        }
    }

    // Read-only migration from the previous release. No new followers get individual records.
    public sealed class CloudFollower : IExposable
    {
        internal int source;
        internal string teacher, name;
        internal bool travelling;
        public void ExposeData()
        {
            Scribe_Values.Look(ref source,"source");
            Scribe_Values.Look(ref teacher,"teacher");
            Scribe_Values.Look(ref name,"name");
            Scribe_Values.Look(ref travelling,"travelling");
        }
    }

    public sealed partial class CloudFaith
    {
        internal List<StarSeat> sky=new();
        internal List<CloudFollower> kin=new();
        internal List<string> ledger=new();
        internal int starsReady, stored, fullUntil, offering=-1;
        internal int Capacity=>Math.Clamp(Realm-2,0,3)*3;
        internal int Placed=>sky.Count(x=>x.id!=Palace.Empty);
        internal int Level(Palace id)
        {
            if(!Active)return 0;
            foreach(var seat in sky)if(seat.id==id)return seat.level;
            return 0;
        }
        internal void Record(string label,int delta=0)
        {
            if(ledger.Count>=75)ledger.RemoveRange(0,ledger.Count-74);
            ledger.Add($"第 {Now/GenDate.TicksPerDay+1} 日   {label}    {delta:+0;-0;—}    余 {faith}");
        }
        internal void ExposeStars()
        {
            Scribe_Collections.Look(ref sky,"cloudSeats",LookMode.Deep);
            Scribe_Collections.Look(ref kin,"cloudFollowers",LookMode.Deep);
            Scribe_Collections.Look(ref ledger,"cloudLedger",LookMode.Value);
            Scribe_Values.Look(ref starsReady,"starReady");
            Scribe_Values.Look(ref stored,"starEnergy");
            Scribe_Values.Look(ref fullUntil,"starVoyageEnd");
            Scribe_Values.Look(ref offering,"starOffering",-1);
            Scribe_Collections.Look(ref personal,"cloudDisciples",LookMode.Reference);
            Scribe_Values.Look(ref counted,"cloudCounted");
            Scribe_Values.Look(ref ordinary,"cloudOrdinary");
            ExposeRescue();
            if(Scribe.mode!=LoadSaveMode.PostLoadInit)return;
            sky??=new(); kin??=new(); ledger??=new(); personal??=new();
            sky.RemoveAll(x=>x==null);kin.RemoveAll(x=>x==null);
        }
        internal void OpenSky()
        {
            if(!Active)return;
            while(sky.Count<Capacity)sky.Add(new StarSeat());
            if(sky.Take(Capacity).Any(p=>p.x<0||p.x>1||p.y<0||p.y>1))
                LayoutSky(0);
        }
        internal void LayoutSky(int mode)
        {
            for(int i=0;i<Capacity;i++)
            {
                var seat=sky[i];
                float a=2*Mathf.PI*(i-1)/(Capacity-1);
                int grid=i switch {1=>0,2=>8,3=>2,4=>6,5=>1,6=>7,7=>3,_=>5};
                (seat.x,seat.y)=mode switch {
                    _ when i==0=>(.5f,.5f),
                    1=>(grid%3*.5f,grid/3*.5f),
                    2=>(grid%3*.48f+.02f,grid/3*.42f+(grid%3==1?.16f:0f)),
                    _ when Capacity==3=>(i==1?.12f:.88f,.5f),
                    _=>(.5f+.49f*Mathf.Sin(a),.5f-.5f*Mathf.Cos(a))
                };
            }
        }
        internal int PriceFor(StarSeat slot,Palace id)
            =>slot.id!=Palace.Empty?5:id==Palace.Heart?30:10*(1+Placed/3);
        internal string CanBuild(StarSeat slot,Palace id)
        {
            if(!Active||!sky.Take(Capacity).Contains(slot)||!StarRule.ById.TryGetValue(id,out var rule))return "当前星位不可用";
            if(slot.id==Palace.Heart||slot.id==id)return "不能替换此殿";
            if(id==Palace.Heart&&slot!=sky[0])return "请在中央点亮紫薇殿";
            if(id!=Palace.Heart&&Level(Palace.Heart)==0)return "请先立紫薇殿";
            if(Realm<rule.MinRealm)return "金丹境开放";
            if(sky.Count(x=>x.id==id)>=rule.Limit)return "已达建造上限";
            return faith<PriceFor(slot,id)?"香火不足":null;
        }
        internal bool Build(StarSeat slot,Palace id)
        {
            if(CanBuild(slot,id)!=null)return false;
            int cost=PriceFor(slot,id);
            int before=TripDays;
            string old=slot.id==Palace.Empty?"点亮":slot.Rule.Name+"换为";
            if(slot.id==Palace.Treasure)offering=-1;
            slot.id=id;slot.level=1;
            faith-=cost;Record(old+slot.Rule.Name,-cost);AdjustTrips(before);return true;
        }
        internal static int UpgradeCost(StarSeat seat)=>seat.id==Palace.Heart?HallPrice(seat.level):
            seat.level switch {1=>20,2=>50,_=>0};
        internal string UpgradeBlock(StarSeat seat)
        {
            if(!Active||!sky.Take(Capacity).Contains(seat)||seat.id==Palace.Empty)return "无可升级的星宫";
            if(seat.level>=seat.Rule.MaxLevel)return "已满级";
            if(seat.id==Palace.Heart&&seat.level==2&&Realm<4)return "结丹后方可升至三级";
            int cost=UpgradeCost(seat);
            return cost<=0?"无法升阶":faith<cost?Shortfall(cost):null;
        }
        internal bool Improve(StarSeat seat)
        {
            if(UpgradeBlock(seat)!=null)return false;
            int cost=UpgradeCost(seat),before=TripDays;
            faith-=cost;seat.level++;Record($"{seat.Rule.Name}升至 {seat.level} 级",-cost);
            AdjustTrips(before);return true;
        }
        // One record per actual colonist. Store references, never duplicate the pawn or its equipment.
        internal List<Pawn> personal=new();
        internal int ordinary;
        bool counted;
        internal int PersonalLimit=>Math.Max(1,5*Level(Palace.Companion));
        internal int OrdinaryLimit=>Realm>=4?1000*Level(Palace.Lineage):0;
        internal int OrdinaryDaily=>Math.Min(ordinary,OrdinaryLimit)/100;
        internal int TripDays=>8-Level(Palace.Hasten);
        internal bool Certain(Pawn p)=>Founded && p!=null && p.Ideo==ideo && p.ideo.Certainty>=1f;
        internal bool Registered(Pawn p)=>personal.Contains(p);
        internal bool Seated(Pawn p)=>personal.Take(PersonalLimit).Contains(p);
        internal bool Devout(Pawn p)=>Seated(p)&&Certain(p);
        internal int DevoutCount=>personal.Take(PersonalLimit).Count(Certain);
        internal int Growth=>Math.Min(Math.Max(0,OrdinaryLimit-ordinary),DevoutCount*5);
        internal void Admit(Pawn p,bool rescue=false)
        {
            if(p==founder||!Certain(p)||!p.IsFreeNonSlaveColonist||p.IsQuestLodger())return;
            if(rescue)
            {
                personal.Remove(p);
                personal.Insert(0,p);
            }
            else if(personal.Count<PersonalLimit&&!Registered(p))personal.Add(p);
        }
        void PrunePersonal()
        {
            personal.RemoveAll(p=>p==null||p.Dead||p.Destroyed||
                (!missions.Any(m=>m.Member==p)&&(!p.IsFreeNonSlaveColonist||p.Ideo!=ideo)));
        }
        // Existing save files may contain more disciples than the new cap. Keep all identities.
        public override void FinalizeInit()
        {
            base.FinalizeInit();
            if(!Founded)return;
            if(!counted)
            {
                var applicants=PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists
                    .Where(p=>p!=founder&&p.IsFreeNonSlaveColonist&&!p.IsQuestLodger()&&Certain(p));
                var guest=rescuePaid?rescue?.GetFirstPartOfType<QuestPart_CloudShelter>()?.maid:null;
                personal=missions.Select(m=>m.Member).Concat(applicants).Where(p=>p!=null)
                    .Distinct().OrderByDescending(p=>p==guest).ThenByDescending(p=>p==Teacher).ToList();
                counted=true;
            }
            PrunePersonal();
            MigrateSky();
        }
        void MigrateSky()
        {
            // Retired seats are refunded once. Swap old supplementary clocks for the single trip clock.
            int refund=0,n=0;
            foreach(var seat in sky)
            {
                if(seat.id==Palace.Empty)continue;
                if(!StarRule.ById.TryGetValue(seat.id,out var rule))
                {
                    refund+=10*(1+n/3)+(seat.level==3?70:seat.level==2?20:0);
                    seat.id=Palace.Empty;seat.level=0;
                }
                else if(seat.level>rule.MaxLevel)
                {
                    seat.level=rule.MaxLevel;refund+=50;
                }
                n++;
            }
            if(stored>0){refund+=Math.Min(15,stored*10);stored=0;}
            if(kin.Count>0){ordinary+=kin.Count;kin.Clear();}
            if(refund>0){faith+=refund;Record("旧星宫与回灵储备折还",refund);}
        }
        internal void ReceiveDaily()
        {
            if(!Active)return;
            PrunePersonal();
            int gain=Growth;
            ordinary+=gain;
            int income=Daily;
            faith+=income;
            if(income>0||gain>0)Record(gain>0?$"每日供奉 · 普通信徒 +{gain}":"每日供奉",income);
        }
        internal int StarDaily(int localCount)
        {
            if(localCount==0)return 0;
            return (missions.Count>0?Level(Palace.Watch):0)+
                sky.Where(s=>s.id==Palace.Home).OrderByDescending(s=>s.level).Take(localCount).Sum(s=>s.level);
        }
        internal int RoadBonus(CloudMission m)
        {
            int ix=missions.IndexOf(m);
            return ix<0?0:sky.Where(s=>s.id==Palace.Road).Select(s=>s.level).OrderByDescending(x=>x).ElementAtOrDefault(ix);
        }
        void AdjustTrips(int before)
        {
            int change=(TripDays-before)*GenDate.TicksPerDay;
            if(change==0)return;
            foreach(var m in missions)
                if(m.due>Now)m.due=Math.Max(Now,m.due+change);
        }
    }
}
