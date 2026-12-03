using TaleWorlds.CampaignSystem.Settlements;

namespace TAOM.Features.FortProduction;

public readonly struct BoundFortFacts
{
    public BoundFortFacts(bool isCastle, int garrisonMen, bool underSiege)
    {
        IsCastle = isCastle;
        GarrisonMen = garrisonMen;
        UnderSiege = underSiege;
    }

    public bool IsCastle { get; }
    public int GarrisonMen { get; }
    public bool UnderSiege { get; }

    public static BoundFortFacts From(Village? village)
    {
        var bound = village?.Bound;
        return bound == null
            ? default
            : new BoundFortFacts(bound.IsCastle, bound.Town?.GarrisonParty?.MemberRoster?.TotalManCount ?? 0, bound.IsUnderSiege);
    }
}
