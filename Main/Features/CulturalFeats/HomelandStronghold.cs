using System.Runtime.CompilerServices;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TAOM.Features.CultureConversion;

namespace TAOM.Features.CulturalFeats;

public sealed class HomelandStronghold
{
    private static readonly ConditionalWeakTable<CultureObject, CultureFeatAdapter>.CreateValueCallback CreateAdapter =
        static culture => new CultureFeatAdapter(culture);

    private readonly ConditionalWeakTable<CultureObject, CultureFeatAdapter> _adapters = new();
    private readonly ICulturalFeatsService _feats;
    private readonly ICultureConversionStore _conversions;

    public HomelandStronghold(ICulturalFeatsService feats, ICultureConversionStore conversions)
    {
        _feats = feats;
        _conversions = conversions;
    }

    public float Raise(float advantage, Settlement fort) =>
        fort.SiegeEvent != null && fort.IsFortification ? advantage * (1f + BonusOf(fort)) : advantage;

    public float BonusOf(Settlement? fort)
    {
        var owner = fort?.OwnerClan?.Culture;
        if (owner == null || fort!.Culture != owner || _conversions.IsConverted(fort.StringId))
            return 0f;
        return _feats.StrongholdBonus(_adapters.GetValue(owner, CreateAdapter));
    }
}
