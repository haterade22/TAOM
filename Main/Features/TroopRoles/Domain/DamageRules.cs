using System;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>The damage rules that changed a blow: one flag for each of the factors the damage scaling multiplies.</summary>
[Flags]
public enum DamageRules
{
    None = 0,
    Charge = 1,
    Bonus = 2,
    Weak = 4,
    Might = 8,
    Resist = 16,

    /// <summary>A dynamic rule (#1652 slice 3) held and changed the might or resist factor of the blow. Set beside Might or Resist.</summary>
    Dynamic = 32,

    /// <summary>A culture's rage after its leader's fall (#1652 slice 6) raised the attacker's might percent for this blow. Set beside Might when both changed it.</summary>
    Rage = 64,

    /// <summary>A melee aura (#1652 slice 7) raised the attacker's might percent for this blow. Set beside Might when both changed it.</summary>
    AuraMelee = 128,

    /// <summary>A charge aura (#1652 slice 7) raised the damage percent of the attacker's charge impact for this blow. Set beside Charge when both changed it.</summary>
    AuraCharge = 256,

    /// <summary>A bane weapon (#1652 slice 8) raised the damage against the victim's race. Counts once for the blow, beside the other rules that changed it.</summary>
    Bane = 512,

    /// <summary>A set spear (#1652 slice 10) raised the damage of a still spearman's thrust at a charging rider or mount. Counts once for the blow, beside the other rules that changed it.</summary>
    SetSpear = 1024,

    /// <summary>A reach (#1652 slice 10) softened the engine's non-tip thrust multiplier for this blow. Counts once for the blow, beside the other rules that changed it.</summary>
    NonTip = 2048,

    /// <summary>A war machine's ram (#1670 slice 3) raised the damage of its mount's horse charge. Never set beside Charge: charge= counts the weapon's charge alone.</summary>
    Ram = 4096,

    /// <summary>A missile hit the mount of a troop whose animals are weak to missiles (#1670 slice 3). Counts once for the blow, beside the other rules that changed it.</summary>
    MountWeak = 8192,
}
