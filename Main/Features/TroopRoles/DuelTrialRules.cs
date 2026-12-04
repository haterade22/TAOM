using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>The two armies of the duel step: troop A and its count, troop B and its count, whether A stands on the player's side (the defenders) or on the enemy's (the attackers), and whether A
/// stands in Shield Wall and holds while B charges (<see cref="DuelTrialRules.WallsSide"/>).</summary>
internal sealed record DuelArmies(string A, int CountA, string B, int CountB, bool AOnPlayerSide, bool AWall = false)
{
    internal SeatTrialGroup PlayerGroup => AOnPlayerSide ? new SeatTrialGroup(A, CountA) : new SeatTrialGroup(B, CountB);

    internal SeatTrialGroup EnemyGroup => AOnPlayerSide ? new SeatTrialGroup(B, CountB) : new SeatTrialGroup(A, CountA);

    internal string ASide => AOnPlayerSide ? "player" : "enemy";

    internal string AOrder => AWall ? "wall" : "charge";
}

/// <summary>One battle the arm file lists (#1678): the ids as it wrote them, kept for the line that refuses the battle, and its armies, or why there are none.</summary>
internal sealed record DuelRow(string? A, string? B, DuelArmies? Armies, string? Problem);

/// <summary>How a duel's mission runs: the mission seconds every frame adds (0 is the frame's own real time), and whether the scene is drawn.</summary>
internal readonly record struct DuelPace(float StepSeconds, bool Drawn);

/// <summary>One look at one side's men of its duel troop, the hero left out: the live men, those of them who run, those on a mount, the sum of their health and of their full health, and
/// their mean place on the ground (no number when the side has nobody).</summary>
internal readonly record struct DuelSideReading(int Men, int Fleeing, int Mounted, float Health, float HealthLimit, float CentreX = float.NaN, float CentreY = float.NaN)
{
    /// <summary>The live men who do not run.</summary>
    internal int Fighting => Men - Fleeing;
}

/// <summary>What the duel's watch saw: the armies, each troop's culture, each side at the battle's first tick, at the charge and at the end, the real and the mission seconds of the watch,
/// how far the hero was moved aside (NaN when there was no hero to move), and the mission's pace.</summary>
internal sealed record DuelFight(DuelArmies Duel, string ACulture, string BCulture, DuelSideReading AFirst, DuelSideReading AStart, DuelSideReading ALeft, DuelSideReading BFirst,
    DuelSideReading BStart, DuelSideReading BLeft, float RealSeconds, float MissionSeconds, float HeroMoved, DuelPace Pace);

/// <summary>
/// The battle rows, the times, the end rule and the result line of the roles_duel step of the command trial (#1670, docs/reference/unattended-game-runs.md): troop A against troop B in a custom battle, both
/// sides held still from the battle's first tick, then ordered to charge (or, when the row asks for the wall, A in Shield Wall at its own place while B charges), until a side has no fighting man left or the watch limit. The step is a measurement: it passes whenever it measured, and it fails only
/// when it could not. Its times are mission seconds, because a fixed step runs the mission faster than the wall clock; the wait for the battle and the budget are real seconds.
/// </summary>
internal static class DuelTrialRules
{
    /// <summary>The most men of one troop a side may field. Two full sides and the hero fit the smallest Battle Size option of the game, so every man stands at the start and none comes as a reinforcement.</summary>
    internal const int MaxCount = 99;

    internal const float BattleWaitSeconds = RolesTrialRules.BattleWaitSeconds;

    /// <summary>Mission seconds after the battle begins at which the counts start and both sides are ordered to charge: long enough for the formations to stand. Both sides are held still until then.</summary>
    internal const float DeploySeconds = 4f;

    /// <summary>Mission seconds from the charge order at which the watch ends when both sides still fight.</summary>
    internal const float WatchLimitSeconds = 150f;

    internal const float ReadEverySeconds = RolesTrialRules.ReadEverySeconds;

    /// <summary>The step's budget in real seconds: the wait for the battle, the deployment, the longest watch, ten seconds for the verdict, and a margin for a PC that draws fewer frames a second than the fixed
    /// step needs to keep up with the wall clock.</summary>
    internal const float BudgetSeconds = 300f;

