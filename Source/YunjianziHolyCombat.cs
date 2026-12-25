using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    // Track only the unique cultivator(s) on this map. No colony-wide pawn scan per bullet.
    public sealed partial class HolyMap : MapComponent
    {
        internal readonly List<CompYunjianziCultivation> casters = new List<CompYunjianziCultivation>();
        public HolyMap(Map map):base(map){}
    }

    [HarmonyPatch(typeof(Thing),nameof(Thing.TakeDamage))]
    internal static class HolyDamage
    {
        private struct Hit
        {
            public List<CompYunjianziCultivation> casters;
            public bool standing;
        }
        private static void Prefix(Thing __instance,ref DamageInfo dinfo,out Hit __state)
        {
            __state=default;
            if(!__instance.Spawned || !dinfo.Def.harmsHealth || dinfo.Amount<=0) return;
            var victim=__instance as Pawn;
            // Only a gate defender braces against the initial volley. Ordinary escorts are unchanged.
            if(victim is MingshengGuardian {gateWard:true} guard && guard.End-HolyLight.Now>GateWard.Duration-180)
                dinfo.SetAmount(dinfo.Amount*.4f);
            var ward=victim?.health.hediffSet.GetFirstHediffOfDef(HolyDefs.YJZ_HolyWard);
            if(ward!=null)
            {
                float absorbed=Mathf.Min(dinfo.Amount,ward.Severity);
                if(absorbed>0)
                {
                    var source=dinfo.Instigator;
                    var at=victim.DrawPos;
                    var from=source?.Map==victim.Map ? source.DrawPos : at+Vector3.forward;
                    victim.Map.GetComponent<HolyMap>().Shine(absorbed>=ward.Severity ? Radiance.Break : Radiance.Block,
                        at,26,victim,from);
                }
                dinfo.SetAmount(dinfo.Amount-absorbed);
                if(absorbed>=ward.Severity) victim.health.RemoveHediff(ward); else ward.Severity-=absorbed;
            }
            if(dinfo.Amount<=0 || dinfo.Instigator?.Faction==null || dinfo.Def==HolyDefs.YJZ_HolyLight || dinfo.Def==WindDefs.YJZ_WindCut) return;
            __state.casters=__instance.Map.GetComponent<HolyMap>().casters;
            __state.standing=victim!=null && !victim.Dead && !victim.Downed;
        }
        private static void Postfix(Thing __instance,DamageInfo dinfo,DamageWorker.DamageResult __result,Hit __state)
        {
            if(__state.casters==null || __result.totalDamageDealt<=0) return;
            var enemyOrAlly=__instance as Pawn;
            var attacker=dinfo.Instigator;
            foreach(var c in __state.casters)
            {
                var owner=c.Pawn;
                if(owner.Dead || owner.Downed || !owner.Spawned || !c.HasLearned(YunjianziSkills.Prayer)) continue;
                if(attacker is Pawn hostile && hostile.HostileTo(owner) && HolyLight.Ally(enemyOrAlly,owner))
                { c.Remember(hostile,enemyOrAlly); continue; }
                if(attacker.Faction!=owner.Faction && attacker.Faction.RelationKindWith(owner.Faction)!=FactionRelationKind.Ally) continue;
                // HostileTo may change on death, while the defeated pawn's faction is retained.
                if(!__instance.HostileTo(owner) && __instance.Faction?.HostileTo(owner.Faction)!=true) continue;
                var striker=attacker as Pawn;
                if(c.HasSkill(YunjianziSkills.Bless))
                {
                    int stacks=striker==null ? 0 : CompYunjianziCultivation.Stacks(striker);
                    if(__instance.Spawned && enemyOrAlly?.Dead!=true)
                        HolyLight.Strike(__instance,owner,4+2*stacks);
                    if(stacks==3)
                    {
                        striker.health.RemoveHediff(striker.health.hediffSet.GetFirstHediffOfDef(HolyDefs.YJZ_HolyPraise));
                        c.Shield+=18;
                        owner.Map.GetComponent<HolyMap>().Shine(Radiance.Return,owner.DrawPos,38,owner,striker.DrawPos);
                    }
                }
                if(__state.standing && (enemyOrAlly.Dead || enemyOrAlly.Downed)) c.Relieve(enemyOrAlly,attacker);
                break;
            }
        }
    }

    public sealed class CompProperties_WishNecklace:CompProperties
    { public CompProperties_WishNecklace(){compClass=typeof(CompWishNecklace);} }

    public sealed class CompWishNecklace:ThingComp
    {
        private int wishes,swapReady,borrowReady;
        private Pawn Wearer => (parent as Apparel)?.Wearer;
        internal int Wishes => wishes;
        internal void Gain(CompYunjianziCultivation c)
        {
            if (c.Pawn != Wearer) return;
            wishes = Mathf.Min(10, wishes + 1);
            if (autoWishes && wishes == 10) AnswerWishes();
        }
        private bool autoWishes = true;

        internal void AnswerWishes()
        {
            var caster = Wearer;
            if (wishes < 10 || caster?.Spawned != true || caster.Dead) return;
            wishes -= 10;
            caster.Map.GetComponent<HolyMap>().Shine(Radiance.Answer,caster.DrawPos,64,caster);
            foreach(var target in caster.Map.mapPawns.AllPawnsSpawned.Where(p=>SuimingFire.Enemy(p,caster))
                .OrderBy(p=>p.Position.DistanceToSquared(caster.Position)).Take(20).ToList())
                HolyLight.Strike(target,caster,32);
        }
        private bool Available(Pawn p) => Wearer?.Spawned==true && !Wearer.Downed && HolyLight.Ally(p,Wearer);
        internal bool Swap(Pawn ally)
        {
            var caster=Wearer;
            if(!Available(ally) || ally==caster || HolyLight.Now<swapReady ||
                !ally.Position.Standable(caster.Map) || !caster.Position.Standable(caster.Map)) return false;
            var map=caster.Map; var a=caster.Position; var b=ally.Position;
            var pursuers=map.mapPawns.AllPawnsSpawned.Where(p=>p.HostileTo(caster) && p.CurJobDef==JobDefOf.AttackMelee && p.CurJob.targetA.Thing==ally).ToList();
            caster.Position=b; ally.Position=a; caster.Notify_Teleported(); ally.Notify_Teleported();
            foreach(var enemy in pursuers) MingshengGuardian.Pursue(enemy,caster);
            map.GetComponent<HolyMap>().Shine(Radiance.Swap,b.ToVector3Shifted(),43,from:a.ToVector3Shifted());
            swapReady=HolyLight.Now+1200; return true;
        }
        internal int Borrow(Pawn target)
        {
            if(!Available(target) || HolyLight.Now<borrowReady) return 0;
            int total=0;
            foreach(var ally in Wearer.Map.mapPawns.AllPawnsSpawned.Where(p=>HolyLight.Ally(p,Wearer)))
            {
                int n=CompYunjianziCultivation.Stacks(ally);
                if(n<2) continue;
                ally.health.hediffSet.GetFirstHediffOfDef(HolyDefs.YJZ_HolyPraise).Severity=1;
                target.Map.GetComponent<HolyMap>().Shine(Radiance.Borrow,target.DrawPos,40,target,ally.DrawPos,ally.thingIDNumber,n-1);
                total+=n-1;
            }
            if(total>0)
            {
                HolyLight.Restore(target,total*12); HolyLight.Show(target.Map,target.DrawPos,HolyDefs.YJZ_HolyLotus,1.8f);
                target.Map.GetComponent<HolyMap>().Shine(Radiance.Mend,target.DrawPos,58,target);
                borrowReady=HolyLight.Now+600;
            }
            else Messages.Message("同图友方尚无可借的第二层锋颂。",Wearer,MessageTypeDefOf.RejectInput,false);
            return total;
        }
        internal IEnumerable<Gizmo> Commands(CompYunjianziCultivation c)
        {
            var answer = new Command_ElementCycle {
                defaultLabel = "十愿齐应" + (autoWishes ? "（自动）" : ""),
                defaultDesc = "十愿蓄满后照击至多二十名敌人。左键施放，右键切换蓄满自发。关闭自动时可留存十愿。",
                icon = parent.def.uiIcon,
                Toggle = () => autoWishes = !autoWishes,
                action = () => { if (Wearer == c.Pawn && Wearer?.Spawned == true && Wearer.Awake() && !Wearer.Downed && !Wearer.stances.stunner.Stunned) AnswerWishes(); }
            };
            if (wishes < 10) answer.Disable("需要积满十愿。");
            else if (!c.Pawn.Awake() || c.Pawn.Downed || c.Pawn.stances.stunner.Stunned) answer.Disable("需要清醒且能行动。");
            yield return answer;
            yield return new GizmoWishMeter(this);
            yield return c.HolyCommand("易位应愿","与一名同图友方交换位置，接过追击对方的近战敌人。","Crossing",
                ()=>Find.Targeter.BeginTargeting(new TargetingParameters{canTargetPawns=true,canTargetLocations=false,
                    validator=t=>t.Thing is Pawn p && Available(p) && p!=Wearer},t=>Swap((Pawn)t.Thing)),swapReady);
            yield return c.HolyCommand("借众愿","每名友军留一层锋颂，将其余层数集中疗伤或修复，每层12点。","Chime",
                ()=>Find.Targeter.BeginTargeting(new TargetingParameters{canTargetPawns=true,canTargetLocations=false,
                    validator=t=>t.Thing is Pawn p && Available(p) && p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Any(h=>!h.IsPermanent())},t=>Borrow((Pawn)t.Thing)),borrowReady);
        }
        public override void PostExposeData()
        {
            Scribe_Values.Look(ref autoWishes, "autoAnswerWishes", true);
            Scribe_Values.Look(ref wishes,"gatheredWishes"); Scribe_Values.Look(ref swapReady,"swapReady"); Scribe_Values.Look(ref borrowReady,"borrowReady");
        }
    }

    [StaticConstructorOnStartup]
    internal sealed class GizmoWishMeter:Gizmo
    {
        private static readonly Texture2D pearl=HolyLight.Icon("GraceGlint");
        private readonly CompWishNecklace item;
        internal GizmoWishMeter(CompWishNecklace item){this.item=item;}
        public override float GetWidth(float maxWidth)=>140;
        public override GizmoResult GizmoOnGUI(Vector2 topLeft,float maxWidth,GizmoRenderParms parms)
        {
            var rect=new Rect(topLeft.x,topLeft.y,GetWidth(maxWidth),75);
            Widgets.DrawWindowBackground(rect);
            Widgets.Label(new Rect(rect.x+8,rect.y+6,125,26),"众愿  "+item.Wishes+" / 10");
            // Two groups of five mirror the ten lights released by the necklace.
            for(int i=0;i<10;i++)
            {
                float x=rect.x+14+i*12+(i>=5 ? 4 : 0);
                float y=rect.y+42+9*Mathf.Sin(i*Mathf.PI/9f);
                bool lit=i<item.Wishes;
                float size=lit ? 16 : 12;
                Widgets.DrawTextureFitted(new Rect(x-size*.5f,y-size*.5f,size,size),pearl,1f,lit ? 1f : .25f);
            }
            TooltipHandler.TipRegion(rect,"友方每新得一层锋颂积一愿。满十点时，最多二十名敌人各受32点圣光伤害。");
            return new GizmoResult(GizmoState.Clear);
        }
    }
}
