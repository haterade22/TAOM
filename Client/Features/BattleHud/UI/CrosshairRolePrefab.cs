using System;
using System.Text;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.BattleHud.UI;

/// <summary>
/// The plate with the role and the marks of the soldier at the crosshair (#1722), in the prefab that shows his name (Native's AgentFocus). It goes into the root's
/// children, a plain <c>Widget</c> whose children no engine code counts or indexes, and not into the list that holds the name: a row more there would lift the name
/// for each soldier with a role. The three outer widgets repeat the three conditions under which that list shows the name, on the engine's own properties, so the
/// plate goes in the same frame as the name. <c>{..}</c> goes back to the HUD's view model, which holds the values
/// (<see cref="MissionAgentStatusBattleHudMixin"/>). Each mark has a widget of its own that is shown or hidden: a changed picture would be read from the disk.
/// </summary>
[PrefabExtension("AgentFocus", "descendant::Widget[@DataSource='{InteractionInterface}']/Children")]
internal sealed class CrosshairRolePrefab : PrefabExtensionInsertPatch
{
    private const string Cover = @"DoNotAcceptEvents=""true"" WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""CoverChildren""";

    private const string Icon = @"DoNotAcceptEvents=""true"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed"" SuggestedWidth=""24"" SuggestedHeight=""24"" VerticalAlignment=""Center""";

    public override InsertType Type => InsertType.Child;

    public override int Index => int.MaxValue;

    [PrefabExtensionXmlDocument]
    public XmlDocument GetDocument()
    {
        var doc = new XmlDocument();
        doc.LoadXml($@"
<Widget Id=""TaomTargetRole"" {Cover} HorizontalAlignment=""Center"" VerticalAlignment=""Bottom"" IsVisible=""@DisplayInteractionText"">
  <Children>
    <Widget {Cover} IsHidden=""@HasForcedMessages"">
      <Children>
        <Widget {Cover} IsVisible=""@IsActive"">
          <Children>
            <Widget Id=""TaomTargetRolePlate"" DataSource=""{{..}}"" DoNotAcceptEvents=""true"" WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""Fixed"" SuggestedHeight=""36""
                    PositionYOffset=""@HudTargetOffset"" Sprite=""BlankWhiteSquare_9"" Color=""#0D0A08B8"" IsVisible=""@HudTargetShown"">
              <Children>
                <Widget DoNotAcceptEvents=""true"" WidthSizePolicy=""CoverChildren"" HeightSizePolicy=""Fixed"" SuggestedHeight=""36"" Sprite=""WhiteFrame_9"" Color=""#8F7A4AB0"">
                  <Children>
                    <ListPanel {Cover} VerticalAlignment=""Center"" MarginLeft=""12"" MarginRight=""12"" StackLayout.LayoutMethod=""HorizontalLeftToRight"">
                      <Children>
                        <TaomTroopRoleWidget {Icon} Role=""@HudTargetRole"" Color=""#E6CC8CFF"" />
                        <TextWidget {Cover} VerticalAlignment=""Center"" MarginLeft=""8"" MarginRight=""6"" Text=""@HudTargetRoleName""
                            Brush=""Mission.MainAgentHUD.TakenDamageFeed.Text"" Brush.FontSize=""22"" Brush.FontColor=""#F0E6D0FF"" />
                        {Marks()}
                      </Children>
                    </ListPanel>
                  </Children>
                </Widget>
              </Children>
            </Widget>
          </Children>
        </Widget>
      </Children>
    </Widget>
  </Children>
</Widget>");
        return doc;
    }

    private static string Marks()
    {
        var xml = new StringBuilder();
        foreach (EffectMark mark in Enum.GetValues(typeof(EffectMark)))
            xml.Append($@"<FactionImageWidget {Icon} MarginLeft=""4"" ImageId=""{TroopMarkLook.IconOf(mark)}"" IsVisible=""@HudTarget{mark}"" />");
        return xml.ToString();
    }
}
