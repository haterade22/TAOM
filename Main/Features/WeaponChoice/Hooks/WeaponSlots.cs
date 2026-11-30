using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.WeaponChoice.Hooks;

/// <summary>
/// Reads a soldier's four weapon slots as the Weapon Choice rules need them (#1666). Managed reads
/// only (the equipment array and each item's primary usage), so it is safe wherever
/// <c>Agent.UpdateAgentProperties</c> runs. The primary usage decides, as it does for the engine's
/// shield test (audit_polearm_shield_parity.py): a spear whose primary usage needs both hands is a
/// <see cref="CarriedKind.PolearmNoShield"/>. A wide-grip axe is not a polearm here although the
/// engine's chooser counts every wide-grip usage as one: the rule is about spears, pikes and
/// glaives, and such an axe is left out of both sides (<see cref="CarriedKind.Other"/>).
/// </summary>
internal static class WeaponSlots
{
    public const int Count = 4;

    public static CarriedKind KindOf(in MissionWeapon weapon)
    {
        if (weapon.IsEmpty)
            return CarriedKind.None;
        var primary = weapon.Item?.PrimaryWeapon;
        if (primary == null || primary.IsShield || primary.IsConsumable)
            return CarriedKind.Other;
        if (primary.IsRangedWeapon)
            return CarriedKind.Launcher;
        if (!primary.IsMeleeWeapon)
            return CarriedKind.Other;
        switch (primary.WeaponClass)
        {
            case WeaponClass.OneHandedPolearm:
            case WeaponClass.TwoHandedPolearm:
            case WeaponClass.LowGripPolearm:
                return (primary.WeaponFlags & WeaponFlags.NotUsableWithOneHand) != 0
                    ? CarriedKind.PolearmNoShield
                    : CarriedKind.Polearm;
            default:
                return (primary.WeaponFlags & WeaponFlags.WideGrip) != 0 ? CarriedKind.Other : CarriedKind.OtherMelee;
        }
    }

    public static CarriedKind KindAt(MissionEquipment equipment, int slot)
    {
        var weapon = equipment[slot];
        return KindOf(in weapon);
    }

    /// <summary>
    /// True when the banner slot holds an item. A weapon change drops the banner, so a bearer gets
    /// neither the favour nor the order.
    /// </summary>
    public static bool CarriesBanner(Agent agent)
    {
        var equipment = agent.Equipment;
        return equipment != null && !equipment[EquipmentIndex.ExtraWeaponSlot].IsEmpty;
    }

    /// <summary>
    /// True for a <see cref="WeaponFavorRules.IsDualCarrier"/> kit. Gives the soldier's Polearm
    /// skill and the best of his skills with the sidearms he carries (OneHanded, TwoHanded).
    /// </summary>
    public static bool TryReadDualCarrier(Agent agent, out int polearmSkill, out int meleeSkill)
    {
        polearmSkill = 0;
        meleeSkill = 0;
        var equipment = agent.Equipment;
        var character = agent.Character;
        if (equipment == null || character == null)
            return false;
        if (!WeaponFavorRules.IsDualCarrier(KindAt(equipment, 0), KindAt(equipment, 1), KindAt(equipment, 2), KindAt(equipment, 3)))
            return false;
        for (var i = 0; i < Count; i++)
        {
            var weapon = equipment[i];
            if (KindOf(in weapon) != CarriedKind.OtherMelee)
                continue;
            var skill = character.GetSkillValue(weapon.Item.PrimaryWeapon.RelevantSkill);
            if (skill > meleeSkill)
                meleeSkill = skill;
        }
        polearmSkill = character.GetSkillValue(DefaultSkills.Polearm);
        return true;
    }

    public static bool CarriesShield(MissionEquipment equipment)
    {
        for (var i = 0; i < Count; i++)
        {
            var weapon = equipment[i];
            if (!weapon.IsEmpty && weapon.Item?.PrimaryWeapon?.IsShield == true)
                return true;
        }
        return false;
    }
}
