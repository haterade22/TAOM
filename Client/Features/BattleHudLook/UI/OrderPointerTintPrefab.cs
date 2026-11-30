using System.Collections.Generic;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using Attr = Bannerlord.UIExtenderEx.Prefabs2.PrefabExtensionSetAttributePatch.Attribute;

namespace TAOM.Features.BattleHudLook.UI;

[PrefabExtension("OrderSetBar", "descendant::Widget[@Sprite='StdAssets\\arrow_little']")]
internal sealed class OrderPointerTintPrefab : PrefabExtensionSetAttributePatch
{
    public override List<Attr> Attributes => new() { new Attr("Color", "#D6B266FF") };
}
