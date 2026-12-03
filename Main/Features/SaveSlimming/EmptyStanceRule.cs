using TAOM.Adapters;

namespace TAOM.Features.SaveSlimming;

/// <summary>
/// The rule of #1713: a link is empty when the engine would make the same link again (<c>FactionManager.GetStanceLinkInternal</c>).
/// A link between two kingdoms always stays in the save: there are few, and they hold the diplomacy the player sees.
/// </summary>
internal static class EmptyStanceRule
{
    internal static bool IsEmpty(IStanceView link) =>
        link.IsPair
        && !link.BothKingdoms
        && link.IsNeutral
        && link.BehaviorPriority == 0
        && !link.HasWarStartDate
        && !link.HasPeaceDeclarationDate
        && link.TroopCasualties1 == 0
        && link.TroopCasualties2 == 0
        && link.ShipCasualties1 == 0
        && link.ShipCasualties2 == 0
        && link.SuccessfulSieges1 == 0
        && link.SuccessfulSieges2 == 0
        && link.SuccessfulRaids1 == 0
        && link.SuccessfulRaids2 == 0
        && link.SuccessfulTownSieges1 == 0
        && link.SuccessfulTownSieges2 == 0
        && link.TotalTribute == 0
        && link.DailyTribute == 0
        && link.DailyTributeInstallments == 0
        && !link.DefaultIsWar;
}
