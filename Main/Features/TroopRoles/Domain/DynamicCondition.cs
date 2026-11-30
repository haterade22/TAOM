using System;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>The inputs a dynamic condition may read. A hook that serves a rule reads only the inputs its profile's rules need.</summary>
[Flags]
public enum DynamicNeeds
{
    None = 0,
    Team = 1,
    Formation = 2,
    Speed = 4,
    Health = 8,
}

/// <summary>The troop's formation as the dynamic keys see it: whether he has one, whether it is in the shield wall, whether it is braced (a square or a circle), how many units it holds.</summary>
public readonly struct FormationReading
{
    public FormationReading(bool known, bool shieldWall, int count, bool square = false)
    {
        Known = known;
        ShieldWall = shieldWall;
        Count = count;
        Square = square;
    }

    public bool Known { get; }

    public bool ShieldWall { get; }

    /// <summary>The formation stands in the Square or the Circle arrangement: the two stances of a formation braced against horse.</summary>
    public bool Square { get; }

    public int Count { get; }
}

/// <summary>
/// What one troop's dynamic rules are asked about, taken from data the engine already holds (the blow's <c>AttackInformation</c>, or the agent
/// the morale model passes) and the team board. Plain values, so the evaluation names no engine type. A value that was not read is
/// <c>default</c> or NaN, which no key accepts.
/// </summary>
public readonly struct DynamicInputs
{
    public DynamicInputs(TeamReading team, FormationReading formation, float speed, float healthRate)
    {
        Team = team;
        Formation = formation;
        Speed = speed;
        HealthRate = healthRate;
    }

    public TeamReading Team { get; }

    public FormationReading Formation { get; }

    /// <summary>The troop's own speed in metres a second.</summary>
    public float Speed { get; }

    /// <summary>The troop's hit points over his limit.</summary>
    public float HealthRate { get; }
}

/// <summary>
/// The dynamic keys of one conditional entry (#1652 slice 3, docs/features/troop-roles.md): <c>outnumbered</c>, <c>winning</c>,
/// <c>leaderDead</c>, <c>still</c>, <c>shieldWall</c>, <c>braced</c>, <c>inBody</c> and <c>healthBelow</c>. A key that was not named is not asked. Every
/// key must hold, and each is a positive requirement, so an input that is NaN, not read or out of range never satisfies one.
/// Immutable and pure: any thread may call <see cref="Holds"/>.
/// </summary>
public sealed class DynamicCondition
{
    /// <summary>The speed under which a troop is still.</summary>
    public const float StillBelow = 0.5f;

    public DynamicCondition(float outnumberedFrom = float.NaN, bool? winning = null, bool? leaderDead = null, bool still = false, bool shieldWall = false,
        int inBody = 0, float healthBelow = float.NaN, bool braced = false)
    {
        OutnumberedFrom = outnumberedFrom;
        Winning = winning;
        LeaderDead = leaderDead;
        Still = still;
        ShieldWall = shieldWall;
        InBody = inBody;
        HealthBelow = healthBelow;
        Braced = braced;
        Needs = NeedsOf(this);
    }

    /// <summary>The ratio from which the team is outnumbered; NaN when the key is not named.</summary>
    public float OutnumberedFrom { get; }

    public bool? Winning { get; }

    public bool? LeaderDead { get; }

    public bool Still { get; }

    public bool ShieldWall { get; }

    /// <summary>The troop's formation must stand in the Square or the Circle arrangement (<c>braced</c>): what the brace behaviours order, and what a player orders himself.</summary>
    public bool Braced { get; }

    /// <summary>The units the troop's formation must hold; zero when the key is not named.</summary>
    public int InBody { get; }

    /// <summary>The fraction of hit points the troop must be under; NaN when the key is not named.</summary>
    public float HealthBelow { get; }

    /// <summary>The inputs the keys read, so a hook can skip a native read no rule of the profile asks about.</summary>
    public DynamicNeeds Needs { get; }

    public bool Holds(in DynamicInputs inputs)
    {
        if (!float.IsNaN(OutnumberedFrom) && !(inputs.Team.Known && inputs.Team.Ratio >= OutnumberedFrom))
            return false;
        if (Winning.HasValue && !(inputs.Team.Known && inputs.Team.Winning == Winning.Value))
            return false;
        if (LeaderDead.HasValue && !(inputs.Team.Known && inputs.Team.LeaderDead == LeaderDead.Value))
            return false;
        if (Still && !(inputs.Speed >= 0f && inputs.Speed < StillBelow))
            return false;
        if (ShieldWall && !(inputs.Formation.Known && inputs.Formation.ShieldWall))
            return false;
        if (Braced && !(inputs.Formation.Known && inputs.Formation.Square))
            return false;
        if (InBody > 0 && !(inputs.Formation.Known && inputs.Formation.Count >= InBody))
            return false;
        return float.IsNaN(HealthBelow) || (inputs.HealthRate >= 0f && inputs.HealthRate < HealthBelow);
    }

    private static DynamicNeeds NeedsOf(DynamicCondition c)
    {
        var needs = DynamicNeeds.None;
        if (!float.IsNaN(c.OutnumberedFrom) || c.Winning.HasValue || c.LeaderDead.HasValue)
            needs |= DynamicNeeds.Team;
        if (c.Still)
            needs |= DynamicNeeds.Speed;
        if (c.ShieldWall || c.Braced || c.InBody > 0)
            needs |= DynamicNeeds.Formation;
        if (!float.IsNaN(c.HealthBelow))
            needs |= DynamicNeeds.Health;
        return needs;
    }
}
