using System;
using TAOM.Core.Validation;

namespace TAOM.Features.ArmyTargeting.Ladder;

public sealed class TargetLadderService
{
    private const float MinTravelTerm = 0.1f;
    private const float MaxTravelTerm = 1.25f;

    private const double EngineSiegeOdds = 2.0;
    private const double EngineValueExponent = 0.33;
    private const double EngineOwnTargetFactor = 1.3;
    private const double EngineRunningSiegeFactor = 4.0;

    private readonly LadderConfig _config;
    private readonly IFortValueProvider _forts;

    public TargetLadderService(IArmyTargetingConfigProvider configProvider, IFortValueProvider forts)
    {
        _config = configProvider.GetConfig()?.Ladder ?? new LadderConfig();
        _forts = forts;
    }

    public bool Enabled => _config.Enabled;

    public float OverallScale => _config.OverallScale;

    public float VillageDefence => _config.VillageDefence;

    public LadderMove BesiegeMove(string? attackerId, string? fortId) =>
        !string.IsNullOrEmpty(attackerId) && string.Equals(_forts.Get(fortId).Home, attackerId, StringComparison.Ordinal)
            ? LadderMove.Retake
            : LadderMove.Attack;

    public float BesiegerStrength(LadderMove move, float ourStrength, float aggression) =>
        (float)(PositiveOr(ourStrength, 0.0) * NormalFactor(move, aggression));

    public float WeakFactor(LadderMove move, float aggression, bool canStarve)
    {
        if (move != LadderMove.Attack && move != LadderMove.Retake)
            return 0f;

        double weak = move == LadderMove.Attack ? PositiveOr(aggression, 1.0) : 0.0;
        if (canStarve)
            weak = Math.Max(weak, EngineSiegeOdds / _config.StarveTownOdds);

        return weak > NormalFactor(move, aggression) ? (float)weak : 0f;
    }

    public float StarveFactor(LadderMove move, float aggression)
    {
        if (move != LadderMove.Attack && move != LadderMove.Retake)
            return 0f;

        double starve = EngineSiegeOdds / _config.StarveTownOdds;
        return starve > NormalFactor(move, aggression) ? (float)starve : 0f;
    }

    public bool MeetsNormalOdds(LadderMove move, float totalStrength, float estimate)
    {
        if (!FiniteFloatValidator.IsFinite(totalStrength) || !FiniteFloatValidator.IsFinite(estimate) || !(estimate >= 0f))
            return true;

        float odds = move == LadderMove.Retake ? _config.RetakeOdds : _config.AttackOdds;
        return totalStrength >= odds * estimate;
    }

    private double NormalFactor(LadderMove move, float aggression) => move switch
    {
        LadderMove.Attack => EngineSiegeOdds / _config.AttackOdds,
        LadderMove.Retake => Math.Max(PositiveOr(aggression, 1.0), EngineSiegeOdds / _config.RetakeOdds),
        _ => 1.0,
    };

    public float ReliefMinOdds(string? fortId, string? holderId, bool isCastle, bool isLastFort) =>
        isCastle && !isLastFort && TierOf(fortId, holderId) == FortTier.Standard
            ? _config.CastleReliefMinOdds
            : _config.ReliefMinOdds;

    public bool IsCovered(float friendsOnTheWay, float besiegers)
    {
        double friends = PositiveOr(friendsOnTheWay, 0.0);
        return friends > 0.0 && besiegers >= 0f && friends >= (double)_config.CoverOdds * besiegers;
    }

    public bool HasEnoughBesiegers(float camp, float inside)
    {
        if (!FiniteFloatValidator.IsFinite(camp) || !(camp > 0f) || !FiniteFloatValidator.IsFinite(inside) || !(inside >= 0f))
            return false;

        return camp >= (double)_config.CastleJoinOdds * inside;
    }

    public float DefenderStrength(float ours, float friendsOnTheWay, float besiegers, float minOdds)
    {
        if (!FiniteFloatValidator.IsFinite(besiegers) || !(besiegers > 0f))
            return ours;
        if (!FiniteFloatValidator.IsFinite(ours) || !(ours > 0f))
            return 0f;
        if (!(ours + PositiveOr(friendsOnTheWay, 0.0) >= (double)minOdds * besiegers))
            return 0f;

        return (float)Math.Min(ours, (double)_config.DefenderOddsCap * besiegers);
    }

