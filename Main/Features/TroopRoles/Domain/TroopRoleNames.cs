using System;
using System.Collections.Generic;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>The snake_case names the two JSON files use for the enums. A name is exact: no case folding, no numbers.</summary>
public static class TroopRoleNames
{
    private static readonly Dictionary<string, TroopRoleWeight> Weights = new Dictionary<string, TroopRoleWeight>(StringComparer.Ordinal)
    {
        ["light"] = TroopRoleWeight.Light,
        ["medium"] = TroopRoleWeight.Medium,
        ["heavy"] = TroopRoleWeight.Heavy,
        ["extra_heavy"] = TroopRoleWeight.ExtraHeavy,
        ["colossal"] = TroopRoleWeight.Colossal,
    };

    private static readonly Dictionary<string, TroopRoleFunction> Functions = new Dictionary<string, TroopRoleFunction>(StringComparer.Ordinal)
    {
        ["line"] = TroopRoleFunction.Line,
        ["shock"] = TroopRoleFunction.Shock,
        ["spear"] = TroopRoleFunction.Spear,
        ["skirmisher"] = TroopRoleFunction.Skirmisher,
        ["berserker"] = TroopRoleFunction.Berserker,
        ["guard"] = TroopRoleFunction.Guard,
        ["bowman"] = TroopRoleFunction.Bowman,
        ["crossbowman"] = TroopRoleFunction.Crossbowman,
        ["melee_cavalry"] = TroopRoleFunction.MeleeCavalry,
        ["shock_cavalry"] = TroopRoleFunction.ShockCavalry,
        ["horse_archer"] = TroopRoleFunction.HorseArcher,
        ["support"] = TroopRoleFunction.Support,
        ["commander"] = TroopRoleFunction.Commander,
        ["captain"] = TroopRoleFunction.Captain,
        ["beast"] = TroopRoleFunction.Beast,
        ["machinery"] = TroopRoleFunction.Machinery,
        ["beast_rider"] = TroopRoleFunction.BeastRider,
        ["outrider"] = TroopRoleFunction.Outrider,
        ["cataphract"] = TroopRoleFunction.Cataphract,
        ["mounted_skirmisher"] = TroopRoleFunction.MountedSkirmisher,
        ["pike"] = TroopRoleFunction.Pike,
        ["shieldbearer"] = TroopRoleFunction.Shieldbearer,
        ["dual_wielder"] = TroopRoleFunction.DualWielder,
        ["hybrid_archer"] = TroopRoleFunction.HybridArcher,
        ["longbowman"] = TroopRoleFunction.Longbowman,
        ["charioteer"] = TroopRoleFunction.Charioteer,
    };

    /// <summary>The assassin mark's name in a culture's specialties (#1670 slice 2): a third role name, neither a function nor a weight.</summary>
    public const string Assassin = "assassin";

    /// <summary>The name a function has in the data files, or null for a value that is not one.</summary>
    public static string? NameOf(TroopRoleFunction function) => FunctionNames.TryGetValue(function, out var name) ? name : null;

    private static readonly Dictionary<TroopRoleFunction, string> FunctionNames = BuildFunctionNames();

    private static Dictionary<TroopRoleFunction, string> BuildFunctionNames()
    {
        var names = new Dictionary<TroopRoleFunction, string>();
        foreach (var pair in Functions)
            names[pair.Value] = pair.Key;
        return names;
    }

    public static bool TryWeight(string? name, out TroopRoleWeight weight)
    {
        weight = TroopRoleWeight.Medium;
        return name != null && Weights.TryGetValue(name, out weight);
    }

    public static bool TryFunction(string? name, out TroopRoleFunction function)
    {
        function = TroopRoleFunction.Line;
        return name != null && Functions.TryGetValue(name, out function);
    }

    private static readonly Dictionary<string, TroopRoleTier> Tiers = new Dictionary<string, TroopRoleTier>(StringComparer.Ordinal)
    {
        ["uncommon"] = TroopRoleTier.Uncommon,
        ["rare"] = TroopRoleTier.Rare,
        ["legendary"] = TroopRoleTier.Legendary,
    };

    /// <summary>A tier's name in the data (#1670). <see cref="TroopRoleTier.None"/> has none: a culture names only the roles it has made its own.</summary>
    public static bool TryTier(string? name, out TroopRoleTier tier)
    {
        tier = TroopRoleTier.None;
        return name != null && Tiers.TryGetValue(name, out tier);
    }
}
