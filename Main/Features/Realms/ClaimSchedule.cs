using System;
using System.Collections.Generic;
using System.Globalization;
using TAOM.Core.Domain;
using TAOM.Core.Logging;
using TAOM.Features.Realms.Domain.Services;

namespace TAOM.Features.Realms;

/// <summary>The hero table of a sweep (<see cref="ClaimWorld"/>), seen by the schedule and by a test fake.</summary>
internal interface ISweepWorld
{
    void BeginSweep();

    void EndSweep();
}

/// <summary>
/// Which day of the week each clan makes its AI claims on (#1715). A clan acts on the day of the week its id hashes to,
/// so each day carries about a seventh of the clans instead of the whole week's work landing in one frame. The
/// first claims come on day <c>daysInWeek</c>, as the single weekly sweep did. Engine-free: the caller reads the elapsed
/// days and the length of the week.
/// </summary>
internal static class ClaimSchedule
{
    /// <summary>The in-game check id for the daily AI claims sweep (#1715, tools/ingame_checks/1715.toml).</summary>
    internal const string DailyCheckId = "taom.realms.ai-claims";

    /// <summary>A day whose claims stay at or under this many milliseconds passes the #1715 check (debug build bar).</summary>
    internal const long MaxDayMs = 20;

    /// <summary>The weekday (0 up to <paramref name="daysInWeek"/>) the clan acts on; 0 when the week has no days.</summary>
    internal static int DayOf(string? clanId, int daysInWeek) =>
        daysInWeek > 0 ? (int)(StableHash.Of(clanId) % (uint)daysInWeek) : 0;

    /// <summary>
    /// The clan acts on this day: its weekday is today's, as the engine counts it
    /// (<c>elapsed days % days in a week</c>), and the first week is over. Over any run of <paramref name="daysInWeek"/>
    /// days in a row from day <paramref name="daysInWeek"/> on, a clan is due exactly once.
    /// </summary>
    internal static bool IsDue(string? clanId, int elapsedDays, int daysInWeek) =>
        daysInWeek > 0 && elapsedDays >= daysInWeek && elapsedDays % daysInWeek == DayOf(clanId, daysInWeek);

    /// <summary>
    /// Asks each clan due today that <paramref name="isEligible"/> accepts, in the order given. The sweep begins at
    /// the first clan to ask and ends however the day ends, so a day with nobody to ask builds no hero table and a claim that
    /// throws leaves none behind. The exception goes on, as it did from the weekly sweep.
    /// </summary>
    /// <param name="asked">How many clans were asked.</param>
    internal static List<TitleEvent> Run<TClan>(
        ISweepWorld world,
        IEnumerable<TClan> clans,
        int elapsedDays,
        int daysInWeek,
        Func<TClan, string?> idOf,
        Func<TClan, bool> isEligible,
        Func<TClan, IEnumerable<TitleEvent>> ask,
        out int asked)
    {
        var events = new List<TitleEvent>();
        var begun = false;
        asked = 0;
        try
        {
            foreach (var clan in clans)
            {
                if (!IsDue(idOf(clan), elapsedDays, daysInWeek) || !isEligible(clan))
                    continue;
                if (!begun)
                {
                    begun = true;
                    world.BeginSweep();
                }

                asked++;
                events.AddRange(ask(clan));
            }
        }
        finally
        {
            if (begun)
                world.EndSweep();
        }

        return events;
    }

    /// <summary>
    /// Records one day's AI claims to <paramref name="outcomes"/> (#1715): pass at <see cref="MaxDayMs"/> ms or less,
    /// fail above it, keyed by campaign day so each day writes one line. The first claim day of a campaign session
    /// (<paramref name="firstOfSession"/>) is a skip with its time: in the first session of a game process the runtime
    /// compiles most of the claim code in that frame (#1715), so only the later days are held to the bar.
    /// </summary>
    internal static void RecordDay(IOutcomeLog? outcomes, int day, int asked, long elapsedMs, int events, bool firstOfSession)
    {
        if (outcomes == null)
            return;
        var dayKey = day.ToString(CultureInfo.InvariantCulture);
        var detail = string.Format(CultureInfo.InvariantCulture, "day={0} clans={1} ms={2} events={3}",
            dayKey, asked, elapsedMs, events);
        if (firstOfSession)
            outcomes.Skip(DailyCheckId, dayKey, "reason=first-day " + detail);
        else if (elapsedMs <= MaxDayMs)
            outcomes.Pass(DailyCheckId, dayKey, detail);
        else
            outcomes.Fail(DailyCheckId, dayKey, detail);
    }
}
