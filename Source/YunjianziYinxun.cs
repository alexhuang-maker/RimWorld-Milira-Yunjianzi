using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    [DefOf]
    public static class WindDefs
    {
        public static DamageDef YJZ_WindCut, YJZ_WindReprisal;
        public static FleckDef YJZ_Fleck_WindBlade, YJZ_Fleck_WindReed, YJZ_Fleck_WindEddy, YJZ_Fleck_WindSeed;
        public static HediffDef YJZ_WindWard, YJZ_WindBind;
        internal static Texture2D Icon(string name) => ContentFinder<Texture2D>.Get("Yunjianzi/Yinxun/"+name);
        internal static bool Enemy(Pawn pawn,Pawn owner) => pawn?.Spawned==true && !pawn.Downed && !pawn.Dead &&
            owner?.Spawned==true && owner.Map==pawn.Map && pawn.HostileTo(owner);
        internal static bool Related(Thing thing,Pawn owner) => thing?.Faction!=null && owner.Faction!=null &&
            (thing.Faction==owner.Faction || thing.Faction.RelationKindWith(owner.Faction)==FactionRelationKind.Ally);
    }

    public sealed partial class CompYunjianziCultivation
    {
        private Pawn windTarget, previousWindSword;
        private IntVec3 windLastCell=IntVec3.Invalid;
        private int windUntil, orderUntil, orderReady, sleeveReady, chorusReady;
        private List<Pawn> chorusWaiting=new List<Pawn>();
        private int chorusDeadline;
        private List<Pawn> borrowedWind=new List<Pawn>();
        internal Pawn WindTarget => HolyLight.Now<windUntil && WindDefs.Enemy(windTarget,Pawn) ? windTarget : null;
        internal bool WindOpening(Thing other) => other!=previousWindSword && HasSkill(YunjianziSkills.WindSign);
        internal CompWindBell Bell => Pawn.apparel?.WornApparel.Select(a=>a.TryGetComp<CompWindBell>()).FirstOrDefault(b=>b!=null);
        internal bool UnderOrder(Pawn p) => p==windTarget && orderUntil>HolyLight.Now && HasSkill(YunjianziSkills.WindOrder);
        internal bool WindActive => Pawn.Spawned && !Pawn.Downed && Pawn.Awake() && HasSkill(YunjianziSkills.WindSign);
        private void ExposeWind()
        {
            Scribe_References.Look(ref windTarget,"windSignTarget");
            Scribe_References.Look(ref previousWindSword,"windSwordTarget");
            Scribe_Values.Look(ref windLastCell,"windLastCell",IntVec3.Invalid);
            Scribe_Values.Look(ref windUntil,"windSignUntil");
            Scribe_Values.Look(ref orderUntil,"windOrderUntil");
            Scribe_Values.Look(ref orderReady,"windOrderReady");
            Scribe_Values.Look(ref sleeveReady,"windSleeveReady");
            Scribe_Values.Look(ref chorusReady,"windChorusReady");
            Scribe_Collections.Look(ref chorusWaiting,"windChorusWaiting",LookMode.Reference);
            Scribe_Values.Look(ref chorusDeadline,"windChorusDeadline");
            if(Scribe.mode==LoadSaveMode.PostLoadInit) chorusWaiting??=new List<Pawn>();
            Scribe_Collections.Look(ref borrowedWind,"windBorrowers",LookMode.Reference);
            if(Scribe.mode==LoadSaveMode.PostLoadInit) borrowedWind??=new List<Pawn>();
        }
        internal void MarkBySword(Pawn target)
        {
            if(!WindDefs.Enemy(target,Pawn)) return;
            bool changed=previousWindSword!=target;
            previousWindSword=target;
            if(orderUntil>HolyLight.Now) return;
            if(changed || WindTarget==null) SetWindTarget(target,HolyLight.Now+240);
        }
        private void SetWindTarget(Pawn target,int until)
        {
            if(target!=windTarget || windUntil<=HolyLight.Now) borrowedWind.Clear();
            windTarget=target;
            windUntil=until;
            windLastCell=target.Position;
        }
        internal void PrepareWindSword(Pawn target,ref DamageInfo info)
        {
            if(target!=WindTarget || !HasSkill(YunjianziSkills.TraceWound)) return;
            var set=target.health.hediffSet;
            // Only an existing wound opens its own anatomical branch. Shallow wounds qualify.
            var injuries=set.hediffs.OfType<Hediff_Injury>().Where(h=>h.Part!=null && !set.PartIsMissing(h.Part))
                .OrderByDescending(h=>h.Severity);
            BodyPartRecord fallback=null;
            foreach(var injury in injuries)
            {
                var part=injury.Part;
                fallback??=part;
                var organ=set.GetNotMissingParts().Where(p=>p.depth==BodyPartDepth.Inside && Within(p,part))
                    .OrderBy(p=>p.def.IsSolid(p,set.hediffs)).ThenByDescending(p=>p.coverageAbs).FirstOrDefault();
                if(organ!=null){info.SetHitPart(organ);return;}
            }
            if(fallback!=null) info.SetHitPart(fallback);
        }
        private static bool Within(BodyPartRecord part,BodyPartRecord ancestor)
        {
            for(var p=part;p!=null;p=p.parent)
            {
                if(p==ancestor)return true;
                if(p.depth==BodyPartDepth.Outside)return false;
            }
            return false;
        }
        internal bool BorrowOpening(Pawn friend,Pawn target)
        {
            if(target!=WindTarget || !HasSkill(YunjianziSkills.EastWind) || !HolyLight.Ally(friend,Pawn) ||
                borrowedWind.Contains(friend)) return false;
            borrowedWind.Add(friend);return true;
        }
        internal bool Parry(Pawn friend,Pawn attacker)
        {
            if(!WindActive || HolyLight.Now<sleeveReady || !HasSkill(YunjianziSkills.WindSleeve) ||
                !HolyLight.Ally(friend,Pawn) || !WindDefs.Enemy(attacker,Pawn)) return false;
            sleeveReady=HolyLight.Now+ElementDelay(240);
            HolyLight.SetTimed(friend,WindDefs.YJZ_WindWard,20,180);
            var fx=Pawn.Map.GetComponent<WindMap>();
            fx.ShowWard(friend);
            fx.Touch(Pawn.DrawPos,friend.DrawPos-Pawn.DrawPos);
            return true;
        }
        internal void TickWind()
        {
            if(!Pawn.Spawned) return;
            if(Pawn.IsHashIntervalTick(6)) Bell?.Tick(this);
            if(chorusWaiting.Count>0)
            {
                if(HolyLight.Now>=chorusDeadline || !WindActive || WindTarget==null)chorusWaiting.Clear();
                else for(int i=chorusWaiting.Count-1;i>=0;i--)
                {
                    var ally=chorusWaiting[i];
                    if(!HolyLight.Ally(ally,Pawn) || ally.Downed || IssueVolleyShot(ally,WindTarget))
                        chorusWaiting.RemoveAt(i);
                }
            }
            if(windTarget!=null)
            {
                if(windTarget.Dead || windTarget.Destroyed) RelayWind(windTarget);
                else if(windUntil<=HolyLight.Now || !windTarget.Spawned || windTarget.Map!=Pawn.Map)
                { windTarget=null; borrowedWind.Clear(); }
                else
                {
                    windLastCell=windTarget.Position;
                    if(UnderOrder(windTarget) && Pawn.IsHashIntervalTick(30) && WindActive) FocusMachines();
                }
            }
        }
        internal void RelayWind(Pawn dead)
        {
            if(dead==repeatTarget) repeatTarget=null;
            if(dead!=windTarget) return;
            windTarget=null;
            if(!WindActive || orderUntil<=HolyLight.Now || !windLastCell.IsValid) return;
            var next=GenRadial.RadialDistinctThingsAround(windLastCell,Pawn.Map,12,true).OfType<Pawn>()
                .Where(p=>p!=dead && WindDefs.Enemy(p,Pawn)).OrderBy(p=>p.Position.DistanceToSquared(windLastCell))
                .ThenBy(p=>p.thingIDNumber).FirstOrDefault();
            if(next==null){orderUntil=0;return;}
            Pawn.Map.GetComponent<WindMap>().Carry(windLastCell.ToVector3Shifted(),next.DrawPos);
            SetWindTarget(next,orderUntil);
            FocusMachines();
        }
        internal void GiveWindOrder(Pawn target)
        {
            if(!WindActive || !HasSkill(YunjianziSkills.WindOrder) || HolyLight.Now<orderReady || !WindDefs.Enemy(target,Pawn)) return;
            repeatTarget=repeatOrder ? target : null;
            orderUntil=HolyLight.Now+480;orderReady=HolyLight.Now+ElementDelay(1440);
            SetWindTarget(target,orderUntil);
            InvokeTraits(Omen.Wind,target);
            Pawn.Map.GetComponent<WindMap>().Carry(Pawn.DrawPos,target.DrawPos);
            FocusMachines();
        }
        private void FocusMachines()
        {
            if(WindTarget==null) return;
            foreach(var mech in BoundShenji())
            {
                if(!mech.Spawned || mech.Map!=Pawn.Map || mech.Downed || mech.stances.stunner.Stunned ||
                    mech.CurJobDef==JobDefOf.Goto || mech.CurJob?.playerForced==true || mech.drafter?.FireAtWill==false ||
                    mech.CurJobDef==JobDefOf.AttackStatic && mech.CurJob.targetA.Thing==windTarget) continue;
                var verb=mech.equipment?.PrimaryEq?.PrimaryVerb;
                if(verb==null || verb.IsMeleeAttack || !verb.CanHitTarget(windTarget)) continue;
                var job=JobMaker.MakeJob(JobDefOf.AttackStatic,windTarget);
                job.expiryInterval=System.Math.Max(1,orderUntil-HolyLight.Now);
                job.endIfCantShootTargetFromCurPos=true;
                mech.jobs.StartJob(job,JobCondition.InterruptForced);
            }
        }
        internal void WindVolley() => OrderWindVolley(WindTarget);

        private void OrderWindVolley(Pawn target)
        {
            if(!WindActive || !WindDefs.Enemy(target,Pawn) || !HasSkill(YunjianziSkills.WindChorus) || HolyLight.Now<chorusReady) return;
            bool answered = false;
            foreach(var p in Pawn.Map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (answered) target = WindTarget;
                if(target==null) break;
                if(!HolyLight.Ally(p,Pawn) || p.Downed || !p.Awake() || p.stances?.stunner.Stunned!=false) continue;
                bool engaged=p.CurJobDef==JobDefOf.AttackStatic || p.CurJobDef==JobDefOf.AttackMelee ||
                    p.stances.curStance is Stance_Busy busy && busy.focusTarg.Thing?.HostileTo(p)==true ||
                    p.mindState?.enemyTarget?.HostileTo(p)==true;
                if(!engaged && !p.Drafted) continue;
                var verb=p.TryGetAttackVerb(target,!p.IsColonist);
                if(verb==null || !verb.CanHitTarget(target))continue;
                if (!answered)
                {
                    if (WindTarget == null) SetWindTarget(target,HolyLight.Now+300);
                    answered = true;
                    chorusReady = HolyLight.Now+ElementDelay(3600);
                    chorusDeadline = HolyLight.Now+300;
                    chorusWaiting.Clear();
                }
                if(!IssueVolleyShot(p,target))chorusWaiting.Add(p);
            }
            if (!answered) Messages.Message("射程内没有可合击的征召或接战友方。", Pawn, MessageTypeDefOf.RejectInput, false);
        }
        private bool IssueVolleyShot(Pawn p,Pawn target)
        {
            if(target==null || !p.Awake() || p.stances.stunner.Stunned)return true;
            var verb=p.TryGetAttackVerb(target,!p.IsColonist);
            if(verb==null || !verb.CanHitTarget(target))return true;
            if(verb.state==VerbState.Bursting)return false;
            if(!verb.TryStartCastOn(target))return true;
            if(p.stances.curStance is Stance_Warmup warm && warm.verb==verb)warm.ticksLeft=1;
            Pawn.Map.GetComponent<WindMap>().Touch(p.DrawPos,target.DrawPos-p.DrawPos);
            return true;
        }
        private IEnumerable<Gizmo> WindCommands()
        {
            if(HasSkill(YunjianziSkills.WindOrder))
                yield return FollowCommand("巽令",YunjianziSkills.WindOrder,
                    $"指定集火目标，持续八秒，冷却{ElementSeconds(1440)}。开启续令后，冷却结束时仅对手选的同一名敌人再下令。超出三十格、失去视线或目标倒下即停止。死亡时剩余风信仍可就近传递。"+
                    (repeatTarget?.Spawned==true ? "\n续令目标  "+repeatTarget.LabelShortCap : ""),"续令",repeatOrder,
                    ()=>{repeatOrder=!repeatOrder;if(!repeatOrder)repeatTarget=null;},()=>WindTargeting(false,GiveWindOrder),orderReady);
            if(HasSkill(YunjianziSkills.WindChorus))
            {
                var cmd=WindCommand("八风同律","征召或接战的友方以自身武器合击。没有风信时可先点选敌人。","Chorus",chorusReady,
                    () => {
                        if (WindTarget != null) WindVolley();
                        else WindTargeting(false, OrderWindVolley);
                    },YunjianziSkills.WindChorus);
                yield return cmd;
            }
            if(Bell!=null) yield return Bell.Command(this);
        }
        internal void WindTargeting(bool friendly,System.Action<Pawn> act)
        {
            Find.Targeter.BeginTargeting(new TargetingParameters{canTargetLocations=false,canTargetPawns=true,
                canTargetBuildings=false,validator=t=> t.Thing is Pawn p && (friendly?HolyLight.Ally(p,Pawn):WindDefs.Enemy(p,Pawn))},
                t=>act(t.Pawn));
        }
        internal Command_Action WindCommand(string label,string desc,string sprite,int ready,System.Action action,string id=null)
        {
            var c=new Command_Action{defaultLabel=label,defaultDesc=desc,icon=id==null ? WindDefs.Icon(sprite) : ElementSkillArt.For(id),action=action};
            if(!WindActive)c.Disable("需要清醒且能行动。");
            else if(ready>HolyLight.Now)c.Disable(CooldownText(ready));
            return c;
        }
    }
}
