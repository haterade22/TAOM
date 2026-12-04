using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles.Report;

/// <summary>One troop row of one battle side, free of engine types so <see cref="BattleRoleReportBuilder"/> is pure.</summary>
public readonly struct ReportTroop
{
    public ReportTroop(int side, string name, bool hasRole, TroopRoleFunction function, TroopRoleWeight weight, bool isHero,
        int standing, int kills, int dead, int wounded, int routed)
    {
        Side = side;
        Name = name ?? string.Empty;
        HasRole = hasRole;
        Function = function;
        Weight = weight;
        IsHero = isHero;
        Standing = standing;
        Kills = kills;
        Dead = dead;
        Wounded = wounded;
        Routed = routed;
    }

    public int Side { get; }

    public string Name { get; }

    public bool HasRole { get; }

    public TroopRoleFunction Function { get; }

    public TroopRoleWeight Weight { get; }

    public bool IsHero { get; }

    public int Standing { get; }

    public int Kills { get; }

    public int Dead { get; }

    public int Wounded { get; }

    public int Routed { get; }
}
