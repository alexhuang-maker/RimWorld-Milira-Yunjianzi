using System;
using System.Collections.Generic;

using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    [StaticConstructorOnStartup]
    public sealed partial class ThingYunjianziSwordShadow : Thing
    {
        private enum FlightState
        {
            Approach, // Legacy save value; now returns to the owner like Idle.
            Windup,
            Charge,
            Idle, Circling, Returning, SwordRain
        }

        private Pawn owner;
        private Thing target;
        private Thing previousTarget;
        private int shadowIndex;
        private Vector3 exactPosition;
        private float facingAngle;
        private FlightState flightState;
        private Vector3 exitPoint;
        private int windupUntilTick;
        private int nextChargeTick;
        private int launchTick;
        private int flightMechanismVersion;
        private List<Thing> hitThisRun = new List<Thing>();
        private BossVfx.SwordWake wake;
        public override void DeSpawn(DestroyMode mode=DestroyMode.Vanish)
        {
            wake?.Release();
            wake=null;
            base.DeSpawn(mode);
        }


        public Pawn Owner { get { return owner; } }
        public int ShadowIndex { get { return shadowIndex; } }

        public void Initialize(Pawn pawn, int index, Thing initialTarget)
        {
            owner = pawn;
            shadowIndex = index;
            target = initialTarget;
            exactPosition = Dock(out _);
            nextChargeTick = Find.TickManager.TicksGame + index * 3;
            flightState = FlightState.Idle;
            flightMechanismVersion = 3;
        }

        protected override void Tick()
        {
            base.Tick();
            CompYunjianziCultivation comp = owner == null ? null : owner.TryGetComp<CompYunjianziCultivation>();
            CompYangfuBeanSoldier beanComp = owner == null ? null : owner.TryGetComp<CompYangfuBeanSoldier>();
            int activeShadowCount = owner is SuimingEcho echo ? echo.ShadowCount : comp != null ? comp.ShadowCount : beanComp != null ? beanComp.SwordShadowCount : 0;
            if (flightState == FlightState.SwordRain && Spawned && owner != null && !owner.Dead &&
                shadowIndex < activeShadowCount && owner.ParentHolder is PawnFlyerYunjianziSwordRain flyer &&
                flyer.Spawned && flyer.Map == Map && flyer.FlyingPawn == owner)
            {
                FollowRain(flyer);
                return;
            }
            if (!Spawned || Map == null || owner == null || owner.Dead || !owner.Spawned || owner.Map != Map ||
                activeShadowCount <= 0 || shadowIndex >= activeShadowCount)
            {
                if (!Destroyed) Destroy(DestroyMode.Vanish);
                return;
            }

            int now = Find.TickManager.TicksGame;
            if (flightState == FlightState.SwordRain)
            {
                if (now < rainReleaseTick)
                {
                    ReleaseRain(now);
                    return;
                }
                flightState = FlightState.Circling;
                wake?.Clear();
            }
            Vector3 before=exactPosition;
            bool wasAiming=flightState==FlightState.Windup;
            Fly(now,comp,beanComp,activeShadowCount);
            if (Destroyed || !Spawned || Map == null) return;

            Vector3 movement = exactPosition - before;
            velocity = movement;
            if (!wasAiming && flightState != FlightState.Windup && movement.sqrMagnitude > .0001f)
                facingAngle = Mathf.Atan2(movement.x, movement.z) * Mathf.Rad2Deg;
            IntVec3 cell = exactPosition.ToIntVec3();
            if (cell.InBounds(Map)) Position = cell;

            if(Away && flightState!=FlightState.Windup)(wake??=new BossVfx.SwordWake()).Record(exactPosition,facingAngle);
            else wake?.Clear();
            if(flightState==FlightState.Charge && !wasAiming && this.IsHashIntervalTick(4))
            {
                var heading=Quaternion.AngleAxis(facingAngle,Vector3.up);
                var emitter=exactPosition-heading*Vector3.forward*.68f;
                var cloud=FleckMaker.GetDataStatic(emitter,Map,YJZDefOf.YJZ_Fleck_SwordShadowCloudWake,.19f);
                cloud.instanceColor=SwordPalette.Glow(.48f);
                cloud.rotation=facingAngle;
                cloud.velocityAngle=facingAngle+180f+32f*Mathf.Sin(now+shadowIndex);
                cloud.velocitySpeed=.38f;
                Map.flecks.CreateFleck(cloud);
            }
        }

        // Sample distance, not curve time: differently bent swords accelerate
        // together without stalling at a control point.
        const int Half=24;
        readonly Vector3[] path=new Vector3[Half*2+1];
        readonly float[] lengths=new float[Half*2+1];
        Vector3 startPoint,throughPoint,returnStart,returnTangent;
        float travel,returnLength;
        int returnTick=-1;
        bool pathReady;
        float Hand => (shadowIndex&1)==0 ? 1f : -1f;
        float Spread => .68f+.42f*((shadowIndex/2)%3)+.18f*Mathf.Sin(shadowIndex*2.4f);
        static Vector3 Across(Vector3 v)=>new Vector3(-v.z,0,v.x);
        static Vector3 Cubic(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float t)
        {
            float s=1-t;
            return s*s*s*a+3*s*s*t*b+3*s*t*t*c+t*t*t*d;
        }

        void BuildPath()
        {
            Vector3 f=(throughPoint-startPoint).normalized;
            Vector3 outward=Across(f)*Hand;
            float range=Vector3.Distance(throughPoint,startPoint);
            float flare=Mathf.Min(range*.24f,Spread*1.95f);
            Vector3 first=startPoint+f*(range*.24f)+outward*flare;
            Vector3 second=throughPoint-f*(range*.31f)+outward*flare*.42f;
            Vector3 exit=throughPoint+(throughPoint-second).normalized*Mathf.Min(3f,Vector3.Distance(throughPoint,exitPoint)*.42f);
            Vector3 turn=Vector3.Lerp(throughPoint,exitPoint,.92f)-outward*(Spread*1.6f);
            path[0]=startPoint;lengths[0]=0;
            for(int i=1;i<=2*Half;i++)
            {
                path[i]=ClampToMap(i<=Half?Cubic(startPoint,first,second,throughPoint,i/(float)Half):
                    Cubic(throughPoint,exit,turn,exitPoint,(i-Half)/(float)Half));
                lengths[i]=lengths[i-1]+Vector3.Distance(path[i-1],path[i]);
            }
            pathReady=true;
        }
        Vector3 AtDistance(float distance)
        {
            for(int i=1;i<lengths.Length;i++)
                if(lengths[i]>=distance)
                    return Vector3.Lerp(path[i-1],path[i],Mathf.InverseLerp(lengths[i-1],lengths[i],distance));
            return exitPoint;
        }

        internal bool Away => flightState != FlightState.Idle;
        private Vector3 Dock(out Quaternion tilt)
        {
            tilt=Quaternion.identity;
            var point=LaunchPosition();
            if(!owner.Drafted)return point;
            bool hasCase=owner.TryGetComp<CompYunjianziCultivation>()?.WearingCloudSwordArray==true;
            if(!hasCase||shadowIndex>=6)
            {
                if(!hasCase && owner.TryGetComp<CompYunjianziCultivation>()==null)return point;
                int index=hasCase?shadowIndex-6:shadowIndex;
                float angle=(index%2==0?-1:1)*(19f+18f*(index/2));
                tilt=Quaternion.AngleAxis(angle,Vector3.up);
                return ClampToMap(point+tilt*Vector3.forward*1.96f);
            }
            var slot=CompCloudSwordArray.Slot(owner,shadowIndex,1.22f,3,out tilt,out _,out _);
            slot.y=point.y;
            return ClampToMap(slot);
        }

        private Vector3 LaunchPosition()
        {
            Vector3 point = owner.DrawPos;
            point.z += .15f;
            point.y = Altitudes.AltitudeFor(AltitudeLayer.Projectile);
            return point;
        }

        private void Aim(int now)
        {
            var origin=launching?LaunchPosition():aimOrigin;
            throughPoint=ClampToMap(target.DrawPos);
            var forward=(throughPoint-origin).normalized;
            if(forward.sqrMagnitude<.01f)forward=Vector3.forward;
            float t=Mathf.Clamp01(1f-(windupUntilTick-now)/(float)AimTicks);
            float reach=Mathf.Clamp01(Vector3.Distance(origin,throughPoint)/4f);
            var side=Across(forward)*Hand;
            if(launching)
            {
                var slot=side*(Spread+.32f*Mathf.Sin(t*Mathf.PI))+forward*(1.1f*t-.5f*Mathf.Sin(t*Mathf.PI));
                var dock=Dock(out var tilt);
                exactPosition=ClampToMap(Vector3.Lerp(dock,origin+slot*reach,Mathf.SmoothStep(0,1,t)));
                var aim=forward+side*(1.9f*(1-t)+.25f);
                facingAngle=Mathf.LerpAngle(tilt.eulerAngles.y,Mathf.Atan2(aim.x,aim.z)*Mathf.Rad2Deg,t);
            }
            else
            {
                // Brake and turn on the spot in the enemy formation. No caster snap.
                var tangent=Quaternion.AngleAxis(aimAngle,Vector3.up)*Vector3.forward;
                exactPosition=ClampToMap(aimOrigin+tangent*(t*(2-t)*.68f)-forward*(.38f*t));
                var aim=throughPoint-exactPosition;
                facingAngle=Mathf.LerpAngle(aimAngle,Mathf.Atan2(aim.x,aim.z)*Mathf.Rad2Deg,Mathf.SmoothStep(0,1,t));
            }
            exitPoint=ClampToMap(throughPoint+forward*7.65f+side*(Spread*.75f));
        }


        private void TickWindup(int now)
        {
            Aim(now);
            if (now < windupUntilTick) return;
            flightState = FlightState.Charge;
            startPoint=exactPosition;travel=0;BuildPath();
            launchTick = now;
            hitThisRun.Clear();
            SwordPalette.Sparks(exactPosition, Map);
        }

        private void TickCharge(int now, CompYunjianziCultivation comp, CompYangfuBeanSoldier beanComp, int activeShadowCount)
        {
            Vector3 before = exactPosition;
            // A short acceleration makes the point of departure readable at normal speed.
            float speed = Mathf.Lerp(.25f, .9f, (now - launchTick - 1) / 8f);
            if (comp?.WindOpening(target) == true) speed *= 1.5f;
            if(!pathReady)BuildPath();
            float prior=travel;
            travel=Mathf.Min(travel+speed,lengths[Half*2]);
            if(prior<lengths[Half] && travel>lengths[Half])
            {
                HitAlongSegment(before,throughPoint,comp,beanComp);
                before=throughPoint;
            }
            exactPosition=AtDistance(travel);
            HitAlongSegment(before, exactPosition, comp, beanComp);
            if(travel<lengths[Half*2])return;
            EndPass(now,activeShadowCount);
        }

        private void HitAlongSegment(Vector3 from, Vector3 to, CompYunjianziCultivation comp, CompYangfuBeanSoldier beanComp)
        {
            Vector3 midpoint = (from + to) * .5f;
            float radius = Vector3.Distance(from, to) * .5f + 1.35f;
            foreach (Thing thing in GenRadial.RadialDistinctThingsAround(midpoint.ToIntVec3(), Map, radius, true))
            {
                if (!ValidTarget(thing) || hitThisRun.Contains(thing)) continue;
                if (DistanceToSegment(thing.DrawPos, from, to) > 1.05f) continue;
                hitThisRun.Add(thing);
                Strike(thing,comp,beanComp);
                if (Map != null)
                {
                    SwordPalette.Sparks(thing.DrawPos, Map);
                    MapComponent_CloudCuts.Play(Map, thing.DrawPos-(to-from).normalized*.65f,
                        thing.DrawPos, .68f);
                }
            }
        }

        private void Strike(Thing thing, CompYunjianziCultivation comp, CompYangfuBeanSoldier beanComp)
        {
            ShadowAudio.strikeDepth++;
            try
            {
                if (owner is SuimingEcho echo) echo.Strike(thing,true);
                else if (comp!=null) comp.OnShadowProjectileHit(thing,shadowIndex,flightState == FlightState.SwordRain);
                else beanComp?.OnSwordShadowHit(thing);
            }
            finally { ShadowAudio.strikeDepth--; }
        }

        private bool ValidTarget(Thing thing) => CanEngage(owner,thing);

        private Vector3 ClampToMap(Vector3 point)
        {
            if (Map == null) return point;
            point.x = Mathf.Clamp(point.x, .5f, Map.Size.x - 1.5f);
            point.z = Mathf.Clamp(point.z, .5f, Map.Size.z - 1.5f);
            point.y = Altitudes.AltitudeFor(AltitudeLayer.Projectile);
            return point;
        }

        private static float DistanceToSegment(Vector3 point, Vector3 start, Vector3 end)
        {
            point.y = start.y = end.y = 0f;
            Vector3 segment = end - start;
            float lengthSquared = segment.sqrMagnitude;
            if (lengthSquared < .0001f) return Vector3.Distance(point, start);
            float t = Mathf.Clamp01(Vector3.Dot(point - start, segment) / lengthSquared);
            return Vector3.Distance(point, start + segment * t);
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            // The array renders docked swords. Their flight meshes stay hidden, avoiding
            // duplicate copies during launch and landing.
            bool rain = flightState == FlightState.SwordRain;
            if (!Away || owner == null || (!owner.Spawned && !rain)) return;
            float separate = rain ? RainScale : 1f;
            if (separate <= .01f) return;
            // CloudSwordSpirit's mesh already includes the narrow blade proportions.
            float length = def.graphicData.drawSize.y;
            Quaternion rotation = Quaternion.AngleAxis(facingAngle, Vector3.up);
            if(returnTick>=0)
            {
                Dock(out var tilt);
                float left=returnLength-(Find.TickManager.TicksGame-returnTick);
                rotation=Quaternion.Slerp(rotation,tilt,Mathf.SmoothStep(0,1,1-left/9f));
            }
            var loc=exactPosition;
            bool active=rain||flightState==FlightState.Charge||flightState==FlightState.Windup;
            float scale=(active?1.13f:.87f)*separate;
            float momentum=Mathf.Clamp01(velocity.magnitude/.74f);
            float strength=rain ? .18f + .57f*momentum : flightState==FlightState.Charge?.7f+.3f*momentum:
                flightState==FlightState.Windup?.18f:flightState==FlightState.Returning?.55f*momentum:.24f+.31f*momentum;
            wake?.Draw(shadowIndex,strength*separate);
            bool hasVisibleDock=shadowIndex<6 && owner.TryGetComp<CompYunjianziCultivation>()?.WearingCloudSwordArray==true;
            if(!hasVisibleDock)
            {
                if(returnTick>=0)scale*=Mathf.Clamp01((returnLength-(Find.TickManager.TicksGame-returnTick))/8f);
                else if(launching && flightState==FlightState.Windup)scale*=Mathf.Clamp01(1-(windupUntilTick-Find.TickManager.TicksGame)/8f);
            }
            var body=Matrix4x4.TRS(loc+Vector3.up*.004f,rotation,new Vector3(length*scale,1,length*scale));
            if(active && separate > .75f)
                BossVfx.SwordLight(loc,rotation,rain ? -1f : flightState==FlightState.Charge?-Mathf.Clamp((Find.TickManager.TicksGame-launchTick)/8f,.05f,1f):
                    Mathf.Clamp01(1f-(windupUntilTick-Find.TickManager.TicksGame)/8f));
            CloudSwordSpirit.Draw(body,shadowIndex,flightState==FlightState.Windup ? 0 : momentum);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref owner, "yjz_shadowOwner");
            Scribe_References.Look(ref target, "yjz_shadowTarget");
            Scribe_References.Look(ref previousTarget, "yjz_shadowPreviousTarget");
            Scribe_Values.Look(ref shadowIndex, "yjz_shadowIndex", 0);
            Scribe_Values.Look(ref exactPosition, "yjz_shadowPosition");
            Scribe_Values.Look(ref facingAngle, "yjz_shadowAngle", 0f);
            Scribe_Values.Look(ref flightState, "yjz_shadowFlightState", FlightState.Approach);
            Scribe_Values.Look(ref exitPoint, "yjz_shadowExitPoint");
            Scribe_Values.Look(ref windupUntilTick, "yjz_shadowWindupUntil", 0);
            Scribe_Values.Look(ref nextChargeTick, "yjz_shadowNextCharge", 0);
            Scribe_Values.Look(ref launchTick, "yjz_shadowLaunchTick", 0);
            Scribe_Values.Look(ref flightMechanismVersion, "yjz_shadowFlightMechanismVersion", 0);
            Scribe_Values.Look(ref startPoint,"yjz_arcStart");
            Scribe_Values.Look(ref throughPoint,"yjz_arcAim");
            Scribe_Values.Look(ref travel,"yjz_arcTravel");
            Scribe_Values.Look(ref returnTick,"yjz_returnTick",-1);
            Scribe_Values.Look(ref returnStart,"yjz_returnStart");
            Scribe_Values.Look(ref returnTangent,"yjz_returnTangent");
            Scribe_Values.Look(ref returnLength,"yjz_returnLength");
            Scribe_Values.Look(ref velocity,"yjz_sortieVelocity");
            Scribe_Values.Look(ref launching,"yjz_sortieLaunch");
            Scribe_Values.Look(ref aimOrigin,"yjz_sortieOrigin");
            Scribe_Values.Look(ref aimAngle,"yjz_sortieHeading");
            Scribe_Values.Look(ref rainReleaseTick,"yjz_rainReleaseTick");
            Scribe_Values.Look(ref passNumber,"yjz_sortiePass");
            Scribe_Collections.Look(ref hitThisRun, "yjz_shadowHitThisRun", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (hitThisRun == null) hitThisRun = new List<Thing>();
                if (flightMechanismVersion == 2)
                {
                    if (returnTick>=0) flightState=FlightState.Returning;
                    if (previousTarget!=null || returnTick>=0) passNumber=1;
                    launching=flightState==FlightState.Windup;
                    flightMechanismVersion=3;
                }
                if (flightMechanismVersion < 2 || flightState==FlightState.Approach)
                {
                    // Pre-curve saves do not contain enough points to rebuild a pass.
                    flightState = FlightState.Idle;
                    hitThisRun.Clear();
                    flightMechanismVersion = 3;
                }
            }
        }
    }

}
