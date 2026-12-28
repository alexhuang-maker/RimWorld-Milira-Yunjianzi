using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using UnityEngine;

namespace Yunjianzi
{
    public sealed class CompProperties_Zhuxie : CompProperties
    {
        public CompProperties_Zhuxie()=>compClass=typeof(CompLegacySword);
    }

    // Read old flat weapon keys once. Transfer them only when the sword is
    // equipped; undiscovered legacy swords can still survive another save.
    public sealed class CompLegacySword : ThingComp
    {
        internal CompZhuxie book;
        public override void PostPostMake()
        {
            base.PostPostMake();
            CloudFaith.Instance?.RecordSword(parent);
        }
        public override void PostExposeData()
        {
            base.PostExposeData();
            if(Scribe.mode==LoadSaveMode.PostLoadInit) CloudFaith.Instance?.RecordSword(parent);
            if(Scribe.mode==LoadSaveMode.LoadingVars)book=new CompZhuxie();
            book?.ExposeData();
            if(Scribe.mode==LoadSaveMode.PostLoadInit && book!=null && book.kills==0 && book.path.Level==0 && book.slots.All(i=>i==-1))book=null;
        }
    }

    public sealed partial class CompZhuxie : IExposable
    {
        internal static readonly int[] Roles={7,8,10,11,12};
        internal static readonly string[] Lords={"葬星碑主","真理曲象","吞日乌皇","永生轮回","世界终局"};
        // IDs 0..24 also identify combat hooks and saved picks. Two old hooks can
        // now belong to the same seal. Only its first ID is offered to the player.
        internal sealed class SwordSeal
        {
            internal readonly int Id, Other;
            internal readonly string Name, Style, Description;
            internal SwordSeal(int id,string name,string style,string description,int other=-1)
            { Id=id;Name=name;Style=style;Description=description;Other=other; }
        }
        private static readonly SwordSeal[] Seals={
            new(0,"裂碑","攻坚","诛邪对建筑增伤 250%，敌人不足半血时增伤 120%",4),
            new(1,"镇山","固守","护盾上限提高 55%，静止时受到的伤害降低 35%",2),
            new(3,"埋锋","险守","无盾时诛邪命中回盾 25%，盾低于三成时诛邪增伤 80%"),
            new(5,"无相","破甲","诛邪每第三剑无视护甲，且额外增伤 210%",7),
            new(8,"析影","剑影","常随剑影增伤 85%，剑影与闪身斩穿甲增加 1.2",6),
            new(9,"明心","蓄灵","灵力不低于六成时，剑法增伤 75%"),
            new(10,"吞日","回灵","亲斩回灵 12%（冷却 20 秒）\n诛邪命中使天剑雨回转 3 秒",14),
            new(11,"掠空","闪身","闪身斩冷却缩短 50%，斩击伤害提高 60%"),
            new(12,"黑羽","先手","常随剑影增加四道\n敌人生命不低于九成时\n诛邪增伤 120%",13),
            new(15,"回生","疗伤","亲手斩敌疗愈 18 点伤势，并回复 20% 护盾",17),
            new(16,"轮转","连击","诛邪每第三剑回盾 12%，并使闪身斩回转 2 秒",18),
            new(19,"复始","蓄势","天剑雨额外储存两次，充能时间缩短 25%"),
            new(20,"斩祟","诛邪","诛邪对邪物增伤 110%，对邪物首领再增伤 160%",21),
            new(23,"绝阵","剑雨","天剑雨伤害提高 110%，亲斩邪物使其回转 8 秒",22),
            new(24,"余烬","破盾","破盾后剑法增伤 140%，持续 12 秒，再次破盾刷新")
        };
        internal static int EffectCount=>Roles.Length*5;
        private static readonly int[][] Hands=Enumerable.Range(0,Roles.Length)
            .Select(i=>Seals.Where(s=>s.Id/5==i).Select(s=>s.Id).ToArray()).ToArray();
        private static readonly SwordSeal[] ByEffect=IndexSeals();
        private static SwordSeal[] IndexSeals()
        {
            var table=new SwordSeal[EffectCount];
            foreach(var seal in Seals){
                table[seal.Id]=seal;
                if(seal.Other>=0)table[seal.Other]=seal;
            }
            return table;
        }
        internal static SwordSeal SealFor(int effect)=>ByEffect[effect];
        internal bool Revealed(int slot)=>slot>=0 && slot<Roles.Length && slots[slot]!=-1;
        internal int[] Hand(int slot)=>Revealed(slot)
            ? Hands[slot] : Array.Empty<int>();
        internal CompYunjianziCultivation owner;
        internal int seed;
        internal bool CanLearn=>owner!=null && owner.HoldingZhuxie && owner.Blade==this;
        internal RobePath path=new RobePath();
        internal List<int> grades=new List<int>(),slots=new List<int>{-1,-1,-1,-1,-1};
        internal int merit,weight,kills,evilKills,emberUntil,lastValue,lastGain;
        internal string lastName="";
        internal static int Cost(int level)=>InsightGrowth.Sword.Cost(level);
        internal static int Quality(int draw,int score)=>draw<Gold(score)?3:draw<Rare(score)?2:1;
        internal static int Rare(int score)=>18+65*score/100;
        internal static int Gold(int score)=>2+36*score/100;
        internal static int Score(float value,bool evil)=>Math.Min(100,Mathf.RoundToInt(100f*value/(value+2500f))+(evil?12:0));
        internal static bool Evil(Pawn p)=>p?.TryGetComp<CompYunjianziEntity>()!=null || (p?.Faction!=null && ModsConfig.AnomalyActive && p.Faction==Faction.OfEntities);
        internal int NextGrade=>path.picks.Count<grades.Count?grades[path.picks.Count]:0;
        internal int[] Cards=>path.Hand(4,seed,NextGrade);
        internal bool Has(int id)=>slots[id/5]==SealFor(id).Id;
        internal bool Choose(int slot,int id)
        {
            if(!CanLearn||!Revealed(slot)||slots[slot]!=-2||!Hand(slot).Contains(id))return false;
            slots[slot]=id;return true;
        }
        internal bool Learn(int id,int limit)
        {
            if(!CanLearn||path.picks.Count>=Math.Min(Math.Min(owner.Realm*10,limit),path.Level)||!Cards.Contains(id))return false;
            return path.Acquire(id);
        }
        private void OpenSeal(int index,Pawn owner)
        {
            if(index<0 || slots[index]!=-1)return;
            slots[index]=-2;
            Messages.Message($"诛邪 · {Lords[index]}剑印已解封，可从三道神品中择一。",owner,MessageTypeDefOf.PositiveEvent,false);
        }
        internal void Credit(CompYunjianziCultivation c,Pawn victim,float market,bool evil,int role)
        {
            if(!CanLearn || c.Blade!=this || !victim.Dead)return;
            OpenSeal(Array.IndexOf(Roles,role),c.Pawn);
            float value=Mathf.Max(market,(victim.kindDef?.combatPower??0)*2f);
            if(role>=0 && role<YunjianziEntityRules.Costs.Length)value=Math.Max(value,2*YunjianziEntityRules.Costs[role]);
            value=Mathf.Clamp(value,1,100000);
            kills++;if(evil)evilKills++;
            lastName=victim.LabelShort;lastValue=Mathf.RoundToInt(value);
            int score=Score(value,evil);
            int amount=Math.Max(1,Mathf.RoundToInt(Mathf.Sqrt(value)*(evil?4.5f:1.5f)));
            int old=path.Level;
            lastGain=Math.Max(0,Math.Min(amount,Cost(c.Realm*10)-merit));
            int left=lastGain;
            // Attribute each level's odds proportionally, even when a kill spans several levels.
            while(left>0 && grades.Count<50)
            {
                int level=grades.Count;
                int amountHere=Math.Min(left,Cost(level+1)-merit);
                if(amountHere<=0)break;
                weight+=amountHere*score;
                merit+=amountHere;left-=amountHere;
                if(merit==Cost(level+1)){
                    grades.Add(Mathf.RoundToInt(weight/(float)(Cost(level+1)-Cost(level))));
                    weight=0;path.xp=RobePath.Cost(level+1);
                }
            }
            if(path.Level>old)Messages.Message($"诛邪升至 {path.Level} 重，可参悟剑法。",c.Pawn,MessageTypeDefOf.PositiveEvent,false);
        }
        public void ExposeData()
        {
            Scribe_Values.Look(ref seed,"zSeed");
            ExposeEcho();
            Scribe_Deep.Look(ref path,"zBlade");
            Scribe_Collections.Look(ref grades,"zGrades",LookMode.Value);
            Scribe_Collections.Look(ref slots,"zSeals",LookMode.Value);
            Scribe_Values.Look(ref merit,"zMerit");Scribe_Values.Look(ref weight,"zWeight");
            if(InsightGrowth.LoadingLegacy()){
                merit=InsightGrowth.Sword.Migrate(merit,out int before,out int after);
                // Preserve the average quality of the kills already credited to this rank.
                weight=before==0 ? 0 : (int)(((long)weight*after+before/2)/before);
            }
            Scribe_Values.Look(ref kills,"zKills");Scribe_Values.Look(ref evilKills,"zEvilKills");
            Scribe_Values.Look(ref emberUntil,"zEmber");Scribe_Values.Look(ref lastName,"zLast","");
            Scribe_Values.Look(ref lastValue,"zValue");Scribe_Values.Look(ref lastGain,"zGain");
            if(Scribe.mode==LoadSaveMode.PostLoadInit){
                path??=new RobePath();grades??=new List<int>();slots??=new List<int>();
                // zHands used to store a random three-of-five. A pending slot
                // now always draws the complete trio, independent of that roll.
                while(slots.Count<Roles.Length)slots.Add(-1);
                if(slots.Count>Roles.Length)slots.RemoveRange(Roles.Length,slots.Count-Roles.Length);
                for(int i=0;i<slots.Count;i++){
                    int id=slots[i];
                    if(id==-1 || id==-2)continue;
                    slots[i]=id>=0 && id/5==i ? SealFor(id).Id : -1;
                }
            }
        }
    }

    public sealed partial class CompYunjianziCultivation
    {
        internal bool Seal(int id)=>Blade?.Has(id)==true;
        internal void BladeAdvance(int ticks)=>AdvanceRain(ticks);
        internal void BladeRestore(float ratio)=>RestoreFromRobe(ShieldMax*ratio);
        internal void AdvanceBlink(int ticks)
        {
            if(blinkReadyTick>Find.TickManager.TicksGame)
                blinkReadyTick=Math.Max(Math.Max(Find.TickManager.TicksGame,blinkEarliest),blinkReadyTick-ticks);
        }
        private int BlinkDelay=>Mathf.RoundToInt(RobeCooldown(300)*(Seal(11)?.50f:1f));
        private float SealForce=>(Seal(9)&&Energy>=.6f*EnergyMax?.75f:0f)+(Seal(24)&&Blade.emberUntil>Find.TickManager.TicksGame?1.4f:0f);
    }
}
