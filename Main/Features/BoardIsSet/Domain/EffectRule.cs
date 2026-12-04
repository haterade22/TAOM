namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>What one kind of hit leaves: <see cref="Step"/> more of the effect, up to <see cref="Cap"/>, for a number of rounds.</summary>
internal sealed class EffectRule
{
    public EffectRule(BoardEffect effect, int step, int cap, int rounds)
    {
        Effect = effect;
        Step = step;
        Cap = cap;
        Rounds = rounds;
    }

    public BoardEffect Effect { get; }

    public int Step { get; }

    public int Cap { get; }

    public int Rounds { get; }
}
