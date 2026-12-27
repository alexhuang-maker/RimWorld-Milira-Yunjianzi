using System;
using System.Linq;
using System.Collections.Generic;
using Verse;

namespace Yunjianzi
{
    public sealed partial class RobePath
    {
        // Removed entries reopen the level they paid for. This queue only carries
        // their quality floor. A refund never grants XP or spends another brocade.
        internal List<int> returns=new List<int>();
        internal int Returned=>returns.Count;
        internal int daoMask;
        private bool checkedRolls;
        internal bool CanImprove(Stitch s)
        {
            int id=(int)s;
            if(id<0 || id>=TraitCount || !Allowed(id))return false;
            for(int i=0;i<picks.Count;i++)if(picks[i]/4==id)return false;
            return true;
        }
        private bool Allowed(int id) => Insight.For(id)?.dao==null || (daoMask&Insight.For(id).bit)!=0;
        internal bool Eligible(int card) => card>0 && card/4<TraitCount && card%4==Insight.Grade(card/4) && CanImprove((Stitch)(card/4));
        internal bool Acquire(int card)
        {
            if(!Eligible(card))return false;
            picks.Add(card);
            if(Returned>0)returns.RemoveAt(0);
            else if(finePicks>0)finePicks--;
            return true;
        }

        internal void Bind(int mask,int group,bool reset=false)
        {
            if(checkedRolls && daoMask==mask && !reset)return;
            daoMask=mask; checkedRolls=true;
            int removed=0;
            // Legacy copies collapse into the first slot. Keep its best original
            // power and return the price of each displaced duplicate.
            var seen=new Dictionary<int,int>();
            for(int i=0;i<picks.Count;)
            {
                int card=picks[i],id=card/4;
                bool valid=card>0 && id<TraitCount && Blade(id)==(group==4) &&
                    Allowed(id) && (!reset || Insight.For(id)?.dao==null);
                if(valid && !seen.TryGetValue(id,out _))
                {
                    seen[id]=i;
                    i++;continue;
                }
                int floor=card%4;
                if(valid)
                {
                    int old=seen[id];
                    floor=Math.Min(floor,picks[old]%4);
                    picks[old]=Math.Max(picks[old],card);
                    if(washSlot==i)washSlot=old;
                }
                else
                {
                    ForgetPulse((Stitch)id);
                    if(washSlot==i){washSlot=-1;washCards=null;washOld=0;}
                }
                if(washSlot>i)washSlot--;
                picks.RemoveAt(i);
                returns.Add(Math.Max(1,floor)); removed++;
            }
            foreach(var entry in seen)
            {
                int slot=entry.Value;
                picks[slot]=Math.Max(picks[slot],4*entry.Key+Insight.Grade(entry.Key));
            }
            if(removed>0)
            {
                returns.Sort((l,r)=>r.CompareTo(l));
                rollSalt=unchecked(rollSalt*397+removed*104729+mask);
            }
            if(washSlot>=0 && washSlot<picks.Count)
            {
                int original=picks[washSlot];
                if(original!=washOld || washCards==null || washCards.Count!=3 ||
                    washCards.Select(v=>v/4).Distinct().Count()!=3 ||
                    washCards.Any(v=>!Eligible(v) || Blade(v/4) || v%4<original%4 || reset && Insight.For(v/4)?.dao!=null))
                {
                    washOld=original;
                    washCards=Hand(group,unchecked(++washRoll*104729+washSlot),replacing:original).ToList();
                }
            }
        }

