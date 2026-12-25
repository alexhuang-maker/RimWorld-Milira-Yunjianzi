using System.IO;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        // Exercise the actual selection panel and the skill book at each realm.
        static bool RealmUIAudit()
        {
            int elapsed=frame-13;
            int index=elapsed/12;
            if(index>=10)return elapsed>=126;
            int realm=index%5+1;
            if(elapsed%12==0)
            {
                if(index==0)
                {
                    Find.Selector.ClearSelection();
                    Find.Selector.Select(pawn);
                    Find.CameraDriver.SetRootPosAndSize(pawn.DrawPos,7f);
                    Note($"Screen {Screen.width}x{Screen.height}, UI {UI.screenWidth}x{UI.screenHeight}");
                }
                WardRealm(realm);
                c.AddCultivation(c.Missing,false);
                c.Energy=c.EnergyMax;
                if(index==5)Find.WindowStack.Add(new Window_YunjianziCultivationTree(c));
                Messages.Clear();
            }
            if(elapsed%12==8)
            {
                string name="realm-lit-"+(index<5?"panel":"book")+"-"+realm;
                Check(c.Realm==realm && Find.Selector.IsSelected(pawn) &&
                    (Find.WindowStack.WindowOfType<Window_YunjianziCultivationTree>()!=null)==(index>=5),name);
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder,name+".png"));
            }
            return false;
        }
    }
}
