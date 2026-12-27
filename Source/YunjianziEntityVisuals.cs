using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Import three original atlas cells at runtime. No repainted or flattened sprite derivatives.
    public class Graphic_YunjianziEntity : Graphic
    {
        readonly Material[] materials=new Material[4];
        public override Material MatNorth=>materials[0];
        public override Material MatEast=>materials[1];
        public override Material MatSouth=>materials[2];
        public override Material MatWest=>materials[3];
        public override Material MatSingle=>MatSouth;
        public override bool ShouldDrawRotated=>false;
        public override Material MatAt(Rot4 rot,Thing thing=null)=>materials[rot.AsInt];
        public override void Init(GraphicRequest req)
        {
            data=req.graphicData;path=req.path;color=req.color;colorTwo=req.colorTwo;drawSize=req.drawSize;
            var source=ContentFinder<Texture2D>.Get(path);
            RenderTexture previous=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(source.width,source.height,0,RenderTextureFormat.ARGB32);
            var read=new Texture2D(source.width,source.height,TextureFormat.RGBA32,false);
            try
            {
                Graphics.Blit(source,rt);RenderTexture.active=rt;
                read.ReadPixels(new Rect(0,0,source.width,source.height),0,0);read.Apply();
                int width=source.width/3;
                for(int direction=0;direction<4;direction++)
                {
                    int frame=direction==0?2:direction==2?0:1;
                    Color[] pixels=read.GetPixels(frame*width,0,width,source.height);
                    bool mirror=direction==1;
                    if(path.EndsWith("Sniper",StringComparison.Ordinal))mirror=direction==3;
                    if(mirror)for(int y=0;y<source.height;y++)for(int x=0;x<width/2;x++)
                    {int a=y*width+x,b=y*width+width-1-x;var t=pixels[a];pixels[a]=pixels[b];pixels[b]=t;}
                    // Compress only the brightest stone planes. Leave black
                    // contours, saturated eyes/cores and coverage untouched.
                    for(int i=0;i<pixels.Length;i++)
                    {
                        var c=pixels[i];
                        if(c.a<=0)continue;
                        float low=Mathf.Min(c.r,Mathf.Min(c.g,c.b));
                        float shade=.085f*Mathf.Clamp01((low-.39f)/.46f);
                        c.r*=1-shade;c.g*=1-shade;c.b*=1-shade;
                        pixels[i]=c;
                    }
                    BestiaryInk.Entity(path, pixels, width, source.height, direction);
                    // Build each facing's mip chain separately to prevent
                    // shimmer and neighbouring poses bleeding into the edge.
                    var tex=new Texture2D(width,source.height,TextureFormat.RGBA32,true);
                    tex.name=path+"_"+direction;tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Trilinear;
                    tex.SetPixels(pixels);tex.Apply(true,true);
                    materials[direction]=MaterialPool.MatFrom(tex,req.shader,color);
                }
            }
            finally {RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.Destroy(read);}
        }
        public override void TryInsertIntoAtlas(TextureAtlasGroup groupKey)
        {foreach(var mat in materials)GlobalTextureAtlasManager.TryInsertStatic(groupKey,(Texture2D)mat.mainTexture,null);}
        public override Graphic GetColoredVersion(Shader shader,Color first,Color second)
            =>GraphicDatabase.Get<Graphic_YunjianziEntity>(path,shader,drawSize,first,second,data);
    }

    public class PawnRenderNodeWorker_YunjianziEntity : PawnRenderNodeWorker_AnimalBody
    {
        // AppendDrawRequests may run in parallel. Only select an already
        // initialized surface there; Unity mesh writes belong to PreDraw.
        public override void AppendDrawRequests(PawnRenderNode node,PawnDrawParms parms,List<PawnGraphicDrawRequest> requests)
        {
            var c=parms.pawn.TryGetComp<CompYunjianziEntity>();
            if(c?.pose==null || !c.Active || parms.flags.FlagSet(PawnRenderFlags.Portrait))
            {
                // The entity atlas already contains a mirrored west material.
                // Animal meshes flip west a second time, so use the unflipped
                // east quad without changing the material's facing.
                if(parms.facing==Rot4.West && node.PrimaryGraphic is Graphic_YunjianziEntity)
                {
                    var west=GetFinalizedMaterial(node,parms);
                    var meshParms=parms;meshParms.facing=Rot4.East;
                    var quad=node.GetMesh(meshParms);
                    if(west!=null&&quad!=null)requests.Add(new PawnGraphicDrawRequest(node,quad,west));
                }
                else base.AppendDrawRequests(node,parms,requests);
                return;
            }
            var mat=GetFinalizedMaterial(node,parms);
            if(mat!=null)requests.Add(new PawnGraphicDrawRequest(node,c.pose.Surface,mat));
        }
        public override void PreDraw(PawnRenderNode node,Material mat,PawnDrawParms parms)
        {
            base.PreDraw(node,mat,parms);
            if(parms.flags.FlagSet(PawnRenderFlags.Portrait))return;
            var c=parms.pawn.TryGetComp<CompYunjianziEntity>();
            if(c==null||!c.Active||!(node.PrimaryGraphic is Graphic_YunjianziEntity))return;
            if(c.pose==null)
            {
                c.pose=new EntityPose(c.Role);
                node.requestRecache=true;
            }
            c.pose.Update(c,parms.facing,node.PrimaryGraphic.drawSize);
        }
        public override MaterialPropertyBlock GetMaterialPropertyBlock(PawnRenderNode node,Material material,PawnDrawParms parms)
        {
            // Preserve invisibility and faction tint. Retain a readable stone
            // silhouette underneath the vanilla red damage flash.
            var c=parms.tint;
            if(c.r>c.g&&c.r>c.b&&!parms.Statue)
            {
                c.g+=.42f*(c.r-c.g);
                c.b+=.42f*(c.r-c.b);
                parms.tint=c;
            }
            return base.GetMaterialPropertyBlock(node,material,parms);
        }
    }

    public static class EntityVisuals
    {
        public static readonly Material Red=SolidColorMaterials.SimpleSolidColorMaterial(new Color(.65f,.16f,.22f,.8f));
        public static readonly Material Stone=SolidColorMaterials.SimpleSolidColorMaterial(new Color(.32f,.29f,.30f));
        static Mesh shard;
        static Mesh Shard
        {
            get
            {
                if(shard!=null)return shard;
                shard=new Mesh{name="YJZ_FleshStoneShard"};
                shard.vertices=new[]{new Vector3(0,0,.65f),new Vector3(.23f,0,.12f),new Vector3(.13f,0,-.45f),new Vector3(-.12f,0,-.35f),new Vector3(-.19f,0,.08f)};
                shard.triangles=new[]{0,1,4,1,2,4,2,3,4};shard.RecalculateNormals();shard.RecalculateBounds();return shard;
            }
        }
        public static void Pulse(Map map,Vector3 pos,float size)
        {
            if(map==null)return;
            map.GetComponent<MapComponent_YunjianziEntityEffects>().Add(pos,size);
        }
        public static void Projectile(Vector3 pos,Quaternion rotation,float size)
        {
            pos.y=AltitudeLayer.Projectile.AltitudeFor();
            Graphics.DrawMesh(Shard,Matrix4x4.TRS(pos,rotation,new Vector3(size,1,size)),Stone,0);
            Graphics.DrawMesh(Shard,Matrix4x4.TRS(pos+new Vector3(0,.001f,0),rotation,new Vector3(size*.3f,1,size*.72f)),Red,0);
        }
        public static void FallingStone(Vector3 target,float remaining)
        {
            bool mirrored=Building_YunjianziTombstone.MirroredAt(target.ToIntVec3());
            target+=new Vector3(.5f,0,.5f+Mathf.Clamp01(remaining/45f)*6);
            target.y=AltitudeLayer.Projectile.AltitudeFor();
            var graphic=DefDatabase<ThingDef>.GetNamed("YJZ_EntityTombstone").graphicData.Graphic;
            Graphics.DrawMesh(mirrored?MeshPool.GridPlaneFlip(graphic.drawSize):MeshPool.GridPlane(graphic.drawSize),target,Quaternion.identity,graphic.MatSingle,0);
        }
        // Normalized landmarks in the three-view art. The back view hides
        // the eye, so show the shot clearing the top of the carapace.
        internal static Vector2 EmitterPoint(int role,Rot4 facing)
        {
            if(role==6)return new Vector2(facing.FacingCell.x*.077f,facing==Rot4.North?.225f:.186f);
            return new Vector2(facing.IsHorizontal?facing.FacingCell.x*.19f:0,
                facing==Rot4.North?.355f:.265f);
        }
        internal static Vector3 Emitter(CompYunjianziEntity c)
        {
            Pawn p=c.Pawn;
            var at=EmitterPoint(c.Role,p.Rotation);
            var size=p.kindDef.lifeStages[0].bodyGraphicData.drawSize;
            var follow=c.pose?.Facing(p.Rotation)==true?c.pose.EmitterOffset:Vector3.zero;
            return p.DrawPos+new Vector3(at.x*size.x,0,at.y*size.y)+follow;
        }
        internal static Vector3 LaunchOffset(Thing launcher,Vector3 origin)
        {
            var entity=launcher?.TryGetComp<CompYunjianziEntity>();
            if(entity==null)return Vector3.zero;
            entity.shotPoint=Emitter(entity);
            entity.shotTick=Find.TickManager.TicksGame;
            return (entity.shotPoint-origin).WithY(0);
        }
        // Preserve the simulation's launch position for hit tests and flight time.
        public static Vector3 Muzzle(Thing launcher,Vector3 fallback)
        {
            var pawn=launcher as Pawn;var comp=pawn?.TryGetComp<CompYunjianziEntity>();
            if(comp==null)return fallback;
            Vector2 size=pawn.kindDef.lifeStages[0].bodyGraphicData.drawSize;
            float x,z;
            if(comp.Role==6)
            {
                x=pawn.Rotation.FacingCell.x*.46f;
                z=pawn.Rotation==Rot4.North?.27f:pawn.Rotation==Rot4.South?.06f:.04f;
            }
            else
            {
                x=pawn.Rotation==Rot4.North?-.25f:pawn.Rotation==Rot4.South?.25f:pawn.Rotation.FacingCell.x*.31f;
                z=.28f;
            }
            return fallback+new Vector3(x*size.x,0,z*size.y);
        }
    }
    public class MapComponent_YunjianziEntityEffects : MapComponent
    {
        struct Flash {public Vector3 pos;public float size;public int tick;}
        readonly List<Flash> flashes=new List<Flash>();
        public MapComponent_YunjianziEntityEffects(Map map):base(map){}
        internal readonly List<Projectile_YunjianziFleshShell> shells=new List<Projectile_YunjianziFleshShell>();
        public void Add(Vector3 p,float size)
        {
            if(flashes.Count>=64)flashes.RemoveAt(0);
            flashes.Add(new Flash{pos=p,size=size,tick=Find.TickManager.TicksGame});
        }
        public override void MapComponentTick()=>flashes.RemoveAll(f=>Find.TickManager.TicksGame-f.tick>26);
        public override void MapComponentUpdate()
        {
            if(Find.CurrentMap!=map)return;
            int now=Find.TickManager.TicksGame;
            flashes.RemoveAll(f=>now-f.tick>26);
            foreach(var shell in shells) shell.DrawLanding();
            foreach(var f in flashes)
            {
                float t=Mathf.Clamp01((now-f.tick)/26f);
                var cell=f.pos.ToIntVec3();
                if(cell.InBounds(map)&&!cell.Fogged(map))BossVfx.Fracture(f.pos,f.size,t);
            }
        }
    }
    public class Projectile_YunjianziSpine : Bullet
    {
        Vector3 drawOffset;
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref drawOffset,"yjzSpineDrawOffset");
        }
        public override void Launch(Thing launcher,Vector3 origin,LocalTargetInfo usedTarget,LocalTargetInfo intendedTarget,ProjectileHitFlags hitFlags,bool preventFriendlyFire=false,Thing equipment=null,ThingDef targetCoverDef=null)
        {
            var start=EntityVisuals.Muzzle(launcher,origin);
            drawOffset=EntityVisuals.LaunchOffset(launcher,start);
            base.Launch(launcher,start,usedTarget,intendedTarget,hitFlags,preventFriendlyFire,equipment,targetCoverDef);
        }
        protected override void DrawAt(Vector3 drawLoc,bool flip=false){
            var point=ExactPosition+drawOffset*(1-DistanceCoveredFraction);
            var path=(destination-origin-drawOffset).WithY(0);
            var facing=path.sqrMagnitude>.0001f?Quaternion.LookRotation(path):ExactRotation;
            BossVfx.EnemyTrail(point,facing,path.magnitude*DistanceCoveredFraction);
            EntityVisuals.Projectile(point,facing,.8f);
        }
        protected override void Impact(Thing hitThing,bool blockedByShield=false)
        {EntityVisuals.Pulse(Map,ExactPosition,.6f);base.Impact(hitThing,blockedByShield);}
    }
    public class Projectile_YunjianziFleshShell : Projectile_Explosive
    {
        Vector3 drawOffset;
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref drawOffset,"yjzShellDrawOffset");
        }
        public override void Launch(Thing launcher,Vector3 origin,LocalTargetInfo usedTarget,LocalTargetInfo intendedTarget,ProjectileHitFlags hitFlags,bool preventFriendlyFire=false,Thing equipment=null,ThingDef targetCoverDef=null)
        {
            var start=EntityVisuals.Muzzle(launcher,origin);
            drawOffset=EntityVisuals.LaunchOffset(launcher,start);
            base.Launch(launcher,start,usedTarget,intendedTarget,hitFlags,preventFriendlyFire,equipment,targetCoverDef);
        }
        protected override void DrawAt(Vector3 drawLoc,bool flip=false)
            =>base.DrawAt(drawLoc+drawOffset*(1-DistanceCoveredFraction),flip);
        public override void SpawnSetup(Map map,bool respawningAfterLoad)
        {
            base.SpawnSetup(map,respawningAfterLoad);
            map.GetComponent<MapComponent_YunjianziEntityEffects>().shells.Add(this);
        }
        public override void DeSpawn(DestroyMode mode=DestroyMode.Vanish)
        {
            Map?.GetComponent<MapComponent_YunjianziEntityEffects>().shells.Remove(this);
            base.DeSpawn(mode);
        }
        internal void DrawLanding()
        {
            var cell=destination.ToIntVec3();
            if(Spawned && cell.InBounds(Map) && !cell.Fogged(Map))
                BossVfx.Warning(cell.ToVector3Shifted(),def.projectile.explosionRadius,DistanceCoveredFraction,6,true);
        }

        protected override void Impact(Thing hitThing,bool blockedByShield=false)
        {if(!blockedByShield)EntityVisuals.Pulse(Map,ExactPosition,2.8f);base.Impact(hitThing,blockedByShield);}
    }
}
