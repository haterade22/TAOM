using TaleWorlds.Core;

namespace TAOM.Adapters;

/// <summary>The weapon classes that a character can take into a battle (#1690): the troop page names a trait that needs a weapon only for a troop who has one.</summary>
public static class CharacterWeaponClasses
{
    /// <summary>
    /// One bit for each <see cref="WeaponClass"/> in any battle set, every usage of a weapon counted: a soldier draws each slot from one of his sets when he spawns
    /// (<c>Equipment.GetRandomEquipmentElements</c>). The engine has 31 classes, so a ulong holds them. For a page, never for a hit.
    /// </summary>
    public static ulong MaskOf(BasicCharacterObject character)
    {
        var mask = 0UL;
        foreach (var equipment in character.BattleEquipments)
        {
            if (equipment == null)
                continue;
            for (var slot = EquipmentIndex.WeaponItemBeginSlot; slot < EquipmentIndex.NumAllWeaponSlots; slot++)
            {
                var weapons = equipment[slot].Item?.Weapons;
                if (weapons == null)
                    continue;
                foreach (var weapon in weapons)
                    mask |= 1UL << (int)weapon.WeaponClass;
            }
        }
        return mask;
    }
}
