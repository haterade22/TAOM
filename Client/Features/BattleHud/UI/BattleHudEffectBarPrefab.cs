using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;

namespace TAOM.Features.BattleHud.UI;

/// <summary>
/// Inserts the player effect bar beside <c>TaomBattleHud</c> inside Native's <c>AgentStatus</c> container so it
/// inherits the combat HUD's <c>IsCombatUIActive</c> visibility and slide. Anchored bottom right above the 160 x 160
/// circular HUD (28 + 160 + 12 = 200), drawing nothing when no row is visible and ignoring all pointer events.
/// </summary>
[PrefabExtension("AgentStatus",
    "descendant::Widget[@VisualDefinition='AgentStatus']/Children")]
internal class BattleHudEffectBarPrefab : PrefabExtensionInsertPatch
{
    public override InsertType Type => InsertType.Child;

    /// <summary>First child, alongside CareerEnergyBarPrefab, so it draws under vanilla overlays.</summary>
    public override int Index => 0;

    [PrefabExtensionXmlDocument]
    public XmlDocument GetDocument()
    {
        var doc = new XmlDocument();
        doc.LoadXml(@"
<Widget Id=""TaomBattleHudEffects"" WidthSizePolicy=""Fixed"" HeightSizePolicy=""CoverChildren""
        SuggestedWidth=""262""
        HorizontalAlignment=""Right"" VerticalAlignment=""Bottom"" MarginRight=""28"" MarginBottom=""200""
        IsVisible=""@ShowEffectBar"" DoNotAcceptEvents=""true"" DoNotPassEventsToChildren=""true"">
  <Children>
    <ListPanel Id=""TaomBattleHudEffectList"" DataSource=""{EffectBarRows}""
               WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""CoverChildren""
               StackLayout.LayoutMethod=""VerticalTopToBottom""
               DoNotAcceptEvents=""true"" DoNotPassEventsToChildren=""true"">
      <ItemTemplate>
        <Widget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed""
                SuggestedWidth=""262"" SuggestedHeight=""56"" MarginTop=""6""
                IsVisible=""@IsVisible"" DoNotAcceptEvents=""true"" DoNotPassEventsToChildren=""true"">
          <Children>
            <Widget WidthSizePolicy=""StretchToParent"" HeightSizePolicy=""StretchToParent""
                    Sprite=""BlankWhiteSquare_9"" Color=""#0E0B09C8"" DoNotAcceptEvents=""true"" />
            <TextWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed""
                        SuggestedWidth=""146"" SuggestedHeight=""24""
                        HorizontalAlignment=""Left"" VerticalAlignment=""Top"" MarginLeft=""10"" MarginTop=""3""
                        Text=""@Name""
                        Brush=""Mission.MainAgentHUD.TakenDamageFeed.Text"" Brush.FontSize=""20""
                        Brush.TextHorizontalAlignment=""Left"" Brush.TextVerticalAlignment=""Center""
                        Brush.FontColor=""@NameColor"" DoNotAcceptEvents=""true"" />
            <TextWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed""
                        SuggestedWidth=""44"" SuggestedHeight=""24""
                        HorizontalAlignment=""Left"" VerticalAlignment=""Top"" MarginLeft=""156"" MarginTop=""3""
                        Text=""@SecondsText""
                        Brush=""Mission.MainAgentHUD.TakenDamageFeed.Text"" Brush.FontSize=""18""
                        Brush.TextHorizontalAlignment=""Right"" Brush.TextVerticalAlignment=""Center""
                        Brush.FontColor=""#F0E4CCFF"" DoNotAcceptEvents=""true"" />
            <TextWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed""
                        SuggestedWidth=""190"" SuggestedHeight=""19""
                        HorizontalAlignment=""Left"" VerticalAlignment=""Top"" MarginLeft=""10"" MarginTop=""27""
                        Text=""@StrengthText""
                        Brush=""Mission.MainAgentHUD.TakenDamageFeed.Text"" Brush.FontSize=""16""
                        Brush.TextHorizontalAlignment=""Left"" Brush.TextVerticalAlignment=""Center""
                        Brush.FontColor=""#F0E4CCFF"" DoNotAcceptEvents=""true"" />
            <Widget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed""
                    SuggestedWidth=""190"" SuggestedHeight=""3""
                    HorizontalAlignment=""Left"" VerticalAlignment=""Bottom"" MarginLeft=""10"" MarginBottom=""4""
                    Sprite=""BlankWhiteSquare_9"" Color=""#FFFFFF22"" DoNotAcceptEvents=""true"">
              <Children>
                <Widget WidthSizePolicy=""Fixed"" HeightSizePolicy=""StretchToParent""
                        SuggestedWidth=""@BarWidth"" HorizontalAlignment=""Right"" VerticalAlignment=""Center""
                        Sprite=""BlankWhiteSquare_9"" Color=""@BarColor"" DoNotAcceptEvents=""true"" />
              </Children>
            </Widget>
            <FactionImageWidget WidthSizePolicy=""Fixed"" HeightSizePolicy=""Fixed""
                                SuggestedWidth=""50"" SuggestedHeight=""50""
                                HorizontalAlignment=""Right"" VerticalAlignment=""Center"" MarginRight=""3""
                                ImageId=""@ImageId"" DoNotAcceptEvents=""true"" />
          </Children>
        </Widget>
      </ItemTemplate>
    </ListPanel>
  </Children>
</Widget>");
        return doc;
    }
}
