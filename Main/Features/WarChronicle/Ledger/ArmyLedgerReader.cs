using TaleWorlds.CampaignSystem;
using TAOM.Adapters;

namespace TAOM.Features.WarChronicle.Ledger;

/// <summary>
/// Reads an army that is breaking up into <see cref="ArmyLedgerFacts"/> at the entry point (ADR-007). The engine raises
/// <c>ArmyDispersed</c> at the top of <c>Army.DisperseInternal</c>, before the parties leave and before the kingdom is cleared. When the
/// leader's party is removed it raises the event again, with the kingdom cleared, so only an army with a kingdom is read.
/// </summary>
internal static class ArmyLedgerReader
{
    internal static ArmyLedgerFacts? ReadDispersed(Army? army, Army.ArmyDispersionReason reason)
    {
        if (army?.Kingdom == null)
            return null;

        var siege = army.LeaderParty?.BesiegerCamp?.SiegeEvent;
        return new ArmyLedgerFacts
        {
            Kingdom = army.Kingdom.StringId,
            Reason = reason.ToString(),
            Parties = army.Parties?.Count,
            Cohesion = army.Cohesion,
            LeaderClanInfluence = (army.LeaderParty?.LeaderHero ?? army.ArmyOwner)?.Clan?.Influence,
            FortId = siege?.BesiegedSettlement?.StringId,
            SiegeDays = siege?.SiegeStartTime.ElapsedDaysUntilNow,
        };
    }
}
