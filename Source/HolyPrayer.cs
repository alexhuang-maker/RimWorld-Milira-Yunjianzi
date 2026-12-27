using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    // One channel per ally. Keep its reserve separate from the timed afterglow
    // and the guardian's shield so stopping never removes another source's ward.
    public sealed class Hediff_HolyMandate : Hediff
    {
        internal Pawn source;
        internal float reserve;
        internal float Power => CurStageIndex switch { 2 => 2f, 1 => 1.6f, _ => 1.25f };
        internal float Taken => CurStageIndex switch { 2 => .50f, 1 => .65f, _ => .85f };
        internal bool Linked => source?.Spawned==true && source.Map==pawn.Map &&
            source.CurJobDef==HolyDefs.YJZ_HolyPrayer && !source.Downed &&
            pawn.CurJobDef!=HolyDefs.YJZ_HolyPrayer && !pawn.IsPrisoner && HolyLight.Ally(pawn,source);
        public override bool ShouldRemove => base.ShouldRemove || !Linked;
        public override string TipStringExtra => base.TipStringExtra +
            $"\n对敌伤害 +{(Power-1)*100:0}%　减伤 {(1-Taken)*100:0}%\n护光 {reserve:0.#} / 24";
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref source,"prayerSource");
            Scribe_Values.Look(ref reserve,"prayerReserve");
        }
        internal static Hediff_HolyMandate On(Pawn p) =>
            p?.health?.hediffSet.GetFirstHediffOfDef(HolyDefs.YJZ_HolyMandate) as Hediff_HolyMandate;

        internal void Absorb(ref DamageInfo hit)
        {
            float incoming=hit.Amount*Taken;
            float used=Mathf.Min(incoming,reserve);
            hit.SetAmount(incoming-used);
            if(used<=0)return;
            reserve-=used;
            var from=hit.Instigator?.Map==pawn.Map?hit.Instigator.DrawPos:pawn.DrawPos+Vector3.forward;
            pawn.Map.GetComponent<HolyMap>().Shine(reserve<=0?Radiance.Break:Radiance.Block,
                pawn.DrawPos,22,pawn,from);
        }
    }

    public sealed partial class CompYunjianziCultivation
    {
        private readonly List<Hediff_HolyMandate> mandates=new List<Hediff_HolyMandate>();
        private int lastPrayerSweep=-1;
        internal bool Praying => prayerStart>=0 && Pawn.CurJobDef==HolyDefs.YJZ_HolyPrayer;
        private bool CanPray => Pawn.Spawned && !Pawn.Dead && !Pawn.Downed && !Pawn.InMentalState &&
            Pawn.Awake() && Pawn.stances?.stunner.Stunned!=true && HasLearned(YunjianziSkills.Prayer);
        private bool CanBless(Pawn ally) => ally!=Pawn && HolyLight.Ally(ally,Pawn) &&
            !ally.IsPrisoner && ally.CurJobDef!=HolyDefs.YJZ_HolyPrayer;

        internal void BeginPrayer()
        {
            prayerStart=HolyLight.Now;
            autoBlinkOpeningUntil=0;
            lastPrayerSweep=-1;
            MaintainPrayer(prayerStart);
        }
        internal void RememberMandate(Hediff_HolyMandate h)
        {
            if(!mandates.Contains(h)) mandates.Add(h);
        }
        private void ClearMandates(Map previousMap=null)
        {
            DismissPrayerGuards(previousMap??Pawn.Map);
            foreach(var h in mandates)
                if(h.source==Pawn && h.pawn.health.hediffSet.hediffs.Contains(h))
                    h.pawn.health.RemoveHediff(h);
            mandates.Clear();
            lastPrayerSweep=-1;
        }

        private void MaintainPrayer(int now)
        {
            if(!Praying || !CanPray)
            {
                bool running=Praying;
                FinishPrayer();
                if(running)Pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
                return;
            }
            int age=now-prayerStart;
            if(lastPrayerSweep==now || (lastPrayerSweep>=0 && age%15!=0))return;
            lastPrayerSweep=now;
            for(int i=mandates.Count-1;i>=0;i--)
            {
                var h=mandates[i];
                if(h.source==Pawn && CanBless(h.pawn) && h.pawn.health.hediffSet.hediffs.Contains(h))continue;
                mandates.RemoveAt(i);
                if(h.source==Pawn && h.pawn.health.hediffSet.hediffs.Contains(h))h.pawn.health.RemoveHediff(h);
            }
            foreach(var ally in Pawn.Map.mapPawns.AllPawnsSpawned)
            {
                if(!CanBless(ally))continue;
                var h=Hediff_HolyMandate.On(ally);
                if(h==null)
                {
                    h=(Hediff_HolyMandate)HediffMaker.MakeHediff(HolyDefs.YJZ_HolyMandate,ally);
                    h.source=Pawn;
                    ally.health.AddHediff(h);
                    mandates.Add(h);
                }
                if(h.source!=Pawn)continue;
                int stage=age<180?1:ally.TryGetComp<CompYunjianziShenji>()!=null?3:2;
                if(h.Severity!=stage)h.Severity=stage;
                if(age>0 && age%60==0)h.reserve=Mathf.Min(24,h.reserve+8);
            }
        }

        private Command_Toggle PrayerCommand()
        {
            string desc="驻足祝祷，持续加持同图神机与其他友方，自身不受加持。已有剑影可在全图驰援，优先攻击与友军交战的敌人。\n\n"+
                "起手提高25%伤害、15%移速，减伤15%，攻击冷却缩短15%。每秒补8点护光，最多24点。\n"+
                "三秒后，友军伤害提高60%、移速提高35%，减伤35%，攻击冷却缩短30%。神机伤害翻倍、移速提高50%，减伤50%，攻击冷却缩短40%。\n\n"+
                "再次点击、移动、亲自攻击或失去行动能力时结束，剑影恢复原本的索敌距离。";
            desc+="\n紫府起　祈祷中可指定自己或同图友方，召出三名圣光护卫。每次祈祷限召一次，冷却24小时。";
            if(Realm>=3 && PrayerGuardWait>0)desc+="\n圣光护卫还需 "+PrayerGuardWait.ToStringTicksToPeriod()+"。";
            if(HasSkill(YunjianziSkills.Resonance))desc+="\n余音　满三秒收势，所有同图友方获得24点护盾，持续六秒。";
            if(Praying)
            {
                int left=prayerStart+180-HolyLight.Now;
                desc+="\n\n正在护持 "+mandates.Count+" 名友军。"+(left>0?"距全力加持还需 "+CombatSeconds(left)+"。":"已全力加持。");
            }
            var cmd=new Command_Toggle{defaultLabel=Praying?"静心祝 · 收势":"静心祝",
                defaultDesc=desc, icon=ElementSkillArt.For(YunjianziSkills.Prayer), isActive=()=>Praying,toggleAction=Pray};
            if(!Praying && !CanPray)cmd.Disable("需要清醒且能行动。");
            return cmd;
        }
    }
}
