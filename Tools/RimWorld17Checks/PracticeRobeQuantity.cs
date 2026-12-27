using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal sealed partial class RobeWindow
    {
        internal int TestQuantity => quantity;
        internal void SelectSilver()
        {
            Reload();
            SelectStock(stock.Single(s=>s.Def==ThingDefOf.Silver));
        }
    }

    // -YJZPracticeAudit -YJZRobeQuantity, disposable test profile only.
    internal static partial class PracticeRuntime
    {
        static RobeWindow quantityBook;
        static string inputAction;
        static int inputStep;
        static readonly (string action,int step,int expected)[] quantityCases={
            ("+1",1,1),("+10",10,11),("-10",10,1),("-1",1,0),
            ("+100",100,100),("+100",100,200),("+100",100,300),("+100",100,400),("+100",100,500),
            ("+1000",1000,1250),("-1000",1000,250),("-1000",1000,0),
            ("最大",1,1250),("清零",1,0),("key5",1,5),("key0",1,50),("key0",1,500),
            ("-100",100,400),("=",1,0),("=99999",1,1250),("=500",1,500),
            ("吸收 × 500",1,500),("吸收 × 500",1,500)
        };

        // Inject the button result or edited text at the GUI boundary. The game's
        // key bindings, numeric parsing, quote, confirmation and consumption run normally.
        static void QuantityKeys(out (EventModifiers,bool) __state)
        {
            var e=Event.current;
            __state=(e.modifiers,e.shift);
            e.shift=inputStep is 100 or 1000;
            e.modifiers=(inputStep is 10 or 1000 ? EventModifiers.Control : 0) |
                (inputStep is 100 or 1000 ? EventModifiers.Shift : 0);
        }
        static void RestoreQuantityKeys((EventModifiers,bool) __state)=>(Event.current.modifiers,Event.current.shift)=__state;
        static void QuantityButton(string name,bool enabled,ref bool __result)
        {
            if(enabled && inputAction==name && Event.current.type==EventType.Repaint)
            {
                __result=true;
                inputAction=null;
            }
        }
        static void QuantityDigit(Rect rect,out Event __state)
        {
            __state=Event.current;
            if(rect.width!=88 || inputAction?.StartsWith("key")!=true || __state.type!=EventType.Repaint)return;
            // Focus the named numeric control once. Subsequent digits must keep the caret.
            if(inputAction=="key5")GUI.FocusControl("TextField"+rect.y.ToString("F0")+rect.x.ToString("F0"));
            Event.current=new Event {type=EventType.KeyDown,rawType=EventType.KeyDown,character=inputAction[3]};
            inputAction=null;
        }
        static void QuantityTyping(Rect rect,ref string __result,Event __state)
        {
            Event.current=__state;
            if(rect.width==88 && inputAction?.StartsWith("=")==true && Event.current.type==EventType.Repaint)
            {
                __result=inputAction.Substring(1);
                inputAction=null;
            }
        }
        static bool RobeQuantityAudit()
        {
            int Silver()=>RobeOffering.Stored(pawn).Where(t=>t.def==ThingDefOf.Silver).Sum(t=>t.stackCount);
            if(phase==0)
            {
                Setup();c.RealmHediff.Severity=5;
                var zone=new Zone_Stockpile((StorageSettingsPreset)0,map.zoneManager);
                map.zoneManager.RegisterZone(zone);
                zone.settings.filter.SetAllowAll(null);
                for(int i=0;i<5;i++)
                {
                    zone.AddCell(Cell(4+i,4));
                    Place<Thing>("Silver",4+i,4).stackCount=250;
                }
                Check(Silver()==1250,"five usable silver stacks");
                foreach(var w in Find.WindowStack.Windows.Where(w=>w.forcePause).ToList())Find.WindowStack.TryRemove(w,false);
                var h=new Harmony("local.yjz.practice.quantity");
                HarmonyMethod Hook(string name)=>new HarmonyMethod(typeof(PracticeRuntime),name);
                h.Patch(AccessTools.Method(typeof(RobeWindow),"DrawQuantity"),prefix:Hook(nameof(QuantityKeys)),postfix:Hook(nameof(RestoreQuantityKeys)));
                h.Patch(AccessTools.Method(typeof(RobeWindow),"Button"),postfix:Hook(nameof(QuantityButton)));
                h.Patch(AccessTools.Method(typeof(Widgets),"TextField",new[]{typeof(Rect),typeof(string)}),
                    prefix:Hook(nameof(QuantityDigit)),postfix:Hook(nameof(QuantityTyping)));
                quantityBook=new RobeWindow(c,c.WornRobe);
                quantityBook.SelectSilver();
                Messages.Clear();
                Find.WindowStack.Add(quantityBook);
                Check(quantityBook.TestQuantity==0,"multiple items start at zero");
                phase=100;frame=0;return false;
            }
            if(frame<5)return false;
            if(inputAction!=null)
            {
                if(frame>35)throw new Exception("control missing or disabled: "+inputAction+" / "+quantityBook.TestQuantity);
                return false;
            }
            int index=phase-100;
            if(index is 0 or 9 or 21)
            {
                if(frame==5)ScreenCapture.CaptureScreenshot(Path.Combine(Folder,index==0?"empty.png":index==9?"shift.png":"typed.png"));
                if(frame<9)return false;
            }
            if(index!=0)
            {
                var (action,step,expected)=quantityCases[index-1];
                Check(quantityBook.TestQuantity==expected,action+" => "+expected+" (actual "+quantityBook.TestQuantity+")");
                if(index==13)quantityBook.windowRect=new Rect(76,45,952,637);
                if(action.StartsWith("吸收"))
                {
                    var confirm=Find.WindowStack.WindowOfType<Dialog_MessageBox>();
                    Check(confirm!=null && Silver()==1250,"confirmation required, stock intact");
                    var yes=confirm.buttonAAction;
                    confirm.Close();
                    if(index==quantityCases.Length)
                    {
                        int before=c.WornRobe.Active.xp;
                        yes();
                        Check(Silver()==750 && quantityBook.TestQuantity==0,"consume exactly 500 across stacks, reset input");
                        Check(c.WornRobe.Active.xp==before+500*RobeOffering.Value(ThingDefOf.Silver,c.WornRobe.Group),"exact XP credit");
                        c.WornRobe.Active.xp=RobePath.Cost(c.WornRobe.Limit)-1;
                        quantityBook.SelectSilver();
                        Check(quantityBook.TestQuantity==1,"one item left to cap starts at one");
                        c.WornRobe.Active.xp++;
                        quantityBook.SelectSilver();
                        Check(quantityBook.TestQuantity==0 && Silver()==750,"full path prevents further use");
                        return true;
                    }
                }
            }
            (inputAction,inputStep,_)=quantityCases[index];
            phase++;frame=0;return false;
        }
    }
}
