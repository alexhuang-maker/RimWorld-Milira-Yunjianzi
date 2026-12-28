using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal static class SpringBelief
    {
        internal const int WashCost = 300, ConvertCost = 120;
        private static float Chance(int realm) => Mathf.Clamp01(.6f + .2f * (realm-3));
        private static float Power(int realm) => .50f + .15f * (realm-3);

        private static int Realm(Map map) => CloudFaith.Instance.Founded ? CloudFaith.Instance.Realm :
            CloudFaith.Candidate(map)?.TryGetComp<CompYunjianziCultivation>()?.Realm ?? 0;

        internal static bool Eligible(CompJadeSpring pool, Pawn p, bool wash)
        {
            if (pool == null || !pool.Online || pool.IsGate || p?.Spawned != true || p.Map != pool.parent.Map ||
                p.Dead || !p.RaceProps.Humanlike || p.DevelopmentalStage.Baby() || p.IsQuestLodger() ||
                Realm(p.Map) < 3) return false;
            if (wash) return p.IsPrisonerOfColony && p.guest?.Recruitable == false;
            var faith = CloudFaith.Instance;
            return faith.Founded && p.ideo != null && !faith.Certain(p) &&
                (p.IsPrisonerOfColony || p.IsSlaveOfColony || (p.IsFreeNonSlaveColonist && p.HomeFaction == Faction.OfPlayer));
        }

        internal static void AddRites(CompJadeSpring pool,List<FloatMenuOption> menu)
        {
            Add(true,"涤心泉 · 洗去死忠",WashCost);
            Add(false,"照心泉 · 转信或坚信",ConvertCost);
            void Add(bool wash,string title,int cost)
            {
                var map = pool.parent.Map;
                var faith = CloudFaith.Instance;
                string reason = !wash && !faith.Founded ? "先在云鹤团花开宗" :
                    Realm(map) < 3 ? "需紫府云间子" :
                    !pool.CanDraw(cost) ? $"差 {Mathf.CeilToInt(cost-pool.reserve)} 点" :
                    map.mapPawns.AllPawnsSpawned.Any(p => Eligible(pool,p,wash)) ? null :
                    wash ? "本图无死忠囚犯" : "本图无合适人选";
                menu.Add(new FloatMenuOption($"{title}  ·  {cost}" + (reason == null ? "" : "  ｜  "+reason),
                    reason == null ? () => Choose(pool,wash) : null));
            }
        }

        private static void Choose(CompJadeSpring pool,bool wash)
        {
            var map = pool.parent.Map;
            if (map == null || map != Find.CurrentMap) return;
            var faith = CloudFaith.Instance;
            var options = new List<FloatMenuOption>();
            foreach (var p in map.mapPawns.AllPawnsSpawned.Where(p => Eligible(pool,p,wash)))
            {
                string detail = wash ? $"死忠  ·  成功率 {Chance(Realm(map)):P0}" :
                    $"{p.Ideo?.name} {p.ideo.Certainty:P1}  →  "+(p.Ideo == faith.ideo ? "坚定信仰" : faith.ideo.name);
                options.Add(new FloatMenuOption($"{p.LabelShort}  ·  {detail}", () => {
                    string prompt = wash
                        ? $"耗费 {WashCost} 点池灵，为{p.LabelShort}洗去死忠？成功率 {Chance(Realm(map)):P0}，失败也会消耗池灵。\n\n成功后可以正常招募。抵抗、意志和原有信仰不变。"
                        : $"耗费 {ConvertCost} 点池灵，引导{p.LabelShort}信奉「{faith.ideo.name}」？\n\n削弱原信仰的确信度，降至零时改信。已入教者则坚定信仰。基础幅度 {Power(Realm(map)):P0}，实际效果受个人特性影响。";
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(prompt,() => {
                        if (Find.CurrentMap != map || !Cast(pool,p,wash))
                            Messages.Message("目标或池况有变，未消耗池灵。",MessageTypeDefOf.RejectInput,false);
                    }));
                }));
            }
            if (options.Count > 0) Find.WindowStack.Add(new FloatMenu(options));
        }

        internal static bool Cast(CompJadeSpring pool,Pawn p,bool wash)
        {
            int cost = wash ? WashCost : ConvertCost;
            if (!Eligible(pool,p,wash) || !pool.CanDraw(cost)) return false;
            pool.reserve -= cost;
            int realm = Realm(p.Map);
            if (wash)
            {
                bool success = Rand.Chance(Chance(realm));
                if (success) p.guest.Recruitable = true;
                Messages.Message(p.LabelShort + (success ? "放下了死忠的誓言。现在可以尝试招募。" : "仍然坚守旧誓。此次涤心未成。"),
                    p,success ? MessageTypeDefOf.PositiveEvent : MessageTypeDefOf.NeutralEvent,false);
            }
            else CloudFaith.Instance.Influence(p,Power(realm));
            FleckMaker.ThrowDustPuffThick(p.DrawPos,p.Map,1.1f,new Color(.45f,.89f,.87f));
            return true;
        }
    }
}
