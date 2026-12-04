using System;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>Pure front-arc and weight checks for a shield wall holding against a horse charge.</summary>
public static class ChargeDefenceRules
{
    private const double DegreesPerRadian = 180.0 / Math.PI;
    private const double BoundaryToleranceDegrees = 1e-4;

    /// <summary>
    /// True when the ground-plane angle between the victim's look direction and the vector from the victim to the charger
    /// is at most half of <paramref name="arcDegrees"/>. Any non-finite number, out-of-range arc or zero-length vector returns false.
    /// </summary>
    public static bool InFrontArc(
        float lookX,
        float lookY,
        float victimX,
        float victimY,
        float chargerX,
        float chargerY,
        float arcDegrees)
    {
        if (!IsFinite(lookX) || !IsFinite(lookY)
            || !IsFinite(victimX) || !IsFinite(victimY)
            || !IsFinite(chargerX) || !IsFinite(chargerY)
            || !IsFinite(arcDegrees)
            || arcDegrees < EffectLimits.ChargeDefenceArcMin
            || arcDegrees > EffectLimits.ChargeDefenceArcMax)
        {
            return false;
        }

        double dx = (double)chargerX - victimX;
        double dy = (double)chargerY - victimY;
        double lookLenSq = (double)lookX * lookX + (double)lookY * lookY;
        double toLenSq = dx * dx + dy * dy;
        if (lookLenSq <= 0.0 || toLenSq <= 0.0 || double.IsInfinity(lookLenSq) || double.IsInfinity(toLenSq))
            return false;

        double cos = ((double)lookX * dx + (double)lookY * dy) / Math.Sqrt(lookLenSq * toLenSq);
        if (double.IsNaN(cos))
            return false;
        if (cos > 1.0)
            cos = 1.0;
        else if (cos < -1.0)
            cos = -1.0;

        double angleDegrees = Math.Acos(cos) * DegreesPerRadian;
        return angleDegrees <= arcDegrees * 0.5 + BoundaryToleranceDegrees;
    }

    /// <summary>True when the combined charger and rider weight is within the ceiling and the charger stands inside the front arc.</summary>
    public static bool Holds(
        ChargeDefenceTrait? defence,
        int combinedWeight,
        float lookX,
        float lookY,
        float victimX,
        float victimY,
        float chargerX,
        float chargerY) =>
        defence != null && IsFinite(defence.MaxChargerWeight) && combinedWeight >= 0 && combinedWeight <= defence.MaxChargerWeight
        && InFrontArc(lookX, lookY, victimX, victimY, chargerX, chargerY, defence.ArcDegrees);

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}
