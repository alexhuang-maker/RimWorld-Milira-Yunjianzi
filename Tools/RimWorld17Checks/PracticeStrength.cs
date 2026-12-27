using System;
using System.Linq;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        internal void ResetRecoveryProbe()
        {
            lastDamageTick=GenTicks.TicksGame-1300;
            zuowangTicks=insightTicks=0;
            Pawn.mindState.enemyTarget=null;
        }
        internal string[] StrengthDescriptions() => YunjianziSkills.All.Select(node => node.Description)
            .Concat(new[] { SwordRainDescription, BlinkDescription }).ToArray();

        internal float[] StrengthProbe() => new[]{SwordDamage, MeleeEdge, BlinkOpening, BlinkDamage,
            ShadowDamage, RainShadowDamage, OrderDamage, ThingYunjianziThunderSpear.UnitDamage(Realm),
            ThingYunjianziThunderSpear.DamageAtRealm(Realm)};
    }

    internal static partial class PracticeRuntime
    {
        static bool StrengthAudit()
        {
            if(phase==0){
                if(System.IO.File.Exists(System.IO.Path.Combine(Folder,"Saves","PracticeBladeLoadout.rws"))){
                    Reload(5400,"PracticeBladeLoadout");return false;
                }
                // A new map also works when an old training save references retired mod defs.
                Setup();
                WardRealm(4);
                c.AddCultivation(2800f,false);
                Perk(YunjianziSkills.SummonZhuxie);
                Perk(YunjianziSkills.SwordWard);
                pawn.equipment.DestroyAllEquipment();
                pawn.equipment.AddEquipment(ShareGear("YJZ_Weapon_Zhuxie"));
                c.Energy=c.EnergyMax;
                Check(c.Realm==4 && c.EnergyMax<c.RealmEnergyCap,"fresh training map with room to cultivate");
            }
            if(phase==5401){
                if(frame==18)UnityEngine.ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Folder,"strength-menu.png"));
                return frame>=32;
            }
            Bind();
            var s=YunjianziStrength.Settings;
            var mod=LoadedModManager.GetMod<YunjianziLegacyDefLoader>();
            Check(!string.IsNullOrEmpty(mod.SettingsCategory()) && s==mod.GetSettings<YunjianziStrengthSettings>(),"native mod menu and shared settings");
            const int pctDefault=YunjianziStrengthSettings.DefaultPercent;
            const float scale=pctDefault/100f;
            const float damageScale=YunjianziStrengthSettings.DefaultDamagePercent/100f;
            Check(new YunjianziStrengthSettings() is {recovery:30,practice:30,pool:30,damage:40},"damage defaults to 40%, other defaults to 30%");
            var seat=cushion.TryGetComp<CompYunjianziMeditationSeat>();
            float energy=c.Energy, max=c.EnergyMax, cap=c.RealmEnergyCap, shield=c.ShieldMax;
            int charge=c.ElementCost(YunjianziSkills.SwordRain);
            var sword=c.Blade.path.picks.ToArray();var robe=c.WornRobe.Active.picks.ToArray();
            c.ResetRecoveryProbe();
            s.SetAll(100);
            float pill=c.PillGain, factor=c.RobeEnergyRecoveryFactor*c.CloudSwordArrayRecoveryFactor;
            var reference=c.StrengthProbe();
            float cultivation=c.PracticeRate(seat.TotalRecoveryFactor), kills=c.CultivationGainPerHour;
            float forecast=c.PracticeHours(180f,seat.TotalRecoveryFactor,0);
            bool Close(float a,float b)=>Math.Abs(a-b)<.001f;
            s.ResetDefaults();
            Check(c.Energy==energy && c.EnergyMax==max && c.RealmEnergyCap==cap && c.ShieldMax==shield &&
                c.PillGain==pill && c.ElementCost(YunjianziSkills.SwordRain)==charge &&
                c.Blade.path.picks.SequenceEqual(sword) && c.WornRobe.Active.picks.SequenceEqual(robe) &&
                c.RobeEnergyRecoveryFactor*c.CloudSwordArrayRecoveryFactor==factor,
                $"stored energy {energy}, max {max}, cap {cap}, shields, pill, skill cost, picks and equipment x{factor} unchanged");
            Check(reference.Zip(c.StrengthProbe(),(a,b)=>Close(a*damageScale,b)).All(x=>x),"sword, blink, shadows, order and spear scaled once to 40%");
            Check(Close(c.PracticeRate(seat.TotalRecoveryFactor),cultivation*scale) && Close(c.CultivationGainPerHour,kills*scale) &&
                Close(c.PracticeHours(180f,seat.TotalRecoveryFactor,0),forecast/scale),"cultivation, kills and forecast");
            var descriptions=c.StrengthDescriptions();
            Check(descriptions.All(text=>!string.IsNullOrWhiteSpace(text) &&
                    !System.Text.RegularExpressions.Regex.IsMatch(text,@"\d\s*点(?:基础|切割|圣光|实际)?(?:伤害|剑伤|风伤|冲击)")) &&
                YunjianziSkills.Get(YunjianziSkills.FireVolley).Description.Contains("造成伤害") &&
                YunjianziSkills.Get(YunjianziSkills.Wave).Description.Contains("4.5秒"),
                $"{descriptions.Length} skill and combat descriptions omit damage amounts and retain timing");
            s.damage=100;
            Check(descriptions.SequenceEqual(c.StrengthDescriptions()) && c.SwordDamage==reference[0] &&
                Close(c.CultivationGainPerHour,kills*scale),"damage slider independent of cultivation and descriptions");

            foreach(bool drafted in new[]{false,true}){
                pawn.drafter.Drafted=drafted;
                float[] Rates(int pct){
                    s.recovery=pct;
                    c.Energy=max*.45f;
                    float passive=c.PassivePerSecond;
                    float Gain(Action tick){
                        c.Energy=max*.45f;
                        float before=c.Energy;
                        tick();
                        c.Energy+=max*passive;
                        return c.Energy-before;
                    }
                    return new[]{passive*max,Gain(()=>c.MeditateForTicks(60,seat)),Gain(()=>c.PlayZitherForTicks(60))};
                }
                var full=Rates(100);var reduced=Rates(pctDefault);
                Check(full.Zip(reduced,(a,b)=>a>0 && Close(a*scale,b)).All(x=>x),
                    $"drafted={drafted} passive, seated, zither {string.Join("/",full)} -> {string.Join("/",reduced)}");
            }
            c.Energy=c.EnergyMax;
            c.MeditateForTicks(GenDate.TicksPerHour,seat);
            Check(Close(c.EnergyMax-max,cultivation*scale) && c.Energy==c.EnergyMax,"one real hour of full-energy practice");
            const string id="YJZ_Building_SpiritConvergencePool";
            var pool=Place<Building>(id,1,-7);
            var power=pool.TryGetComp<CompPowerPlant>();
            power.UpdateDesiredPowerOutput();power.PowerOn=true;
            var spring=pool.TryGetComp<CompJadeSpring>();
            Check(spring.Online,"online spring");
            spring.reserve=120;
            for(int i=0;i<10;i++)spring.GatherSpirit();
            Check(Close(spring.reserve,126f) && spring.SpiritReadout.Contains("积蓄 6"),"pool gains 6 per hour at 30%");
            s.pool=100;
            for(int i=0;i<10;i++)spring.GatherSpirit();
            Check(Close(spring.reserve,146f) && CompJadeSpring.ReserveMax==1200 && spring.SpiritReadout.Contains("积蓄 20"),"pool gains 20 per hour at 100%, same cap");

            s.damage=75;s.recovery=125;s.practice=60;s.pool=85;
            mod.WriteSettings();
            var read=LoadedModManager.ReadModSettings<YunjianziStrengthSettings>(mod.Content.FolderName,mod.GetType().Name);
            Check(read.damage==75 && read.recovery==125 && read.practice==60 && read.pool==85,"four percentages persist independently");
            s.damage=30;mod.WriteSettings();
            read=LoadedModManager.ReadModSettings<YunjianziStrengthSettings>(mod.Content.FolderName,mod.GetType().Name);
            Check(read.damage==30 && read.practice==60,"explicit 30% damage persists");
            s.ResetDefaults();mod.WriteSettings();
            read=LoadedModManager.ReadModSettings<YunjianziStrengthSettings>(mod.Content.FolderName,mod.GetType().Name);
            Check(read is {recovery:30,practice:30,pool:30,damage:40},"default settings reload at 40% damage and 30% recovery, practice and pool");
            var machine=mech.TryGetComp<CompYunjianziShenji>();
            Check(machine!=null && YunjianziStrength.IsUnitAttack(mech,machine,
                new DamageInfo(DamageDefOf.Bullet,12f,0,-1,mech,null,Def("YJZ_Weapon_Shenji_Gatling"))) &&
                !YunjianziStrength.IsUnitAttack(mech,machine,new DamageInfo(DamageDefOf.Cut,18f,.8f,-1,mech)) &&
                !YunjianziStrength.IsUnitAttack(pawn,null,new DamageInfo(DamageDefOf.Cut,30f,.8f,-1,pawn)) &&
                !YunjianziStrength.IsUnitAttack(pawn,null,new DamageInfo(DamageDefOf.Bullet,12f,0,-1,pawn,null,Def("Gun_AssaultRifle"))),
                "unit weapons scaled separately from flat affixes and ordinary firearms");
            Find.WindowStack.Add(new Dialog_ModSettings(mod));
            phase=5401;frame=0;return false;
        }
    }
}
