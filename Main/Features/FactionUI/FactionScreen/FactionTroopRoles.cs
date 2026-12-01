using System.Collections.Generic;
using System.Linq;
using TAOM.Features.TroopRoles;

namespace TAOM.Features.FactionUI.FactionScreen;

/// <summary>
/// Reads the rows from <see cref="TroopRoleDescriber.SpecialtyLines"/>, the lookup the kingdom page of the
/// encyclopedia uses, so the two cannot disagree (#1671). The role data loads from its files on first use,
/// so it is there before a campaign exists; the MCM switch is read from the settings instance the main
/// menu already has.
/// </summary>
public sealed class FactionTroopRoles : IFactionTroopRoles
{
    private readonly TroopRoleDescriber _describer;

    public FactionTroopRoles(TroopRoleDescriber describer)
    {
        _describer = describer;
    }

    public IReadOnlyList<FactionTroopRoleRow> RowsFor(string cultureId) =>
        _describer.SpecialtyLines(cultureId)
            .Select(line => new FactionTroopRoleRow(_describer.TierText(line.Tier).ToString(), line.Roles.ToString(), line.Color))
            .ToList();
}
