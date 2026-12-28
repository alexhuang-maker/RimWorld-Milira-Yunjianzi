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
        internal string Describe(int level) => string.Format(effect, amounts[Math.Clamp(level,1,3)-1]);
        internal static readonly StarRule[] All =
        {
            new(Palace.Reservoir, "归元宫", "授法", 1, 3, 15, "蓄灵", "储存 {0} 次百川归元，用完后可再蓄。", "2", "3", "4"),
            new(Palace.Sermon, "传灯宫", "授法", 1, 3, 12, "传道", "同图本教信众确信度增加 {0} 个百分点，不占普通讲道次数。", "20", "25", "30"),
            new(Palace.Voyage, "引航宫", "授法", 1, 3, 20, "引路", "{0} 日内，游方传道按全额物资回报，香火不变。", "5", "7", "9"),
            new(Palace.Aid, "济世宫", "授法", 1, 3, 8, "救急", "救治至多 {0} 名伤势最重的伤员，每人至多 12 点。", "1", "2", "3"),
            new(Palace.Hasten, "斗转宫", "授法", 1, 3, 15, "催归", "最晚回报的 {0} 名门人本趟提前一天，最早明天。", "1", "2", "3"),
            new(Palace.Echo, "回响宫", "授法", 1, 3, 10, "再讲", "当日再开放一次普通讲道，基础花费 {0} 点。", "10", "7", "4"),
            new(Palace.Moon, "太阴宫", "圣宝阁", 1, 3, 0, "低灵回元", "灵力不超过25%时，百川归元回复上限的{0}%。", "30", "35", "40"),
            new(Palace.Rain, "天医宫", "圣宝阁", 1, 3, 0, "甘霖", "甘霖济伤降至 {0} 香火。", "16", "14", "12"),
            new(Palace.Mind, "文昌宫", "圣宝阁", 1, 3, 0, "明心", "众愿明心降至 {0} 香火。", "9", "8", "7"),
            new(Palace.Harmony, "同心宫", "圣宝阁", 1, 3, 0, "讲道", "普通讲道对本教信众再加 {0} 个百分点。", "10", "15", "20"),
            new(Palace.Watch, "守望殿", "香火", 1, 3, 0, "守望", "有留守虔信者和在外门人时，每日另得 {0} 香火。", "1", "2", "3"),
            new(Palace.Balance, "玉衡宫", "圣宝阁", 1, 3, 0, "借光", "星宫神通少花 {0} 点香火，最低 1 点。", "2", "3", "4"),
            new(Palace.Heart, "紫薇殿", "中枢", 1, 3, 0, "升殿", "{0}", "初开内景。结丹前先升至二级。", "已满足结丹所需的主殿等级。", "已满足化神所需的主殿等级。"),
            new(Palace.Treasure, "奉宝阁", "中枢", 1, 3, 0, "供奉", "供奉一件道途法宝，获{0}级加成。", "1", "2", "3"),
            new(Palace.Home, "聚香殿", "香火", 2, 3, 0, "本地供奉", "一名留守虔信者每日另供 {0} 香火，一人一殿。", "1", "2", "3"),
            new(Palace.Road, "行愿殿", "香火", 2, 3, 0, "外派回报", "一名外派门人每趟另得 {0} 香火，一人一殿。", "1", "2", "3"),
            new(Palace.Companion, "同游殿", "外派", 1, 4, 0, "随行", "可派 {0} 位山下信众随行，每趟各供 2 点，替代原有 1 点。", "1", "2", "3"),
            new(Palace.Lineage, "薪传殿", "外派", 1, 4, 0, "结缘", "每位传道者带来至多 {0} 人，总限为此数四倍。仅传一代。", "1", "2", "3"),
            new(Palace.Post, "星驿殿", "外派", 1, 3, 0, "加快往返", "按名册顺序，{0}下一趟少用一天。", "首位门人", "前三位门人", "全部在外门人"),
            new(Palace.Freight, "云辇殿", "外派", 1, 3, 0, "提前收取", "每 {0} 日合送物资和摘要，香火仍按趟结算。", "4", "3", "2"),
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
                if(!StarRule.ById.ContainsKey(id)) id=Palace.Empty;
                level=id==Palace.Empty?0:Math.Clamp(level,1,3);
            }
        }
    }

    // The second generation is a record only. Never put it into the actual Pawn list.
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
        internal int starsReady, stored, fullUntil, offering=-1, lastBatch=-1;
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
            Scribe_Values.Look(ref lastBatch,"starSummaryBase",-1);
            ExposeRescue();
            if(Scribe.mode!=LoadSaveMode.PostLoadInit)return;
            sky??=new(); kin??=new(); ledger??=new();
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
            string old=slot.id==Palace.Empty?"点亮":slot.Rule.Name+"换为";
            if(slot.id==Palace.Treasure)offering=-1;
            slot.id=id;slot.level=1;
            faith-=cost;Record(old+slot.Rule.Name,-cost);SeatChanged();return true;
        }
        internal static int UpgradeCost(StarSeat seat)=>seat.id==Palace.Heart?HallPrice(seat.level):
            seat.level switch {1=>20,2=>50,_=>0};
        internal string UpgradeBlock(StarSeat seat)
        {
            if(!Active||!sky.Take(Capacity).Contains(seat)||seat.id==Palace.Empty)return "无可升级的星宫";
            if(seat.level>=3)return "已升至三级";
            if(seat.id==Palace.Heart&&seat.level==2&&Realm<4)return "结丹后方可升至三级";
            int cost=UpgradeCost(seat);
            return cost<=0?"无法升阶":faith<cost?Shortfall(cost):null;
        }
        internal bool Improve(StarSeat seat)
        {
            if(UpgradeBlock(seat)!=null)return false;
            int cost=UpgradeCost(seat);
            faith-=cost;seat.level++;Record($"{seat.Rule.Name}升至 {seat.level} 级",-cost);
            SeatChanged();return true;
        }
        void SeatChanged()
        {
            ReconcileKin();
            if(nextSummary==0)return;
            if(lastBatch<0)lastBatch=nextSummary-SummaryInterval;
            nextSummary=Math.Max(Now+1,lastBatch+BatchPeriod);
        }
        internal int BatchPeriod=>(5-Level(Palace.Freight))*GenDate.TicksPerDay;
        internal int StarDaily(int localCount)
        {
            if(localCount==0)return 0;
            return (missions.Count>0?Level(Palace.Watch):0)+
                sky.Where(s=>s.id==Palace.Home).OrderByDescending(s=>s.level).Take(localCount).Sum(s=>s.level);
        }
        internal int TripDays(int index)
        {
            int first=Level(Palace.Post) switch {1=>1,2=>3,3=>int.MaxValue,_=>0};
            return CloudHarvest.Days(Realm)-(index>=0&&index<first?1:0);
        }
        internal int RoadBonus(CloudMission m)
        {
            int ix=missions.IndexOf(m);
            return ix<0?0:sky.Where(s=>s.id==Palace.Road).Select(s=>s.level).OrderByDescending(x=>x).ElementAtOrDefault(ix);
        }
        internal bool Linked(CloudFollower k)
        {
            int max=Level(Palace.Lineage);
            return Realm>=4&&max>0&&kin.IndexOf(k)>=0&&kin.IndexOf(k)<4*max&&
                kin.Where(t=>t.source==k.source).Take(max).Contains(k)&&
                missions.Any(m=>m.Member?.thingIDNumber==k.source&&m.duty==CloudDuty.Preach);
        }
        internal void ReconcileKin()
        {
            int capacity=Level(Palace.Companion);
            foreach(var k in kin.Where(x=>x.travelling))
                if(!Linked(k)||capacity--<=0)k.travelling=false;
        }
        internal bool ToggleKin(CloudFollower k)
        {
            if(!Linked(k)||!k.travelling&&kin.Count(x=>x.travelling)>=Level(Palace.Companion))return false;
            k.travelling=!k.travelling;Record(k.name+(k.travelling?"随行":"归里"));return true;
        }
        internal int Spread(CloudMission m)
        {
            int rank=Level(Palace.Lineage);
            if(rank==0||Realm<4||m.duty!=CloudDuty.Preach||m.Member==null||!missions.Contains(m))return 0;
            int source=m.Member.thingIDNumber;
            int paid=kin.Where(k=>k.source==source&&Linked(k)).Sum(k=>k.travelling?2:1);
            if(kin.Count<4*rank&&kin.Count(k=>k.source==source)<rank)
            {
                string name=new[]{"安禾","林澈","杜若","程青","陆芸","南星","松年","江雨","阿珂","小满","齐宁","云舒"}[kin.Count];
                kin.Add(new CloudFollower {source=source,teacher=m.Member.LabelShort,name=name});
                Record($"薪传 · {m.Member.LabelShort}引入{name}");
            }
            return paid;
        }
    }
}
