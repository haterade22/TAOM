using System;
using TAOM.Core.Logging;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;

namespace TAOM.Features.TroopRoles.UI;

/// <summary>
/// The role, its tiers and its marks at the end of the engine's troop tooltip (#1722): the recruitment screen and the encyclopedia show it. No patch: the engine keeps one refresh action
/// for each tooltip type in a public table (SandBox.View fills it in its OnSubModuleLoad), and <see cref="Register"/> puts one around the action that stands there, so another mod's
/// action keeps its part. ClientSubModule calls it once, at the first game start.
/// </summary>
internal static class TroopTooltipRole
{
    internal static void Register()
    {
        if (!InformationManager.RegisteredTypes.TryGetValue(typeof(CharacterObject), out var registered)
            || registered.TooltipType != typeof(PropertyBasedTooltipVM)
            || !(registered.OnRefreshData is Action<PropertyBasedTooltipVM, object[]> refresh))
        {
            Outcomes.Swallowed("TroopRoles", nameof(TroopTooltipRole), new InvalidOperationException("no troop tooltip to stand around: the role is missing in it"));
            return;
        }
        InformationManager.RegisterTooltip<CharacterObject, PropertyBasedTooltipVM>((tooltip, args) =>
        {
            refresh(tooltip, args);
            Append(tooltip, args);
        }, registered.MovieName);
    }

    private static void Append(PropertyBasedTooltipVM tooltip, object[] args)
    {
        try
        {
            if (args == null || args.Length == 0 || !(args[0] is CharacterObject character) || character.IsHero)
                return;
            var rows = TroopRoleWords.TooltipRows(TAOM.IoC.Resolve<TroopRoleDescriber>(), TroopRoleWords.SubjectOf(character));
            if (rows.Count == 0)
                return;
            tooltip.AddProperty("", "");
            foreach (var row in rows)
                tooltip.AddProperty(row.Key, row.Value, 0,
                    row.Key.Length == 0 ? TooltipProperty.TooltipPropertyFlags.MultiLine : TooltipProperty.TooltipPropertyFlags.None);
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("TroopRoles", nameof(TroopTooltipRole), ex);
        }
    }
}
