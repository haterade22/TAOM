using TAOM.Core.Logging;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace TAOM.Features.ArmyTargeting.Ladder;

public delegate float VanillaTargetScore(
    Settlement targetSettlement, Army.ArmyTypes missionType, MobileParty mobileParty, float ourStrength);

/// <summary>Asks the engine for its target score with the strength the ladder allows, then puts the ladder's value on it.</summary>
public interface ITargetScorer
{
    float Score(VanillaTargetScore vanilla, Settlement target, Army.ArmyTypes missionType, MobileParty party, float ourStrength);

    float SiegeTravelTerm(Settlement target, MobileParty party);
}

public sealed class TargetScorer : ITargetScorer
{
    internal const string SiegeId = "taom.army-targeting.ladder-siege";
    internal const string ReliefId = "taom.army-targeting.ladder-relief";
    internal const string CampFullId = "taom.army-targeting.camp-full";
    internal const string WeakHomeId = "taom.army-targeting.weak-home";
    private static readonly OutcomeCounter Sieges = Outcomes.Counter(SiegeId);
    private static readonly OutcomeCounter Reliefs = Outcomes.Counter(ReliefId);
    private static readonly OutcomeCounter CampFull = Outcomes.Counter(CampFullId);
    private static readonly OutcomeCounter WeakHome = Outcomes.Counter(WeakHomeId);

    private readonly TargetLadderService _ladder;
    private readonly IArmyTargetingService _service;
    private readonly IArmyTargetingSettingsProvider _settings;
    private readonly ITargetScoreContextFactory _contexts;
    private readonly ISiegeSituation _sieges;
    private readonly IFortStanding _forts;

    public TargetScorer(
        TargetLadderService ladder,
        IArmyTargetingService service,
        IArmyTargetingSettingsProvider settings,
        ITargetScoreContextFactory contexts,
        ISiegeSituation sieges,
        IFortStanding forts)
    {
        _ladder = ladder;
        _service = service;
        _settings = settings;
        _contexts = contexts;
        _sieges = sieges;
        _forts = forts;
    }

    private bool IsLadderOn => _settings.EnableArmyStrategicIntelligence && _ladder.Enabled;

    public float Score(VanillaTargetScore vanilla, Settlement target, Army.ArmyTypes missionType, MobileParty party, float ourStrength)
    {
        if (!IsLadderOn)
            return ScoreWithoutLadder(vanilla, target, missionType, party, ourStrength);

        switch (missionType)
        {
            case Army.ArmyTypes.Besieger:
                return ScoreSiege(vanilla, target, missionType, party, ourStrength);
            case Army.ArmyTypes.Defender when _sieges.IsUnderHostileSiege(target, party.MapFaction):
                return ScoreRelief(vanilla, target, missionType, party, ourStrength);
            case Army.ArmyTypes.Defender:
                return ScoreWithoutLadder(vanilla, target, missionType, party, ourStrength)
                    * (target.IsVillage ? _ladder.VillageDefence : _ladder.OverallScale);
            default:
                return ScoreWithoutLadder(vanilla, target, missionType, party, ourStrength);
        }
    }

    public float SiegeTravelTerm(Settlement target, MobileParty party)
    {
        if (!IsLadderOn)
            return 1f;

        float travel = _ladder.TravelTerm(_sieges.TravelDays(party, target));
        var siege = party.SiegeEvent;
        if (siege == null || siege.BesiegedSettlement != target || !target.IsTown
            || party.MapFaction == null || siege.BesiegerCamp?.MapFaction != party.MapFaction)
            return travel;

        string? attackerId = party.MapFaction.StringId;
        var move = _ladder.BesiegeMove(attackerId, target.StringId);
        float aggression = _service.GetStrengthMultiplier(attackerId);
        float starveFactor = _ladder.StarveFactor(move, aggression);
        if (ClassifyStandingCamp(target, party, move, starveFactor, 0f, out bool isStarveAttempt, out _))
        {
            travel *= _ladder.WeakCampHoldTerm(isStarveAttempt, move, aggression);
            if (_sieges.IsAiLedSiege(target) && !TargetScoreContextFactory.IsAssaulting(party, target))
                travel *= HomeSiegeWeakMultiplier(party);
        }

        return travel;
    }

