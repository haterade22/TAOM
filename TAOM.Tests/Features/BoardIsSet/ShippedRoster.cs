using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using NSubstitute;
using TAOM.Core.Domain;
using TAOM.Core.Logging;
using TAOM.Core.Infrastructure;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;
using TaleWorlds.Core;

namespace TAOM.Tests.Features.BoardIsSet;

/// <summary>
/// The troops the module ships, as squads: level, culture and race from the troop XML in the repo and the role from the real config. The items live in a module the
/// repo does not hold, so the gear is the plain gear of the role and the armour is the median of the tier, which is what the role tool measured.
/// </summary>
internal static class ShippedRoster
{
    private static readonly Lazy<IReadOnlyDictionary<string, IReadOnlyList<PieceStats>>> Loaded = new(Load);

    /// <summary>Every culture that can field an army, with its squads in the order of their ids.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<PieceStats>> ByCulture => Loaded.Value;

    public static IReadOnlyDictionary<string, TroopRoleProfile> Profiles { get; private set; } = new Dictionary<string, TroopRoleProfile>();

    private static IReadOnlyDictionary<string, IReadOnlyList<PieceStats>> Load()
    {
        var data = RepoPaths.RepoPath("Main", "_Module", "ModuleData");
        var paths = Substitute.For<IPathService>();
        paths.ModuleDataPath.Returns(data);
        var config = new TroopRolesConfigProvider(paths, Substitute.For<IModLogger>()).GetConfig();
        var troops = Directory.EnumerateFiles(Path.Combine(data, "troops"), "*.xml")
            .SelectMany(f => XDocument.Load(f).Descendants("NPCCharacter"))
            .Where(e => e.Attribute("level") != null && e.Attribute("culture") != null)
            .GroupBy(e => (string)e.Attribute("id")!).Select(g => g.First())
            .ToList();

        var races = troops.Select(e => (string?)e.Attribute("race")).OfType<string>().Distinct().OrderBy(r => r, StringComparer.Ordinal).ToList();
        var resolver = new TroopRoleResolver(new FixedConfig(config), RaceManager(races));
        var factory = new PieceFactory(MusterRules.Default);
        var profiles = new Dictionary<string, TroopRoleProfile>();
        var squads = new List<(string Culture, PieceStats Stats)>();
        foreach (var troop in troops)
        {
            var id = (string)troop.Attribute("id")!;
            var culture = ((string)troop.Attribute("culture")!).Replace("Culture.", "");
            var race = (string?)troop.Attribute("race") is { } name ? races.IndexOf(name) + 1 : 0;
            var profile = resolver.Resolve(id, culture, race);
            if (id.StartsWith("fow_", StringComparison.Ordinal) || !PieceFactory.CanMuster(profile))
                continue;

            profiles[id] = profile;
            var level = int.Parse((string)troop.Attribute("level")!);
            squads.Add((culture, factory.Create(FactsOf(id, culture, race, level, profile, config), profile, profile.Function.ToString(),
                ground => resolver.Resolve(id, culture, race, new MissionConditions(LightCondition.None, WeatherCondition.None, ground, false)).Traits)));
        }

        Profiles = profiles;
        return squads.GroupBy(s => s.Culture).Where(g => g.Count() >= 12)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<PieceStats>)g.Select(s => s.Stats).OrderBy(s => s.TroopId, StringComparer.Ordinal).ToList());
    }

    private static TroopFacts FactsOf(string id, string culture, int race, int level, TroopRoleProfile profile, TroopRolesConfig config)
    {
        var medians = new[] { 18, 20, 23, 41, 72, 118, 155, 177, 194, 195, 205 };
        var median = medians[Math.Min(medians.Length - 1, (level + 4) / 5)];
        var byWeight = profile.Weight == TroopRoleWeight.Light ? 65 : profile.Weight == TroopRoleWeight.Heavy ? 130 : 100;
        return new TroopFacts
        {
            Id = id,
            Name = id,
            CultureId = culture,
            RaceId = race,
            Level = level,
            Mounted = IsMounted(profile.Function),
            HasShield = profile.Function is TroopRoleFunction.Line or TroopRoleFunction.Shieldbearer or TroopRoleFunction.MeleeCavalry or TroopRoleFunction.Skirmisher,
            ArmourSum = median * byWeight / 100,
            Weapons = GearOf(profile.Function),
        };
    }

    private static bool IsMounted(TroopRoleFunction function) => function is TroopRoleFunction.MeleeCavalry or TroopRoleFunction.ShockCavalry or TroopRoleFunction.HorseArcher
        or TroopRoleFunction.BeastRider or TroopRoleFunction.Outrider or TroopRoleFunction.MountedSkirmisher;

    private static IReadOnlyList<WeaponFacts> GearOf(TroopRoleFunction function)
    {
        var sword = new WeaponFacts(WeaponFamily.OneHanded, (int)WeaponClass.OneHandedSword, DamageKind.Cut);
        var axe = new WeaponFacts(WeaponFamily.TwoHanded, (int)WeaponClass.TwoHandedAxe, DamageKind.Cut);
        var spear = new WeaponFacts(WeaponFamily.Polearm, (int)WeaponClass.OneHandedPolearm, DamageKind.Pierce);
        var bow = new WeaponFacts(WeaponFamily.Bow, (int)WeaponClass.Bow, DamageKind.Pierce);
        return function switch
        {
            TroopRoleFunction.Spear or TroopRoleFunction.Pike or TroopRoleFunction.ShockCavalry => new[] { spear, sword },
            TroopRoleFunction.Shock or TroopRoleFunction.Berserker => new[] { axe },
            TroopRoleFunction.Bowman or TroopRoleFunction.Longbowman or TroopRoleFunction.HorseArcher or TroopRoleFunction.HybridArcher => new[] { bow, sword },
            TroopRoleFunction.Crossbowman => new[] { new WeaponFacts(WeaponFamily.Crossbow, (int)WeaponClass.Crossbow, DamageKind.Pierce), sword },
            TroopRoleFunction.Skirmisher or TroopRoleFunction.MountedSkirmisher => new[] { new WeaponFacts(WeaponFamily.Thrown, (int)WeaponClass.Javelin, DamageKind.Pierce), sword },
            TroopRoleFunction.Beast => new[] { new WeaponFacts(WeaponFamily.TwoHanded, (int)WeaponClass.TwoHandedMace, DamageKind.Blunt) },
            _ => new[] { sword },
        };
    }

    private static IRaceManager RaceManager(IReadOnlyList<string> races)
    {
        var manager = Substitute.For<IRaceManager>();
        manager.IsValidRaceName(Arg.Any<string>()).Returns(c => races.Contains(c.Arg<string>()));
        manager.GetRaceIdFromName(Arg.Any<string>()).Returns(c => races.ToList().IndexOf(c.Arg<string>()) + 1);
        return manager;
    }

    private sealed class FixedConfig : ITroopRolesConfigProvider
    {
        private readonly TroopRolesConfig _config;

        public FixedConfig(TroopRolesConfig config) => _config = config;

        public TroopRolesConfig GetConfig() => _config;
    }
}
