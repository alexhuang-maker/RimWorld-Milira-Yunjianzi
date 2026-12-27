using System.Linq;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    public sealed class HolyShieldDef : ThingDef
    {
        public override void ResolveReferences()
        {
            base.ResolveReferences();
            var shield = GetCompProperties<AncotLibrary.CompProperties_PhysicalShield>();
            string path = graphicData.texPath;
            shield.graphicPath_Holding = path + "_Holding";
            shield.graphicPath_Ready = path + "_Ready";
            shield.graphicPath_Disabled = path + "_Disabled";
        }
    }

    public sealed class HolyShieldNode : AncotLibrary.PawnRenderNode_PhysicalShield_Apparel
    {
        public HolyShieldNode(Pawn pawn, PawnRenderNodeProperties props, PawnRenderTree tree)
            : base(pawn, props, tree) { }

        public HolyShieldNode(Pawn pawn, PawnRenderNodeProperties props, PawnRenderTree tree, Apparel apparel)
            : base(pawn, props, tree, apparel) { }

        protected override IEnumerable<Graphic> GraphicsFor(Pawn pawn)
        {
            foreach (var stateGraphic in base.GraphicsFor(pawn))
                yield return stateGraphic.GetColoredVersion(ShaderDatabase.TransparentPostLight, Color.white, Color.white);
        }
    }

    public sealed class HolySpearNode : PawnRenderNode
    {
        public HolySpearNode(Pawn pawn, PawnRenderNodeProperties props, PawnRenderTree tree)
            : base(pawn, props, tree) { }

        public override Graphic GraphicFor(Pawn pawn) => pawn.equipment?.Primary?.Graphic;
    }

    public sealed class HolySpearWorker : PawnRenderNodeWorker
    {
        public override bool CanDrawNow(PawnRenderNode node, PawnDrawParms parms) =>
            parms.pawn.equipment?.Primary != null && base.CanDrawNow(node, parms);

        public override Vector3 OffsetFor(PawnRenderNode node, PawnDrawParms parms, out Vector3 pivot)
        {
            var v = base.OffsetFor(node, parms, out pivot);
            bool left = parms.facing == Rot4.South || parms.facing == Rot4.East;
            return v + new Vector3(left ? -.36f : .36f, 0f, .06f);
        }

        public override Quaternion RotationFor(PawnRenderNode node, PawnDrawParms parms)
        {
            var stance = parms.pawn.stances?.curStance as Stance_Busy;
            float angle = stance?.focusTarg.IsValid == true
                ? (stance.focusTarg.CenterVector3 - parms.pawn.DrawPos).AngleFlat() - 45f
                : parms.facing == Rot4.West ? 45f : parms.facing == Rot4.North ? -34f : -53f;
            return Quaternion.AngleAxis(angle, Vector3.up);
        }
    }

    public sealed class MingshengGuardian : Pawn
    {
        internal Pawn Ward;
        internal Pawn PrayerMaster;
        internal Pawn Summoner;
        internal bool gateWard;
        internal int End;
        private Apparel shield;
        private ThingWithComps spear;
        private int nextPush, nextThrow;

        public override void SpawnSetup(Map map,bool respawningAfterLoad)
        {
            base.SpawnSetup(map,respawningAfterLoad);
            if(respawningAfterLoad) return;
            equipment ??= new Pawn_EquipmentTracker(this);
            apparel ??= new Pawn_ApparelTracker(this);
            abilities ??= new Pawn_AbilityTracker(this);
            spear=(ThingWithComps)ThingMaker.MakeThing(ThingDef.Named("YJZ_HolySpear"));
            shield=(Apparel)ThingMaker.MakeThing(ThingDef.Named("YJZ_HolyShield"),ThingDefOf.Silver);
            equipment.AddEquipment(spear);
            apparel.Wear(shield,false,true);
            if(!gateWard)
            {
                drafter ??= new Pawn_DraftController(this);
                drafter.Drafted=true;
            }
            shield.TryGetComp<AncotLibrary.CompPhysicalShield>().holdShield=true;
        }
        internal static void Pursue(Pawn attacker,Pawn target)
        {
            if(attacker.jobs==null || attacker.Downed || attacker.Dead || PairedMelee.Active(attacker)) return;
            var job=JobMaker.MakeJob(JobDefOf.AttackMelee,target);
            job.expiryInterval=150; job.checkOverrideOnExpire=true;
            attacker.jobs.StartJob(job,JobCondition.InterruptForced);
        }
        protected override void Tick()
        {
            base.Tick();
            if(!Spawned || Dead) return;
            if(Downed) { Destroy(); return; }
            if(PrayerMaster!=null)
            {
                if(PrayerMaster.Map!=Map || PrayerMaster.Dead || PrayerMaster.Downed ||
                    PrayerMaster.TryGetComp<CompYunjianziCultivation>()?.Praying!=true)
                { Destroy(); return; }
                // The vow is bound to the prayer, even if its beneficiary leaves.
                if(!HolyLight.Ally(Ward,PrayerMaster) || Ward.IsPrisoner) Ward=PrayerMaster;
            }
            else if((!gateWard && (Ward?.Spawned!=true || Ward.Dead || Ward.Map!=Map)) || HolyLight.Now>=End)
            { Destroy(); return; }
            if(this.IsHashIntervalTick(75)) HolyLight.Sparks(this,1);
            if(gateWard || !this.IsHashIntervalTick(10)) return;
            Defend();
        }
        internal void Defend()
        {
            int now=HolyLight.Now;
            var threat=GenRadial.RadialDistinctThingsAround(Ward.Position,Map,4.5f,true).OfType<Pawn>()
                .Where(p=>!p.Downed && !p.Dead && (p.HostileTo(Ward) || p.HostileTo(Ward.Faction)))
                .OrderBy(p=>p.Position.DistanceToSquared(Ward.Position)).FirstOrDefault();
            if(threat!=null)
            {
                rotationTracker.FaceTarget(threat);
                if(!PairedMelee.Active(threat) && threat.Position.AdjacentTo8WayOrInside(Ward.Position) && now>=nextPush)
                {
                    var away=GenAdj.AdjacentCells.Select(d=>threat.Position+d)
                        .Where(c=>c.InBounds(Map) && c.Standable(Map) && c.GetFirstPawn(Map)==null &&
                            c.DistanceToSquared(Ward.Position)>threat.Position.DistanceToSquared(Ward.Position))
                        .OrderByDescending(c=>c.DistanceToSquared(Ward.Position)).FirstOrDefault(IntVec3.Invalid);
                    if(away.IsValid)
                    {
                        var from=threat.DrawPos;
                        threat.Position=away; threat.Notify_Teleported();
                        Map.GetComponent<HolyMap>().Shine(Radiance.Push,away.ToVector3Shifted(),27,from:from);
                    }
                    nextPush=now+120;
                }
                // A trio shares one interception. Don't restart an enemy's
                // attack job every time another member checks the same ward.
                if(threat.CurJobDef!=JobDefOf.AttackMelee ||
                    threat.CurJob.targetA.Thing is not MingshengGuardian other || other.Ward!=Ward)
                    Pursue(threat,this);
                if(Position.AdjacentTo8WayOrInside(threat.Position)) meleeVerbs.TryMeleeAttack(threat);
                else if(!pather.Moving || pather.Destination.Thing!=threat) pather.StartPath(threat,PathEndMode.Touch);
                return;
            }
            if(!Position.InHorDistOf(Ward.Position,2.5f))
            { if(!pather.Moving || pather.Destination.Thing!=Ward) pather.StartPath(Ward,PathEndMode.Touch); return; }
            var art=abilities?.GetAbility(DefDatabase<AbilityDef>.GetNamedSilentFail("Milira_Skill_Spear"),true);
            if(now>=nextThrow && art?.CanCast==true && CurJob?.ability!=art)
            {
                nextThrow=now+90;
                var enemy=Map.mapPawns.AllPawnsSpawned.FirstOrDefault(p=>!p.Downed && !p.Dead && !p.Position.Fogged(Map) && (p.HostileTo(Ward) || p.HostileTo(Ward.Faction))
                    && p.Position.InHorDistOf(Ward.Position,18) && !Map.mapPawns.AllPawnsSpawned.Any(a=>
                        !a.HostileTo(Ward) && !a.HostileTo(Ward.Faction) && a.Position.InHorDistOf(p.Position,10)) && art.CanApplyOn(new LocalTargetInfo(p)) && art.verb.CanHitTarget(p));
                if(enemy!=null) { jobs.StartJob(art.GetJob(enemy,enemy),JobCondition.InterruptForced); return; }
            }
            if(CurJob?.ability==null && CurJobDef!=HolyDefs.YJZ_HolyWatch)
                jobs.StartJob(JobMaker.MakeJob(HolyDefs.YJZ_HolyWatch),JobCondition.InterruptForced);
        }
        public override void Kill(DamageInfo? dinfo,Hediff exactCulprit=null) { if(!Destroyed) Destroy(); }
        public override void Destroy(DestroyMode mode=DestroyMode.Vanish)
        {
            if(spear!=null && !spear.Destroyed) spear.Destroy();
            if(shield!=null && !shield.Destroyed) shield.Destroy();
            if(Spawned) Map.GetComponent<HolyMap>().Shine(Radiance.Departure,DrawPos,47);
            base.Destroy(DestroyMode.Vanish);
        }
        public override void ExposeData()
        {
            base.ExposeData(); Scribe_References.Look(ref Ward,"holyWardTarget"); Scribe_Values.Look(ref End,"holyEnd");
            Scribe_References.Look(ref PrayerMaster,"holyPrayerMaster");
            Scribe_References.Look(ref Summoner,"yjzHolySummoner");
            Scribe_Values.Look(ref gateWard,"yjzGateWard");
            Scribe_References.Look(ref spear,"summonedSpear"); Scribe_References.Look(ref shield,"summonedShield");
            Scribe_Values.Look(ref nextPush,"holyPush"); Scribe_Values.Look(ref nextThrow,"holyThrow");
        }
    }
}
