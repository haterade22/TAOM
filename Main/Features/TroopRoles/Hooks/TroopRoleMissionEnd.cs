using TAOM.Core.Logging;
using TaleWorlds.Core;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// The mission end's check lines (#1649): gathers the counts the hooks kept, the aura pulse's totals (the rally's and, since #1652 slice 7, the auras') and the generals named, and
/// hands them to <see cref="TroopRoleChecks.AtMissionEnd"/>. Main thread, once per mission, before the runtime is cleared.
/// Boundary code, game-tested (ADR-008): the formatting and every branch of it are TroopRoleChecks'.
/// </summary>
internal static class TroopRoleMissionEnd
{
    internal static void Write(IOutcomeLog log, TroopRoleRuntime runtime, AuraPulse pulse, double liveSeconds)
    {
        var snapshot = Read(runtime, pulse, liveSeconds);
        TroopRoleChecks.AtMissionEnd(log, runtime.Telemetry.MissionKey, runtime.Live, snapshot, SlotName);
    }

    /// <summary>The counts so far: what <see cref="Write"/> hands the check lines, and what the command trial's roles step reads while the battle runs.</summary>
    internal static TroopRoleSnapshot Read(TroopRoleRuntime runtime, AuraPulse pulse, double liveSeconds)
    {
        var snapshot = runtime.Telemetry.Snapshot();
        snapshot.Seconds = liveSeconds;
        snapshot.RangeStoodDown = runtime.RangeProbes.StoodDown;
        snapshot.RallySources = pulse.SourcesRegistered;
        snapshot.RallyPulses = pulse.Pulses;
        snapshot.RallyAllies = pulse.AlliesRallied;
        snapshot.RallyMorale = pulse.MoraleGiven;
        snapshot.RallySlowestMs = pulse.SlowestFrameMs;
        snapshot.RallyFirstMs = pulse.FirstFrameMs;
        snapshot.RallyNearby = pulse.NearbySeen;
        snapshot.RallySlowestAt = pulse.SlowestAtSeconds;
        snapshot.RallyTotalMs = pulse.TotalFrameMs;
        snapshot.RallyStoodDown = pulse.StoodDown;
        snapshot.HeartenSources = pulse.Hearten.Sources;
        snapshot.HeartenRolls = pulse.Hearten.Rolls;
        snapshot.HeartenWins = pulse.Hearten.Wins;
        snapshot.HeartenCleansed = pulse.Hearten.Cleansed;
        snapshot.HeartenEffectsRemoved = pulse.Hearten.EffectsRemoved;
        snapshot.HeartenStoodDown = pulse.Hearten.StoodDown;
        snapshot.AuraSources = pulse.AuraSources;
        snapshot.AuraBearers = pulse.AuraBearers;
        snapshot.AuraPulses = pulse.AuraPulses;
        snapshot.AuraMorale = pulse.AuraMorale;
        snapshot.AuraMaxStrength = pulse.AuraMaxStrength;
        snapshot.AuraSlowestMs = pulse.SlowestFrameMs;
        snapshot.AuraTotalMs = pulse.TotalFrameMs;
        snapshot.AuraRowsDropped = pulse.RowsDropped;
        snapshot.PoisonVictims = runtime.Effects.PoisonVictims;
        snapshot.PoisonTicks = runtime.Effects.PoisonTicks;
        snapshot.PoisonHealth = runtime.Effects.PoisonHealth;
        snapshot.PoisonMax = runtime.Effects.MaxPoison;
        snapshot.CareerHeroes = runtime.LedHeroes;
        snapshot.CareerTroops = runtime.LedTroops;
        snapshot.EffectsOn = runtime.EffectsLive;
        snapshot.EffectsStoodDown = runtime.Effects.StoodDown;
        snapshot.EffectHits = runtime.Effects.Hits;
        snapshot.EffectsDropped = runtime.Effects.Dropped;
        snapshot.BleedVictims = runtime.Effects.BleedVictims;
        snapshot.BleedTicks = runtime.Effects.BleedTicks;
        snapshot.BleedHealth = runtime.Effects.BleedHealth;
        snapshot.BleedMax = runtime.Effects.MaxBleed;
        snapshot.SunderVictims = runtime.Effects.SunderVictims;
        snapshot.SunderMax = runtime.Effects.MaxSunder;
        snapshot.MoraleVictims = runtime.Effects.MoraleVictims;
        snapshot.MoraleTicks = runtime.Effects.MoraleTicks;
        snapshot.MoraleTaken = runtime.Effects.MoraleTaken;
        snapshot.MoraleMax = runtime.Effects.MaxMorale;
        snapshot.MoraleWalled = runtime.Effects.Walled;
        snapshot.SlowVictims = runtime.Effects.SlowVictims;
        snapshot.SlowRefreshes = runtime.Effects.SlowRefreshes;
        snapshot.SlowMax = runtime.Effects.MaxSlow;
        snapshot.WheelCarts = runtime.Wheels.CartsSeen;
        snapshot.WheelsRefused = runtime.Wheels.Refused;
        snapshot.WheelRolls = runtime.Wheels.Rolls;
        snapshot.WheelFloored = runtime.Wheels.Floored;
        snapshot.WheelResisted = runtime.Wheels.Resisted;
        snapshot.WheelsStoodDown = runtime.Wheels.StoodDown;
        snapshot.ChargedShaken = runtime.Effects.UnsteadyShaken;
        snapshot.ChargedMorale = runtime.Effects.UnsteadyMoraleTaken;
        snapshot.RecklessKills = runtime.Reckless.Kills;
        snapshot.RecklessMorale = runtime.Reckless.MoraleGiven;
        snapshot.RecklessRolls = runtime.Reckless.Rolls;
        snapshot.RecklessStarted = runtime.Reckless.Started;
        snapshot.RecklessExtended = runtime.Reckless.Extended;
        snapshot.RecklessEnded = runtime.Reckless.Ended;
        snapshot.RecklessKeptOrders = runtime.Reckless.KeptOrders;
        snapshot.RecklessStoodDown = runtime.Reckless.StoodDown;
        snapshot.Commanders = runtime.CommanderCount();
        snapshot.BoardTicks = runtime.Board.Ticks;
        snapshot.BoardTeams = runtime.Board.TeamsSeen;
        snapshot.BoardMaxRatio = runtime.Board.MaxRatio;
        snapshot.LeaderDeaths = runtime.Board.LeaderDeaths;
        snapshot.SwayConfigured = runtime.Resolver.HasAnySway;
        return snapshot;
    }

    /// <summary>The engine's name for a formation class index, for the slot list.</summary>
    private static string SlotName(int slot) => ((FormationClass)slot).ToString();
}
