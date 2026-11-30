using TAOM.Features.Diplomacy.Models;
using TAOM.Features.WarOfTheRingMomentum.Domain;

namespace TAOM.Features.WarOfTheRingMomentum;

/// <summary>
/// Victory evaluation + application. On a win it freezes the momentum state, ends the
/// phase-machine war (lifting all three peace-block layers), then peaces out every
/// cross-side at-war pair — strictly in that order, because MakePeaceAction is blocked
/// until the phase leaves FullWar.
/// </summary>
public interface IMomentumVictoryService
{
    /// <summary>
    /// Saves the whole day the war started, once, when the war has started and the day is finite (#1665).
    /// The session-launch sweep can start the war with no victory check after it, so it calls this itself.
    /// </summary>
    void NoteWarStart(MomentumWarState state, double elapsedCampaignDays);

    /// <summary>
    /// Returns the outcome decided by THIS call; None when the war continues (or already ended), and None
    /// before the earliest day: the later of the configured Full War day and the saved start day less one,
    /// plus MinimumWarDaysForVictory, in whole days. A day that is not finite returns None. It first calls
    /// <see cref="NoteWarStart"/>, also while victory is off.
    /// </summary>
    WarOutcome CheckAndApplyVictory(MomentumWarState state, double elapsedCampaignDays);
}