    /// <summary>The distances behind the own side's centre, farthest first, at which the hero may stand out of the fight.</summary>
    internal static readonly IReadOnlyList<float> AsideDistances = new[] { 80f, 60f, 40f };

    /// <summary>Two centres closer than this give no direction to move the hero in.</summary>
    private const float MinCentreDistance = 1f;

    /// <summary>One battle from its line <c>a,count_a,b,count_b[,player|enemy[,charge|wall]]</c>; a line of another shape, or with a bad value, has no armies and says why, starting with the value it names. An id is a non-empty run of ASCII letters, digits, underscores, dots and hyphens; a count is a whole number from 1 to <see cref="MaxCount"/>; the side is player (the default) or enemy; the order of A is charge (the default) or wall.</summary>
    internal static DuelRow Row(string text)
    {
        var parts = text.Split(',').Select(p => p.Trim()).ToArray();
        if (parts.Length < 4 || parts.Length > 6)
            return new DuelRow(null, null, null, "row=" + text.Trim() + " is not a,count_a,b,count_b[,player|enemy[,charge|wall]]");
        var side = parts.Length >= 5 ? parts[4].ToLowerInvariant() : "";
        var order = parts.Length == 6 ? parts[5].ToLowerInvariant() : "";
        var countA = CountProblem("count_a", parts[1], out var na);
        var countB = CountProblem("count_b", parts[3], out var nb);
        var problem = IdProblem("a", parts[0]) ?? countA ?? IdProblem("b", parts[2]) ?? countB
            ?? (side is "" or "player" or "enemy" ? null : "a_side=" + parts[4] + " is neither player nor enemy")
            ?? (order is "" or "charge" or "wall" ? null : "a_order=" + parts[5] + " is neither charge nor wall");
        return new DuelRow(parts[0], parts[2], problem == null ? new DuelArmies(parts[0], na, parts[2], nb, side != "enemy", order == "wall") : null, problem);
    }

    /// <summary>Whether the duel's order puts the player's side (<paramref name="playerSide"/> true) or the other side in Shield Wall at its own place, in place of the hold or the charge it gives
    /// the other formations (#1738, #1740): A's side only, and only when its row asks for the wall.</summary>
    internal static bool WallsSide(DuelArmies duel, bool playerSide) => duel.AWall && playerSide == duel.AOnPlayerSide;

    /// <summary>The value a problem of <see cref="Row"/> names.</summary>
    internal static string KeyOf(string problem)
    {
        var end = problem.IndexOfAny(new[] { '=', ' ' });
        return end < 0 ? problem : problem.Substring(0, end);
    }

    /// <summary>The watch ends at its limit, or when either side has no fighting man left. A time that is no number ends it.</summary>
    internal static bool WatchIsOver(float watched, DuelSideReading a, DuelSideReading b) =>
        !(watched < WatchLimitSeconds) || a.Fighting <= 0 || b.Fighting <= 0;

    /// <summary>a or b when only that side still fights, draw when neither does, none while both do (the watch reached its limit).</summary>
    internal static string Winner(DuelSideReading a, DuelSideReading b) =>
        a.Fighting > 0 && b.Fighting <= 0 ? "a" : b.Fighting > 0 && a.Fighting <= 0 ? "b" : a.Fighting <= 0 && b.Fighting <= 0 ? "draw" : "none";

    /// <summary>wipe when a beaten side has no live man, rout when its live men all run, limit when both sides still fight. When both sides are beaten, wipe only when neither has a live man.</summary>
    internal static string Ended(DuelSideReading a, DuelSideReading b)
    {
        if (a.Fighting > 0 && b.Fighting > 0)
            return "limit";
        if (a.Fighting <= 0 && b.Fighting <= 0)
            return a.Men <= 0 && b.Men <= 0 ? "wipe" : "rout";
        var beaten = a.Fighting <= 0 ? a : b;
        return beaten.Men <= 0 ? "wipe" : "rout";
    }

