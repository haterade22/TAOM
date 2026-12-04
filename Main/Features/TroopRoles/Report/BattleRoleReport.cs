using System.Collections.Generic;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles.Report;

/// <summary>Aggregated numbers and score for one role row (or the single no-role row) on one battle side.</summary>
public sealed class RoleReportEntry
{
    public RoleReportEntry(bool hasRole, TroopRoleFunction function, int standing, int kills, long uses,
        int dead, int wounded, int routed, int score, bool isBestEligible)
    {
        HasRole = hasRole;
        Function = function;
        Standing = standing;
        Kills = kills;
        Uses = uses;
        Dead = dead;
        Wounded = wounded;
        Routed = routed;
        Score = score;
        IsBestEligible = isBestEligible;
    }

    public bool HasRole { get; }

    public TroopRoleFunction Function { get; }

    public int Standing { get; }

    public int Kills { get; }

    public long Uses { get; }

    public int Dead { get; }

    public int Wounded { get; }

    public int Routed { get; }

    public int Men => Standing + Dead + Wounded + Routed;

    public int Score { get; }

    public bool IsBestEligible { get; }
}

/// <summary>Aggregated numbers and score for one weight class (excluding heroes and troops without a role) on one battle side.</summary>
public sealed class WeightReportEntry
{
    public WeightReportEntry(TroopRoleWeight weight, int standing, int kills, int dead, int wounded, int routed, int score, bool isBestEligible)
    {
        Weight = weight;
        Standing = standing;
        Kills = kills;
        Dead = dead;
        Wounded = wounded;
        Routed = routed;
        Score = score;
        IsBestEligible = isBestEligible;
    }

    public TroopRoleWeight Weight { get; }

    public int Standing { get; }

    public int Kills { get; }

    public int Dead { get; }

    public int Wounded { get; }

    public int Routed { get; }

    public int Men => Standing + Dead + Wounded + Routed;

    public int Score { get; }

    public bool IsBestEligible { get; }
}

/// <summary>The winning non-hero troop of one battle side after merging identical troops across parties.</summary>
public sealed class TroopReportBest
{
    public TroopReportBest(string name, TroopRoleFunction function, int men, int kills, int score)
    {
        Name = name;
        Function = function;
        Men = men;
        Kills = kills;
        Score = score;
    }

    public string Name { get; }

    public TroopRoleFunction Function { get; }

    public int Men { get; }

    public int Kills { get; }

    public int Score { get; }
}

/// <summary>One role function's share of a mark's uses on one battle side.</summary>
public readonly struct RoleUseCount
{
    public RoleUseCount(TroopRoleFunction function, long count)
    {
        Function = function;
        Count = count;
    }

    public TroopRoleFunction Function { get; }

    public long Count { get; }
}

/// <summary>Total uses of one effect mark on one battle side, with at most five contributing roles ordered highest first.</summary>
public sealed class MarkReportEntry
{
    public MarkReportEntry(EffectMark mark, long total, IReadOnlyList<RoleUseCount> topRoles)
    {
        Mark = mark;
        Total = total;
        TopRoles = topRoles;
    }

    public EffectMark Mark { get; }

    public long Total { get; }

    public IReadOnlyList<RoleUseCount> TopRoles { get; }
}

/// <summary>Complete role report for one side of a battle.</summary>
public sealed class SideReport
{
    public SideReport(int side, int totalMen, IReadOnlyList<RoleReportEntry> roles, IReadOnlyList<WeightReportEntry> weights,
        IReadOnlyList<MarkReportEntry> marks, RoleReportEntry? bestRole, WeightReportEntry? bestWeight, TroopReportBest? bestTroop,
        MarkReportEntry? mostUsed)
    {
        Side = side;
        TotalMen = totalMen;
        Roles = roles;
        Weights = weights;
        Marks = marks;
        BestRole = bestRole;
        BestWeight = bestWeight;
        BestTroop = bestTroop;
        MostUsed = mostUsed;
    }

    public int Side { get; }

    public int TotalMen { get; }

    public bool HasScore => TotalMen > 0;

    public bool HasAnyUse => MostUsed != null;

    public IReadOnlyList<RoleReportEntry> Roles { get; }

    public IReadOnlyList<WeightReportEntry> Weights { get; }

    public IReadOnlyList<MarkReportEntry> Marks { get; }

    public RoleReportEntry? BestRole { get; }

    public WeightReportEntry? BestWeight { get; }

    public TroopReportBest? BestTroop { get; }

    public MarkReportEntry? MostUsed { get; }
}

/// <summary>Both sides' role reports for a battle, indexed by Bannerlord's BattleSideEnum integer value (0 defender, 1 attacker).</summary>
public sealed class BattleRoleReport
{
    public const int DefenderSide = 0;
    public const int AttackerSide = 1;

    public BattleRoleReport(SideReport defenders, SideReport attackers) =>
        Sides = new[] { defenders, attackers };

    public IReadOnlyList<SideReport> Sides { get; }

    public SideReport Defenders => Sides[DefenderSide];

    public SideReport Attackers => Sides[AttackerSide];

    public SideReport Side(int side) => Sides[side];
}
