using TAOM.Core.Validation;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace TAOM.Features.ArmyTargeting;

/// <summary>
/// Turns the sealed TaleWorlds arguments of <c>GetTargetScoreForFaction</c> into a
/// <see cref="TargetScoreContext"/>.
///
/// <para><b>Why this type exists rather than doing it inline.</b> gamemodels.md rule 4 is binary:
/// a model override body may hold a single constant expression, or boundary conversion plus a
/// direct delegate, and any branching or multi-line computation is a violation. Doing the mission
/// mapping and the strength inflation inside the model body broke that rule.</para>
/// </summary>
public interface ITargetScoreContextFactory
{
    /// <summary>The strength to hand to vanilla: a Besieger's carries the faction aggression that lifts vanilla's siege gate.</summary>
    float StrengthForVanilla(Army.ArmyTypes missionType, MobileParty mobileParty, float ourStrength);

    /// <summary>Builds the context for one candidate. The siege signals are read only for a score vanilla left above zero.</summary>
    TargetScoreContext Create(
        Settlement targetSettlement, Army.ArmyTypes missionType, MobileParty mobileParty, float ourStrength, float baseScore);

    float NearestHomeSiegeDays(MobileParty mobileParty);

    /// <summary>Drops the cached party and the spent log latches. Called at campaign start and at teardown.</summary>
    void Reset();
}

public class TargetScoreContextFactory : ITargetScoreContextFactory
{
    private readonly IArmyTargetingService _service;
    private readonly IArmyTargetingSettingsProvider _settings;
    private readonly ISiegeSituation _sieges;

    private MobileParty _cachedHomeSiegeParty;
    private double _cachedHomeSiegeHours;
    private float _cachedHomeSiegeDays;

    public TargetScoreContextFactory(
        IArmyTargetingService service, IArmyTargetingSettingsProvider settings, ISiegeSituation sieges)
    {
        _service = service;
        _settings = settings;
        _sieges = sieges;
    }

    public float StrengthForVanilla(Army.ArmyTypes missionType, MobileParty mobileParty, float ourStrength) =>
        _service.GetEffectiveStrength(
            mobileParty?.MapFaction?.StringId,
            ArmyMissionMapper.FromArmyType(missionType) == ArmyTargetingMission.Besieger,
            ourStrength);

    public TargetScoreContext Create(
        Settlement targetSettlement, Army.ArmyTypes missionType, MobileParty mobileParty, float ourStrength, float baseScore)
    {
        var context = new TargetScoreContext
        {
            BaseScore = baseScore,
            Mission = ArmyMissionMapper.FromArmyType(missionType),
            FactionId = mobileParty?.MapFaction?.StringId,
            TargetFactionId = targetSettlement?.MapFaction?.StringId,
            TargetSettlementId = targetSettlement?.StringId,
            CommittedTargetId = (mobileParty?.Army?.AiBehaviorObject as Settlement)?.StringId,
        };

        if (_settings.EnableArmyStrategicIntelligence && targetSettlement != null && mobileParty != null
            && FiniteFloatValidator.IsFinite(baseScore) && baseScore > 0f)
            AddSiegeSignals(context, targetSettlement, mobileParty, ourStrength);

        return context;
    }

    private void AddSiegeSignals(TargetScoreContext context, Settlement target, MobileParty party, float ourStrength)
    {
        if (context.Mission == ArmyTargetingMission.Defender)
        {
            context.IsTargetBesiegedFortification = _sieges.IsUnderHostileSiege(target, party.MapFaction);
        }
        else if (context.Mission == ArmyTargetingMission.Besieger && !IsAssaulting(party, target))
        {
            context.HasReachableHomeSiege = _service.IsWithinDefenderSiegeReach(NearestHomeSiegeDays(party));
            context.NearestReliefThreatInTownGaps = _sieges.NearestReliefThreatInTownGaps(target, party, ourStrength);
        }
    }

    internal static bool IsAssaulting(MobileParty party, Settlement target)
    {
        var battle = party.MapEvent;
        return battle?.Component is SiegeAssaultEventComponent && battle.MapEventSettlement == target;
    }

    public float NearestHomeSiegeDays(MobileParty mobileParty)
    {
        if (mobileParty == null)
            return float.PositiveInfinity;

        double hours = CampaignTime.Now.ToHours;
        if (!ReferenceEquals(mobileParty, _cachedHomeSiegeParty) || hours != _cachedHomeSiegeHours)
        {
            _cachedHomeSiegeDays = _sieges.NearestHomeSiegeDays(mobileParty);
            _cachedHomeSiegeParty = mobileParty;
            _cachedHomeSiegeHours = hours;
        }

        return _cachedHomeSiegeDays;
    }

    public void Reset()
    {
        _cachedHomeSiegeParty = null;
        _service.ResetDiagnostics();
    }
}