    /// <summary>Metres between the centres of two readings; no number when either side had nobody.</summary>
    internal static float Distance(DuelSideReading from, DuelSideReading to)
    {
        if (from.Men <= 0 || to.Men <= 0)
            return float.NaN;
        var dx = to.CentreX - from.CentreX;
        var dy = to.CentreY - from.CentreY;
        return (float)Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>Points behind the own side's centre, on the far side from the foe's, at each of <see cref="AsideDistances"/>; none when a centre is no number or the two are too close for a direction.</summary>
    internal static IReadOnlyList<(float X, float Y)> AsidePoints(float ownX, float ownY, float foeX, float foeY)
    {
        var dx = ownX - foeX;
        var dy = ownY - foeY;
        var length = (float)Math.Sqrt(dx * dx + dy * dy);
        if (!(length >= MinCentreDistance) || float.IsInfinity(length))
            return Array.Empty<(float, float)>();
        return AsideDistances.Select(d => (ownX + dx / length * d, ownY + dy / length * d)).ToList();
    }

    /// <summary>The first requirement the duel did not meet, or null: the Troop Roles gate was open, so the duel measured the game with its roles on.</summary>
    internal static string? FirstUnmet(RolesReading roles) => roles.Live ? null : "live";

    internal static bool Passes(RolesReading roles) => FirstUnmet(roles) == null;

    /// <summary>The facts of the step's line: <c>why=</c> first when a requirement failed, then the duel, both clocks, the mission's pace and the gap between the sides at the charge, then each side's numbers (with how far its centre
    /// moved from the battle's first tick to the charge), the hero's, and the Troop Roles counts. One token per value, so a runner reads it as key=value pairs.</summary>
    internal static string Facts(DuelFight fight, DuelTallyReading tally, RolesReading roles)
    {
        var why = FirstUnmet(roles);
        var text = new StringBuilder();
        if (why != null)
            text.Append("why=").Append(why).Append(' ');
        text.Append("a=").Append(Token(fight.Duel.A)).Append(" b=").Append(Token(fight.Duel.B)).Append(" a_side=").Append(fight.Duel.ASide).Append(" a_order=").Append(fight.Duel.AOrder)
            .Append(" a_culture=").Append(Token(fight.ACulture)).Append(" b_culture=").Append(Token(fight.BCulture))
            .Append(" winner=").Append(Winner(fight.ALeft, fight.BLeft)).Append(" ended=").Append(Ended(fight.ALeft, fight.BLeft))
            .Append(" real_s=").Append(SeatTrialRules.Num(fight.RealSeconds)).Append(" mission_s=").Append(SeatTrialRules.Num(fight.MissionSeconds))
            .Append(" step_ms=").Append(SeatTrialRules.Num(fight.Pace.StepSeconds * 1000f)).Append(" drawn=").Append(fight.Pace.Drawn ? "true" : "false")
            .Append(" gap=").Append(SeatTrialRules.Num(Distance(fight.AStart, fight.BStart)));
        Side(text, "a", fight.Duel.CountA, fight.AFirst, fight.AStart, fight.ALeft, tally.A, tally.B);
        Side(text, "b", fight.Duel.CountB, fight.BFirst, fight.BStart, fight.BLeft, tally.B, tally.A);
        var s = roles.Snapshot;
        text.Append(" hero_gave=").Append(Whole(tally.HeroGave)).Append(" hero_took=").Append(Whole(tally.HeroTook)).Append(" hero_kills=").Append(Whole(tally.HeroKills))
            .Append(" hero_moved=").Append(SeatTrialRules.Num(fight.HeroMoved))
            .Append(" live=").Append(roles.Live ? "true" : "false").Append(" calls=").Append(Whole(s.Calls)).Append(" scaled=").Append(Whole(s.Scaled))
            .Append(" charge=").Append(Whole(s.Charge)).Append(" bonus=").Append(Whole(s.Bonus)).Append(" weak=").Append(Whole(s.Weak)).Append(" might=").Append(Whole(s.Might))
            .Append(" resist=").Append(Whole(s.Resist)).Append(" dynamic=").Append(Whole(s.Dynamic)).Append(" bane=").Append(Whole(s.Bane))
            .Append(" kd_rolls=").Append(Whole(s.KnockdownRolls)).Append(" knockdowns=").Append(Whole(s.Knockdowns)).Append(" ward_rolls=").Append(Whole(s.WardRolls))
            .Append(" warded=").Append(Whole(s.Warded)).Append(" pierced=").Append(Whole(s.Pierced)).Append(" reach_knockbacks=").Append(Whole(s.ReachKnockbacks))
            .Append(" set_blows=").Append(Whole(s.SetBlows)).Append(" rears=").Append(Whole(s.Rears)).Append(" seconds=").Append(SeatTrialRules.Num((float)s.Seconds));
        return text.ToString();
    }

    /// <summary>The facts of the FAIL line the launcher writes when it refuses a duel it cannot field: the ids as the arm file wrote them, the value its row was refused for (<c>row</c> when the file has no row for the battle), and what the game lacks.</summary>
    internal static string RefusedFacts(DuelRow? row, IReadOnlyList<string> missing) =>
        "why=refused a=" + Token(row?.A) + " b=" + Token(row?.B) + " bad_key=" + (row == null ? "row" : row.Problem == null ? "none" : Token(KeyOf(row.Problem)))
        + " missing=" + (missing.Count == 0 ? "none" : string.Join(",", missing.Select(Token)));

    private static void Side(StringBuilder text, string p, int count, DuelSideReading first, DuelSideReading start, DuelSideReading left, DuelPartyCounts own, DuelPartyCounts other)
    {
        text.Append(' ').Append(p).Append("_count=").Append(Whole(count)).Append(' ').Append(p).Append("_start=").Append(Whole(start.Men))
            .Append(' ').Append(p).Append("_moved=").Append(SeatTrialRules.Num(Distance(first, start))).Append(' ').Append(p).Append("_left=").Append(Whole(left.Men)).Append(' ').Append(p).Append("_fleeing=").Append(Whole(left.Fleeing))
            .Append(' ').Append(p).Append("_mounted=").Append(Whole(left.Mounted)).Append(' ').Append(p).Append("_hp=").Append(SeatTrialRules.Num(left.Health))
            .Append(' ').Append(p).Append("_hp_full=").Append(SeatTrialRules.Num(left.HealthLimit)).Append(' ').Append(p).Append("_hp_start=").Append(SeatTrialRules.Num(start.HealthLimit))
            .Append(' ').Append(p).Append("_kills=").Append(Whole(own.Kills)).Append(' ').Append(p).Append("_dead=").Append(Whole(own.Dead))
            .Append(' ').Append(p).Append("_wounded=").Append(Whole(own.Wounded)).Append(' ').Append(p).Append("_routed=").Append(Whole(own.Routed))
            .Append(' ').Append(p).Append("_hits=").Append(Whole(own.Hits)).Append(' ').Append(p).Append("_blocked=").Append(Whole(own.Blocked))
            .Append(' ').Append(p).Append("_dmg=").Append(SeatTrialRules.Num(own.Damage)).Append(' ').Append(p).Append("_taken=").Append(SeatTrialRules.Num(other.Damage))
            .Append(' ').Append(p).Append("_mount_hits=").Append(Whole(own.MountHits)).Append(' ').Append(p).Append("_mount_dmg=").Append(SeatTrialRules.Num(own.MountDamage))
            .Append(' ').Append(p).Append("_mhits=").Append(Whole(own.MissileHits)).Append(' ').Append(p).Append("_shots=").Append(Whole(own.Shots))
            .Append(' ').Append(p).Append("_walk_shots=").Append(Whole(own.WalkShots))
            .Append(' ').Append(p).Append("_ff=").Append(SeatTrialRules.Num(own.FriendlyDamage));
    }

    private static string? IdProblem(string key, string id)
    {
        if (id.Length == 0)
            return key + " is missing";
        return id.All(c => c < 128 && (char.IsLetterOrDigit(c) || c == '_' || c == '.' || c == '-')) ? null : key + "=" + id + " is not a troop id";
    }

    private static string? CountProblem(string key, string text, out int count)
    {
        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count) && count >= 1 && count <= MaxCount)
            return null;
        return key + "=" + text + " is not a whole number from 1 to " + Whole(MaxCount);
    }

    /// <summary>One token for the line: blanks become underscores, and nothing is none.</summary>
    private static string Token(string? value)
    {
        var text = (value ?? "").Trim();
        if (text.Length == 0)
            return "none";
        var token = new StringBuilder(text.Length);
        foreach (var c in text)
            token.Append(char.IsWhiteSpace(c) ? '_' : c);
        return token.ToString();
    }

    private static string Whole(long value) => value.ToString(CultureInfo.InvariantCulture);
}
