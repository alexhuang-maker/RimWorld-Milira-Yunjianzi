using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    [DefOf]
    public static class HolyDefs
    {
        public static JobDef YJZ_HolyPrayer, YJZ_HolyWatch;
        public static HediffDef YJZ_HolyPraise, YJZ_HolyWard;
        public static DamageDef YJZ_HolyLight;
        public static PawnKindDef YJZ_HolyGuard;
        public static FleckDef YJZ_Fleck_GraceGlint, YJZ_Fleck_GraceHalo, YJZ_Fleck_GraceTwin, YJZ_HolyBeam, YJZ_HolyGlint, YJZ_HolyVeil, YJZ_HolyCrossing, YJZ_HolyLotus;
    }

    internal static class HolyLight
    {
        internal static int Now => Find.TickManager.TicksGame;
        internal static Texture2D Icon(string name) => ContentFinder<Texture2D>.Get("Yunjianzi/Mingsheng/" + name);
        internal static bool Ally(Pawn friend, Pawn owner) => friend != null && !friend.Dead && friend.Spawned &&
            friend.Map == owner.Map && friend.Faction != null && !friend.HostileTo(owner) &&
            (friend.Faction == owner.Faction || friend.Faction.RelationKindWith(owner.Faction) == FactionRelationKind.Ally);
        internal static void Show(Map map, Vector3 point, FleckDef graphic, float size)
        {
            if (map == null || map != Find.CurrentMap) return;
            var motion=map.GetComponent<ElementMotion>();
            if(graphic==HolyDefs.YJZ_HolyLotus)
                motion.Play(SpellShape.Bloom,point,size*1.4f,size*1.4f,56);
            else if(graphic==HolyDefs.YJZ_HolyVeil)
                motion.Play(SpellShape.Wing,point,size*1.46f,size*1.55f,48);
            else if(graphic==HolyDefs.YJZ_HolyBeam || graphic==HolyDefs.YJZ_HolyCrossing)
                motion.Play(SpellShape.Prism,point,size*1.36f,size*1.65f,36);
            else FleckMaker.Static(point, map, graphic, size);
        }
        internal static void Sparks(Pawn pawn, int count)
        {
            if (!pawn.Spawned || pawn.Map != Find.CurrentMap) return;
            for (int i = 0; i < count; i++)
            {
                float a = (Now + i * 137) * Mathf.Deg2Rad;
                var start = pawn.DrawPos + new Vector3(Mathf.Sin(a)*.25f,0,Mathf.Cos(a)*.18f);
                var data = FleckMaker.GetDataStatic(start,pawn.Map,HolyDefs.YJZ_HolyGlint,.32f + .08f*(i%3));
                data.velocityAngle = 24f * Mathf.Sin(a); data.velocitySpeed = .65f + i*.09f;
                data.airTimeLeft = .8f;
                pawn.Map.flecks.CreateFleck(data);
            }
        }
        internal static void Restore(Pawn pawn, float amount, bool sparks=true)
        {
            foreach (var injury in pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>()
                .Where(h => !h.IsPermanent()).OrderByDescending(h => h.BleedRate).ThenByDescending(h => h.Severity).ToList())
            {
                float heal = Mathf.Min(injury.Severity, amount);
                injury.Heal(heal); amount -= heal;
                if (amount <= 0) break;
            }
            if (sparks) Sparks(pawn,3);
        }
        internal static Hediff SetTimed(Pawn pawn, HediffDef def, float severity, int duration)
        {
            var h = pawn.health.hediffSet.GetFirstHediffOfDef(def) ?? pawn.health.AddHediff(def);
            h.Severity = severity;
            h.TryGetComp<HediffComp_Disappears>().ticksToDisappear = duration;
            return h;
        }
        internal static void Strike(Thing target, Pawn owner, float amount)
        {
            if (!target.Spawned) return;
            var fx=target.Map.GetComponent<ElementFlecks>();
            var at=target.DrawPos+new Vector3(0,0,.28f);
            // Each of the necklace's simultaneous hits needs its own impact, even
            // after a burst of ordinary Bless hits has exhausted the fleck budget.
            if(amount>=20)
                target.Map.GetComponent<HolyMap>().Shine(Radiance.Pillar,target.DrawPos,46,seed:target.thingIDNumber);
            else if(fx.Admit(ParticleGroup.Holy,target.Position.ToVector3Shifted(),10,7,9))
            {
                float tilt=(target.thingIDNumber%5-2)*6f;
                float side=target.thingIDNumber%2==0?.16f:-.16f;
                Vector3 glint=at+new Vector3(side,0,.19f);
                int style = fx.HolyStyles.Next();
                target.Map.GetComponent<HolyMap>().Shine(Radiance.Edge,at,21,seed:style,power:amount/10f);
                float size = .31f + .022f*amount;
                if (style == 1)
                    fx.Throw(HolyDefs.YJZ_Fleck_GraceHalo,glint,size*1.13f,tilt,0f,.22f,24f);
                else if (style == 2)
                    fx.Throw(HolyDefs.YJZ_Fleck_GraceTwin,glint,size*1.13f,-tilt,tilt-18f,.82f,-16f);
                else
                    fx.Throw(HolyDefs.YJZ_Fleck_GraceGlint,glint,size,tilt,tilt,.5f,-tilt);
            }
            target.TakeDamage(new DamageInfo(HolyDefs.YJZ_HolyLight,amount,1f,-1,owner));
        }
    }

    public sealed class JobDriver_HolyPrayer : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed) => true;
        protected override IEnumerable<Toil> MakeNewToils()
        {
            var chant = new Toil { defaultCompleteMode = ToilCompleteMode.Never };
            chant.initAction = () => pawn.pather.StopDead();
            yield return chant;
        }
    }

    public sealed class HolyRescue : IExposable
    {
        public Pawn enemy, ally;
        public int until;
        public void ExposeData()
        {
            Scribe_References.Look(ref enemy,"enemy"); Scribe_References.Look(ref ally,"ally");
            Scribe_Values.Look(ref until,"until");
        }
    }

    public sealed partial class CompYunjianziCultivation
    {
        private int prayerStart = -1, hymnUntil, wishUntil, wishReady, guardReady;
        private List<HolyRescue> recentThreats = new List<HolyRescue>();
        internal CompWishNecklace Necklace => Pawn.apparel?.WornApparel.Select(a=>a.TryGetComp<CompWishNecklace>()).FirstOrDefault(c=>c!=null);
        private bool WishGrants(string id)
        {
            if (wishUntil <= 0 || wishUntil <= HolyLight.Now || !HasLearned(YunjianziSkills.Wish)) return false;
            var node = YunjianziSkills.Get(id);
            return node != null && node.Realm <= 4 && node.Branch != 5 && YunjianziSkills.DaoPathFor(node) != null;
        }
        internal void Remember(Pawn enemy, Pawn ally)
        {
            var record = recentThreats.FirstOrDefault(t=>t.enemy==enemy && t.ally==ally);
            if (record==null) recentThreats.Add(record=new HolyRescue{enemy=enemy,ally=ally});
            record.until=HolyLight.Now+600;
        }
        internal void Relieve(Pawn defeated, Thing victor)
        {
            var saved=recentThreats.Where(t=>t.enemy==defeated && t.until>HolyLight.Now && HolyLight.Ally(t.ally,Pawn)).ToList();
            recentThreats.RemoveAll(t=>t.enemy==defeated);
            foreach(var record in saved)
            {
                var ally=record.ally;
                if (ally==Pawn && HasSkill(YunjianziSkills.Praise))
                {
                    var wound=Pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h=>h.BleedRate>0 && h.TendableNow())
                        .OrderByDescending(h=>h.BleedRate).FirstOrDefault();
                    wound?.Tended(1f,1f);
                    if(wound!=null) Pawn.Map.GetComponent<HolyMap>().Shine(Radiance.Mend,Pawn.DrawPos,42,Pawn);
                }
                if(victor!=Pawn || !HasSkill(YunjianziSkills.Reward)) continue;
                HolyLight.Restore(ally,8);
                int old=Stacks(ally);
                HolyLight.SetTimed(ally,HolyDefs.YJZ_HolyPraise,Math.Min(3,old+1),1200);
                ally.Map.GetComponent<HolyMap>().Shine(Radiance.Praise,ally.DrawPos,52,ally,seed:Math.Min(3,old+1));
                if(old<3) Necklace?.Gain(this);
            }
        }
        internal static int Stacks(Pawn ally) => Mathf.RoundToInt(ally.health.hediffSet.GetFirstHediffOfDef(HolyDefs.YJZ_HolyPraise)?.Severity ?? 0f);
        private void TickHoly()
        {
            if(!Pawn.Spawned || !HasLearned(YunjianziSkills.Prayer)) return;
            int now=HolyLight.Now;
            if(wishUntil>0 && now>=wishUntil)
            {
                wishUntil=0;
                if(!HasLearned(YunjianziSkills.EmberBody)) { orbitStars=0; fireCombat=false; mantleLayers=0; mantleCell=IntVec3.Invalid; }
            }
            if(prayerStart>=0 && (Pawn.CurJobDef!=HolyDefs.YJZ_HolyPrayer || Pawn.Downed || !Pawn.Awake())) FinishPrayer();
            if(prayerStart>=0 && releasePrayer && now-prayerStart>=180 && HasSkill(YunjianziSkills.Resonance) &&
                Pawn.CurJobDef==HolyDefs.YJZ_HolyPrayer)
            {
                FinishPrayer();
                Pawn.jobs.EndCurrentJob(JobCondition.Succeeded);
            }
            if(!Pawn.IsHashIntervalTick(60)) return;
            recentThreats.RemoveAll(t=>t.until<=now || t.ally?.Spawned!=true || t.enemy?.Spawned!=true);
            if(prayerStart>=0 || hymnUntil>now) { Shield+=8; HolyLight.Sparks(Pawn,2); }
        }
        private void FinishPrayer()
        {
            int start=prayerStart; prayerStart=-1;
            if(start<0 || !Pawn.Spawned || Pawn.Downed || HolyLight.Now-start<180 || !HasSkill(YunjianziSkills.Resonance)) return;
            hymnUntil=HolyLight.Now+360;
            InvokeTraits(Omen.Holy);
            var light=Pawn.Map.GetComponent<HolyMap>();
            light.Shine(Radiance.Release,Pawn.DrawPos,47,seed:HolyLight.Now-start);
            foreach(var ally in Pawn.Map.mapPawns.AllPawnsSpawned.Where(p=>HolyLight.Ally(p,Pawn) && p.Position.InHorDistOf(Pawn.Position,8)))
            {
                light.WatchWard(HolyLight.SetTimed(ally,HolyDefs.YJZ_HolyWard,24,360));
            }
        }
        internal void Pray()
        {
            if(Pawn.Downed || !Pawn.Spawned || !Pawn.Awake() || !HasLearned(YunjianziSkills.Prayer)) return;
            if(Pawn.CurJobDef==HolyDefs.YJZ_HolyPrayer) { FinishPrayer(); Pawn.jobs.EndCurrentJob(JobCondition.InterruptForced); return; }
            if(Pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(HolyDefs.YJZ_HolyPrayer)))
            { prayerStart=HolyLight.Now; HolyLight.Show(Pawn.Map,Pawn.DrawPos,HolyDefs.YJZ_HolyVeil,1.5f); }
        }
        internal void GreatWish()
        {
            if(!HasLearned(YunjianziSkills.Wish) || !CanCastElement || HolyLight.Now<wishReady || !CastWithRobe(ElementCost(YunjianziSkills.Wish))) return;
            wishUntil=HolyLight.Now+1200; wishReady=HolyLight.Now+ElementDelay(7200);
            domainEndTick=Math.Max(wishUntil,domainEndTick);
            HolyLight.Show(Pawn.Map,Pawn.DrawPos,HolyDefs.YJZ_HolyLotus,2.65f);
        }
        internal void CallGuard(bool renewal=false)
        {
            if(!HasSkill(YunjianziSkills.Guard) || !CanCastElement || HolyLight.Now<guardReady) return;
            var map=Pawn.Map;
            var escorts=map.mapPawns.AllPawnsSpawned.OfType<MingshengGuardian>().Select(g=>g.Ward).ToList();
            var mechs=map.mapPawns.AllPawnsSpawned.Where(p=>p.Faction==Pawn.Faction && !p.Dead && p.TryGetComp<CompYunjianziShenji>()!=null && !escorts.Contains(p)).ToList();
            if(mechs.Count==0) { if(!renewal) Messages.Message("同图没有待守护的己方神机。",Pawn,MessageTypeDefOf.RejectInput,false); return; }
            if (!CastWithRobe(ElementCost(YunjianziSkills.Guard),!renewal)) return;
            guardContactUntil=renewGuard ? HolyLight.Now+360 : 0;
            foreach(var mech in mechs)
            {
                var guard=(MingshengGuardian)PawnGenerator.GeneratePawn(HolyDefs.YJZ_HolyGuard,Pawn.Faction);
                guard.Ward=mech; guard.End=HolyLight.Now+1200;
                // Standable includes the occupied origin. Give the shield and
                // the mech separate silhouettes, still within the escort radius.
                bool Free(IntVec3 c) => c.InBounds(map) && c.GetFirstPawn(map)==null &&
                    GenSight.LineOfSight(mech.Position,c,map,true);
                var cell=CellFinder.StandableCellNear(mech.Position,map,2,
                    c=>Mathf.Abs(c.x-mech.Position.x)==2 && Free(c));
                if(!cell.IsValid) cell=CellFinder.StandableCellNear(mech.Position,map,2,Free);
                GenSpawn.Spawn(guard,cell.IsValid ? cell : mech.Position,map);
                HolyLight.Show(map,guard.DrawPos,HolyDefs.YJZ_HolyVeil,1.8f);
                map.GetComponent<HolyMap>().Shine(Radiance.Arrival,guard.DrawPos,57,guard,mech.DrawPos);
            }
            guardReady=HolyLight.Now+ElementDelay(2400);
        }
        private IEnumerable<Gizmo> HolyCommands()
        {
            bool gathered=prayerStart>=0 && HolyLight.Now-prayerStart>=180;
            bool resonance=HasSkill(YunjianziSkills.Resonance);
            string prayer="驻足祝祷，每秒回补8点剑罡，再次点击可收势。";
            if(resonance)
                prayer += prayerStart<0 ? "\n持续三秒后收势，可为八格内友方加持24点护盾，持续六秒。" :
                    gathered ? "\n祝祷已成，现在收势即可护住八格内友方。" :
                    "\n还需祝祷 " + CombatSeconds(180-(HolyLight.Now-prayerStart)) + "，收势时才会护住友方。";
            string label=prayerStart>=0 ? (resonance && gathered ? "收势 · 护持" : "收势") : "静心祝";
            if(resonance)
                yield return FollowCommand(label,YunjianziSkills.Prayer,prayer+"\n开启三秒收势后，手动开始的祝祷满三秒即护持友军并结束。","三秒收势",
                    releasePrayer,()=>releasePrayer=!releasePrayer,Pray);
            else yield return HolyCommand(label,prayer,"Prayer",Pray,0,YunjianziSkills.Prayer);
            if(HasSkill(YunjianziSkills.Guard))
                yield return FollowCommand("圣卫侍机",YunjianziSkills.Guard,
                    $"手动为同图每台己方神机召出圣卫，守护20秒，冷却{ElementSeconds(2400)}。开启续召后，神机遭锁定或十五格内有可见敌人时，冷却结束可再召。连续六秒无威胁即停止，下次须重新手动施放。"+
                    (guardContactUntil>HolyLight.Now ? "\n本轮续召中。" : ""),"续召",renewGuard,
                    ()=>{renewGuard=!renewGuard;if(!renewGuard)guardContactUntil=0;},()=>CallGuard(),guardReady);
            if(HasSkill(YunjianziSkills.Wish)) yield return HolyCommand("大愿如是","二十秒内借用其他次等道途金丹及以下的主动和被动。","Lotus",GreatWish,wishReady,YunjianziSkills.Wish);
            var necklace=Necklace;
            if(necklace!=null) foreach(var g in necklace.Commands(this)) yield return g;
        }
        internal Command_Action HolyCommand(string label,string desc,string icon,Action action,int ready=0,string id=null)
        {
            var cmd=new Command_Action{defaultLabel=label,defaultDesc=desc,icon=id==null ? HolyLight.Icon(icon) : ElementSkillArt.For(id),action=action};
            if (id!=null) DescribeCast(cmd,id);
            if(Pawn.Downed || !Pawn.Awake()) cmd.Disable("需要清醒且能行动。");
            else if(ready>HolyLight.Now) cmd.Disable(CooldownText(ready));
            return cmd;
        }
        private void ExposeHoly()
        {
            Scribe_Values.Look(ref prayerStart,"holyPrayer",-1); Scribe_Values.Look(ref hymnUntil,"holyHymn");
            Scribe_Values.Look(ref wishUntil,"holyWish"); Scribe_Values.Look(ref wishReady,"holyWishReady");
            Scribe_Values.Look(ref guardReady,"holyGuardReady");
            Scribe_Collections.Look(ref recentThreats,"holyThreats",LookMode.Deep);
            if(Scribe.mode==LoadSaveMode.PostLoadInit) recentThreats ??= new List<HolyRescue>();
        }
    }
}