    private float ScoreWithoutLadder(
        VanillaTargetScore vanilla, Settlement target, Army.ArmyTypes missionType, MobileParty party, float ourStrength)
    {
        float baseScore = vanilla(target, missionType, party, _contexts.StrengthForVanilla(missionType, party, ourStrength));
        if (!(baseScore > 0f))
            return baseScore;

        return _service.ApplyTargetScoreModifiers(_contexts.Create(target, missionType, party, ourStrength, baseScore));
    }

    private float ScoreSiege(
        VanillaTargetScore vanilla, Settlement target, Army.ArmyTypes missionType, MobileParty party, float ourStrength)
    {
        if (target.IsCastle && _sieges.IsOwnAiSiegeOfOthers(target, party))
        {
            float camp = _sieges.BesiegerStrength(target);
            float inside = _sieges.GarrisonStrength(target);
            if (_ladder.HasEnoughBesiegers(camp, inside))
            {
                CampFull.Pass();
                return 0f;
            }
        }

        string? attackerId = party.MapFaction?.StringId;
        var move = _ladder.BesiegeMove(attackerId, target.StringId);
        float aggression = _service.GetStrengthMultiplier(attackerId);
        float starveFactor = target.IsTown ? _ladder.StarveFactor(move, aggression) : 0f;

        var siege = target.SiegeEvent;
        bool ownSiegeStands = siege != null && party.MapFaction != null && siege.BesiegerCamp?.MapFaction == party.MapFaction;

        float baseScore;
        bool isStarveAttempt = false;
        bool isAggressionAttempt = false;

        if (ownSiegeStands)
        {
            baseScore = vanilla(target, missionType, party, _ladder.BesiegerStrength(move, ourStrength, aggression));
            if (!(baseScore > 0f))
                return baseScore;

            ClassifyStandingCamp(target, party, move, starveFactor, ourStrength, out isStarveAttempt, out isAggressionAttempt);
        }
        else if (!TryProbeSiege(
            vanilla, target, missionType, party, ourStrength, move, aggression, starveFactor,
            out baseScore, out isStarveAttempt, out isAggressionAttempt))
        {
            return baseScore;
        }

        bool isRetake = move == LadderMove.Retake;
        var viewer = isRetake ? party.MapFaction : target.MapFaction;
        float score = _ladder.Score(new LadderFacts
        {
            BaseScore = baseScore,
            Move = move,
            IsCastle = target.IsCastle,
            FortId = target.StringId,
            ViewerId = viewer?.StringId,
            IsLastFort = isRetake && _forts.IsLastFort(target, viewer),
            Geography = _forts.Geography(target, party.MapFaction!),
            ExposureInTownGaps = _forts.ExposureInTownGaps(target, viewer),
            IsRunningSiege = party.TargetSettlement == target && party.SiegeEvent?.BesiegedSettlement == target,
            IsAggressionAttempt = isAggressionAttempt,
            IsStarveAttempt = isStarveAttempt,
        });
        if (target.IsTown && (isStarveAttempt || isAggressionAttempt)
            && !TargetScoreContextFactory.IsAssaulting(party, target)
            && (!ownSiegeStands || (party.SiegeEvent != siege && _sieges.IsAiLedSiege(target))))
            score *= HomeSiegeWeakMultiplier(party);
        Sieges.Pass();
        return _service.ApplyTargetScoreModifiers(_contexts.Create(target, missionType, party, ourStrength, score));
    }

    private float HomeSiegeWeakMultiplier(MobileParty party)
    {
        float term = _ladder.HomeSiegeWeakTerm(_contexts.NearestHomeSiegeDays(party));
        if (term < 1f)
            WeakHome.Pass();
        return term;
    }

