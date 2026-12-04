using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;

namespace TAOM.Adapters;

/// <summary>Reads troops from the engine's object manager (<see cref="IBoardTroopAdapter"/>): the mean of each soldier's battle sets, his level, race, mount and shield.</summary>
internal sealed class BoardTroopAdapter : IBoardTroopAdapter
{
    private readonly IModLogger _logger;

    public BoardTroopAdapter(IModLogger logger) => _logger = logger;

    public IReadOnlyList<TroopFacts> SoldiersOf(string cultureId)
    {
        var facts = new List<TroopFacts>();
        foreach (var troop in Soldiers().Where(c => CharacterCulture.IdOf(c) == cultureId).OrderBy(c => c.StringId, StringComparer.Ordinal))
            try
            {
                facts.Add(FactsOf(troop));
            }
            catch (Exception ex)
            {
                _logger.LogWarning($"[BoardIsSet] troop '{troop.StringId}' could not be read ({ex.GetType().Name}: {ex.Message}); it is left out");
            }

        return facts;
    }

    internal static WeaponFamily FamilyOf(WeaponClass weaponClass) => weaponClass switch
    {
        WeaponClass.Dagger or WeaponClass.OneHandedSword or WeaponClass.OneHandedAxe or WeaponClass.Mace or WeaponClass.Pick => WeaponFamily.OneHanded,
        WeaponClass.TwoHandedSword or WeaponClass.TwoHandedAxe or WeaponClass.TwoHandedMace => WeaponFamily.TwoHanded,
        WeaponClass.OneHandedPolearm or WeaponClass.TwoHandedPolearm or WeaponClass.LowGripPolearm => WeaponFamily.Polearm,
        WeaponClass.Bow => WeaponFamily.Bow,
        WeaponClass.Crossbow => WeaponFamily.Crossbow,
        WeaponClass.Javelin or WeaponClass.ThrowingAxe or WeaponClass.ThrowingKnife => WeaponFamily.Thrown,
        _ => WeaponFamily.Unarmed,
    };

    private static IEnumerable<BasicCharacterObject> Soldiers() =>
        (MBObjectManager.Instance?.GetObjectTypeList<BasicCharacterObject>() ?? Enumerable.Empty<BasicCharacterObject>())
        .Where(c => c is { IsSoldier: true, IsObsolete: false } && !c.StringId.StartsWith("fow_", StringComparison.Ordinal));

    private static TroopFacts FactsOf(BasicCharacterObject troop)
    {
        var sets = troop.BattleEquipments.ToList();
        if (sets.Count == 0)
            sets.Add(troop.Equipment);
        var weapons = sets.SelectMany(WeaponsOf).GroupBy(w => w.WeaponClassId).Select(g => g.First()).ToList();
        return new TroopFacts
        {
            Id = troop.StringId,
            Name = FordsEngine.DisplayName(troop.Name?.ToString() ?? troop.StringId),
            CultureId = CharacterCulture.IdOf(troop) ?? "",
            RaceId = troop.Race,
            Level = troop.Level,
            Mounted = sets.Count(g => g[EquipmentIndex.Horse].Item != null) * 2 > sets.Count,
            HasShield = sets.Count(HasShield) * 2 > sets.Count,
            ArmourSum = (int)sets.Average(g => g.GetHeadArmorSum() + g.GetHumanBodyArmorSum() + g.GetArmArmorSum() + g.GetLegArmorSum()),
            Weapons = weapons,
        };
    }

    private static IEnumerable<WeaponFacts> WeaponsOf(Equipment gear) =>
        WeaponsIn(gear).Where(w => FamilyOf(w.WeaponClass) != WeaponFamily.Unarmed).Select(w => new WeaponFacts(FamilyOf(w.WeaponClass), (int)w.WeaponClass, KindOf(w)));

    private static bool HasShield(Equipment gear) => WeaponsIn(gear).Any(w => w.IsShield);

    private static IEnumerable<WeaponComponentData> WeaponsIn(Equipment gear)
    {
        for (var slot = EquipmentIndex.WeaponItemBeginSlot; slot < EquipmentIndex.NumAllWeaponSlots; slot++)
            if (gear[slot].Item?.PrimaryWeapon is { } weapon)
                yield return weapon;
    }

    private static DamageKind KindOf(WeaponComponentData weapon)
    {
        var type = weapon.SwingDamage >= weapon.ThrustDamage ? weapon.SwingDamageType : weapon.ThrustDamageType;
        return type switch
        {
            DamageTypes.Cut => DamageKind.Cut,
            DamageTypes.Blunt => DamageKind.Blunt,
            _ => DamageKind.Pierce,
        };
    }
}
