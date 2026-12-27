using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    internal static class SuimingFX
    {
        private const string Folder = "Yunjianzi/Suiming/";
        private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        private static Mesh openGourd;
        private static Material bottleArt;
        // The source illustration is stoppered. Clip at the gold neck band while pouring.
        internal static void DrawPouringGourd(Vector3 mouth,float yaw)
        {
            if(openGourd==null)
            {
                openGourd=MeshMakerPlanes.NewPlaneMesh(1f);
                var verts=openGourd.vertices;var uv=openGourd.uv;
                for(int i=0;i<verts.Length;i++)
                    if(verts[i].z>0f){verts[i].z=.24f;uv[i].y=.74f;}
                openGourd.vertices=verts;openGourd.uv=uv;openGourd.RecalculateBounds();
                bottleArt=MaterialPool.MatFrom(Folder+"Gourd",ShaderDatabase.Transparent);
            }
            Quaternion rot=Quaternion.AngleAxis(yaw,Vector3.up);
            var pos=mouth-rot*new Vector3(-.052f,0,.24f)*1.2f;
            pos.y=AltitudeLayer.MoteOverhead.AltitudeFor()+.018f;
            Graphics.DrawMesh(openGourd,Matrix4x4.TRS(pos,rot,new Vector3(1.2f,1,1.2f)),bottleArt,0);
        }
        internal static Texture2D Icon(string name) => ContentFinder<Texture2D>.Get(Folder + name);
        internal static void Draw(string sprite, Vector3 point, float size, float angle)
        {
            if (!materials.TryGetValue(sprite, out var material))
            {
                Color tint=sprite=="Gourd" ? Color.white : sprite=="Return" || sprite=="Ward"
                    ? new Color(1f,.88f,.62f) : new Color(1f,.63f,.29f);
                materials[sprite]=material=MaterialPool.MatFrom(Folder+sprite,sprite=="Gourd"?ShaderDatabase.Transparent:ShaderDatabase.TransparentPostLight,tint);
            }
            point.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(point, Quaternion.AngleAxis(angle, Vector3.up),
                new Vector3(size, 1, size)), material, 0);
        }
        internal static void Pulse(Map map, string sprite, Vector3 point, float size)
            => PulseFacing(map,sprite,point,size,0f);
        private static void PulseFacing(Map map,string sprite,Vector3 point,float size,float yaw)
        {
            if(map==null || !map.GetComponent<ElementFlecks>().Admit(ParticleGroup.FireImpact,point,6,7,8))return;
            var motion=map.GetComponent<ElementMotion>();
            if(sprite=="Wave" || sprite=="Splash" && size>=2.5f)
                motion.Play(SpellShape.Crown,point,size*1.22f,size,42);
            else if(sprite=="Splash" || sprite=="Heat")
                motion.Play(SpellShape.Torch,point,size*1.22f,size*1.55f,34);
            else if(sprite=="Slash")
                motion.Play(SpellShape.Scythe,point,size*1.45f,size*1.45f,32,yaw);
            else Trail(map, sprite, point, point, size, 22);
            int count = Mathf.Clamp(Mathf.RoundToInt(size * 1.3f), 2, 5);
            float start = (Find.TickManager.TicksGame * 17 + point.x * 7) % 360f;
            for (int i = 0; i < count; i++)
                ThrowEmber(map, point, start + i * 360f / count, .65f + .18f * size, .26f + i % 3 * .085f);
        }
        internal static void SwordCut(Map map,Vector3 target,Vector3 from)
            => PulseFacing(map,"Slash",target,1.65f,Mathf.Atan2(target.x-from.x,target.z-from.z)*Mathf.Rad2Deg);
        internal static void Ember(Map map, Vector3 at, float angle, float speed, float scale)
        {
            if (map == null || map != Find.CurrentMap || !at.ToIntVec3().InBounds(map) ||
                !Find.CameraDriver.CurrentViewRect.ExpandedBy(2).Contains(at.ToIntVec3())) return;
            if(!map.GetComponent<ElementFlecks>().Admit(ParticleGroup.Ember,at,2,12,6))return;
            ThrowEmber(map, at, angle, speed, scale);
        }
        internal static void ThrowEmber(Map map, Vector3 at, float angle, float speed, float scale)
        {
            var fleck = FleckMaker.GetDataStatic(at, map, SuimingDefs.YJZ_Fleck_SuimingCinder, scale);
            fleck.velocityAngle = angle; fleck.velocitySpeed = speed;
            fleck.rotation = angle; fleck.rotationRate = 24f * Mathf.Sin(angle * Mathf.Deg2Rad);
            fleck.airTimeLeft = .7f;
            fleck.instanceColor = Color.Lerp(new Color(1f,.79f,.51f), Color.white, Mathf.Abs(Mathf.Sin(angle*Mathf.Deg2Rad)));
            map.flecks.CreateFleck(fleck);
        }
        internal static void Trail(Map map, string sprite, Vector3 start, Vector3 end, float size, int duration)
            => map?.GetComponent<SuimingEffects>()?.Add(sprite, start, end, size, duration);
    }

    public sealed partial class SuimingEffects : MapComponent
    {
        private struct Trace
        {
            public string sprite;
            public Vector3 from, to;
            public float size;
            public int start, end;
        }
        private readonly List<Trace> traces = new List<Trace>();
        private readonly HashSet<CompFireGourd> pouring = new HashSet<CompFireGourd>();
        private readonly HashSet<SuimingEcho> echoes = new HashSet<SuimingEcho>();
        internal void Register(SuimingEcho echo) => echoes.Add(echo);
        internal void Unregister(SuimingEcho echo) => echoes.Remove(echo);
        internal void Register(CompFireGourd gourd) => pouring.Add(gourd);
        internal void Unregister(CompFireGourd gourd) => pouring.Remove(gourd);
        public SuimingEffects(Map map) : base(map) { }
        internal void Add(string sprite, Vector3 from, Vector3 to, float size, int duration)
        {
            int now = Find.TickManager.TicksGame;
            if (traces.Count >= 160) traces.RemoveAt(0);
            traces.Add(new Trace { sprite = sprite, from = from, to = to, size = size, start = now, end = now + duration });
        }
        public override void MapComponentTick()
        {
            if (traces.Count > 0) traces.RemoveAll(t => t.end <= Find.TickManager.TicksGame);
            TickFinishes(HolyLight.Now);
        }
        public override void MapComponentUpdate()
        {
            if (departures.Count>0) DrawDepartures();
            if (map != Find.CurrentMap) return;
            int now = Find.TickManager.TicksGame;
            var view=Find.CameraDriver.CurrentViewRect.ExpandedBy(2);
            foreach (var caster in map.GetComponent<HolyMap>().casters)
                if (caster.InFireCombat && view.Contains(caster.Pawn.Position) && !caster.Pawn.Position.Fogged(map))
                    caster.DrawSuiming();
            foreach (var echo in echoes) echo.DrawProjection();
            foreach (var gourd in pouring) gourd.DrawPour();
            DrawFinishes(now,view);
            foreach (var t in traces)
            {
                float a = Mathf.Clamp01((now - t.start) / (float)(t.end - t.start));
                float envelope = Mathf.Min(1f, (1f-a)*5f) * (.7f + .3f*Mathf.Sin(a*Mathf.PI));
                SuimingFX.Draw(t.sprite, Vector3.Lerp(t.from,t.to,a), t.size*envelope, 0);
            }
        }
    }

    public sealed class CompProperties_FireGourd : CompProperties
    {
        public CompProperties_FireGourd() { compClass = typeof(CompFireGourd); }
    }
    public sealed class CompFireGourd : ThingComp
    {
        private const int PourTicks=60,FlightTicks=30,ContactTick=12;
        private int FirstBurnTick => pourEnd-PourTicks+ContactTick+GourdPools.Interval/2;
        private struct AimScore { internal int count,fresh,spread; }
        private readonly Dictionary<(IntVec3 cell,bool mirror),AimScore> aimCells=new Dictionary<(IntVec3,bool),AimScore>();
        private Pawn victim;
        private int pourEnd, ready;
        private Map pourMap;
        private IntVec3 pourCell = IntVec3.Invalid;
        private IntVec3 firstSite=IntVec3.Invalid,secondSite=IntVec3.Invalid;
        private Vector3 flightFrom;
        private int poursLeft;
        internal int Ready => ready;
        private Vector3 PourPosition => victim?.DrawPos ?? pourCell.ToVector3Shifted();
        private bool mirrored,fromMirrored,firstMirrored,secondMirrored,angled;
        private int pattern,firstPattern,secondPattern;
        private int NextPattern=>1+pattern%4;
        private static Vector3 MouthOffset(bool mirror)=>new Vector3(mirror?-1.2f:1.2f,0,1.2f);
        private Vector3 lastSpill;
        private int spillTick=-1;
        private Pawn Wearer => (parent as Apparel)?.Wearer;
        internal void TickWorn()
        {
            var wearer = Wearer;
            if (wearer == null || !wearer.Spawned || wearer.Dead) return;
            int now = Find.TickManager.TicksGame;
            if (pourEnd > 0)
            {
                if(wearer.Map!=pourMap || !pourCell.InBounds(pourMap)){ResetPour();return;}
                if(victim!=null)
                {
                    if(SuimingFire.Enemy(victim,wearer))pourCell=victim.Position;
                    else victim=null; // Finish over the last known cell instead of losing the remaining pours.
                }
                pourMap.GetComponent<SuimingEffects>().Register(this);
                Vector3 contact=PourPosition;
                int elapsed=PourTicks-(pourEnd-now);
                if (now < pourEnd)
                {
                    // Leave the liquid where it landed, even if the victim subsequently moves.
                    if(elapsed>=ContactTick && (spillTick<0 || now-spillTick>=9 && (contact-lastSpill).sqrMagnitude>.81f))
                    {
                        pourMap.GetComponent<GourdPools>().Deposit(contact,wearer,FirstBurnTick,mirrored,pattern,angled);
                        lastSpill=contact;spillTick=now;
                    }
                    return;
                }
                Map map = wearer.Map; var at = victim?.Position ?? pourCell;
                victim=null;
                map.GetComponent<GourdPools>().FinishPour(wearer,FirstBurnTick,at);
                if(poursLeft>0 && Wearer==wearer && wearer.Spawned && wearer.Map==map && !wearer.Downed)
                {
                    if(!firstSite.IsValid){firstSite=at;firstMirrored=mirrored;firstPattern=pattern;}
                    else{secondSite=at;secondMirrored=mirrored;secondPattern=pattern;}
                    var next=ChooseAim(wearer,true,out bool nextMirror);
                    if(next.IsValid)
                    {
                        flightFrom=contact;fromMirrored=mirrored;mirrored=nextMirror;pattern=NextPattern;angled=poursLeft==1;pourCell=next.Cell;spillTick=-1;
                        poursLeft--;pourEnd=now+FlightTicks+PourTicks;
                        return;
                    }
                }
                ResetPour();
            }
            if (now < ready || !wearer.IsHashIntervalTick(30)) return;
            var c = wearer.TryGetComp<CompYunjianziCultivation>();
            if (c?.InFireCombat != true) return;
            var aim=BestAutoAim(wearer);
            if(aim.IsValid)BeginPour(aim);
        }

        private bool NearPrevious(IntVec3 c,float radius)=>
            (firstSite.IsValid && c.InHorDistOf(firstSite,radius)) || (secondSite.IsValid && c.InHorDistOf(secondSite,radius));
        internal LocalTargetInfo BestAutoAim(Pawn caster)=>ChooseAim(caster,false,out _);
        private LocalTargetInfo ChooseAim(Pawn caster,bool followup,out bool chosenMirror)
        {
            var map=caster.Map;aimCells.Clear();Pawn nearest=null;int nearestDistance=int.MaxValue;
            chosenMirror=!mirrored;
            int nextPattern=NextPattern;
            bool nextAngled=followup && poursLeft==1;
            int offsets=GenRadial.NumCellsInRadius(6f);
            foreach(var enemy in map.mapPawns.AllPawnsSpawned)
            {
                if(!SuimingFire.Enemy(enemy,caster))continue;
                var pos=enemy.Position;int distance=caster.Position.DistanceToSquared(pos);
                bool fresh=!followup || !(GourdPools.MatureCoverage(firstSite,pos,firstMirrored,firstPattern) || GourdPools.MatureCoverage(secondSite,pos,secondMirrored,secondPattern));
                if(distance<nearestDistance || distance==nearestDistance && enemy.thingIDNumber<nearest.thingIDNumber)
                {nearest=enemy;nearestDistance=distance;}
                for(int j=0;j<offsets;j++)
                {
                    var cell=pos+GenRadial.RadialPattern[j];
                    if(followup && NearPrevious(cell,2.99f))continue;
                    bool left=GourdPools.MatureCoverage(cell,pos,false,nextPattern,nextAngled),right=GourdPools.MatureCoverage(cell,pos,true,nextPattern,nextAngled);
                    if(!left && !right)continue;
                    if(!cell.InBounds(map) || cell.Fogged(map) || !cell.Walkable(map) || cell.GetTerrain(map).extinguishesFire ||
                        !GenSight.LineOfSight(cell,pos,map,true))continue;
                    if(left)Score(cell,false,pos,fresh);
                    if(right)Score(cell,true,pos,fresh);
                }
            }
            IntVec3 best=IntVec3.Invalid;AimScore high=default;int bestDistance=int.MaxValue;
            foreach(var pair in aimCells)
            {
                var score=pair.Value;var cell=pair.Key.cell;bool mirror=pair.Key.mirror;int distance=(followup?pourCell:caster.Position).DistanceToSquared(cell);
                if(score.fresh<high.fresh)continue;
                if(score.fresh==high.fresh)
                {
                    if(score.count<high.count)continue;
                    if(score.count==high.count)
                    {
                        if(followup && mirror!=chosenMirror){if(mirror==mirrored)continue;}
                        else if(score.spread>high.spread || score.spread==high.spread &&
                            (distance>bestDistance || distance==bestDistance && (cell.z>best.z || cell.z==best.z && cell.x>=best.x)))continue;
                    }
                }
                best=cell;high=score;bestDistance=distance;chosenMirror=mirror;
            }
            aimCells.Clear();
            if(high.count>=2 || followup && best.IsValid)return new LocalTargetInfo(best);
            if(followup)
            {
                chosenMirror=!mirrored;
                // A manually targeted patch of empty ground still gets a spread of three pools.
                // Indoors, keep all fallback sites on visible, dry ground reachable by a direct flight.
                var preferred=firstSite+(secondSite.IsValid?new IntVec3(-2,0,4):new IntVec3(4,0,0));
                foreach(var cell in GenRadial.RadialCellsAround(preferred,7,true))
                    if(cell.InBounds(map) && !NearPrevious(cell,2.99f) && !cell.Fogged(map) && cell.Walkable(map) &&
                        !cell.GetTerrain(map).extinguishesFire && GenSight.LineOfSight(pourCell,cell,map,true))
                        return new LocalTargetInfo(cell);
                return LocalTargetInfo.Invalid;
            }
            return nearest!=null?new LocalTargetInfo(nearest):LocalTargetInfo.Invalid;
        }
        private void Score(IntVec3 cell,bool mirror,IntVec3 pos,bool fresh)
        {
            var key=(cell,mirror);
            aimCells.TryGetValue(key,out var score);score.count++;if(fresh)score.fresh++;
            score.spread+=pos.DistanceToSquared(cell);aimCells[key]=score;
        }
        private bool FirstDirection(Pawn caster,IntVec3 cell)
        {
            int balance=0;
            foreach(var e in caster.Map.mapPawns.AllPawnsSpawned)
            {
                if(!SuimingFire.Enemy(e,caster))continue;
                bool left=GourdPools.MatureCoverage(cell,e.Position,false,pattern),right=GourdPools.MatureCoverage(cell,e.Position,true,pattern);
                if(left==right || !GenSight.LineOfSight(cell,e.Position,caster.Map,true))continue;
                balance+=right?1:-1;
            }
            return balance!=0?balance>0:caster.Position.x==cell.x?!mirrored:caster.Position.x<cell.x;
        }
        internal void BeginPour(LocalTargetInfo aim)
        {
            var wearer = Wearer;
            if (wearer?.Spawned != true || wearer.Downed || !wearer.Awake() ||
                wearer.stances.stunner.Stunned || !aim.IsValid || !aim.Cell.InBounds(wearer.Map) ||
                aim.Cell.Fogged(wearer.Map) || aim.HasThing && !SuimingFire.Enemy(aim.Pawn, wearer) ||
                pourEnd > 0 || HolyLight.Now < ready) return;
            victim = aim.Pawn;
            pourCell = aim.Cell;
            pattern=NextPattern;angled=false;
            mirrored=FirstDirection(wearer,pourCell);
            int now = HolyLight.Now;
            pourMap = wearer.Map; pourEnd = now + PourTicks; ready = now + 720;
            firstSite=secondSite=IntVec3.Invalid;poursLeft=2;spillTick=-1; RefreshWorn();
        }
        private void ResetPour() { pourMap?.GetComponent<SuimingEffects>()?.Unregister(this); victim = null; pourEnd = 0; pourMap = null;spillTick=-1;poursLeft=0;firstSite=secondSite=IntVec3.Invalid; RefreshWorn(); }
        public override void Notify_Unequipped(Pawn pawn) { base.Notify_Unequipped(pawn); ResetPour(); }
        internal bool Pouring => pourEnd > 0;
        private void RefreshWorn() => Wearer?.Drawer?.renderer?.SetAllGraphicsDirty();
        internal void DrawPour()
        {
            if (Wearer?.Spawned == true && pourEnd > 0 && Wearer.Map == pourMap && (victim?.Spawned == true || pourCell.IsValid))
            {
                int elapsed=HolyLight.Now-(pourEnd-PourTicks);
                if(elapsed<0)
                {
                    float u=Mathf.Clamp01(1f+elapsed/(float)FlightTicks);
                    float arc=Mathf.Sin(u*Mathf.PI);
                    var mouth=Vector3.Lerp(flightFrom+MouthOffset(fromMirrored),PourPosition+MouthOffset(mirrored),Mathf.SmoothStep(0f,1f,u))+new Vector3(0,0,.65f*arc);
                    float turn=Mathf.LerpAngle(fromMirrored?135f:-135f,mirrored?95f:-95f,u);
                    SuimingFX.DrawPouringGourd(mouth,turn+(fromMirrored==mirrored?(mirrored?-72f:72f):0f)*arc);
                    return;
                }
                float t=Mathf.Clamp01(elapsed/(float)PourTicks);
                var center=PourPosition+new Vector3(mirrored?-.24f:.24f,0,.35f);
                center.y=AltitudeLayer.MoteOverhead.AltitudeFor()+.012f;
                ElementMotionArt.Draw(SpellShape.Furnace,Mathf.Min((int)(t*32),31),
                    Matrix4x4.TRS(center,Quaternion.identity,new Vector3(3f,1,2.5f)),mirrored);
                float yaw=Mathf.Lerp(-95f,-135f,Mathf.SmoothStep(0,1,Mathf.Clamp01(t/.15f)));
                SuimingFX.DrawPouringGourd(PourPosition+MouthOffset(mirrored),mirrored?-yaw:yaw);
            }
        }
        public override void PostExposeData()
        {
            Scribe_References.Look(ref victim, "suimingGourdVictim"); Scribe_References.Look(ref pourMap, "suimingGourdMap");
            Scribe_Values.Look(ref pourCell, "suimingPourCell", IntVec3.Invalid);
            Scribe_Values.Look(ref pourEnd, "suimingPourEnd"); Scribe_Values.Look(ref ready, "suimingGourdReady");
            Scribe_Values.Look(ref spillTick,"suimingLastDepositTick",-1);Scribe_Values.Look(ref lastSpill,"suimingLastDepositPos");
            Scribe_Values.Look(ref poursLeft,"suimingPoursLeft");Scribe_Values.Look(ref flightFrom,"suimingFlightFrom");
            Scribe_Values.Look(ref firstSite,"suimingFirstSite",IntVec3.Invalid);Scribe_Values.Look(ref secondSite,"suimingSecondSite",IntVec3.Invalid);
            Scribe_Values.Look(ref mirrored,"suimingPourMirrored");Scribe_Values.Look(ref fromMirrored,"suimingFlightMirrored");
            Scribe_Values.Look(ref firstMirrored,"suimingFirstMirrored");Scribe_Values.Look(ref secondMirrored,"suimingSecondMirrored");
            Scribe_Values.Look(ref pattern,"suimingFlowPattern");Scribe_Values.Look(ref firstPattern,"suimingFirstPattern");
            Scribe_Values.Look(ref angled,"suimingFlowAngled");
            Scribe_Values.Look(ref secondPattern,"suimingSecondPattern");
        }
    }

    // The echo is an independent, targetable, temporary pawn. Its sword is a
    // projection: the unique owned Zhuxie is never copied into an inventory.
    public sealed partial class SuimingEcho : Pawn
    {
        internal Pawn Source;
        // The folded feathers are part of the idle portrait. Flight uses a
        // clean portrait plus the animated wings, even after a draft toggle.
        private readonly Material[] appearances = new Material[8];
        internal bool HasFlyingWings => Source != null && (Source.Drafted || Source.Flying);
        private int ProjectionIndex => Rotation.AsInt + (HasFlyingWings ? 4 : 0);
        private int expires, nextStrike, nextShadow;
        private bool exploded;
        private CompYunjianziCultivation Master => Source?.TryGetComp<CompYunjianziCultivation>();
        internal int ShadowCount => Master?.HasSkill(YunjianziSkills.SwordShadowsIII) == true ? 8 :
            Master?.HasSkill(YunjianziSkills.SwordShadowsII) == true ? 4 :
            Master?.HasSkill(YunjianziSkills.SwordShadowsI) == true ? 2 : 0;

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            map.GetComponent<SuimingEffects>().Register(this);
            if (!respawningAfterLoad) expires = Find.TickManager.TicksGame + 1800;
        }
        protected override void Tick()
        {
            base.Tick();
            if (!Spawned || Dead) return;
            int now = Find.TickManager.TicksGame;
            if (Source?.Spawned != true || Source.Dead || Source.Map != Map)
            { Destroy(); return; }
            if (now >= expires)
            {
                Map.GetComponent<SuimingEffects>().Finish(DrawPos,FireFinish.Recall);
                Destroy();
                return;
            }
            if (appearances[ProjectionIndex] == null) CaptureProjection();
            if (!Downed) TickFireBlade(now);
            if ((now + thingIDNumber) % 5 == 0)
            {
                float phase = (now + thingIDNumber) * .31f;
                float side = Mathf.Sin(phase) < 0 ? -1f : 1f;
                var edge = DrawPos + new Vector3(side * (.27f + .16f * Mathf.Abs(Mathf.Cos(phase))), 0,
                    -.39f + .28f * Mathf.Sin(phase * .73f));
                SuimingFX.Ember(Map, edge, side * (9f + 17f * Mathf.Cos(phase)), .7f + .3f * Mathf.Sin(phase), .28f + .14f * Mathf.Abs(Mathf.Sin(phase)));
            }
            if (Downed || !this.IsHashIntervalTick(15)) return;
            var enemy = Map.mapPawns.AllPawnsSpawned.Where(p => SuimingFire.Enemy(p,Source))
                .OrderBy(p => p.Position.DistanceToSquared(Position)).FirstOrDefault();
            if (enemy == null) return;
            if (enemy.Position.DistanceToSquared(Position) > 2)
            {
                if (!pather.Moving || pather.Destination.Thing != enemy)
                    pather.StartPath(enemy, PathEndMode.Touch);
            }
            else if (now >= nextStrike)
            {
                Strike(enemy, false);
                nextStrike = now + Mathf.RoundToInt(Master.SwordCooldown * 60);
            }
            if (!enemy.Spawned || now < nextShadow) return;
            nextShadow = now + 90;
            ThingYunjianziSwordShadow.Deploy(this,ShadowCount);
        }
        internal void Strike(Thing t, bool shadow)
        {
            var c = Master;
            if (c == null || !t.Spawned) return;
            var point = t.DrawPos;
            if (!shadow) BeginFireStroke(point);
            var cut = new DamageInfo(DamageDefOf.Cut, c.SwordDamage * (shadow ? .7f : 1f),
                c.SwordArmorPenetration, -1, this, null, YJZDefOf.YJZ_Weapon_Zhuxie);
            cut.SetIgnoreArmor(c.HasSkill(YunjianziSkills.ArmorIgnore));
            c.DealSwordCut(t, cut);
            SuimingFire.Hit(t, Source, shadow ? 12f : 24f);
            if (shadow) SuimingFX.SwordCut(Map,point,DrawPos);
            else ScatterFire(Map, point);
        }
        // Use the caster's current hair, wings and clothing in each facing.
        private void CaptureProjection()
        {
            const int size = 192;
            var previous = RenderTexture.active;
            var capture = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32);
            try
            {
                SuimingEchoAppearance.PrepareHead(Rotation);
                SuimingEchoAppearance.Capturing = this;
                try
                {
                    Find.PawnCacheRenderer.RenderPawn(Source, capture, Vector3.zero, 1f, 0f, Rotation,
                        renderHead: true, renderHeadgear: true, renderClothes: true, portrait: false);
                }
                finally { SuimingEchoAppearance.Capturing = null; }
                RenderTexture.active = capture;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                texture.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                var pixels = texture.GetPixels();
                SuimingEchoAppearance.Tint(pixels);
                BestiaryInk.Ember(pixels, size);
                texture.SetPixels(pixels);
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.Apply(false, true);
                var material = new Material(ShaderDatabase.Transparent);
                material.mainTexture = texture;
                appearances[ProjectionIndex] = material;
            }
            finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(capture); }
        }

        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            var effects=Map?.GetComponent<SuimingEffects>();
            effects?.Unregister(this);
            for (int i = 0; i < appearances.Length; i++)
            {
                var material = appearances[i];
                if (material == null) continue;
                // A draw for this facing may still be queued for the current frame.
                if(effects!=null && i==ProjectionIndex)
                {
                    bool fade=exploded || (expires>0 && HolyLight.Now>=expires && Source?.Map==Map);
                    effects.RetireProjection(material,DrawPos,Rotation,WingBeat,fade);
                }
                else SuimingEffects.DisposeProjection(material);
                appearances[i] = null;
            }
            base.DeSpawn(mode);
        }

        // Share the original eight cel drawings, not a frozen sample of Source.
        static readonly Material[,] wingFrames=new Material[3,8];
        private int WingBeat => HasFlyingWings
            ? (HolyLight.Now+thingIDNumber*7)%36 : -1;
        private static MaterialPropertyBlock projectionTint;
        internal static void DrawImage(Material image,Vector3 p,Rot4 facing,int t,float opacity)
        {
            p.y=AltitudeLayer.Pawn.AltitudeFor();
            var tint=projectionTint ??= new MaterialPropertyBlock();
            tint.SetColor(ShaderPropertyIDs.Color,new Color(1,1,1,opacity));
            Graphics.DrawMesh(MeshPool.plane10,Matrix4x4.TRS(p,Quaternion.identity,new Vector3(2,1,2)),image,0,null,0,tint);
            if(t<0)return;
            int frame=t<3?0:t<9?1:t<12?2:t<15?3:t<21?4:t<25?5:t<30?6:7;
            int view=facing.IsHorizontal?1:facing==Rot4.North?0:2;
            var wing=wingFrames[view,frame];
            if(wing==null)
            {
                string direction=view==1?"East":view==0?"North":"South";
                var tex=ContentFinder<Texture2D>.Get("Yunjianzi/Pawn/Wings/Flight/Milira_Fly"+direction+"_"+(frame+1));
                wing=MaterialPool.MatFrom(BestiaryInk.Surface(tex,BestiaryInk.Part.Feather),
                    ShaderDatabase.TransparentPostLight,new Color(1f,.51f,.16f,.78f));
                wingFrames[view,frame]=wing;
            }
            p.y+=view==0?.025f:-.025f;
            p.z+=.15f;
            if(view==1)p.x+=facing==Rot4.East?.07f:-.07f;
            var mesh=facing==Rot4.West?MeshPool.plane10Flip:MeshPool.plane10;
            tint.SetColor(ShaderPropertyIDs.Color,new Color(1f,.51f,.16f,.78f*opacity));
            Graphics.DrawMesh(mesh,Matrix4x4.TRS(p,Quaternion.identity,new Vector3(4.65f,1,4.65f)),wing,0,null,0,tint);
        }

        internal void DrawProjection()
        {
            if (!Spawned || Source == null) return;
            int index = ProjectionIndex;
            // A paused draft toggle can precede the next capture by a tick.
            if (appearances[index] == null) index ^= 4;
            var material = appearances[index];
            if (material == null) return;
            var drawLoc = DrawPos;
            drawLoc.y = AltitudeLayer.Pawn.AltitudeFor();
            DrawImage(material,drawLoc,Rotation,index < 4 ? -1 : Mathf.Max(0,WingBeat),1f);
            if(hasFireHalo)DrawFireHalo(drawLoc);
            if (!Downed) DrawFireBlade(drawLoc);
            int left=expires-HolyLight.Now;
            if(left>0 && left<=12)FirePlume.Gather(drawLoc,1f-left/12f);
        }
        public override void Kill(DamageInfo? dinfo, Hediff exactCulprit = null)
        {
            if (exploded || Dead) return;
            var map = Map; var cell = Position;
            exploded = true;
            if (map != null && Source != null)
            {
                map.GetComponent<SuimingEffects>().Finish(DrawPos,FireFinish.Shatter);
                SuimingFire.Area(map, cell, Source, 3.9f, 80f);
                SuimingFire.Kindle(map, cell, Source);
            }
            Destroy(DestroyMode.Vanish);
        }
        public override void ExposeData()
        {
            base.ExposeData(); Scribe_References.Look(ref Source,"suimingMaster");
            Scribe_Values.Look(ref expires,"suimingExpires"); Scribe_Values.Look(ref nextStrike,"suimingStrike");
            Scribe_Values.Look(ref nextShadow,"suimingShadow"); Scribe_Values.Look(ref exploded,"suimingExploded");
        }
    }
}
