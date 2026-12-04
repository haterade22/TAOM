using System;
using System.Collections.Generic;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;

namespace TAOM.Features.TroopRoles.UI;

/// <summary>The role of a character object for the windows that only write it as text (#1722): the words come from <see cref="TroopRoleDescriber"/>, as on the troop page.</summary>
internal static class TroopRoleWords
{
    internal static TroopRoleSubject SubjectOf(BasicCharacterObject character) =>
        new TroopRoleSubject(character.StringId, CharacterCulture.IdOf(character), character.Race, character.IsHero, CharacterWeaponClasses.MaskOf(character));

    /// <summary>"Heavy Shock Infantry", or null for a hero, a troop without a role, the switch off and a throw.</summary>
    internal static string? RoleName(BasicCharacterObject? character)
    {
        if (character == null || character.IsHero)
            return null;
        try
        {
            return TAOM.IoC.Resolve<TroopRoleDescriber>().RoleName(SubjectOf(character))?.ToString();
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("TroopRoles", nameof(TroopRoleWords), ex);
            return null;
        }
    }

    /// <summary>The rows that a troop's tooltip gets, label and value: the role, the assassin mark, the tiers, then one line for each mark his hits leave. Empty without a role.</summary>
    internal static IReadOnlyList<KeyValuePair<string, string>> TooltipRows(TroopRoleDescriber describer, TroopRoleSubject troop)
    {
        var rows = new List<KeyValuePair<string, string>>();
        var name = describer.RoleName(troop);
        if (name == null)
            return rows;
        rows.Add(new KeyValuePair<string, string>(describer.RoleLabel().ToString(), name.ToString()));
        var assassin = describer.AssassinLine(troop);
        if (assassin != null)
            rows.Add(new KeyValuePair<string, string>("", assassin.ToString()));
        foreach (var line in describer.TierLines(troop))
            rows.Add(new KeyValuePair<string, string>("", line.ToString()));
        foreach (var mark in describer.Marks(troop))
            rows.Add(new KeyValuePair<string, string>("", mark.Value.ToString()));
        return rows;
    }
}
