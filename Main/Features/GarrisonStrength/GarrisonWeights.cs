using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TAOM.Core.Logging;
using TAOM.Features.ArmyTargeting.Ladder;

namespace TAOM.Features.GarrisonStrength;

public sealed class GarrisonWeights
{
    internal const string TableBuiltId = "taom.garrison-strength.table-built";
    private static readonly OutcomeCounter TableBuilt = Outcomes.Counter(TableBuiltId);

    private readonly GarrisonStrengthService _service;
    private readonly GarrisonWeightTable _table;
    private readonly GarrisonRankReader _ranks;
    private readonly TargetLadderService _ladder;
    private readonly IFortStanding _standing;

    public GarrisonWeights(
        GarrisonStrengthService service,
        GarrisonWeightTable table,
        GarrisonRankReader ranks,
        TargetLadderService ladder,
        IFortStanding standing)
    {
        _service = service;
        _table = table;
        _ranks = ranks;
        _ladder = ladder;
        _standing = standing;
    }

    public float Scale(Settlement? fort, float constant)
    {
        var realm = fort?.MapFaction;
        var realmId = realm?.StringId;
        var fortId = fort?.StringId;
        if (realm == null || realmId == null || fortId == null)
            return constant;

        if (!_table.TryWeight(realmId, fortId, out var weight))
        {
            Rebuild(realm, realmId);
            _table.TryWeight(realmId, fortId, out weight);
        }

        return constant * weight;
    }

    private void Rebuild(IFaction realm, string realmId)
    {
        var raw = new Dictionary<string, float>(StringComparer.Ordinal);
        try
        {
            foreach (var town in realm.Fiefs)
                raw[town.Settlement.StringId] = _service.RawWeight(
                    _ranks.Of(town.Settlement), _ladder.StrategicTerm(_standing.ExposureInTownGaps(town.Settlement, realm)));
            TableBuilt.Pass();
        }
        catch (Exception ex)
        {
            raw.Clear();
            Outcomes.Swallowed("GarrisonStrength", "GarrisonWeights.Rebuild", ex);
        }

        _table.Store(realmId, raw);
    }
}
