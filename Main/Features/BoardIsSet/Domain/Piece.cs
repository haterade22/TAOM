using System;

namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>One squad in a match: who it is, where it stands and what has happened to it. Only <see cref="BoardMatch"/> changes one.</summary>
internal sealed class Piece
{
    public Piece(int id, BoardSide side, PieceStats stats, Hex hex)
    {
        Id = id;
        Side = side;
        Stats = stats;
        Hex = hex;
        Facing = side == BoardSide.West ? 0 : 3;
        Hp = stats.MaxHp;
        Nerve = stats.MaxNerve;
        StrikeBacks = stats.StrikeBacks;
        TurnStart = hex;
        Effects = new EffectStacks();
    }

    private Piece(Piece other)
    {
        Id = other.Id;
        Side = other.Side;
        Stats = other.Stats;
        Hex = other.Hex;
        Facing = other.Facing;
        Hp = other.Hp;
        Nerve = other.Nerve;
        OnBoard = other.OnBoard;
        Done = other.Done;
        MoveSpent = other.MoveSpent;
        TurnStart = other.TurnStart;
        StrikeBacks = other.StrikeBacks;
        Guarding = other.Guarding;
        Watching = other.Watching;
        CallSpent = other.CallSpent;
        SkirmishSteps = other.SkirmishSteps;
        Staggered = other.Staggered;
        BeganStaggered = other.BeganStaggered;
        ShieldWear = other.ShieldWear;
        ShieldLost = other.ShieldLost;
        Effects = other.Effects.Clone();
    }

    public int Id { get; }

    public BoardSide Side { get; }

    public PieceStats Stats { get; }

    public Hex Hex { get; set; }

    /// <summary>The direction the squad faces, as <see cref="Hex"/> numbers them.</summary>
    public int Facing { get; set; }

    /// <summary>The hit points of the whole squad.</summary>
    public int Hp { get; set; }

    public int Nerve { get; set; }

    /// <summary>False once the squad has fallen or broken.</summary>
    public bool OnBoard { get; set; } = true;

    /// <summary>True when the squad has attacked or guards: its turn is over.</summary>
    public bool Done { get; set; }

    /// <summary>The steps it has walked in this turn.</summary>
    public int MoveSpent { get; set; }

    /// <summary>Where it stood when its turn began; a charge is measured from here.</summary>
    public Hex TurnStart { get; set; }

    public int StrikeBacks { get; set; }

    public bool Guarding { get; set; }

    /// <summary>It strikes the first enemy that ends a move in front of it.</summary>
    public bool Watching { get; set; }

    public bool CallSpent { get; set; }

    /// <summary>The steps of the one move it still has after a skirmish attack.</summary>
    public int SkirmishSteps { get; set; }

    /// <summary>Thrown off its feet: it does not strike back until its next turn is over, and that turn has one action point less.</summary>
    public bool Staggered { get; set; }

    /// <summary>True in the turn that pays for a stagger. A squad thrown in its own turn pays in the one after.</summary>
    public bool BeganStaggered { get; set; }

    public int ShieldWear { get; set; }

    public bool ShieldLost { get; set; }

    public EffectStacks Effects { get; }

    public int LivingFigures => Hp <= 0 ? 0 : (Hp + Stats.HpPerFigure - 1) / Stats.HpPerFigure;

    public int AttackDice => LivingFigures * Stats.DicePerFigure;

    public int ShieldDefence => ShieldLost ? 0 : Stats.ShieldDefence;

    public int Defence => Stats.Defence - Stats.ShieldDefence + ShieldDefence;

    public int Armour => Math.Max(0, Stats.Armour - Effects[BoardEffect.Sunder]);

    public int Move => Math.Max(1, Stats.Move - (CanBeSlowed ? Effects[BoardEffect.Slow] : 0));

    public bool CanBeSlowed => Stats.Mounted || Stats.Beast;

    public Piece Clone() => new(this);

    /// <summary>The squad as it would be on another hex, to count what happens there.</summary>
    public Piece At(Hex hex)
    {
        if (hex == Hex)
            return this;

        var there = Clone();
        there.Hex = hex;
        return there;
    }

    /// <summary>True when the hex lies in the three directions the squad looks at.</summary>
    public bool Faces(Hex other) => Hex.Turn(Facing, Hex.DirectionTo(other)) <= 1;

    public override string ToString() => $"#{Id} {Side} {Stats.TroopId} {Hex} hp={Hp} nerve={Nerve}";
}
