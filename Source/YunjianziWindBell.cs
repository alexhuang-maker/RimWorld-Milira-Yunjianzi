using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace Yunjianzi
{
    public sealed class CompProperties_WindBell : CompProperties
    {
        public CompProperties_WindBell(){compClass=typeof(CompWindBell);}
    }
    public sealed class CompWindBell : ThingComp
    {
        internal const float FullReach=26f;
        internal static float HalfWidth(int charge,float along)=>charge>=9
            ? Mathf.Lerp(1.85f,5.5f,along/FullReach) : .65f+charge*.13f;
        internal Pawn ward;
        internal Vector3 facing;
        private int until,ready;
        private List<Thing> shooters=new List<Thing>();
        private List<Pawn> bound=new List<Pawn>();
        internal int Charge=>shooters.Count;
        internal bool Open=>ward?.Spawned==true && until>HolyLight.Now && Wearer?.Map==ward.Map;
        private Pawn Wearer=>(parent as Apparel)?.Wearer;
        internal Vector3 Center=>ward.DrawPos+facing*1.25f;
        internal IEnumerable<Pawn> Bound=>bound;
        public override void PostExposeData()
        {
            Scribe_References.Look(ref ward,"windCurtainWard");Scribe_Values.Look(ref facing,"windCurtainFacing");
            Scribe_Values.Look(ref until,"windCurtainUntil");Scribe_Values.Look(ref ready,"windBellReady");
            Scribe_Collections.Look(ref shooters,"windBellShots",LookMode.Reference);
            Scribe_Collections.Look(ref bound,"windBellBound",LookMode.Reference);
            if(Scribe.mode==LoadSaveMode.PostLoadInit){shooters??=new List<Thing>();bound??=new List<Pawn>();}
        }
        public override void Notify_Unequipped(Pawn pawn)
        {
            ClearBinds();ward=null;until=0;shooters.Clear();base.Notify_Unequipped(pawn);
        }
        internal Command_Action Command(CompYunjianziCultivation c) => Open
            ? c.WindCommand("收铎 · "+Charge+"/9","立即将积风斩回射手。",YunjianziAbilityTextures.WindRiposte,0,()=>Release(c))
            : c.WindCommand("一铎横秋","佩戴即可同时维系两道龙卷，风伤不叠加，无须悬铎。\n在友军面敌的一侧展开四秒横风。挡满九弹时，积风自动扫过前方二十六格，末端宽十一格，不能穿墙。冷却二十四秒。",YunjianziAbilityTextures.WindWard,ready,
                ()=>c.WindTargeting(true,p=>Raise(c,p)));
        internal void Raise(CompYunjianziCultivation c,Pawn p)
        {
            if(Wearer!=c.Pawn || !c.WindActive || !HolyLight.Ally(p,c.Pawn) || HolyLight.Now<ready || Open)return;
            var foe=c.WindTarget ?? p.Map.mapPawns.AllPawnsSpawned.Where(e=>WindDefs.Enemy(e,c.Pawn))
                .OrderBy(e=>e.Position.DistanceToSquared(p.Position)).FirstOrDefault();
            facing=foe!=null ? (foe.DrawPos-p.DrawPos) : p.Rotation.FacingCell.ToVector3();
            facing.y=0;facing=facing.sqrMagnitude>.001f?facing.normalized:Vector3.forward;
            ward=p;shooters.Clear();until=HolyLight.Now+240+15*CloudFaith.Bless(Wearer,"wind");ready=HolyLight.Now+1440;
            Wearer.Drawer.renderer.SetAllGraphicsDirty();
            p.Map.GetComponent<WindMap>().Carry(Wearer.DrawPos,Center);
        }
        internal bool Intercept(CompYunjianziCultivation c,Thing shooter,Vector3 from,Vector3 to)
        {
            if(!Open || !c.WindActive || shooter==null || !shooter.HostileTo(c.Pawn))return false;
            var center=Center;var side=new Vector3(-facing.z,0,facing.x);
            float before=Vector3.Dot(from-center,facing),after=Vector3.Dot(to-center,facing);
            if(before<0 || after>0 || before<=after)return false;
            var hit=Vector3.Lerp(from,to,before/(before-after));
            if(Mathf.Abs(Vector3.Dot(hit-center,side))>2.4f)return false;
            var fx=ward.Map.GetComponent<WindMap>();
            fx.Catch(hit,side*(Vector3.Dot(hit-center,side)<0?-1:1));
            shooters.Add(shooter);
            if(Charge==1) Ring(ward);
            if(Charge>=9) Release(c);
            return true;
        }
        private static void Ring(Pawn p)=>DefDatabase<SoundDef>.GetNamedSilentFail("YJZ_WindBellRing")?.PlayOneShot(new TargetInfo(p.Position,p.Map));
        internal void Release(CompYunjianziCultivation c)
        {
            if(ward==null)return;
            var origin=ward.Spawned?Center:c.Pawn.DrawPos;var map=c.Pawn.Map;
            var shots=shooters.ToArray();shooters.Clear();ward=null;until=0;
            c.Pawn.Drawer.renderer.SetAllGraphicsDirty();
            if(map==null || shots.Length==0 || !c.WindActive)return;
            Ring(c.Pawn);
            bool Eligible(Thing t)=>t?.Spawned==true && t.Map==map && t.HostileTo(c.Pawn) && (!(t is Pawn p)||!p.Dead&&!p.Downed);
            var attackers=shots.Where(Eligible).Distinct().ToList();
            var fallback=map.mapPawns.AllPawnsSpawned.Where(p=>Eligible(p) && p.Position.InHorDistOf(origin.ToIntVec3(),24))
                .OrderBy(p=>p.Position.DistanceToSquared(origin.ToIntVec3())).Cast<Thing>().ToList();
            Vector3 direction=facing;
            int count=shots.Length<3?1:shots.Length;
            for(int i=0;i<count;i++)
            {
                attackers.RemoveAll(t=>!Eligible(t));fallback.RemoveAll(t=>!Eligible(t));
                var target=attackers.Count>0?attackers[i%attackers.Count]:fallback.FirstOrDefault();
                if(target==null)break;
                direction=target.DrawPos-origin;direction.y=0;direction=direction.normalized;
                map.GetComponent<WindMap>().Touch(target.DrawPos,direction);
                target.TakeDamage(new DamageInfo(WindDefs.YJZ_WindReprisal,YunjianziStrength.Damage(12+shots.Length*2),.65f,-1,c.Pawn));
            }
            map.GetComponent<WindMap>().Rebound(origin,direction,shots.Length);
            if(shots.Length>=6)
            {
                foreach(var foe in map.mapPawns.AllPawnsSpawned.Where(p=>Eligible(p)).ToList())
                {
                    var d=foe.DrawPos-origin;d.y=0;float along=Vector3.Dot(d,direction);
                    if(along>=0 && along<=(shots.Length>=9?FullReach:18f) && (d-direction*along).sqrMagnitude<=Mathf.Pow(HalfWidth(shots.Length,along),2) &&
                        GenSight.LineOfSight(origin.ToIntVec3(),foe.Position,map,true))
                    {
                        map.GetComponent<WindMap>().Touch(foe.DrawPos,direction);
                        foe.TakeDamage(new DamageInfo(WindDefs.YJZ_WindReprisal,YunjianziStrength.Damage(shots.Length*7), .85f,-1,c.Pawn));
                    }
                }
            }
            if(shots.Length==9) foreach(var p in bound.Where(p=>WindDefs.Enemy(p,c.Pawn))) Bind(p,480);
        }
        internal void Tick(CompYunjianziCultivation c)
        {
            if(!c.WindActive){Cancel(c.Pawn);return;}
            if(ward!=null && !HolyLight.Ally(ward,c.Pawn)){Cancel(c.Pawn);return;}
            if(ward!=null && !Open) Release(c);
            if(!c.Pawn.IsHashIntervalTick(30))return;
            for(int i=bound.Count-1;i>=0;i--)
            {
                var p=bound[i];
                var bind=p?.health?.hediffSet.GetFirstHediffOfDef(WindDefs.YJZ_WindBind);
                if(bind!=null && WindDefs.Enemy(p,c.Pawn))continue;
                if(bind!=null)p.health.RemoveHediff(bind);
                bound.RemoveAt(i);
            }
            foreach(var p in GenRadial.RadialDistinctThingsAround(c.Pawn.Position,c.Pawn.Map,12,true).OfType<Pawn>()
                .Where(p=>WindDefs.Enemy(p,c.Pawn) && (p.health.hediffSet.hediffs.Any(h=>h is Hediff_Injury || h is Hediff_MissingPart)))
                .OrderByDescending(p=>p.health.hediffSet.BleedRateTotal).ThenBy(p=>p.Position.DistanceToSquared(c.Pawn.Position)))
            {
                if(!bound.Contains(p))
                {
                    if(bound.Count>=2 || p.health.hediffSet.HasHediff(WindDefs.YJZ_WindBind))continue;
                    bound.Add(p);
                }
                Bind(p,180);
            }
        }
        internal static void Bind(Pawn p,int time)
        {
            var old=p.health.hediffSet.GetFirstHediffOfDef(WindDefs.YJZ_WindBind)?.TryGetComp<HediffComp_Disappears>();
            bool impaired=p.health.hediffSet.BleedRateTotal>=.15f || p.health.capacities.GetLevel(PawnCapacityDefOf.Moving)<.85f ||
                p.health.hediffSet.hediffs.Any(h=>h is Hediff_MissingPart);
            HolyLight.SetTimed(p,WindDefs.YJZ_WindBind,impaired?2:1,Mathf.Max(old?.ticksToDisappear??0,time));
        }
        internal void Cancel(Pawn owner)
        {
            if(ward!=null){ward=null;until=0;shooters.Clear();owner.Drawer?.renderer?.SetAllGraphicsDirty();}
            ClearBinds();
        }
        private void ClearBinds()
        {
            foreach(var p in bound)
            {
                var h=p?.health?.hediffSet.GetFirstHediffOfDef(WindDefs.YJZ_WindBind);
                if(h!=null)p.health.RemoveHediff(h);
            }
            bound.Clear();
        }
    }
}
