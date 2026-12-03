using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace TAOM.Features.GarrisonStrength.Hooks;

public static class GarrisonLines
{
    private static GarrisonModelBoundary? _boundary;

    internal static void Initialize(GarrisonModelBoundary? boundary) => _boundary = boundary;

    public static void Limit(Settlement? fort, ref ExplainedNumber limit) => _boundary?.ApplyLimit(fort, ref limit);

    public static ExplainedNumber Wage(MobileParty? party, ExplainedNumber wage) => _boundary == null ? wage : _boundary.ApplyWage(party, wage);

    public static int TakeWish(int wish) => _boundary == null ? wish : _boundary.TakeWish(wish);

    public static void Levy(Settlement? fort, ref ExplainedNumber change) => _boundary?.ApplyLevy(fort, ref change);
}
