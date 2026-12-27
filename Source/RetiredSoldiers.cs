using System;
using System.Xml;

namespace Yunjianzi
{
    internal static class RetiredSoldiers
    {
        const string Race="YJZ_BeanSoldierRace_CloudCommand";
        const string Kind="YJZ_BeanSoldier_CloudCommand";
        const string Ability="YJZ_Ability_ReleaseCloudCommandSoldiers";

        // Strip only the obsolete ability from the implant. A pawn, its corpse and
        // a sword cast by that pawn are separate serialized things.
        internal static void Clean(XmlNode parent)
        {
            for(var node=parent.FirstChild;node!=null;)
            {
                var next=node.NextSibling;
                var first=node.FirstChild;
                if(first?.NodeType==XmlNodeType.Element)Clean(node);
                else if(first?.NodeType==XmlNodeType.Text)
                {
                    var id=first.Value;
                    if(id is Race or Kind or Ability or "Corpse_"+Race or "Meat_"+Race)
                    {
                        if(node.Name is "def" or "kindDef" or "animal")
                        {
                            parent.ParentNode?.RemoveChild(parent);
                            return;
                        }
                        parent.RemoveChild(node);
                    }
                    else if(id.StartsWith("Thing_"+Race,StringComparison.Ordinal) &&
                        int.TryParse(id.Substring(6+Race.Length),out _))
                    {
                        if(node.Name=="yjz_shadowOwner")
                        {
                            parent.ParentNode?.RemoveChild(parent);
                            return;
                        }
                        if(node.Name=="li")parent.RemoveChild(node);
                        else first.Value="null";
                    }
                }
                node=next;
            }
        }
    }
}
