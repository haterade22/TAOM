namespace TAOM.Features.TrollSkills;

/// <summary>The side of the victim a blow came from.</summary>
public enum TrollThrowSide
{
    Front,
    Back,
    Left,
    Right,
}

/// <summary>
/// The engine's own reactions a thrown man plays, by the side the blow came from (Native's naming: the side in
/// <c>act_strike_fall_&lt;side&gt;_...</c> and <c>act_strike_knock_back_abdomen_&lt;side&gt;</c> is where the strike came from, as in
/// <c>act_strike_chest_front</c>). A floored man plays the heavy fall of that side, in his stance; a man who keeps his feet
/// plays the knock-back. The fall names for a blow from the front and from the back are the ones the warg and the spider
/// already play (<c>HumanAnimationConstants</c>).
/// </summary>
public static class TrollThrowClips
{
    public static string Fall(TrollThrowSide side, bool leftStance)
        => "act_strike_fall_" + Name(side) + "_heavy_back_rise" + (leftStance ? "_left_stance" : "");

    public static string KnockBack(TrollThrowSide side)
        => "act_strike_knock_back_abdomen_" + Name(side);

    /// <summary>
    /// Where a blow came from, as a point: one step against the weapon's travel when the swing crossed the ground (so a man
    /// falls the way the swing went), else the attacker's own position. False when the swing's ground travel is too small or
    /// not a number.
    /// </summary>
    public static bool TrySwingOrigin(float victimX, float victimY, float swingX, float swingY, out float originX, out float originY)
    {
        originX = victimX;
        originY = victimY;
        float length = (float)System.Math.Sqrt(swingX * swingX + swingY * swingY);
        bool usable = !float.IsNaN(length) && !float.IsInfinity(length) && length >= 0.3f;
        if (!usable)
            return false;

        originX = victimX - swingX / length;
        originY = victimY - swingY / length;
        return true;
    }

    private static string Name(TrollThrowSide side) => side switch
    {
        TrollThrowSide.Back => "back",
        TrollThrowSide.Left => "left",
        TrollThrowSide.Right => "right",
        _ => "front",
    };
}