    private bool ClassifyStandingCamp(
        Settlement target,
        MobileParty party,
        LadderMove move,
        float starveFactor,
        float joiningStrength,
        out bool isStarveAttempt,
        out bool isAggressionAttempt)
    {
        isStarveAttempt = false;
        isAggressionAttempt = false;
        if (!(starveFactor > 0f))
            return false;

        float camp = _sieges.BesiegerStrength(target);
        float inside = _sieges.GarrisonStrength(target);
        float total = party.SiegeEvent?.BesiegedSettlement == target ? camp : camp + joiningStrength;
        if (_ladder.MeetsNormalOdds(move, total, _sieges.DefenceEstimate(target, inside)))
            return false;

        isStarveAttempt = !_forts.IsStronghold(target);
        isAggressionAttempt = !isStarveAttempt;
        return true;
    }

    private bool TryProbeSiege(
        VanillaTargetScore vanilla,
        Settlement target,
        Army.ArmyTypes missionType,
        MobileParty party,
        float ourStrength,
        LadderMove move,
        float aggression,
        float starveFactor,
        out float baseScore,
        out bool isStarveAttempt,
        out bool isAggressionAttempt)
    {
        isStarveAttempt = false;
        isAggressionAttempt = false;

        bool canStarve = starveFactor > 0f && !_forts.IsStronghold(target);
        if (!canStarve)
            starveFactor = 0f;

        float attempt = 0f;
        float weakFactor = _ladder.WeakFactor(move, aggression, canStarve);
        if (weakFactor > 0f)
        {
            attempt = vanilla(target, missionType, party, ourStrength * weakFactor);
            if (!(attempt > 0f))
            {
                baseScore = attempt;
                return false;
            }

            if (starveFactor > 0f && weakFactor > starveFactor)
            {
                float starveAttempt = vanilla(target, missionType, party, ourStrength * starveFactor);
                if (!(starveAttempt > 0f))
                {
                    baseScore = attempt;
                    isAggressionAttempt = true;
                    return true;
                }

                attempt = starveAttempt;
            }
        }

        baseScore = vanilla(target, missionType, party, _ladder.BesiegerStrength(move, ourStrength, aggression));
        if (attempt > 0f && !(baseScore > 0f))
        {
            baseScore = attempt;
            isStarveAttempt = starveFactor > 0f;
            isAggressionAttempt = !isStarveAttempt;
            return true;
        }

        return baseScore > 0f;
    }

    private float ScoreRelief(
        VanillaTargetScore vanilla, Settlement target, Army.ArmyTypes missionType, MobileParty party, float ourStrength)
    {
        float besiegers = _sieges.BesiegerStrength(target);
        float friends = _sieges.ReliefOnTheWay(target, party);
        var holder = party.MapFaction!;
        bool isLastFort = _forts.IsLastFort(target, holder);
        float minOdds = _ladder.ReliefMinOdds(target.StringId, holder.StringId, target.IsCastle, isLastFort);
        float strength = _ladder.DefenderStrength(ourStrength, friends, besiegers, minOdds);
        if (!(strength > 0f))
            return 0f;

        float baseScore = vanilla(target, missionType, party, strength);
        if (!(baseScore > 0f))
            return baseScore;

        float score = _ladder.Score(new LadderFacts
        {
            BaseScore = baseScore,
            Move = LadderMove.Defend,
            IsCastle = target.IsCastle,
            FortId = target.StringId,
            ViewerId = holder.StringId,
            IsLastFort = isLastFort,
            Geography = _forts.Geography(target, holder),
            ExposureInTownGaps = _forts.ExposureInTownGaps(target, holder),
            IsCovered = _ladder.IsCovered(friends, besiegers),
        });
        Reliefs.Pass();
        var context = _contexts.Create(target, missionType, party, ourStrength, score);
        context.HasLadderScore = true;
        return _service.ApplyTargetScoreModifiers(context);
    }
}
