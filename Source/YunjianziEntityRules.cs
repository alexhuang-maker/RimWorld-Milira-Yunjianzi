using System;
using System.Collections.Generic;

namespace Yunjianzi
{
    // Pure policy shared by runtime generation and the boundary regression checks.
    public static class YunjianziEntityRules
    {
        public static bool Eligible(bool scenario, bool alive, int realm, int tier, bool finale)
            => scenario && alive && (tier == 1 ? realm >= 2 : tier == 2 ? realm >= 4 : tier == 3 && realm >= 4 && finale);

        public static List<int> Compose(float points, int realm, bool boss, Func<int,int> choose)
        {
            var result = new List<int>();
            if (float.IsNaN(points) || float.IsInfinity(points) || points < 0 || realm < 2) return result;
            float remaining = points;
            int mediums = 0, population = 0;
            while (remaining >= MinimumCost && population < 40)
            {
                if (realm >= 4 && remaining >= 1500 && mediums < (realm >= 5 ? 2 : 1))
                {
                    var candidates=new List<int>();
                    foreach(int role in new[]{5,6,9})if(!result.Contains(role)&&remaining>=Costs[role]&&population+(role==9?4:1)<=40)candidates.Add(role);
                    if(candidates.Count>0)
                    {
                        int id=candidates[choose(candidates.Count)];
                        result.Add(id);remaining-=Costs[id];population+=id==9?4:1;mediums++;continue;
                    }
                }
                int small = choose(5);
                int cost = Costs[small];
                if (remaining < cost) { small = 0; cost = MinimumCost; }
                result.Add(small); remaining -= cost; population++;
            }
            // Append AFTER the normal budget and unit cap: the guardian never displaces an ordinary raider.
            if (boss && realm >= 4) {var pool=realm>=5?new[]{7,10,8,11,12}:new[]{7,10};result.Add(pool[choose(pool.Length)]);}
            return result;
        }
        public static bool IsBoss(int role)=>role==7||role==8||role==10||role==11||role==12;
        public static int BossRealm(int role)=>role==8||role==11||role==12?5:4;
        public static bool IsMedium(int role)=>role==5||role==6||role==9;
        public static int GuardianForNode(int index) => index==0?8:index==1?7:index==2?10:index==3?11:index==4?12:-1;
        public const int MinimumCost=250;
        public static readonly int[] Costs = {250,320,280,300,260,1000,1100,2400,6000,1400,3000,6000,7000};
    }
}