    public float TravelTerm(float travelDays)
    {
        if (!(travelDays >= 0f && travelDays < ArmyTargetingService.DefenderSiegeReachDays))
            return MinTravelTerm;

        return MinTravelTerm
            + (MaxTravelTerm - MinTravelTerm) * (1f - travelDays / (ArmyTargetingService.DefenderSiegeReachDays + 0.01f));
    }

    public float WeakCampHoldTerm(bool isStarveAttempt, LadderMove move, float aggression)
    {
        double rung = isStarveAttempt ? _config.StarveTown : 1.0;
        double running = RunningRung(rung);
        double configured = rung * _config.WeakCampFactor / EngineRunningSiegeFactor / running;
        double startFactor = isStarveAttempt ? EngineSiegeOdds / _config.StarveTownOdds : PositiveOr(aggression, 1.0);
        double parity = EngineOwnTargetFactor * rung * startFactor / NormalFactor(move, aggression) / EngineRunningSiegeFactor / running;
        return (float)Math.Max(configured, parity);
    }

    public float HomeSiegeWeakTerm(float days)
    {
        float scale = _config.HomeSiegeWeakScale;
        float full = _config.HomeSiegeWeakFullDays;
        float fade = _config.HomeSiegeWeakFadeDays;
        if (!FiniteFloatValidator.IsFinite(days) || !(days >= 0f) || !(fade > full) || !(days < fade))
            return 1f;
        if (days <= full)
            return scale;

        return (float)(scale + ((double)days - full) / ((double)fade - full) * (1.0 - scale));
    }

    public float StrategicTerm(float exposureInTownGaps)
    {
        if (!FiniteFloatValidator.IsFinite(exposureInTownGaps) || !(exposureInTownGaps >= 0f))
            return 1f;

        double fraction = 1.0 - (double)exposureInTownGaps / _config.ExposureRangeInTownGaps;
        return fraction > 0.0 ? (float)(1.0 + _config.ExposureWeight * fraction) : 1f;
    }

    public FortTier TierOf(string? fortId, string? viewerId)
    {
        var fort = _forts.Get(fortId);
        if (string.IsNullOrEmpty(viewerId) || !string.Equals(fort.Home, viewerId, StringComparison.Ordinal))
            return FortTier.Standard;

        return fort.Tier;
    }

    public float TierMultiplier(string? fortId, string? viewerId, bool isLastFort) =>
        (isLastFort ? FortTier.Crown : TierOf(fortId, viewerId)) switch
        {
            FortTier.Crown => _config.CrownMultiplier,
            FortTier.Key => _config.KeyMultiplier,
            _ => 1f,
        };

    public float Score(in LadderFacts facts)
    {
        if (!FiniteFloatValidator.IsFinite(facts.BaseScore) || !(facts.BaseScore > 0f))
            return facts.BaseScore;

        double worth = Math.Pow(_forts.Get(facts.FortId).Production, _config.ProductionExponent)
            / Math.Pow(PositiveOr(facts.Geography, 1.0), EngineValueExponent);
        double rank = facts.Move switch
        {
            LadderMove.Attack => 1.0,
            LadderMove.Defend when facts.IsCovered => _config.CoveredReliefMultiplier,
            _ => TierMultiplier(facts.FortId, facts.ViewerId, facts.IsLastFort),
        };

        double score = facts.BaseScore * worth * StrategicTerm(facts.ExposureInTownGaps) * rank * Rung(facts) * _config.OverallScale;
        return score > 0.0 ? (float)Math.Min(score, float.MaxValue) : 0f;
    }

    private double Rung(in LadderFacts facts)
    {
        double rung = (facts.Move, facts.IsCastle) switch
        {
            (LadderMove.Attack, false) => _config.AttackTown,
            (LadderMove.Attack, true) => _config.AttackCastle,
            (LadderMove.Retake, false) => _config.RetakeTown,
            (LadderMove.Retake, true) => _config.RetakeCastle,
            (LadderMove.Defend, false) => _config.DefendTown,
            _ => _config.DefendCastle,
        };
        if (facts.IsStarveAttempt)
            rung = _config.StarveTown;
        else if (facts.IsAggressionAttempt)
            rung = 1.0;

        return facts.IsRunningSiege ? RunningRung(rung) : rung;
    }

    private static double RunningRung(double rung) =>
        Math.Max(1.0, rung * EngineOwnTargetFactor / EngineRunningSiegeFactor);

    private static double PositiveOr(float value, double fallback) =>
        FiniteFloatValidator.IsFinite(value) && value > 0f ? value : fallback;
}
