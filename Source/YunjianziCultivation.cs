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
    [StaticConstructorOnStartup]
    internal static class YunjianziAbilityTextures
    {
        public static readonly Texture2D SummonZhuxie = ContentFinder<Texture2D>.Get("Yunjianzi/UI/Abilities/SummonZhuxie");
        public static readonly Texture2D BlinkStrike = ContentFinder<Texture2D>.Get("Yunjianzi/UI/Abilities/BlinkStrike");
        public static readonly Texture2D ImmortalArray = ContentFinder<Texture2D>.Get("Yunjianzi/UI/Abilities/ImmortalArray");
        public static readonly Texture2D Meditate = ContentFinder<Texture2D>.Get("Yunjianzi/Buildings/Meditation/MeditationCushion");
        public static readonly Texture2D SwordRain =
            ContentFinder<Texture2D>.Get("Yunjianzi/UI/Abilities/SwordRain", false) ?? BlinkStrike;
        public static readonly Texture2D ArrayTeleport =
            ContentFinder<Texture2D>.Get("Yunjianzi/UI/Abilities/ArrayTeleport", false) ?? ImmortalArray;
        public static readonly Texture2D CultivationTree =
            ContentFinder<Texture2D>.Get("Yunjianzi/UI/Abilities/CultivationTree", false) ?? SummonZhuxie;
        public static readonly Texture2D SummonShenji =
            ContentFinder<Texture2D>.Get("Yunjianzi/UI/Abilities/SummonShenji", false) ??
            ContentFinder<Texture2D>.Get("Milian/Mechanoid_uiIcon/PawnI", false) ?? SummonZhuxie;
        public static readonly Texture2D SummonSkyWyvern =
#if NETFRAMEWORK
            ContentFinder<Texture2D>.Get("Yunjianzi/UI/Abilities/SummonSkyWyvern", false) ?? SummonShenji;
#else
            ContentFinder<Texture2D>.Get("Yunjianzi/Qilin/Summon", false) ??
            ContentFinder<Texture2D>.Get("Yunjianzi/Qilin/CloudIcon", false) ?? SummonShenji;
#endif
        public static readonly Texture2D QilinBreath =
            ContentFinder<Texture2D>.Get("Yunjianzi/Qilin/Breath", false) ?? SummonSkyWyvern;
        public static readonly Texture2D ThunderWind =
            ContentFinder<Texture2D>.Get("Yunjianzi/UI/Abilities/ThunderWind", false) ?? ImmortalArray;
        public static readonly Texture2D DevX = MakeDevX();

        private static Texture2D MakeDevX()
        {
            const int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[size * size];
            Color transparent = new Color(0f, 0f, 0f, 0f);
            Color outline = new Color(.02f, .10f, .24f, 1f);
            Color blue = new Color(.12f, .62f, 1f, 1f);
            Color highlight = new Color(.55f, .88f, 1f, 1f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int diagonal = Mathf.Min(Mathf.Abs(x - y), Mathf.Abs((size - 1 - x) - y));
                    Color color = transparent;
                    if (diagonal <= 8 && x > 7 && x < size - 8 && y > 7 && y < size - 8) color = outline;
                    if (diagonal <= 5 && x > 9 && x < size - 10 && y > 9 && y < size - 10) color = blue;
                    if (diagonal <= 2 && x > 11 && x < size - 12 && y > 11 && y < size - 12) color = highlight;
                    pixels[y * size + x] = color;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            texture.name = "Yunjianzi_DEV_X";
            return texture;
        }
    }

    public sealed class CompProperties_YunjianziCultivation : CompProperties
    {
        public CompProperties_YunjianziCultivation() { compClass = typeof(CompYunjianziCultivation); }
    }

    [StaticConstructorOnStartup]
    public sealed partial class CompYunjianziCultivation : ThingComp
    {
        private static Material swordWardMaterial;
        private static MaterialPropertyBlock swordWardPropertyBlock;
        // Starting with Foundation Establishment, each realm multiplies its
        // former cultivation requirement by the next power of two:
        // Foundation x2, Purple Palace x4, Golden Core x8, Deity x16.
        private static readonly float[] EnergyCaps = { 0f, 100f, 400f, 2000f, 8000f, 32000f };
        // Sword ward is an innate realm benefit.  Each breakthrough greatly
        // expands its base reserve; the optional SwordWard skill improves it
        // further instead of being required to unlock the mechanic.
        private static readonly float[] ShieldCaps = { 0f, 100f, 300f, 800f, 1500f, 5000f };
        private float energy = -1f;
        private float shield = -1f;
        private int lastDamageTick = -99999;
        private int blinkReadyTick;
        private bool autoBlink;
        private int swordRainReadyTick;
        private int swordRainCharges = -1;
        private int swordRainNextChargeTick;
        private int rainEarliest, blinkEarliest, pureSuppressedUntil;

        private int deathLockUntil;
        private int deathLockReadyTick;
        private List<int> shadowLightningReady = new List<int> { 0, 0, 0, 0, 0, 0, 0, 0 };

        public Pawn Pawn { get { return parent as Pawn; } }
        public bool IsYunjianzi
        {
            get
            {
                Pawn pawn = Pawn;
                return pawn != null && ((pawn.kindDef != null && pawn.kindDef.defName == "YJZ_Yunjianzi") ||
                    (pawn.health != null && pawn.health.hediffSet.HasHediff(YJZDefOf.YJZ_Identity_Yunjianzi)));
            }
        }
        public Hediff RealmHediff { get { return Pawn == null || Pawn.health == null ? null : Pawn.health.hediffSet.GetFirstHediffOfDef(YJZDefOf.YJZ_CultivationRealm); } }
        public int Realm { get { Hediff h = RealmHediff; return Mathf.Clamp(Mathf.FloorToInt(h == null ? 0f : h.Severity), 0, 5); } }
        public string RealmLabel { get { return new[] { "未入道", "练气", "筑基", "紫府", "金丹", "化神" }[Realm]; } }
        public float RealmEnergyCap { get { return EnergyCaps[Realm]; } }
        public float EnergyMax { get { return Mathf.Clamp(cultivatedEnergyMax, 0f, RealmEnergyCap); } }
        public float ShieldMax
        {
            get
            {
                float realmBase = ShieldCaps[Realm];
                float skillFactor = HasSkill(YunjianziSkills.SwordWard) ? 1.5f : 1f;
                float swordArrayFactor = WearingCloudSwordArray ? 1.5f : 1f;
                return realmBase * skillFactor * swordArrayFactor * (1f + .05f*ThreadPower(Stitch.Wall)+(Seal(2)?.55f:0f));
            }
        }
        public float Energy { get { return Mathf.Clamp(energy, 0f, EnergyMax); } set { energy = Mathf.Clamp(value, 0f, EnergyMax); } }
        public float Shield { get { return Mathf.Clamp(shield, 0f, ShieldMax); } set { shield = Mathf.Clamp(value, 0f, ShieldMax); } }

        private static Material SwordWardMaterial
        {
            get
            {
                if (swordWardMaterial == null)
                    swordWardMaterial = MaterialPool.MatFrom("Yunjianzi/Effects/SwordWardShield", ShaderDatabase.TransparentPostLight);
                return swordWardMaterial;
            }
        }

        internal void DrawSwordWardEffect(Vector3 drawLoc)
        {
            Pawn pawn = Pawn;
            if (!IsYunjianzi || pawn == null || pawn.Dead || !pawn.Spawned || !pawn.Drafted ||
                Shield <= 0.001f || ShieldMax <= 0f)
                return;

            if (swordWardPropertyBlock == null) swordWardPropertyBlock = new MaterialPropertyBlock();
            float ratio = Mathf.Clamp01(Shield / ShieldMax);
            float pulse = Mathf.Sin((Find.TickManager.TicksGame + pawn.thingIDNumber * 17) * .045f) * .035f;
            float hitFlash = Find.TickManager.TicksGame - lastDamageTick < 10 ? .18f : 0f;
            float size = 2.02f + pulse + hitFlash;
            float alpha = Mathf.Lerp(.16f, .36f, Mathf.Sqrt(ratio)) + hitFlash * .55f;
            swordWardPropertyBlock.SetColor(ShaderPropertyIDs.Color, new Color(.82f, 1f, 1f, Mathf.Clamp01(alpha)));

            drawLoc.y = Altitudes.AltitudeFor(AltitudeLayer.MoteOverhead);
            float angle = (Find.TickManager.TicksGame * .12f + pawn.thingIDNumber * 29f) % 360f;
            Matrix4x4 matrix = Matrix4x4.TRS(drawLoc, Quaternion.AngleAxis(angle, Vector3.up), new Vector3(size, 1f, size));
            Graphics.DrawMesh(MeshPool.plane10, matrix, SwordWardMaterial, 0, null, 0, swordWardPropertyBlock);
        }

        public override void PostDraw()
        {
            base.PostDraw();
            Pawn pawn = Pawn;
            if (pawn != null)
            {
                DrawSwordScript();
                DrawSwordWardEffect(pawn.DrawPos);
                DrawThunderSpearCharge(pawn.DrawPos);
                if (DomainActive && Find.Selector.IsSelected(pawn))
                    GenDraw.DrawRadiusRing(pawn.Position, DomainRadius, new Color(.62f, .52f, 1f));
            }
        }
        public int ShadowCount
        {
            get
            {
                int baseCount = HasSkill(YunjianziSkills.SwordShadowsIII) ? 8 :
                    HasSkill(YunjianziSkills.SwordShadowsII) ? 4 :
                    HasSkill(YunjianziSkills.SwordShadowsI) ? 2 : 0;
                return baseCount + (WearingCloudSwordArray ? 6 : 0)+(Seal(12)?4:0)+CompCloudWardrobe.ForgeCount(ThreadPower(Stitch.Forge));
            }
        }
        public bool WearingCloudSwordArray
        {
            get
            {
                return Pawn?.apparel?.WornApparel.Any(apparel =>
                    apparel.def == YJZDefOf.YJZ_Apparel_CloudSwordArray) == true;
            }
        }
        public bool WearingJiuxiaoXianxu
        {
            get
            {
                return Pawn?.apparel?.WornApparel.Any(apparel =>
                    apparel.def == YJZDefOf.YJZ_Apparel_JiuxiaoXianxu) == true;
            }
        }
        private float BaseSwordDamage => Realm switch{1=>25,2=>29,3=>50,4=>85,5=>140,_=>0};
        public float SwordDamage => BaseSwordDamage * BladeFactor;
        private float BlinkDamage => SwordDamage * (Seal(11)?4.8f:3f);
        private float ShadowPower => SwordDamage * (1+.06f*ThreadPower(Stitch.Shadows)+(Seal(8)?.85f:0f));
        private float ShadowDamage => ShadowPower * (Realm >= 5 ? .55f : Realm == 4 ? .62f : .70f);
        private float RainShadowDamage => ShadowPower * .70f;
        public float SwordCooldown { get { return new[] { 2f, 2f, 1.75f, 1.5f, 1.25f, 1f }[Realm] * (HasSkill(YunjianziSkills.WindSign) ? .85f : 1f) / (1f + Mathf.Min(4f,.02f*ThreadPower(Stitch.Haste) + (Shield<=0 ? .06f*ThreadPower(Stitch.Risk) : 0))); } }
        public float SwordArmorPenetration { get { return HasSkill(YunjianziSkills.ArmorIgnore) ? 10f : new[] { 0f, .9f, .95f, 1.1f, 1.35f, 1.6f }[Realm]+(Seal(6)?1.2f:0f); } }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (!IsYunjianzi) return;
            EnsureRealmAndAbilities();
            EnsureMechanitorTracker();
            var owners = Pawn.Map.GetComponent<HolyMap>().casters;
            if (!owners.Contains(this)) owners.Add(this);
            InitializeCultivationProgress();
            if (energy < 0f) energy = EnergyMax;
            if (shield < 0f) shield = ShieldMax;
            TryCreateBoundScroll();
        }

        private void EnsureMechanitorTracker()
        {
            if (!ModsConfig.BiotechActive || Pawn == null) return;
            if (Pawn.mechanitor == null)
                Pawn.mechanitor = new Pawn_MechanitorTracker(Pawn);
            // The public load notification refreshes both bandwidth and the
            // number of control groups after the realm Hediff is present.
            Pawn.mechanitor.Notify_PawnSpawned(true);
        }

        private void EnsureRealmAndAbilities()
        {
            if (AwaitingInheritance) return;
            EnsureIdentityStory();
            if (HasOpenedBoundScroll && Realm >= 2 && !HasLearned(YunjianziSkills.Alchemy))
            {
                learnedSkills.Add(YunjianziSkills.Alchemy);
                Current.Game.GetComponent<YunjianziArtifactKnowledge>().Unlock(YunjianziSkills.Alchemy);
            }
            if (RealmHediff == null)
            {
                Hediff realm = HediffMaker.MakeHediff(YJZDefOf.YJZ_CultivationRealm, Pawn);
                realm.Severity = 1f;
                Pawn.health.AddHediff(realm);
            }
        }

        private void EnsureIdentityStory()
        {
            if (AwaitingInheritance) return;
            if (Pawn == null || Pawn.story == null) return;
            if (Pawn.story.Childhood != YJZDefOf.YJZ_Backstory_Childhood)
                Pawn.story.Childhood = YJZDefOf.YJZ_Backstory_Childhood;
            if (Pawn.story.Adulthood != YJZDefOf.YJZ_Backstory_Adulthood)
                Pawn.story.Adulthood = YJZDefOf.YJZ_Backstory_Adulthood;
            if (Pawn.story.traits != null && !Pawn.story.traits.HasTrait(YJZDefOf.YJZ_Trait_CloudseaSwordHeart))
                Pawn.story.traits.GainTrait(new Trait(YJZDefOf.YJZ_Trait_CloudseaSwordHeart, 0), true);
        }

        public override void CompTick()
        {
            base.CompTick();
            if (!IsYunjianzi || Pawn == null || Pawn.Dead) return;
            if (boundScrollReplacementPending && Pawn.IsHashIntervalTick(250)) TryCreateBoundScroll();
            if (AwaitingInheritance) return;
            Sanyuan?.TickWorn();
            if(Pawn.IsHashIntervalTick(HoneInterval)) RechargeHone();
#if NET10_0_OR_GREATER
            if (Pawn.IsHashIntervalTick(6)) WorkArray?.WorkTick(this);
#endif
            TickFollowUps();
            TickThunderDomain();
            TickSuiming();
            TickHoly();
            TickWater();
            TickWind();
            if (Pawn.IsHashIntervalTick(60))
            {
                EnsureRealmAndAbilities();
                UpdateSwordRainCharges();
                UpdateSwordHeartClarity();
                Energy += EnergyMax * PassivePerSecond;
                MaintainFastingNeeds();
                if (EnergyMax>0 && Energy>=EnergyMax && ThreadPower(Stitch.Pure)>0)
                    RestoreFromRobe(ShieldMax*.001f*ThreadPower(Stitch.Pure)*(Find.TickManager.TicksGame<pureSuppressedUntil ? .5f : 1f));
                if (ShieldMax > 0f && Find.TickManager.TicksGame > lastDamageTick + 1200f/(1+.07f*ThreadPower(Stitch.Truce)))
                    Shield += (1+.08f*ThreadPower(Stitch.Knit))*Mathf.Max(1f, ShieldMax /
                        (HasSkill(YunjianziSkills.SwordWard) ? 60f : 180f));
            }
            if (ShadowCount > 0 && Pawn.Spawned && !Pawn.Downed && Pawn.IsHashIntervalTick(12))
                ThingYunjianziSwordShadow.Deploy(Pawn,ShadowCount);
            if (autoBlink && HasSkill(YunjianziSkills.BlinkStrike) && Pawn.Spawned && Pawn.Drafted && !Pawn.Downed &&
                Pawn.Awake() && Pawn.IsHashIntervalTick(15))
                TryAutoBlink();
        }

        internal string RealmTip(bool inBook)
        {
            string heading=$"练气 · 筑基 · 紫府 · 金丹 · 化神\n当前境界为{RealmLabel}。";
            if(Realm<3)return heading;
            string reflection=inBook
                ? "自开紫府，不食亦饱，不眠亦安。\n"+
                  "可闻见新米香，我还是会捧着碗去灶边等。夜雨敲檐，便想早些睡，好借这雨声做个梦。\n"+
                  "修行至今，唯独这点凡心，我舍不得修去。"
                : "灵气养我身。人间一饭一梦，养我这颗凡心。";
            return heading+"\n\n"+reflection+
                $"\n\n辟谷 · 饱食与休息最低保留 {YunjianziNeedUtility.Floor:P0}。\n进食或睡眠每补回 6%，最多增加 1% 娱乐。";
        }

        // Keep legacy saves and newly promoted pawns above the same floor.
        internal void MaintainFastingNeeds()
        {
            if (Realm < 3 || Pawn?.needs == null) return;
            YunjianziNeedUtility.RaiseToFloor(Pawn.needs.food);
            YunjianziNeedUtility.RaiseToFloor(Pawn.needs.rest);
            Hediff malnutrition = Pawn.health?.hediffSet.GetFirstHediffOfDef(HediffDefOf.Malnutrition);
            if (malnutrition != null) Pawn.health.RemoveHediff(malnutrition);
        }

        public bool TrySpend(float amount, bool message = true)
        {
            if (Energy + .001f < amount)
            {
                if (message) Messages.Message(string.Format("灵力不足：需要 {0:0}，当前 {1:0.0}。", amount, Energy), Pawn, MessageTypeDefOf.RejectInput);
                return false;
            }
            Energy -= amount;
            return true;
        }

        // Summoning is preparation, not an emergency combat action.  Drafted
        // pawns and pawns already tracking an enemy must first leave combat.
        // Every summon entry point checks this again so hotkeys and external
        // gizmo activators cannot bypass the disabled Command.
        private bool SummoningBlockedByCombat
        {
            get
            {
                return Pawn != null &&
                    (Pawn.Drafted || Pawn.mindState?.enemyTarget != null);
            }
        }

        private bool RejectSummoningDuringCombat()
        {
            if (!SummoningBlockedByCombat) return false;
            Messages.Message("战斗中无法唤起神机或云麒麟。请先解除征召并脱离交战。",
                Pawn, MessageTypeDefOf.RejectInput, false);
            return true;
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo gizmo in base.CompGetGizmosExtra()) yield return gizmo;
            if (!IsYunjianzi || Pawn == null || Pawn.Dead) yield break;
            if (Realm <= 0) yield break;
            if (Find.Selector.SingleSelectedThing == Pawn)
                yield return new GizmoYunjianziCultivation { comp = this };
            if (Pawn.Faction == Faction.OfPlayer || DebugSettings.ShowDevGizmos)
            {
                if (Pawn.jobs?.curDriver is JobDriver_YunjianziBreakthrough retreat && CanLeaveRetreat(retreat))
                    yield return LeaveRetreatCommand(retreat);
                if (HasOpenedBoundScroll && Pawn.Spawned) yield return SpiritControl();
                var pursuit=GameComponent_YunjianziPursuit.Instance;
                if (Realm>=5 && pursuit?.CanRest==true && pursuit.Home(Pawn))
                    yield return new Command_Action
                    {
                        defaultLabel="驻地休整",
                        defaultDesc=pursuit.PressureText()+"\n只影响模组追兵，其他威胁照旧。",
                        icon=YunjianziAbilityTextures.CultivationTree,
                        action=()=>Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                            "现在启用仅有的一次九十六小时休整？期间没有新的驻地追兵。",()=>pursuit.BeginRespite(Pawn)))
                    };
                Command_Action summon = new Command_Action
                {
                    defaultLabel = "御剑诀·唤剑",
                    defaultDesc = "呼唤已经认主的诛邪，使其回到手中。\n\n消耗10点灵力。",
                    icon = YunjianziAbilityTextures.SummonZhuxie,
                    action = SummonZhuxie
                };
                yield return summon;
                if (HasSkill(YunjianziSkills.BlinkStrike))
                {
                    Command_Action blink = new CommandYunjianziBlink
                    {
                        comp = this,
                        defaultLabel = autoBlink ? "御剑诀·缩地御剑（自动）" : "御剑诀·缩地御剑",
                        defaultDesc = $"闪至敌后斩击，落地接续近战。连斩时只在最后一击后接剑。冷却{BlinkDelay/60f:0.#}秒。右键切换征召时自动出剑。每次追击也会扣费。"+FollowUpReserveTip,
                        icon = YunjianziAbilityTextures.BlinkStrike,
                        action = BeginBlinkTargeting
                    };
                    DescribeCast(blink,YunjianziSkills.BlinkStrike);
                    int remaining = blinkReadyTick - Find.TickManager.TicksGame;
                    if (remaining > 0) blink.Disable(string.Format("冷却中：{0:0.0}秒", remaining / 60f));
                    yield return blink;

                }
                if (HasSkill(YunjianziSkills.SwordRain))
                {
                    UpdateSwordRainCharges();
                    Command_Action swordRain = new Command_Action
                    {
                        defaultLabel = string.Format("御剑诀·天剑雨 {0}/{1}", swordRainCharges, SwordRainMaxCharges),
                        defaultDesc = SwordRainDescription,
                        icon = YunjianziAbilityTextures.SwordRain,
                        action = BeginSwordRainTargeting
                    };
                    int swordRainRemaining = swordRainNextChargeTick - Find.TickManager.TicksGame;
                    if (swordRainCharges <= 0)
                        swordRain.Disable(string.Format("充能中：{0:0.0}秒", Mathf.Max(0, swordRainRemaining) / 60f));
                    else if (Energy + .001f < ElementCost(YunjianziSkills.SwordRain))
                        swordRain.Disable($"灵力不足：需要{ElementCost(YunjianziSkills.SwordRain)}点。");
                    else if (!CanBeginSwordRainJump)
                        swordRain.Disable("当前状态无法起飞。");
                    yield return swordRain;
                }
                if (HasSkill(YunjianziSkills.WindSign))
                    foreach (var command in WindCommands()) yield return command;
                if (HasSkill(YunjianziSkills.Tread))
                    foreach (var command in WaterCommands()) yield return command;
                if (HasSkill(YunjianziSkills.Prayer))
                    foreach (var command in HolyCommands()) yield return command;
                if (HasSkill(YunjianziSkills.EmberBody))
                    foreach (var command in SuimingCommands()) yield return command;
                if (HasSkill(YunjianziSkills.ArrayCore))
                    foreach (Gizmo arrayGizmo in GetThunderDomainGizmos()) yield return arrayGizmo;
                if (HasSkill(YunjianziSkills.ShenjiSummon))
                    foreach (Gizmo shenjiGizmo in GetShenjiGizmos()) yield return shenjiGizmo;
                if (HasSkill(YunjianziSkills.ShenjiWyvern))
                    foreach (Gizmo wyvernGizmo in GetSkyWyvernGizmos()) yield return wyvernGizmo;

                if (Prefs.DevMode && DebugSettings.godMode)
                {
                    if (!HasOpenedBoundScroll)
                    {
                        yield return new Command_Action
                        {
                            defaultLabel = "DEV：直接开卷",
                            defaultDesc = "God Mode调试：立即视为已研读《问道录》，开启修为面板并获得初始10点灵力。",
                            icon = YunjianziAbilityTextures.DevX,
                            action = DebugOpenBoundScroll
                        };
                    }

                    Command_Action advanceRealm = new Command_Action
                    {
                        defaultLabel = "DEV：提升境界",
                        defaultDesc = "God Mode调试：直接提升一个境界，同时把修为上限、当前灵力与剑罡补满。不会自动解锁技能。",
                        icon = YunjianziAbilityTextures.DevX,
                        action = DebugAdvanceRealm
                    };
                    if (Realm >= 5) advanceRealm.Disable("已达到化神境。");
                    yield return advanceRealm;

                    yield return new Command_Action
                    {
                        defaultLabel = "DEV：补满灵力/修为",
                        defaultDesc = "God Mode调试：把当前境界的灵力上限提升至境界极限，并补满当前灵力与剑罡。",
                        icon = YunjianziAbilityTextures.DevX,
                        action = DebugFillCultivation
                    };

                    yield return new Command_Action
                    {
                        defaultLabel = "DEV：解锁境界技能",
                        defaultDesc = "God Mode调试：免费解锁当前境界及之前的全部技能节点。适合快速检查完整境界效果。",
                        icon = YunjianziAbilityTextures.DevX,
                        action = DebugUnlockThroughCurrentRealm
                    };

                    yield return new Command_Action
                    {
                        defaultLabel = "DEV：重置问道录",
                        defaultDesc = "God Mode调试：清除除诛邪剑契外的全部已学节点，取消自动缩地御剑并收起霄雷领域。境界和修为不变。",
                        icon = YunjianziAbilityTextures.DevX,
                        action = DebugResetSkills
                    };
                }
            }
        }

        private void SummonZhuxie()
        {
            if (Pawn.equipment != null && Pawn.equipment.Primary != null && Pawn.equipment.Primary.def == YJZDefOf.YJZ_Weapon_Zhuxie)
            {
                Messages.Message("诛邪在我手里轻轻震了一下。", Pawn, MessageTypeDefOf.NeutralEvent);
                return;
            }
            if (!CastWithRobe(10f)) return;
            ThingWithComps sword = FindExistingZhuxie();
            if (sword == null) sword = (ThingWithComps)ThingMaker.MakeThing(YJZDefOf.YJZ_Weapon_Zhuxie);
            if (sword.Spawned) sword.DeSpawn();
            Pawn previousOwner = Find.Maps.SelectMany(m => m.mapPawns.AllPawns).FirstOrDefault(p => p.equipment != null && p.equipment.Primary == sword);
            if (previousOwner != null && previousOwner.equipment != null) previousOwner.equipment.Remove(sword);
            if (Pawn.equipment.Primary != null)
            {
                ThingWithComps dropped;
                Pawn.equipment.TryDropEquipment(Pawn.equipment.Primary, out dropped, Pawn.Position, false);
            }
            Pawn.equipment.AddEquipment(sword);
            RemoveDuplicateZhuxie(sword);
            Messages.Message("手一伸，诛邪的剑柄恰好落在掌心。", Pawn, MessageTypeDefOf.PositiveEvent);
        }

        private void BeginSwordRainTargeting()
        {
            UpdateSwordRainCharges();
            if (!HasSkill(YunjianziSkills.SwordRain) || swordRainCharges <= 0 || !CanBeginSwordRainJump) return;
            TargetingParameters parms = new TargetingParameters
            {
                canTargetLocations = true,
                canTargetPawns = true,
                canTargetBuildings = false,
                canTargetItems = false,
                validator = target => target.IsValid && IsValidSwordRainLanding(target.Cell)
            };
            Find.Targeter.BeginTargeting(
                parms,
                target => TryCastSwordRain(target.Cell),
                DrawSwordRainTargetHighlight,
                null,
                Pawn,
                null,
                YunjianziAbilityTextures.SwordRain,
                true,
                delegate { Widgets.MouseAttachedLabel(string.Format("霸体跃击落点 · 连斩半径 {0:0.0}", SwordRainRadius)); });
        }

        private void DrawSwordRainTargetHighlight(LocalTargetInfo target)
        {
            if (!target.IsValid || Pawn == null || Pawn.Map == null || !target.Cell.InBounds(Pawn.Map)) return;
            GenDraw.DrawRadiusRing(target.Cell, SwordRainRadius, new Color(.48f, .90f, 1f));
        }

        private bool PaySwordRain() => PaySpellCost(ElementCost(YunjianziSkills.SwordRain),true,false);

        private void TryCastSwordRain(IntVec3 center)
        {
            UpdateSwordRainCharges();
            if (!HasSkill(YunjianziSkills.SwordRain) || !CanBeginSwordRainJump || !IsValidSwordRainLanding(center))
            {
                Messages.Message("天剑雨需要可以起飞，且落点必须是35.9格内可见、无屋顶的可站立位置。", Pawn, MessageTypeDefOf.RejectInput);
                return;
            }
            if (swordRainCharges <= 0)
            {
                Messages.Message("天剑雨尚未完成充能。", Pawn, MessageTypeDefOf.RejectInput);
                return;
            }
            if (!PaySwordRain()) return;
            LaunchSwordRainJump(center, SwordRainDamage, SwordRainRadius);
            swordRainCharges--;
            if (swordRainCharges < SwordRainMaxCharges && swordRainNextChargeTick <= 0)
                StartRainCharge(Find.TickManager.TicksGame);
            swordRainReadyTick = swordRainNextChargeTick;
        }

        private float RobeBaseRecovery => WornRobe != null ? 1.5f : 1f;
        public float RobeEnergyRecoveryFactor => RobeBaseRecovery *
            (1f + .05f*ThreadPower(Stitch.Spring) + (Energy < .3f*EnergyMax ? .12f*ThreadPower(Stitch.Low) : 0f));
        public float CloudSwordArrayRecoveryFactor { get { return WearingCloudSwordArray ? 1.5f : 1f; } }

        private int SwordRainMaxCharges => (HasSkill(YunjianziSkills.SwordRainGolden) ? 2 : 1) +
            RobePath.ExtraCharges(ThreadPower(Stitch.RainStore))+(Seal(19)?2:0);
        private int SwordRainCooldownTicks
        {
            get
            {
                int ticks=RobeCooldown(HasSkill(YunjianziSkills.SwordRainSpirit) ? 1200 :
                    HasSkill(YunjianziSkills.SwordRainGolden) ? 1500 : 1800);
                return Seal(19)?Mathf.RoundToInt(ticks*.75f):ticks;
            }
        }
        private int SwordRainDamage { get { return Mathf.RoundToInt((HasSkill(YunjianziSkills.SwordRainSpirit) ? 168 : 84) * BladeFactor * (Seal(23)?2.1f:1f)); } }
        private float SwordRainRadius { get { return SwordRainEchoMotion.RadiusForRealm(Realm, HasSkill(YunjianziSkills.SwordRainGolden)); } }
        private string SwordRainDescription
        {
            get
            {
                return string.Format("万剑归一。消耗{4}点灵力，纵身而起，收万千剑影于掌中，化作巨剑凌空劈下。每道剑影可在落点半径{1:0.0}格内直击一敌，同一目标至多承受一次直击。劈落后，群剑散开追敌。\n落地时分出一道淡蓝虚影，在同一范围内穿梭斩击8次，持续约2.4秒。八斩尽中共造成{0}点切割伤害，护甲穿透62%，不伤友方。筑基起每提升一境增加1格半径，九霄剑阵额外增加1.5格，斩击宽度与剑痕同步扩大。起飞至落地免疫眩晕打断。需露天起飞，落点须在35.9格内、可见且无屋顶。每次充能冷却{2:0}秒，最多储存{3}次。",
                    SwordRainDamage, SwordRainRadius, SwordRainCooldownTicks / 60f, SwordRainMaxCharges, ElementCost(YunjianziSkills.SwordRain));
            }
        }

        private void StartRainCharge(int start)
        {
            int duration=SwordRainCooldownTicks;
            swordRainNextChargeTick=start+duration;
            rainEarliest=start+Math.Max(150,(duration+3)/4);
        }

        private void UpdateSwordRainCharges()
        {
            if (!HasSkill(YunjianziSkills.SwordRain)) return;
            int now = Find.TickManager == null ? 0 : Find.TickManager.TicksGame;
            int max = SwordRainMaxCharges;
            if (swordRainCharges < 0)
            {
                if (swordRainReadyTick > now)
                {
                    swordRainCharges = 0;
                    swordRainNextChargeTick = swordRainReadyTick;
                }
                else
                {
                    swordRainCharges = max;
                    swordRainNextChargeTick = 0;
                }
            }
            swordRainCharges = Mathf.Clamp(swordRainCharges, 0, max);
            if (swordRainCharges >= max) swordRainNextChargeTick=rainEarliest=0;
            else if (swordRainNextChargeTick <= 0) StartRainCharge(now);
            while (swordRainCharges < max && swordRainNextChargeTick > 0 && now >= swordRainNextChargeTick)
            {
                swordRainCharges++;
                if (swordRainCharges < max) StartRainCharge(swordRainNextChargeTick);
                else swordRainNextChargeTick=rainEarliest=0;
            }
            swordRainReadyTick = swordRainNextChargeTick;
        }

        private ThingWithComps FindExistingZhuxie()
        {
            foreach (Map map in Find.Maps)
            {
                ThingWithComps loose = map.listerThings.ThingsOfDef(YJZDefOf.YJZ_Weapon_Zhuxie).OfType<ThingWithComps>().FirstOrDefault();
                if (loose != null) return loose;
                foreach (Pawn pawn in map.mapPawns.AllPawns)
                {
                    ThingWithComps held = ZhuxieOwnedBy(pawn);
                    if (held != null) return held;
                }
            }
            foreach (Pawn pawn in Find.WorldPawns.AllPawnsAliveOrDead)
            {
                ThingWithComps held = ZhuxieOwnedBy(pawn);
                if (held != null) return held;
            }
            return null;
        }

        private static ThingWithComps ZhuxieOwnedBy(Pawn pawn)
        {
            if (pawn == null) return null;
            ThingWithComps primary = pawn.equipment == null ? null : pawn.equipment.Primary;
            if (primary != null && primary.def == YJZDefOf.YJZ_Weapon_Zhuxie) return primary;
            if (pawn.inventory != null)
                return pawn.inventory.innerContainer.OfType<ThingWithComps>().FirstOrDefault(t => t.def == YJZDefOf.YJZ_Weapon_Zhuxie);
            return null;
        }

        private void RemoveDuplicateZhuxie(ThingWithComps keep)
        {
            foreach (Map map in Find.Maps)
            {
                foreach (Thing thing in map.listerThings.ThingsOfDef(YJZDefOf.YJZ_Weapon_Zhuxie).ToList())
                    if (thing != keep) thing.Destroy(DestroyMode.Vanish);
                foreach (Pawn pawn in map.mapPawns.AllPawns)
                {
                    ThingWithComps weapon = pawn.equipment == null ? null : pawn.equipment.Primary;
                    if (weapon != null && weapon != keep && weapon.def == YJZDefOf.YJZ_Weapon_Zhuxie)
                    {
                        pawn.equipment.Remove(weapon);
                        weapon.Destroy(DestroyMode.Vanish);
                    }
                    if (pawn.inventory != null)
                    {
                        foreach (ThingWithComps carried in pawn.inventory.innerContainer.OfType<ThingWithComps>().Where(t => t != keep && t.def == YJZDefOf.YJZ_Weapon_Zhuxie).ToList())
                        {
                            pawn.inventory.innerContainer.Remove(carried);
                            carried.Destroy(DestroyMode.Vanish);
                        }
                    }
                }
            }
            foreach (Pawn pawn in Find.WorldPawns.AllPawnsAliveOrDead)
            {
                ThingWithComps weapon = pawn.equipment == null ? null : pawn.equipment.Primary;
                if (weapon != null && weapon != keep && weapon.def == YJZDefOf.YJZ_Weapon_Zhuxie)
                {
                    pawn.equipment.Remove(weapon);
                    weapon.Destroy(DestroyMode.Vanish);
                }
                if (pawn.inventory != null)
                {
                    foreach (ThingWithComps carried in pawn.inventory.innerContainer.OfType<ThingWithComps>().Where(t => t != keep && t.def == YJZDefOf.YJZ_Weapon_Zhuxie).ToList())
                    {
                        pawn.inventory.innerContainer.Remove(carried);
                        carried.Destroy(DestroyMode.Vanish);
                    }
                }
            }
        }

        private void BeginBlinkTargeting()
        {
            if (Find.TickManager.TicksGame < blinkReadyTick) return;
            TargetingParameters parms = new TargetingParameters();
            parms.canTargetLocations = false;
            parms.canTargetPawns = true;
            parms.canTargetHumans = true;
            parms.canTargetMechs = true;
            parms.canTargetAnimals = true;
            parms.canTargetBuildings = true;
            Find.Targeter.BeginTargeting(parms, target => TryBlink(target.Thing, true));
        }

        private bool IsValidCombatTarget(Thing target, float range)
        {
            if (target == null || !target.Spawned || target.Destroyed || !target.HostileTo(Pawn) || target.Map != Pawn.Map) return false;
            Pawn targetPawn = target as Pawn;
            if (targetPawn != null && targetPawn.Dead) return false;
            if (!(target is Pawn) && !(target is Building_Turret)) return false;
            return Pawn.Position.DistanceTo(target.Position) <= range;
        }

        // Prefer the far side, but only use a free square from which vanilla
        // melee can actually connect (including corner and multi-cell checks).
        private bool BlinkLanding(Thing target, out IntVec3 destination)
        {
            Map map = Pawn.Map;
            IntVec3 away = target.Position - Pawn.Position;
            IntVec3 behind = target.Position + new IntVec3(Math.Sign(away.x), 0, Math.Sign(away.z));
            destination = IntVec3.Invalid;
            int best = int.MaxValue;
            foreach (IntVec3 cell in GenAdj.CellsAdjacent8Way(target))
            {
                int score = cell.DistanceToSquared(behind);
                if (score >= best || !cell.InBounds(map) || cell.Fogged(map) || !cell.Standable(map) ||
                    (cell.GetFirstPawn(map) is Pawn occupant && occupant != Pawn) ||
                    !ReachabilityImmediate.CanReachImmediate(cell, target, map, PathEndMode.Touch, Pawn)) continue;
                best = score;
                destination = cell;
                if (score == 0) break;
            }
            return destination.IsValid;
        }

        private void FinishBlink(Thing struck)
        {
            if (!Pawn.Spawned || !Pawn.Drafted || Pawn.Downed || Pawn.InMentalState ||
                !Pawn.Awake() || Pawn.stances.FullBodyBusy || Pawn.WorkTagIsDisabled(WorkTags.Violent)) return;

            bool Ready(Thing t) => IsValidCombatTarget(t, 25.9f) && t is not Pawn { Downed: true } &&
                Pawn.CanReachImmediate(t, PathEndMode.Touch);
            Thing next = Ready(struck) ? struck :
                GenRadial.RadialDistinctThingsAround(Pawn.Position, Pawn.Map, 1.5f, true).FirstOrDefault(Ready);
            // Use an ordinary weapon swing, never clear an existing cooldown,
            // replace the player's job, or start a pursuit after the last kill.
            if (next != null) Pawn.meleeVerbs.TryMeleeAttack(next);
        }

        private bool TryBlink(Thing target, bool initial)
        {
            if (!IsValidCombatTarget(target, 25.9f))
            {
                if (initial) Messages.Message("目标必须是25.9格内的敌对作战单位或炮塔。", Pawn, MessageTypeDefOf.RejectInput);
                return false;
            }
            if (!initial && !CanAffordFollowUp(YunjianziSkills.BlinkStrike)) return false;
            if (!BlinkLanding(target, out IntVec3 destination))
            {
                if (initial) Messages.Message("敌人身旁没有能落脚出剑的空位。", Pawn, MessageTypeDefOf.RejectInput);
                return false;
            }
            if (!CastWithRobe(ElementCost(YunjianziSkills.BlinkStrike), initial)) return false;
            Map map = Pawn.Map;
            Vector3 originDrawPos = Pawn.DrawPos;
            Vector3 targetDrawPos = target.DrawPos;
            Pawn.Position = destination;
            if (Pawn.pather.Moving && Pawn.CurJobDef != JobDefOf.AttackMelee)
            {
                // Repath from the landing tile. StopDead alone strands a Goto job.
                Pawn.Drawer.tweener.Notify_Teleported();
                Pawn.pather.ResetToCurrentPosition();
            }
            else Pawn.Notify_Teleported(endCurrentJob: false);
            Pawn.rotationTracker.FaceTarget(new LocalTargetInfo(target));
            DamageInfo info = new DamageInfo(DamageDefOf.Cut, BlinkDamage, SwordArmorPenetration, -1f, Pawn, null, null, DamageInfo.SourceCategory.ThingOrUnknown);
            target.TakeDamage(info);
            if (HasSkill(YunjianziSkills.LightningEnchantment) && !target.Destroyed) ApplyLightning(target, SwordDamage * .75f);
            if (HasSkill(YunjianziSkills.ChainLightningEnchantment) && !target.Destroyed)
                ApplyChainLightning(target);
            blinkReadyTick = Find.TickManager.TicksGame + BlinkDelay;
            blinkEarliest = Find.TickManager.TicksGame + 30;
            YunjianziCombatEffects.ShowBlinkSlash(originDrawPos, targetDrawPos, Pawn.DrawPos, map);
            RiftFollow(originDrawPos,Pawn.DrawPos);
            if (HasSkill(YunjianziSkills.BlinkChain) && (target.Destroyed || (target is Pawn && ((Pawn)target).Dead)) && CanAffordFollowUp(YunjianziSkills.BlinkStrike))
            {
                Thing next = FindBlinkTarget(false);
                if (next != null && TryBlink(next, false)) return true;
            }
            FinishBlink(target);
            return true;
        }

        private Thing FindBlinkTarget(bool preferPawn)
        {
            if (!Pawn.Spawned || Pawn.Downed) return null;
            // Automatic scans and every chained kill share vanilla's attack
            // target cache instead of scanning the entire 25.9-cell disk.
            var candidates = Pawn.Map.attackTargetsCache.GetPotentialTargetsFor(Pawn);
            if (candidates.Count == 0) return null;
            return candidates.Select(entry => entry.Thing)
                .Where(t => IsValidCombatTarget(t, 25.9f) && t is not Pawn { Downed: true } && !t.Position.Fogged(Pawn.Map))
                .OrderBy(t => preferPawn && t is Building_Turret ? 1 : 0)
                .ThenBy(t => t.Position.DistanceToSquared(Pawn.Position))
                .FirstOrDefault(t => BlinkLanding(t, out _));
        }

        private void TryAutoBlink()
        {
            if (!autoBlink || Find.TickManager.TicksGame < blinkReadyTick || !CanAffordFollowUp(YunjianziSkills.BlinkStrike) ||
                Pawn == null || !Pawn.Spawned || Pawn.Map == null || Pawn.Downed || !Pawn.Drafted)
                return;

            Thing target = FindBlinkTarget(true);
            if (target != null)
                TryBlink(target, false);
        }

        public void ToggleAutoBlink()
        {
            autoBlink = !autoBlink;
            Messages.Message(autoBlink
                ? "缩地御剑已转为自行应敌：征召时会主动寻找目标。"
                : "缩地御剑已改回手动施展。",
                Pawn, autoBlink ? MessageTypeDefOf.PositiveEvent : MessageTypeDefOf.NeutralEvent, false);
        }

        public void OnShadowProjectileHit(Thing target, int shadowIndex, bool rainLanding = false)
        {
            if (target == null || target.Destroyed || (target is Pawn && ((Pawn)target).Dead)) return;
            // Only ordinary shadow damage scales down. Preserve full penetration so
            // armor does not discount the attack twice.
            DamageInfo info = new DamageInfo(DamageDefOf.Cut, rainLanding ? RainShadowDamage : ShadowDamage, SwordArmorPenetration, -1f, Pawn, null, null, DamageInfo.SourceCategory.ThingOrUnknown);
            if (HasSkill(YunjianziSkills.WindSign) && target is Pawn windVictim)
                PrepareWindSword(windVictim,ref info);
            var result = target.TakeDamage(info);
            if(result.totalDamageDealt>0) ShadowFollow(target);
            if(result.totalDamageDealt>0 && blinkReadyTick>Find.TickManager.TicksGame && ThreadPower(Stitch.LightningStep)>0)
            {
                int old=blinkReadyTick;
                blinkReadyTick=Math.Max(Math.Max(Find.TickManager.TicksGame,blinkEarliest),blinkReadyTick-RobePath.Rewind(ThreadPower(Stitch.LightningStep),6,180));
                if(blinkReadyTick<old)TraceWeave(Pawn,Stitch.LightningStep);
            }
            if (result.totalDamageDealt > 0 && target is Pawn windTarget && HasSkill(YunjianziSkills.WindSign))
                MarkBySword(windTarget);
            if (HasSkill(YunjianziSkills.ShadowAffixes) && !target.Destroyed && (!(target is Pawn) || !((Pawn)target).Dead))
            {
                Pawn pawnTarget = target as Pawn;
                if (pawnTarget != null && HasSkill(YunjianziSkills.SwordEnchantment)) ApplyControl(pawnTarget);
                while (shadowLightningReady.Count < ShadowCount) shadowLightningReady.Add(0);
                if (HasSkill(YunjianziSkills.LightningEnchantment) && Find.TickManager.TicksGame >= shadowLightningReady[shadowIndex])
                {
                    ApplyLightning(target, SwordDamage * .75f);
                    shadowLightningReady[shadowIndex] = Find.TickManager.TicksGame + 600;
                }
                if (HasSkill(YunjianziSkills.ChainLightningEnchantment)) ApplyChainLightning(target);
            }
        }

        public override void PostPreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
        {
            absorbed = false;
            if (!IsYunjianzi || Pawn == null || Pawn.Dead) return;
            if (AbsorbSuimingDamage(ref dinfo)) { absorbed = true; return; }
            if (WearingCloudSwordArray && dinfo.Def.harmsHealth && dinfo.Amount > 100f)
                dinfo.SetAmount(100f);
            int now = Find.TickManager.TicksGame;
            if (HasSkill(YunjianziSkills.DeathLock) && HoldingZhuxie && (now < deathLockUntil || (Pawn.health.summaryHealth.SummaryHealthPercent < .25f && now >= deathLockReadyTick)))
            {
                if (now >= deathLockUntil)
                {
                    deathLockUntil = now + 1200;
                    deathLockReadyTick = now + 60000;
                    Messages.Message("抱一守命！诛邪替你争来片刻生机，趁现在脱险。", Pawn, MessageTypeDefOf.PositiveEvent);
                }
                absorbed = true;
                return;
            }
            if (dinfo.Def.harmsHealth && dinfo.Amount > 0 && dinfo.Instigator?.HostileTo(Pawn) == true &&
                Sanyuan is { Active: true, CoverTicks: > 0 })
                dinfo.SetAmount(dinfo.Amount * .8f);
            RobeDefense(ref dinfo);
            if (ShieldMax > 0f && Shield > 0f && dinfo.Def.harmsHealth)
            {
                lastDamageTick = now;
                float amount = dinfo.Amount;
                float shieldBefore = Shield;
                if (Shield >= amount)
                {
                    Shield -= amount;
                    if (WearingCloudSwordArray) TriggerSwordWardBursts(shieldBefore, Shield);
                    absorbed = true;
                    if (Pawn.Spawned) FleckMaker.Static(Pawn.Position, Pawn.Map, FleckDefOf.PsycastAreaEffect, .35f);
                }
                else
                {
                    dinfo.SetAmount(amount - Shield);
                    Shield = 0f;
                    if (WearingCloudSwordArray) TriggerSwordWardBursts(shieldBefore, 0f);
                }
                if (Shield<=0f && RescueShield(now)) absorbed=true;
            }
        }

        private void TriggerSwordWardBursts(float before, float after)
        {
            float max = ShieldMax;
            if (max <= 0f || after >= before || Pawn == null || !Pawn.Spawned || Pawn.Map == null) return;
            float third = max / 3f;
            int crossed = Mathf.CeilToInt(Mathf.Clamp(before, 0f, max) / third) -
                Mathf.CeilToInt(Mathf.Clamp(after, 0f, max) / third);
            for (int i = 0; i < crossed; i++) BurstSwordWard();
        }

        private void BurstSwordWard()
        {
            Map map = Pawn.Map;
            bool swordArray = WearingCloudSwordArray;
            float radius = swordArray ? 5f : 3.9f;
            if(swordArray)map.GetComponent<ElementMotion>().Play(SpellShape.SwordWard,Pawn.DrawPos,2*radius,2*radius,32);
            int pushDistance = swordArray ? 4 : 2;
            float damage = (20f + Realm * 15f) * (swordArray ? 1.5f : 1f) * (1+.12f*ThreadPower(Stitch.Shatter));
            List<Thing> enemies = GenRadial.RadialDistinctThingsAround(Pawn.Position, map, radius, true)
                .Where(t => t != Pawn && t.Spawned && t.HostileTo(Pawn) &&
                    ((t is Pawn targetPawn && !targetPawn.Dead) || t is Building_Turret))
                .ToList();

            FleckMaker.Static(Pawn.Position, map, FleckDefOf.PsycastAreaEffect, swordArray ? 2.2f : 1.65f);
            FleckMaker.ThrowLightningGlow(Pawn.DrawPos, map, swordArray ? 2.8f : 2.1f);
            for (int index = 0; index < enemies.Count; index++)
            {
                Thing enemy = enemies[index];
                enemy.TakeDamage(new DamageInfo(DamageDefOf.Cut, damage, SwordArmorPenetration,
                    -1f, Pawn, null, null, DamageInfo.SourceCategory.ThingOrUnknown));
                Pawn enemyPawn = enemy as Pawn;
                if (enemyPawn == null || enemyPawn.Dead || !enemyPawn.Spawned) continue;

                int dx = Math.Sign(enemyPawn.Position.x - Pawn.Position.x);
                int dz = Math.Sign(enemyPawn.Position.z - Pawn.Position.z);
                if (dx == 0 && dz == 0)
                {
                    Rot4 fallback = new Rot4(index % 4);
                    dx = fallback.FacingCell.x;
                    dz = fallback.FacingCell.z;
                }
                IntVec3 direction = new IntVec3(dx, 0, dz);
                IntVec3 destination = enemyPawn.Position;
                for (int step = 1; step <= pushDistance; step++)
                {
                    IntVec3 candidate = enemyPawn.Position + direction * step;
                    if (!candidate.InBounds(map) || !candidate.Standable(map) || candidate.Fogged(map) ||
                        candidate.GetFirstPawn(map) != null) break;
                    destination = candidate;
                }
                if (destination == enemyPawn.Position) continue;
                Vector3 from = enemyPawn.DrawPos;
                enemyPawn.pather?.StopDead();
                enemyPawn.Position = destination;
                enemyPawn.Notify_Teleported(false, true);
                YunjianziCombatEffects.ShowKnockback(from, enemyPawn.DrawPos, map, Realm);
            }
        }

        public bool HoldingZhuxie { get { return Pawn != null && Pawn.equipment != null && Pawn.equipment.Primary != null && Pawn.equipment.Primary.def == YJZDefOf.YJZ_Weapon_Zhuxie; } }

        public void OnZhuxieHit(Pawn target)
        {
            OnSwordTouch(target);
            RobeStrike();
            if (target == null || target.Dead) return;
            if (HasSkill(YunjianziSkills.SwordEnchantment)) ApplyControl(target);
            if (HasSkill(YunjianziSkills.LightningEnchantment))
                ApplyLightning(target, SwordDamage * .75f);
            if (HasSkill(YunjianziSkills.ChainLightningEnchantment)) ApplyChainLightning(target);
            if (HasSkill(YunjianziSkills.SwordHealing))
                HealFromStrike();
        }

        private void ApplyControl(Pawn target)
        {
            if (target == null || target.Dead || target.health.hediffSet.HasHediff(YJZDefOf.YJZ_SwordControlImmunity)) return;
            YunjianziEmp.Apply(target, Pawn, 2.5f);
            if (target.Destroyed || target.Dead || !target.Spawned) return;
            if (target.stances != null && target.stances.stunner != null)
                target.stances.stunner.StunFor(target.RaceProps.IsMechanoid ? 75 : 30, Pawn);
            Hediff immune = HediffMaker.MakeHediff(YJZDefOf.YJZ_SwordControlImmunity, target);
            target.health.AddHediff(immune);
        }

        private void ApplyLightning(Thing target, float amount)
        {
            if (target == null || !target.Spawned) return;
            YunjianziCombatEffects.ShowLightningAt(target.Position, target.Map, Pawn,
                visualStrength: .7f, damage: amount,
                armorPenetration: HasSkill(YunjianziSkills.ArmorIgnore) ? 10f : .75f);
        }

        private void ApplyChainLightning(Thing firstTarget)
        {
            if (Pawn == null || Pawn.Map == null || firstTarget == null || firstTarget.Destroyed) return;
            Map map = Pawn.Map;
            List<Thing> struck = new List<Thing>();
            List<Vector3> arcPoints = new List<Vector3>();
            Thing current = firstTarget;

            // VPE's ChainBolt uses four bounces and a finite bounce range.
            // Keep that readable shape, but use our own low-damage effect so
            // this mod does not acquire a hard dependency on VPE/VEF.
            for (int jump = 0; jump < 5 && current != null; jump++)
            {
                struck.Add(current);
                arcPoints.Add(current.DrawPos);
                IntVec3 hitCell = current.Position;
                YunjianziEmp.Apply(current, Pawn, YunjianziEmp.ChainDamage);
                if (!current.Destroyed && current.Spawned && (!(current is Pawn hitPawn) || !hitPawn.Dead))
                    current.TakeDamage(new DamageInfo(YJZDefOf.YJZ_ShenxiaoLightning,
                    SwordDamage * .15f, .35f, -1f, Pawn,
                    null, null, DamageInfo.SourceCategory.ThingOrUnknown));

                current = GenRadial.RadialDistinctThingsAround(hitCell, map, 6.9f, true)
                    .Where(t => t != null && t.Spawned && !struck.Contains(t) && t.HostileTo(Pawn) &&
                        ((t is Pawn && !((Pawn)t).Dead) || t is Building_Turret))
                    .OrderBy(t => t.Position.DistanceToSquared(hitCell))
                    .FirstOrDefault();
            }

            YunjianziPurpleLightning.Chain(arcPoints, map, realm: Realm);
        }

        private void UpdateSwordHeartClarity()
        {
            if (Pawn.health == null) return;
            Hediff clarity = Pawn.health.hediffSet.GetFirstHediffOfDef(YJZDefOf.YJZ_SwordHeartClarity);
            bool shouldHave = HoldingZhuxie && Pawn.story != null && Pawn.story.traits != null &&
                Pawn.story.traits.HasTrait(YJZDefOf.YJZ_Trait_CloudseaSwordHeart);
            if (shouldHave && clarity == null)
                Pawn.health.AddHediff(HediffMaker.MakeHediff(YJZDefOf.YJZ_SwordHeartClarity, Pawn));
            else if (!shouldHave && clarity != null)
                Pawn.health.RemoveHediff(clarity);
        }

        private void HealFromStrike()
        {
            Hediff_Injury injury = Pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h => h.Severity > 0f).OrderByDescending(h => h.BleedRate).ThenByDescending(h => h.Severity).FirstOrDefault();
            if (injury != null) injury.Heal(Mathf.Min(3f, injury.Severity));
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref volleyTarget,"yjzVolleyTarget",-1);
            Scribe_Values.Look(ref volleyShooter,"yjzVolleyShooter",-1);
            Scribe_Values.Look(ref volleyAt,"yjzVolleyTick");
            Scribe_Deep.Look(ref swordBook,"yjzSwordBook");
            Scribe_Values.Look(ref energy, "yjz_energy", -1f);
            Scribe_Values.Look(ref rallyReady,"yjzSanyuanRallyReady");
            Scribe_Values.Look(ref exchangeReady,"yjzExchangeReady");
            Scribe_Values.Look(ref wardReady,"yjzWardReady");
            Scribe_Values.Look(ref chargeReady,"yjzChargeReady");
            Scribe_Values.Look(ref shield, "yjz_shield", -1f);
            Scribe_Values.Look(ref lastDamageTick, "yjz_lastDamageTick", -99999);
            Scribe_Values.Look(ref blinkReadyTick, "yjz_blinkReadyTick", 0);
            Scribe_Values.Look(ref lastZhuxieSlashVariant, "yjz_lastZhuxieSlashVariant", -1);
            Scribe_Values.Look(ref autoBlink, "yjz_autoBlink", false);
            Scribe_Values.Look(ref swordRainReadyTick, "yjz_swordRainReadyTick", 0);
            Scribe_Values.Look(ref swordRainCharges, "yjz_swordRainCharges", -1);
            Scribe_Values.Look(ref swordRainNextChargeTick, "yjz_swordRainNextChargeTick", 0);
            Scribe_Values.Look(ref rainEarliest, "yjz_robeRainEarliest");
            Scribe_Values.Look(ref blinkEarliest, "yjz_robeBlinkEarliest");
            Scribe_Values.Look(ref pureSuppressedUntil, "yjz_robePureSuppressedUntil");
            Scribe_Values.Look(ref robeRecoveryBudget, "yjz_robeRecoveryBudget");
            Scribe_Values.Look(ref issuedShenjiCores, "yjz_issuedShenjiCores", -1);
            ExposeQilinSummonData();
            Scribe_Values.Look(ref deathLockUntil, "yjz_deathLockUntil", 0);
            Scribe_Values.Look(ref deathLockReadyTick, "yjz_deathLockReadyTick", 0);
            Scribe_Collections.Look(ref shadowLightningReady, "yjz_shadowLightningReady", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && shadowLightningReady == null)
                shadowLightningReady = new List<int> { 0, 0, 0, 0, 0, 0, 0, 0 };
            ExposeArrayData();
            ExposeBreakthroughData();
            ExposeSkillTreeData();
            ExposeCastPreferences();
            ExposeSuiming();
            ExposeHoly();
            ExposeWater();
            ExposeWind();
        }
    }

    public sealed class CommandYunjianziBlink : Command_Action
    {
        public CompYunjianziCultivation comp;

        public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
        {
            Event current = Event.current;
            bool rightClicked = current != null && current.type == EventType.MouseDown && current.button == 1 &&
                new Rect(topLeft.x, topLeft.y, GetWidth(maxWidth), 75f).Contains(current.mousePosition);

            GizmoResult result = base.GizmoOnGUI(topLeft, maxWidth, parms);
            if (!rightClicked || comp == null) return result;

            comp.ToggleAutoBlink();
            current.Use();
            return new GizmoResult(GizmoState.Interacted, current);
        }
    }

    [DefOf]
    public static class YJZDefOf
    {
        public static ThingDef YJZ_PawnFlyer_SwordRain;
        public static ThingDef YJZ_Thing_SwordRainEcho;
        public static FleckDef YJZ_Fleck_SwordRainAura;
        public static FleckDef YJZ_Fleck_SwordRainBurstA;
        public static FleckDef YJZ_Fleck_SwordRainBurstB;
        public static HediffDef YJZ_Identity_Yunjianzi;
        public static HediffDef YJZ_CultivationRealm;
        public static HediffDef YJZ_SwordControlImmunity;
        public static HediffDef YJZ_SwordHeartClarity;
        public static DamageDef YJZ_ShenxiaoLightning;
        public static DamageDef YJZ_ThunderSpearBlast;
        public static DamageDef YJZ_ZhuxieBuildingCut;
        public static TraitDef YJZ_Trait_CloudseaSwordHeart;
        public static TimeAssignmentDef YJZ_Cultivate;
        public static JobDef YJZ_Meditate;
        public static JobDef YJZ_ReadBoundScroll;
        public static JobDef YJZ_Breakthrough;
        public static ThingDef YJZ_Item_BoundImmortalScroll;
        public static BackstoryDef YJZ_Backstory_Childhood;
        public static BackstoryDef YJZ_Backstory_Adulthood;
        public static ThingDef YJZ_Weapon_Zhuxie;
        public static ThingDef YJZ_Apparel_YunjianRobe;
        public static ThingDef YJZ_Item_CloudBrocade;
        public static ThingDef YJZ_Item_FoldedCloudRobe;
        public static ThingDef YJZ_Apparel_CloudSwordArray;
        public static ThingDef YJZ_Apparel_JiuxiaoXianxu;
        public static ThingDef YJZ_Projectile_SwordShadow;
        public static ThingDef YJZ_Thing_SwordRain;
        public static ThingDef YJZ_Effect_LightningChain;
        public static ThingDef YJZ_Projectile_ThunderSpear;
        public static ThingDef YJZ_Effect_ThunderSpearAnchor;
        public static FleckDef YJZ_Fleck_SwordShadowAfterimage;
        public static FleckDef YJZ_Fleck_QilinThunderClawA;
        public static FleckDef YJZ_Fleck_QilinThunderClawB;
        public static FleckDef YJZ_Fleck_SwordShadowCloudWake;
        public static FleckDef YJZ_Fleck_BlinkSlash;
        public static FleckDef YJZ_Fleck_ZhuxieSlashA;
        public static FleckDef YJZ_Fleck_ZhuxieSlashB;
        public static FleckDef YJZ_Fleck_SwordRainBlade;
        public static FleckDef YJZ_Fleck_SwordRainImpact;
        public static FleckDef YJZ_Fleck_ArrayWarpA;
        public static FleckDef YJZ_Fleck_ArrayWarpB;
        public static PawnKindDef YJZ_Shenji;
        public static PawnKindDef YJZ_Shenji_Lingwei;
        public static PawnKindDef YJZ_Shenji_Tianjiang;
        public static PawnKindDef YJZ_SkyWyvern_Purple;
        public static PawnKindDef YJZ_SkyWyvern_Golden;
        public static PawnKindDef YJZ_SkyWyvern_Spirit;
        public static HediffDef YJZ_SkyWyvernAcceleration;
        public static HediffDef YJZ_QilinBattleRoar;
        public static HediffDef YJZ_SkyWyvernRegeneration;
        public static ThingDef YJZ_Weapon_Shenji_Assault;
        public static ThingDef YJZ_Weapon_Shenji_Gatling;
        public static ThingDef YJZ_Weapon_Shenji_Gauss;
        public static ThingDef YJZ_Weapon_Shenji_Legendary;
        public static ThingDef YJZ_Apparel_ShenjiArmor_Base;
        public static ThingDef YJZ_Apparel_ShenjiArmor_Intermediate;
        public static ThingDef YJZ_Apparel_ShenjiArmor_Final;
        public static ThingDef YJZ_Apparel_ShenjiVisor;
        public static ThingDef YJZ_Apparel_JiuxiaoImmortalCrown;
        public static ThingDef Milian_Lining;
        public static ThingDef Milira_FeatherThread;
        public static ThingDef YJZ_Projectile_ShenjiLaser;
        public static ThingDef YJZ_Projectile_ShenjiChainLaser;
        public static HediffDef YJZ_ShenjiArmor_Base;
        public static HediffDef YJZ_ShenjiArmor_Intermediate;
        public static HediffDef YJZ_ShenjiArmor_Final;
        public static HediffDef YJZ_Hediff_CloudCommandChip;
        public static ThingDef YJZ_MilianFitting_CloudCommandChip;
        public static PawnKindDef YJZ_ThunderBeast;
        // Optional in the frozen 1.6 content branch; do not produce missing-Def
        // errors if the common sources are built against that branch later.
        public static PawnKindDef YJZ_ThunderBeast_Weak => DefDatabase<PawnKindDef>.GetNamedSilentFail("YJZ_ThunderBeast_Weak");
        public static PawnKindDef YJZ_ThunderBeast_Strong => DefDatabase<PawnKindDef>.GetNamedSilentFail("YJZ_ThunderBeast_Strong");
        static YJZDefOf() { DefOfHelper.EnsureInitializedInCtor(typeof(YJZDefOf)); }
    }

    internal static class YunjianziCombatEffects
    {
        public static void ShowLightning(Thing target, Pawn caster = null, float paidLightningCost = 0f)
        {
            if (target == null || !target.Spawned || target.Map == null) return;
            ShowLightningAt(target.Position, target.Map, caster, paidLightningCost, .7f);
        }

        public static void ShowLightningAt(IntVec3 cell, Map map, Pawn caster = null, float paidLightningCost = 0f,
            float visualStrength = 1f, float damage = -1f, float armorPenetration = .75f,
            float radius = YunjianziLightningDamage.MinimumRadius)
        {
            if (map == null || !cell.InBounds(map)) return;
            YunjianziPurpleLightning.Strike(cell, map, visualStrength, caster, damage, armorPenetration, radius);
            ChargeSwordWardFromLightning(caster);
            ThunderBeastUtility.TrySummon(caster, cell, map, false, paidLightningCost);
        }

        public static void ChargeSwordWardFromLightning(Pawn caster)
        {
            CompYunjianziCultivation cultivation = caster == null
                ? null
                : caster.TryGetComp<CompYunjianziCultivation>();
            if (cultivation == null || !cultivation.WearingJiuxiaoXianxu || cultivation.ShieldMax <= 0f) return;
            cultivation.Shield += Mathf.Max(10f, cultivation.ShieldMax * .005f);
        }

        public static void ShowBlinkSlash(Vector3 origin, Vector3 target, Vector3 destination, Map map)
        {
            if (map == null) return;
            Vector3 direction = target - origin;
            direction.y = 0f;
            float angle = direction.sqrMagnitude < .001f ? 0f : Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

            YunjianziPurpleLightning.Glow(origin, map, .78f, SwordPalette.Cyan);
            FleckMaker.Static(destination.ToIntVec3(), map, FleckDefOf.PsycastSkipOuterRingExit, .85f);

            FleckCreationData slash = FleckMaker.GetDataStatic(target, map, YJZDefOf.YJZ_Fleck_BlinkSlash, 1.18f);
            slash.rotation = angle + 90f;
            map.flecks.CreateFleck(slash);

            MapComponent_CloudCuts.Play(map, origin, target, 1.24f);
            int count = Mathf.Clamp(Mathf.CeilToInt(direction.magnitude / 1.7f), 1, 7);
            for (int i = 1; i <= count; i++)
            {
                Vector3 point = Vector3.Lerp(origin, target, i / (count + 1f));
                FleckCreationData wake = FleckMaker.GetDataStatic(point, map, YJZDefOf.YJZ_Fleck_SwordShadowAfterimage, .65f + i * .055f);
                wake.rotation = angle;
                map.flecks.CreateFleck(wake);
            }
            SwordPalette.Sparks(target, map);
            YunjianziPurpleLightning.Glow(target, map, 1.1f, SwordPalette.Cyan);
        }

        public static void ShowThunderStep(Vector3 origin, Vector3 destination, Map map, int realm)
        {
            if (map == null) return;
            YunjianziPurpleLightning.Glow(origin, map, 1.7f, realm);
            YunjianziPurpleLightning.Arc(origin, destination, map, 1.1f, realm);
            YunjianziPurpleLightning.Burst(destination, map, 1.25f, realm);
        }

        public static void ShowKnockback(Vector3 origin, Vector3 destination, Map map, int realm = 3)
        {
            if (map == null) return;
            Vector3 delta = destination - origin;
            delta.y = 0f;
            float angle = delta.sqrMagnitude < .001f ? 0f : Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
            for (int i = 0; i <= 4; i++)
            {
                Vector3 point = Vector3.Lerp(origin, destination, i / 4f);
                FleckCreationData arc = FleckMaker.GetDataStatic(point, map, YJZDefOf.YJZ_Fleck_ArrayWarpB, .42f + i * .08f);
                arc.rotation = angle + 90f;
                arc.instanceColor = LightningPalette.TextureTint(realm);
                map.flecks.CreateFleck(arc);
            }
            YunjianziPurpleLightning.Glow(destination, map, 1.1f, realm);
        }
    }

    internal static class YunjianziRealmUtility
    {
        public static int RealmOf(Pawn pawn)
        {
            CompYunjianziCultivation comp = pawn == null ? null : pawn.TryGetComp<CompYunjianziCultivation>();
            return comp != null && comp.IsYunjianzi ? comp.Realm : 0;
        }
    }

    public sealed class ThoughtWorker_YunjianziSpiritualCirculation : ThoughtWorker
    {
#if NET10_0_OR_GREATER
        // Read only while displaying the thought. Its stage and mood stay realm-based.
        public override string PostProcessDescription(Pawn pawn, string description) =>
            base.PostProcessDescription(pawn, CloudJournal.Impression(pawn) ?? description);
#endif

        protected override ThoughtState CurrentStateInternal(Pawn pawn)
        {
            int realm = YunjianziRealmUtility.RealmOf(pawn);
            return realm <= 0 ? ThoughtState.Inactive : ThoughtState.ActiveAtStage(realm - 1);
        }
    }

    internal static class YunjianziNeedUtility
    {
        // Verse.Need keeps its owner in a protected field. Cache a strongly typed
        // accessor once instead of constructing a Traverse on every need tick.
        private static readonly AccessTools.FieldRef<Need, Pawn> PawnRef =
            AccessTools.FieldRefAccess<Need, Pawn>("pawn");

        internal static Pawn PawnOf(Need need) => need == null ? null : PawnRef(need);
        internal const float Floor=.70f;

        internal static void RaiseToFloor(Need need)
        {
            if(need!=null && need.CurLevelPercentage<Floor)need.CurLevelPercentage=Floor;
        }

        // Replenishing the full 30% headroom grants up to 5% recreation.
        internal static void Enjoy(Pawn pawn,float gain,JoyKindDef kind)
        {
            if(gain>0f) pawn.needs?.joy?.GainJoy(Mathf.Min(gain,1f-Floor)/6f,kind);
        }
    }

    [HarmonyPatch(typeof(Need),"set_CurLevel")]
    internal static class Patch_Yunjianzi_FastingFloor
    {
        private static void Prefix(Need __instance,ref float __0)
        {
            if(__instance is not Need_Food && __instance is not Need_Rest)return;
            Pawn pawn=YunjianziNeedUtility.PawnOf(__instance);
            if(YunjianziRealmUtility.RealmOf(pawn)>=3)
                __0=Mathf.Max(__0,__instance.MaxLevel*YunjianziNeedUtility.Floor);
        }
    }

    [HarmonyPatch(typeof(Thing),nameof(Thing.Ingested))]
    internal static class Patch_Yunjianzi_EnjoyFood
    {
        private static void Postfix(Thing __instance,Pawn __0,float __result)
        {
            if(__result<=0f || __instance.def.IsDrug || __0?.needs?.food is not Need_Food food ||
                YunjianziRealmUtility.RealmOf(__0)<3 || food.MaxLevel<=0f)return;
            // Ingested returns nutrition before the caller adds it to the food need.
            float gain=Mathf.Min(__result/food.MaxLevel,1f-food.CurLevelPercentage);
            YunjianziNeedUtility.Enjoy(__0,gain,JoyKindDefOf.Gluttonous);
        }
    }

    [HarmonyPatch(typeof(Need_Rest),nameof(Need_Rest.NeedInterval))]
    internal static class Patch_Yunjianzi_EnjoySleep
    {
        private static void Prefix(Need_Rest __instance,out float __state)
        {
            __state=-1f;
            if(!__instance.Resting)return;
            Pawn pawn=YunjianziNeedUtility.PawnOf(__instance);
            if(YunjianziRealmUtility.RealmOf(pawn)>=3 && !pawn.Awake())
                __state=Mathf.Max(__instance.CurLevelPercentage,YunjianziNeedUtility.Floor);
        }

        private static void Postfix(Need_Rest __instance,float __state)
        {
            if(__state<0f)return;
            YunjianziNeedUtility.Enjoy(YunjianziNeedUtility.PawnOf(__instance),
                __instance.CurLevelPercentage-__state,JoyKindDefOf.Meditative);
        }
    }

    [HarmonyPatch(typeof(Need_Food), "get_FoodFallPerTick")]
    internal static class Patch_NeedFood_YunjianziCultivation
    {
        private static readonly float[] Factors = { 1f, .90f, .75f };

        private static void Postfix(Need_Food __instance, ref float __result)
        {
            Pawn pawn = YunjianziNeedUtility.PawnOf(__instance);
            int realm = YunjianziRealmUtility.RealmOf(pawn);
            if (realm > 0) __result *= Factors[Math.Min(realm, Factors.Length-1)];
        }
    }

    [HarmonyPatch(typeof(Need_Rest), "get_RestFallPerTick")]
    internal static class Patch_NeedRest_YunjianziCultivation
    {
        private static readonly float[] Factors = { 1f, .95f, .85f };

        private static void Postfix(Need_Rest __instance, ref float __result)
        {
            Pawn pawn = YunjianziNeedUtility.PawnOf(__instance);
            int realm = YunjianziRealmUtility.RealmOf(pawn);
            if (realm > 0) __result *= Factors[Math.Min(realm, Factors.Length-1)];
        }
    }

    [HarmonyPatch(typeof(Pawn), "PostApplyDamage")]
    internal static class Patch_Pawn_PostApplyDamage_Yunjianzi
    {
        private static bool applyingPassive;
        private static void Postfix(Pawn __instance, DamageInfo dinfo, float __1)
        {
            if (__1<=0 || applyingPassive || __instance == null || dinfo.Weapon != YJZDefOf.YJZ_Weapon_Zhuxie) return;
            Pawn attacker = dinfo.Instigator as Pawn;
            CompYunjianziCultivation comp = attacker == null ? null : attacker.TryGetComp<CompYunjianziCultivation>();
            if (comp == null || !comp.IsYunjianzi || !comp.HoldingZhuxie) return;
            try { applyingPassive = true; comp.OnZhuxieHit(__instance); }
            finally { applyingPassive = false; }
        }
    }

    /// <summary>
    /// Play Zhuxie's cultivated sword-light at the start of every real melee
    /// cast, so misses and dodges still visibly read as committed slashes.
    /// </summary>
    [HarmonyPatch(typeof(Verb), "TryCastNextBurstShot")]
    internal static class Patch_Verb_TryCastNextBurstShot_ZhuxieSlash
    {
        private static void Prefix(Verb __instance)
        {
            if (__instance == null || __instance.EquipmentSource == null ||
                __instance.EquipmentSource.def != YJZDefOf.YJZ_Weapon_Zhuxie ||
                __instance.verbProps == null || !__instance.verbProps.IsMeleeAttack) return;
            Pawn attacker = __instance.CasterPawn;
            Thing target = __instance.CurrentTarget.Thing;
            CompYunjianziCultivation cultivation = attacker == null
                ? null
                : attacker.TryGetComp<CompYunjianziCultivation>();
            if (cultivation == null || !cultivation.IsYunjianzi || cultivation.Realm < 1 ||
                target == null || !attacker.Spawned || target.Map != attacker.Map) return;

            cultivation.PlayZhuxieSlash(target.DrawPos);
        }
    }

    [HarmonyPatch(typeof(Thing), "TakeDamage")]
    internal static class Patch_Thing_TakeDamage_ZhuxieScaling
    {
        private static bool Prefix(Thing __instance, ref DamageInfo dinfo)
        {
            Pawn target = __instance as Pawn;
            Pawn attacker = dinfo.Instigator as Pawn;
            CompYunjianziCultivation attackerComp = attacker == null ? null : attacker.TryGetComp<CompYunjianziCultivation>();
            if ((dinfo.Def == YJZDefOf.YJZ_ShenxiaoLightning || dinfo.Def == YJZDefOf.YJZ_ThunderSpearBlast) &&
                attackerComp?.WearingJiuxiaoXianxu == true)
                dinfo.SetAmount(dinfo.Amount * 2f);

            CompYunjianziCultivation targetComp = target == null ? null : target.TryGetComp<CompYunjianziCultivation>();
            if (dinfo.Def.harmsHealth && targetComp?.WearingJiuxiaoXianxu == true)
                dinfo.SetAmount(dinfo.Amount * .5f);

            if (dinfo.Weapon != YJZDefOf.YJZ_Weapon_Zhuxie) return true;
            CompYunjianziCultivation comp = attacker == null ? null : attacker.TryGetComp<CompYunjianziCultivation>();
            if (comp == null || !comp.IsYunjianzi || !comp.HoldingZhuxie) return true;
            dinfo.SetAmount(dinfo.Amount * (comp.SwordDamage / 25f) * comp.RobeHitFactor(__instance));
            // Buildings receive only the cultivated sword edge: no lightning
            // or other OnZhuxieHit pawn effects. Passable buildings take x4;
            // impassable buildings such as walls take x6 through DamageDef.
            if (__instance.def.category == ThingCategory.Building)
                dinfo.Def = YJZDefOf.YJZ_ZhuxieBuildingCut;
            if (comp.HasSkill(YunjianziSkills.ArmorIgnore) || (comp.Seal(5) && comp.Blade.path.chain==2 && target!=null)) dinfo.SetIgnoreArmor(true);
            return true;
        }
    }

    [HarmonyPatch(typeof(VerbProperties), nameof(VerbProperties.AdjustedCooldownTicks),
        new Type[] { typeof(Verb), typeof(Pawn) })]
    internal static class Patch_VerbProperties_AdjustedCooldownTicks_Zhuxie
    {
        private static void Postfix(Verb ownerVerb, Pawn attacker, ref int __result)
        {
            if (ownerVerb == null || ownerVerb.EquipmentSource == null ||
                ownerVerb.EquipmentSource.def != YJZDefOf.YJZ_Weapon_Zhuxie) return;
            CompYunjianziCultivation comp = attacker == null
                ? null
                : attacker.TryGetComp<CompYunjianziCultivation>();
            if (comp == null || !comp.IsYunjianzi || !comp.HoldingZhuxie) return;

            // Preserve every external cooldown multiplier already applied by
            // vanilla while replacing Zhuxie's two-second base interval with
            // its current realm interval.
            __result = Mathf.Max(1, Mathf.RoundToInt(__result * (comp.SwordCooldown / 2f)));
        }
    }
}
