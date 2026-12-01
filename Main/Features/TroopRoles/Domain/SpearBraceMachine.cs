using System;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>What the set-spears behaviour must do after a step of <see cref="SpearBraceMachine"/>. The behaviour runs them in the order they are declared.</summary>
[Flags]
public enum SpearBraceActs
{
    None = 0,

    /// <summary>Give the formation its wide form back: a ring's custom width is over.</summary>
    Wide = 1 << 0,

    /// <summary>Forget the ring's centre.</summary>
    DropRing = 1 << 1,

    /// <summary>Forget the ground of an earlier square.</summary>
    ForgetGround = 1 << 2,

    /// <summary>Hold the ground the formation stands on now.</summary>
    HoldGround = 1 << 3,

    Square = 1 << 4,
    Line = 1 << 5,
    CountBrace = 1 << 6,
    CountScreen = 1 << 7,

    /// <summary>Go into the Circle, read its spacings and ask <see cref="SpearBraceMachine.OfferRing"/>.</summary>
    TryRing = 1 << 8,

    CountRing = 1 << 9,

    /// <summary>Fix the ring's centre on the friends and its facing toward the horse.</summary>
    FixRing = 1 << 10,

    /// <summary>Give the circle the width of <see cref="SpearBraceMachine.RingRadius"/>.</summary>
    SizeRing = 1 << 11,
}

/// <summary>
/// The states of the set-spears behaviour (#1652, the AI part of slice 10; docs/features/troop-roles.md "The AI sets its spears"): the mode that runs, whether a
/// ring stands and how large, and whether this activation counted its screen. Each step takes counts, spacings and flags and returns the acts the behaviour must
/// do; the engine's values (positions, the friends' formation) stay in the behaviour. Pure, one instance for each behaviour, no allocation after construction.
/// </summary>
public sealed class SpearBraceMachine
{
    private bool _screenCounted;
    private int _ringSpears;
    private int _ringFriends;

    /// <summary>The mode whose orders were given last.</summary>
    public SpearBraceMode Applied { get; private set; }

    /// <summary>True while the spearmen stand in a ring round their friends.</summary>
    public bool Ring { get; private set; }

    /// <summary>The radius of the ring that stands; zero with no ring.</summary>
    public float RingRadius { get; private set; }

    /// <summary>One word for the status line.</summary>
    public string Status => Applied == SpearBraceMode.Set ? "SpearsSet" : Applied == SpearBraceMode.Screen ? "Screening" : "";

    /// <summary>A new activation. A formation taken by the player and handed back may never have seen <see cref="Stop"/>, so a ring left behind ends here.</summary>
    public SpearBraceActs Start()
    {
        var acts = Ring ? SpearBraceActs.Wide | SpearBraceActs.DropRing : SpearBraceActs.DropRing;
        Clear();
        return acts;
    }

    /// <summary>
    /// The acts of a mode that has just begun; nothing while the mode stays or when there is none. A ring holds as it stands through a charge and back.
    /// A screen is counted once in each activation, whatever came first.
    /// </summary>
    public SpearBraceActs Enter(SpearBraceMode mode, bool hasWard)
    {
        if (mode == Applied || mode == SpearBraceMode.None)
            return SpearBraceActs.None;
        Applied = mode;
        if (mode == SpearBraceMode.Set)
            return Ring ? SpearBraceActs.CountBrace : SpearBraceActs.CountBrace | SpearBraceActs.HoldGround | SpearBraceActs.Square;
        var acts = SpearBraceActs.ForgetGround;
        if (!_screenCounted)
        {
            _screenCounted = true;
            acts |= SpearBraceActs.CountScreen;
        }
        if (Ring)
            return acts;
        return acts | (hasWard ? SpearBraceActs.TryRing : SpearBraceActs.Line);
    }

    /// <summary>The answer to <see cref="SpearBraceActs.TryRing"/>: a ring when the spearmen can close one (<see cref="SpearBraceRules.TryRingRadius"/>), else a line in front.</summary>
    public SpearBraceActs OfferRing(int spears, int friends, float friendUnit, float unit, float interval, float distance)
    {
        if (!SpearBraceRules.TryRingRadius(spears, friends, friendUnit, unit, interval, distance, out var radius))
            return SpearBraceActs.Line;
        Ring = true;
        Size(radius, spears, friends);
        return SpearBraceActs.CountRing | SpearBraceActs.FixRing | SpearBraceActs.SizeRing;
    }

    /// <summary>
    /// Sizes the ring again when either count changes, as the engine's defensive ring does on each tick. A ring that can no longer close ends: in a square
    /// where it stands while a charge is on, else in a line. Friends that are gone (a count of zero) close no ring.
    /// </summary>
    public SpearBraceActs Keep(int spears, int friends, float friendUnit, float unit, float interval, float distance)
    {
        if (!Ring || (spears == _ringSpears && friends == _ringFriends))
            return SpearBraceActs.None;
        if (SpearBraceRules.TryRingRadius(spears, friends, friendUnit, unit, interval, distance, out var radius))
        {
            Size(radius, spears, friends);
            return SpearBraceActs.SizeRing;
        }
        Ring = false;
        RingRadius = 0f;
        var end = SpearBraceActs.Wide | SpearBraceActs.DropRing;
        return Applied == SpearBraceMode.Set ? end | SpearBraceActs.HoldGround | SpearBraceActs.Square : end | SpearBraceActs.Line;
    }

    /// <summary>
    /// The behaviour was canceled. Orders only for a formation the AI still holds (the engine cancels with no such test, <c>BehaviorComponent.cs:117</c> tests it
    /// only on activation): a formation the player took back keeps the player's orders. The state is always cleared.
    /// </summary>
    public SpearBraceActs Stop(bool aiControlled)
    {
        var acts = SpearBraceActs.DropRing | SpearBraceActs.ForgetGround;
        if (aiControlled && Ring)
            acts |= SpearBraceActs.Wide | SpearBraceActs.Line;
        Clear();
        return acts;
    }

    private void Size(float radius, int spears, int friends)
    {
        RingRadius = radius;
        _ringSpears = spears;
        _ringFriends = friends;
    }

    private void Clear()
    {
        Applied = SpearBraceMode.None;
        Ring = false;
        RingRadius = 0f;
        _screenCounted = false;
    }
}
