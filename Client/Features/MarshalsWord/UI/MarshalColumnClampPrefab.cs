using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;

namespace TAOM.Client.Features.MarshalsWord.UI;

// OrderSetBar.xml (v1.5.7) holds two widgets next to the set's own button: the arrow (MarginLeft 80) and the column of entries (MarginLeft 115, IsVisible
// @IsSelected), whose only children are the Orders list. Nothing in the VM reads that Children list by index, so one more child is safe. The patch adds a
// zero-size widget that keeps the column on the screen (TaomOrderColumnClampWidget). A path that matches nothing is a silent no-op in game, so
// MarshalPanelWiringTests pins the path against the vanilla file when the game is installed.
[PrefabExtension("OrderSetBar", "descendant::Widget[@MarginLeft='115']/Children")]
internal class MarshalColumnClampPrefab : PrefabExtensionInsertPatch
{
    // Last child: the widget draws nothing, so its place among the siblings is only a reading convenience.
    public override InsertType Type => InsertType.Child;

    public override int Index => int.MaxValue;

    [PrefabExtensionXmlDocument]
    public XmlDocument GetDocument()
    {
        var doc = new XmlDocument();
        doc.LoadXml("<TaomOrderColumnClampWidget WidthSizePolicy=\"Fixed\" HeightSizePolicy=\"Fixed\" SuggestedWidth=\"0\" SuggestedHeight=\"0\" DoNotAcceptEvents=\"true\" />");
        return doc;
    }
}
