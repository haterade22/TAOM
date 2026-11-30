using System;
using System.Collections.Generic;
using TaleWorlds.Core;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>Percent more damage from a set of weapon classes. A class is the bit 1 &lt;&lt; (int)WeaponClass of the mask.</summary>
public readonly struct WeakToRule
{
    private static readonly Dictionary<string, WeaponClass> Classes = BuildClasses();

    public WeakToRule(ulong weaponClassMask, bool thrustOnly, float percent)
    {
        WeaponClassMask = weaponClassMask;
        ThrustOnly = thrustOnly;
        Percent = percent;
    }

    public ulong WeaponClassMask { get; }

    public bool ThrustOnly { get; }

    public float Percent { get; }

    public bool Covers(WeaponClass weaponClass) => (WeaponClassMask & (1UL << (int)weaponClass)) != 0;

    /// <summary>
    /// The mask of the named classes, false when the list is empty or a name is not a weapon class. The engine's own
    /// markers (Undefined, NumClasses) and a number in place of a name are not weapon classes.
    /// </summary>
    public static bool TryParseMask(IEnumerable<string>? names, out ulong mask, out string? badName)
    {
        mask = 0;
        badName = null;
        if (names == null)
            return false;
        foreach (var name in names)
        {
            if (name == null || !Classes.TryGetValue(name, out var weaponClass))
            {
                badName = name;
                mask = 0;
                return false;
            }
            mask |= 1UL << (int)weaponClass;
        }
        return mask != 0;
    }

    private static Dictionary<string, WeaponClass> BuildClasses()
    {
        var classes = new Dictionary<string, WeaponClass>(StringComparer.Ordinal);
        foreach (WeaponClass weaponClass in Enum.GetValues(typeof(WeaponClass)))
            if (weaponClass != WeaponClass.Undefined && weaponClass != WeaponClass.NumClasses)
                classes[weaponClass.ToString()] = weaponClass;
        return classes;
    }
}
