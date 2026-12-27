using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Only 合香 tracks flavors. Keep the stored names and bits for existing robeTasted values.
    [Flags]
    internal enum PillFlavor { None = 0, Grain = 1, Bloom = 2, Fungus = 4 }

    public sealed partial class RobePath
    {
        internal const PillFlavor ThreeFlavors = PillFlavor.Grain | PillFlavor.Bloom | PillFlavor.Fungus;
        internal PillFlavor tasted;
        internal int pillReady, pillUntil;
        private int primed;

        private static int Flag(Stitch s) => 1 << (s - Stitch.GoldThread);
        internal void Arm(Stitch s) => primed |= Flag(s);
        internal bool Armed(Stitch s) => (primed & Flag(s)) != 0 && Find.TickManager.TicksGame < pillUntil;
        internal bool Trigger(Stitch s)
        {
            if (!Armed(s)) return false;
            primed &= ~Flag(s);
            return true;
        }
        internal void ClearMedicine(Stitch s)
        {
            if (s == Stitch.Blend) tasted=PillFlavor.None;
            if (s>=Stitch.GoldThread && s<=Stitch.Aftertaste) primed &= ~Flag(s);
        }
        internal void BeginMedicine(int now)
        {
            primed=0;
            pillReady=now+600;
            pillUntil=now+1800;
        }
        private void ExposeMedicine()
        {
            Scribe_Values.Look(ref tasted,"robeTasted",PillFlavor.None);
            Scribe_Values.Look(ref primed,"robePillCharges");
            Scribe_Values.Look(ref pillReady,"robePillReady");
            Scribe_Values.Look(ref pillUntil,"robePillUntil");
        }
        internal int BlendCount(int limit) => tasted==ThreeFlavors ? Remedy.Promote(Strength(Power(Stitch.Blend,limit))) : 0;
    }

    internal static class Remedy
    {
        internal static PillFlavor FlavorOf(string pill) => pill switch
        {
            AlchemyPillEffect.Lingqi or AlchemyPillEffect.Guiyuan => PillFlavor.Grain,
            AlchemyPillEffect.Xumai or AlchemyPillEffect.Ningshen => PillFlavor.Bloom,
            AlchemyPillEffect.Zuowang or AlchemyPillEffect.Daoyuan => PillFlavor.Fungus,
            _ => PillFlavor.None
        };

        internal static float Repair(float p) => Math.Min(10f,1f+p);
        internal static int Restart(float p) => Math.Min(480,90+Mathf.RoundToInt(30*p));
        internal static float Charge(float p) => Math.Min(12,3+p);
        internal static float Volley(float p) => Math.Min(60,15+5*p);
        internal static float Share(float p) => Math.Min(8,2+p);
        internal static int Stun(float p) => Math.Min(120,30+Mathf.RoundToInt(10*p));
        internal static float Cushion(float p) => Math.Min(45,12+3*p);
        internal static float Sweet(float p) => Math.Min(100,20+8*p);
        internal static int Focus(float p) => Math.Min(60,10+Mathf.RoundToInt(5*p));
        internal static int Promote(float p) => p>=8 ? 3 : p>=4 ? 2 : p>0 ? 1 : 0;

        internal static string Describe(Stitch s,float p) => s switch
        {
            Stitch.GoldThread => $"服丹后，修复附近受损最重的神机 {Repair(p):0.#} 点",
            Stitch.Rekindle => $"服丹为附近神机回盾 {Charge(p):0.#}%，破盾则减停机 {Restart(p)/60f:0.#} 秒",
            Stitch.Torch => $"服丹后神机首次接力集火增伤 {Volley(p):0.#}%",
            Stitch.ShareScent => $"服丹后，为失血最多的同伴疗伤 {Share(p):0.#} 点",
            Stitch.ThunderSeed => $"服丹后首次破盾，震晕近敌 {Stun(p)/60f:0.#} 秒",
            Stitch.Salve => $"服丹后挡下敌方下次伤害的 {Cushion(p):0.#}%，化为灵力",
            Stitch.Aftertaste => $"服丹后下次施术返灵 {100*RobePath.Refund(Sweet(p)):0.#}%",
            Stitch.Lingering => $"服丹后，额外积攒 {Focus(p)} 分钟凝神",
            Stitch.Blend => $"服齐三味，下次参悟最多 {Promote(p)} 张凡品升珍",
            _ => ""
        };
        internal static string Note(RobePath path,Stitch s)
        {
            string text=s switch
            {
                Stitch.GoldThread => "选十二格内普通损伤总量最高的一台绑定神机，先补最深的伤口。",
                Stitch.Rekindle => "作用于十二格内所有绑定神机。断盾时只缩短停机，不直接恢复盾量。",
                Stitch.Torch => "两台绑定神机在两秒内接连攻击同一敌人，后击消耗一次。可与交叉火力相加。",
                Stitch.ShareScent => "只救八格内视线可及的己方或盟友人类，不含自己。按总出血量选人，先治出血最重的普通伤口。",
                Stitch.ThunderSeed => "护盾耗尽时，震晕四格内可见的至多三名近敌。不会抵消破盾余伤。",
                Stitch.Salve => "在常规减伤后、扣盾前结算。每挡下一点伤害回一点灵力，至多回满。",
                Stitch.Aftertaste => "仅成功耗灵的招式消耗药力。与回澜、三花、玉露合算，最多返还八成。",
                Stitch.Lingering => "每积攒 6 小时凝神可重抽 1 次，最多储存 3 次。此效果不增加洗纹次数。",
                Stitch.Blend => "云粳（灵气丹、归元丹）、望舒（续脉丹、凝神丹）、灵芝（坐忘丹、道源丹）各服 1 颗，次序不限。最多储存 1 次。重抽、洗纹或候选中没有凡品时保留效果。",
                _ => ""
            };
            if (s==Stitch.Blend)
                return text+"\n"+Flavors(path.tasted);
            if (s==Stitch.Lingering) return text;
            int now=Find.TickManager.TicksGame;
            if (s is Stitch.Torch or Stitch.ThunderSeed or Stitch.Salve or Stitch.Aftertaste)
                text+="\n药力持续30秒，只存一次。"+(path.Armed(s)?$"剩余 {(path.pillUntil-now)/60f:0.#} 秒。":"");
            return text+"\n服丹触发间隔10秒，不影响丹药本身。"+(path.pillReady>now?$"还需 {(path.pillReady-now)/60f:0.#} 秒。":"");
        }
        internal static string Flavors(PillFlavor kinds)
        {
            if (kinds==RobePath.ThreeFlavors) return "合香已成 · 下次抽到凡品时升珍";
            string missing="";
            if ((kinds&PillFlavor.Grain)==0) missing+=" 云粳";
            if ((kinds&PillFlavor.Bloom)==0) missing+=" 望舒";
            if ((kinds&PillFlavor.Fungus)==0) missing+=" 灵芝";
            return "合香尚缺"+missing;
        }
    }

    public sealed partial class CompYunjianziShenji
    {
        internal void Rekindle(float power,int now)
        {
            if (ShieldMax<=0) return;
            if (shieldBrokenUntil>now)
                shieldBrokenUntil=Math.Max(now,shieldBrokenUntil-Remedy.Restart(power));
            else shield=Math.Min(ShieldMax,shield+ShieldMax*Remedy.Charge(power)/100f);
        }
    }

    public sealed partial class CompYunjianziCultivation
    {
        internal string MedicineTip
        {
            get
            {
                var path=WornRobe?.Active;
                if (path==null || path.picks.Count==0) return "";
                var now=Find.TickManager.TicksGame;
                string text="";
                if (path.pillUntil>now)
                {
                    var waiting=new List<string>();
                    foreach (var s in new[]{Stitch.Torch,Stitch.ThunderSeed,Stitch.Salve,Stitch.Aftertaste})
                        if (path.Armed(s) && ThreadPower(s)>0) waiting.Add(CompCloudWardrobe.Titles[(int)s]);
                    if (waiting.Count>0) text+=$"\n药力待发  ·  {string.Join("、",waiting)}　{(path.pillUntil-now)/60f:0.#} 秒";
                    if (path.pillReady>now) text+=$"\n再过 {(path.pillReady-now)/60f:0.#} 秒服丹可再次触发战斗衣纹。";
                }
                if (ThreadPower(Stitch.Blend)>0) text+="\n"+Remedy.Flavors(path.tasted);
                return text;
            }
        }

        internal void TakeMedicine(CompCloudWardrobe robe,string pill)
        {
            var path=robe.Active;
            if (path.picks.Count==0) return;
            InvokeTraits(Omen.Pill);
            float linger=ThreadPower(Stitch.Lingering);
            if (linger>0 && robe.focus<3*CompCloudWardrobe.FocusCost)
            {
                robe.focus=Math.Min(3*CompCloudWardrobe.FocusCost,robe.focus+Remedy.Focus(linger)*GenDate.TicksPerHour/60);
                TraceMedicine(Pawn,Stitch.Lingering);
            }
            if (ThreadPower(Stitch.Blend)>0 && path.tasted!=RobePath.ThreeFlavors)
            {
                path.tasted |= Remedy.FlavorOf(pill);
                if (path.tasted==RobePath.ThreeFlavors)
                    TraceMedicine(Pawn,Stitch.Blend);
            }
            int now=Find.TickManager.TicksGame;
            if (now<path.pillReady) return;
            float mend=ThreadPower(Stitch.GoldThread), rekindle=ThreadPower(Stitch.Rekindle);
            float share=ThreadPower(Stitch.ShareScent);
            if (mend+rekindle+share==0 && ThreadPower(Stitch.Torch)==0 && ThreadPower(Stitch.ThunderSeed)==0 &&
                ThreadPower(Stitch.Salve)==0 && ThreadPower(Stitch.Aftertaste)==0) return;
            path.BeginMedicine(now);
            if (ThreadPower(Stitch.Torch)>0) path.Arm(Stitch.Torch);
            if (ThreadPower(Stitch.ThunderSeed)>0) path.Arm(Stitch.ThunderSeed);
            if (ThreadPower(Stitch.Salve)>0) path.Arm(Stitch.Salve);
            if (ThreadPower(Stitch.Aftertaste)>0) path.Arm(Stitch.Aftertaste);
            // Stored effects stay quiet until the charge actually fires.
            if (share>0)
            {
                var patient=Neighbors(8).Where(a=>a.RaceProps.Humanlike && HolyLight.Ally(a,Pawn))
                    .Select(a=>new { pawn=a, bleed=Injuries(a).Sum(h=>h.BleedRate) })
                    .Where(v=>v.bleed>0).OrderByDescending(v=>v.bleed).ThenBy(v=>v.pawn.thingIDNumber).FirstOrDefault();
                if (patient!=null)
                {
                    HolyLight.Restore(patient.pawn,Remedy.Share(share),sparks:false);
                    TraceMedicine(patient.pawn,Stitch.ShareScent);
                }
            }
            if (mend+rekindle<=0) return;
            Pawn worst=null;
            float loss=0;
            foreach(var ally in Neighbors(12))
            {
                var gear=ally.TryGetComp<CompYunjianziShenji>();
                if (gear?.IsBoundTo(Pawn)!=true || ally.Faction!=Pawn.Faction || ally.HostileTo(Pawn)) continue;
                if (rekindle>0 && gear.ShieldMax>0 && (gear.ShieldBrokenTicksRemaining>0 || gear.ShieldEnergy<gear.ShieldMax))
                {
                    gear.Rekindle(rekindle,now);
                    TraceMedicine(ally,Stitch.Rekindle);
                }
                if (mend<=0) continue;
                float amount=Injuries(ally).Sum(h=>h.Severity);
                if (amount>loss || amount==loss && worst!=null && ally.thingIDNumber<worst.thingIDNumber)
                {
                    worst=ally;
                    loss=amount;
                }
            }
            if (worst!=null)
            {
                float left=Remedy.Repair(mend);
                foreach(var h in Injuries(worst).OrderByDescending(h=>h.Severity).ToList())
                {
                    float heal=Math.Min(left,h.Severity);
                    h.Heal(heal);
                    left-=heal;
                    if (left<=0) break;
                }
                TraceMedicine(worst,Stitch.GoldThread);
            }
        }

        private static IEnumerable<Hediff_Injury> Injuries(Pawn a) =>
            a.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h=>!h.IsPermanent() && h.Severity>0);

        private IEnumerable<Pawn> Neighbors(int radius) =>
            Pawn.Map.mapPawns.AllPawnsSpawned.Where(a=>a!=Pawn && !a.Dead && a.Position.InHorDistOf(Pawn.Position,radius)
                && GenSight.LineOfSight(Pawn.Position,a.Position,Pawn.Map,true));

        private void BreakThunderSeed(CompCloudWardrobe robe)
        {
            if (robe==null || !robe.Active.Armed(Stitch.ThunderSeed) || !Pawn.Spawned) return;
            float p=ThreadPower(Stitch.ThunderSeed);
            if (p<=0 || !robe.Active.Trigger(Stitch.ThunderSeed)) return;
            foreach(var enemy in Neighbors(4).Where(a=>!a.Downed && a.HostileTo(Pawn))
                .OrderBy(a=>a.Position.DistanceToSquared(Pawn.Position)).ThenBy(a=>a.thingIDNumber).Take(3))
            {
                var stun=enemy.stances?.stunner;
                if (stun==null) continue;
                stun.StunFor(Remedy.Stun(p),Pawn,addBattleLog:false);
                TraceMedicine(enemy,Stitch.ThunderSeed);
            }
        }
    }
}