        // Exhaust a school only after trying its other legal tiers. A paid
        // minimum takes precedence over the school, including on the 50th pick.
        private int Draw(System.Random rand,int school,int grade,int floor,int[] hand,int exclude,bool exact=false)
        {
            int FindCard(int[] pool,int q)
            {
                int normal=-1,linked=-1,n=0,k=0;
                foreach(int id in pool)
                {
                    if(id==exclude || Insight.Grade(id)!=q || !CanImprove((Stitch)id))continue;
                    if((hand[0]!=0 && hand[0]/4==id) || (hand[1]!=0 && hand[1]/4==id) || (hand[2]!=0 && hand[2]/4==id))continue;
                    if(Insight.For(id)?.dao!=null){if(rand.Next(++k)==0)linked=id;}
                    else if(rand.Next(++n)==0)normal=id;
                }
                int best=k!=0 && (n==0 || rand.Next(3)==0) ? linked : normal;
                return best<0 ? 0 : 4*best+q;
            }
            int result=FindCard(Pools[school],grade);
            if(result==0 && exact)return school==4 ? 0 : FindCard(Pools[0],grade);
            for(int q=grade+1;q<=3 && result==0;q++)result=FindCard(Pools[school],q);
            for(int q=grade-1;q>=floor && result==0;q--)result=FindCard(Pools[school],q);
            if(school!=4)
            {
                for(int q=grade;q<=3 && result==0;q++)result=FindCard(Pools[0],q);
                for(int q=grade-1;q>=floor && result==0;q--)result=FindCard(Pools[0],q);
            }
            // Only reachable for an old sword with more stacked gold rolls
            // than distinct gold arts. Always offer the best remaining arts.
            else for(int q=floor-1;q>=1 && result==0;q--)result=FindCard(Pools[4],q);
            return result;
        }
        internal int[] Hand(int group,int seed,int merit=-1,int replacing=0,int limit=50,bool applyBlend=true,int rollOffset=0)
        {
            var rand=new System.Random(unchecked(seed*397 ^ rollSalt ^ group*1597334677 ^ picks.Count*7919 ^ (rerolls+rollOffset)*65537));
            int[] hand=new int[3];
            int floor=replacing!=0 ? replacing%4 : Returned>0 ? returns[0] : group!=4 && finePicks>0 ? 3 : 1;
            for(int i=0;i<3;i++)
            {
                int school=group;
                if(group==0)school=1+rand.Next(3);
                else if(group!=4){
                    int roll=rand.Next(10);
                    if(roll>=8)school=1+(group+roll-8)%3;
                }
                int q=rand.Next(100);
                int grade=merit<0 ? (q<7?3:q<34?2:1) : CompZhuxie.Quality(q,merit);
                hand[i]=Draw(rand,school,Math.Max(grade,floor),floor,hand,replacing==0?-1:replacing/4);
            }
            if(applyBlend && group!=4 && replacing==0 && finePicks<=0 && Returned==0)
            {
                int upgrades=BlendCount(limit);
                for(int i=0;i<3 && upgrades>0;i++)
                {
                    if(hand[i]%4!=1)continue;
                    int card=Draw(rand,School(hand[i]/4),2,2,hand,-1,true);
                    if(card>0){hand[i]=card;upgrades--;}
                }
            }
            return hand;
        }
    }

    public sealed partial class CompCloudWardrobe
    {
        private int boundId, boundReset, knownMask=-1;
        internal int PendingReturns=>paths.Sum(p=>p.Returned);
        internal void Attune(CompYunjianziCultivation c)
        {
            if(c==null || Scribe.mode!=LoadSaveMode.Inactive || !c.CanUseCloudRobe)return;
            int mask=c.OwnedPaths, id=c.Pawn.thingIDNumber;
            bool reset=boundId!=0 && (boundId!=id || boundReset!=c.daoReset);
            if(!reset && knownMask==mask && boundId==id)return;
            boundId=id;boundReset=c.daoReset;knownMask=mask;
            for(int i=0;i<paths.Count;i++)
            {
                var path=paths[i];
                bool paid=path.Washing;
                path.Bind(mask,GroupOf(i),reset);
                // If the thing being washed vanished, return the paid wash as
                // well as its draft. Changing just the offers keeps it pending.
                if(paid && !path.Washing)washes++;
            }
        }
        public override void Notify_Equipped(Pawn pawn)
        {
            base.Notify_Equipped(pawn);
            Attune(pawn?.TryGetComp<CompYunjianziCultivation>());
        }
    }

    public sealed partial class CompYunjianziCultivation
    {
        internal int daoReset;
        private int knownPaths=-1;
        internal int OwnedPaths
        {
            get
            {
                if(knownPaths>=0)return knownPaths;
                int bits=0;
                foreach(string path in selectedDaoPaths)
                {
                    string node=Insight.Required(path);
                    if(node!=null && HasLearned(node))bits|=Insight.Bit(path);
                }
                return knownPaths=bits;
            }
        }
        private void SyncInsights(bool reset=false)
        {
            if(reset)daoReset++;
            knownPaths=-1;
            if(Scribe.mode!=LoadSaveMode.Inactive)return;
            YunjianziDaoArtifacts.ReturnUnattuned(Pawn);
            swordBook?.path.Bind(OwnedPaths,4);
            WornRobe?.Attune(this);
        }
    }
}
