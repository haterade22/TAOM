using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NSubstitute;
using TAOM.Core.Domain;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Tests.Features.TroopRoles;

internal static class TroopRolesTestData
{
    internal const int TrollRaceId = 7;
    internal const int HumanRaceId = 0;

    /// <summary>The role effects (#1690) a trait set can name, found by the type of their rows, so a new one needs no line in a test.</summary>
    internal static readonly IReadOnlyList<PropertyInfo> EffectRows =
        typeof(TraitSet).GetProperties().Where(p => p.PropertyType == typeof(StackRow) || p.PropertyType == typeof(StunRow) || p.PropertyType == typeof(WheelsRow) || p.PropertyType == typeof(UnsteadyRow) || p.PropertyType == typeof(ChargeDefenceRow) || p.PropertyType == typeof(RecklessRow) || p.Name == nameof(TraitSet.Fearless)).ToList();

    internal static IRaceManager RaceManager(params (string Name, int Id)[] races)
    {
        var manager = Substitute.For<IRaceManager>();
        foreach (var (name, id) in races)
        {
            manager.IsValidRaceName(name).Returns(true);
            manager.GetRaceIdFromName(name).Returns(id);
        }
        return manager;
    }

    internal static TroopRoleResolver Resolver(TroopRolesConfig config, params (string Name, int Id)[] races)
    {
        var provider = Substitute.For<ITroopRolesConfigProvider>();
        provider.GetConfig().Returns(config);
        return new TroopRoleResolver(provider, RaceManager(races));
    }

    internal static TraitSet Ward(float chance) => new TraitSet { MissileWard = new ChanceRow { Chance = chance } };

    internal static TraitSet Charge(float damagePercent, float knockdownChance, float minSpeed = 3f, float fullSpeed = 6f) =>
        new TraitSet
        {
            ChargeImpact = new ChargeImpactRow
            {
                MinSpeed = minSpeed,
                FullSpeed = fullSpeed,
                DamagePercent = damagePercent,
                KnockdownChance = knockdownChance,
            },
        };

    internal static WeakToRow ThrustWeakness(float percent, params string[] weaponClasses) =>
        new WeakToRow { WeaponClasses = new System.Collections.Generic.List<string>(weaponClasses), ThrustOnly = true, Percent = percent };

    internal static TroopRolesConfig OneTroop(string troopId, TroopRoleWeight weight, TroopRoleFunction function)
    {
        var config = new TroopRolesConfig();
        config.Troops[troopId] = new TroopRoleRow(weight, function);
        return config;
    }
}
