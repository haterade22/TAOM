namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>
/// The dice of a match. The whole state is one number, so a match can be cloned for the AI to think with, and two machines with the same seed
/// and the same commands roll the same dice (xorshift32; <c>System.Random</c> has no state to copy).
/// </summary>
internal sealed class BoardDice
{
    private const uint SeedWhenZero = 0x9E3779B9u;
    private const int WarmUpTurns = 8;

    public BoardDice(uint seed)
    {
        State = seed == 0 ? SeedWhenZero : seed;
        for (var i = 0; i < WarmUpTurns; i++)
            Next();
    }

    private BoardDice(BoardDice other) => State = other.State;

    public uint State { get; private set; }

    public BoardDice Clone() => new(this);

    /// <summary>One die with the given number of sides: 1 to <paramref name="sides"/>.</summary>
    public int Roll(int sides) => sides <= 1 ? 1 : (int)(Next() % (uint)sides) + 1;

    /// <summary>True in <paramref name="percent"/> of 100 rolls. Rolls nothing at 0 or less and at 100 or more.</summary>
    public bool Chance(int percent) => percent >= 100 || (percent > 0 && Roll(100) <= percent);

    private uint Next()
    {
        var s = State;
        s ^= s << 13;
        s ^= s >> 17;
        s ^= s << 5;
        State = s;
        return s;
    }
}
