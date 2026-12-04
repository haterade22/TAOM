namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>The dice of a weapon, such as 1d10+2. A critical hit rolls the dice twice and adds the bonus once.</summary>
internal readonly struct DamageRoll
{
    public DamageRoll(int count, int sides, int bonus)
    {
        Count = count;
        Sides = sides;
        Bonus = bonus;
    }

    public int Count { get; }

    public int Sides { get; }

    public int Bonus { get; }

    public int DiceRolled(bool critical) => critical ? Count * 2 : Count;

    public int Roll(BoardDice dice, bool critical)
    {
        var total = Bonus;
        for (var i = DiceRolled(critical); i > 0; i--)
            total += dice.Roll(Sides);
        return total;
    }

    public override string ToString() => Bonus == 0 ? $"{Count}d{Sides}" : $"{Count}d{Sides}{(Bonus > 0 ? "+" : "")}{Bonus}";
}
