using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Domain;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Mode;

/// <summary>Turning culture troops into board squads, named picks and drafted armies.</summary>
[TestClass]
[TestCategory("RequiresGame")]
public class BoardRosterServiceTests
{
    [TestMethod]
    public void SquadsOf_MixedTroops_CreatesEligibleSquadsSkipsIneligibleAndLogsSummary()
    {
        var config = new TroopRolesConfig();
        config.Troops["gondor_foot"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Troops["gondor_bow"] = new TroopRoleRow(TroopRoleWeight.Light, TroopRoleFunction.Bowman);
        config.Troops["gondor_chariot"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Charioteer);
        var (service, describer, troops, logger) = Create(config);
        troops.SoldiersOf("gondor").Returns(new[]
        {
            Troop("gondor_foot", "gondor", level: 15),
            Troop("gondor_bow", "gondor", level: 10, weapons: new[] { new WeaponFacts(WeaponFamily.Bow, 1, DamageKind.Pierce) }),
            Troop("gondor_chariot", "gondor", level: 20),
            Troop("gondor_unroled", "gondor", level: 5),
        });

        var squads = service.SquadsOf("gondor");

        CollectionAssert.AreEqual(new[] { "gondor_foot", "gondor_bow" }, squads.Select(s => s.TroopId).ToList());
        Assert.AreEqual(describer.FunctionText(TroopRoleFunction.Line).ToString(), squads[0].RoleName);
        Assert.AreEqual(describer.FunctionText(TroopRoleFunction.Bowman).ToString(), squads[1].RoleName);
        var min = squads.Min(s => s.Cost);
        var max = squads.Max(s => s.Cost);
        logger.Received(1).LogInfo($"[BoardIsSet] roster of gondor: 2 squads, 2 troops with no place on the board, cost {min} to {max}");
    }

    [TestMethod]
    public void SquadsOf_CultureWithGroundConditional_AppliesHomeGroundTraits()
    {
        var config = new TroopRolesConfig();
        config.Troops["elf_guard"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.CultureConditionals["lothlorien"] = new List<ConditionalRow>
        {
            new(new ConditionWhen { Grounds = new[] { GroundCondition.Forest } },
                new TraitSet { Might = new MightRow { MeleePercent = 10f } },
                functions: null),
        };
        var (service, _, troops, _) = Create(config);
        troops.SoldiersOf("lothlorien").Returns(new[] { Troop("elf_guard", "lothlorien", level: 15) });

        var squad = service.SquadsOf("lothlorien").Single();

        Assert.IsTrue(squad.On(HexKind.Wood).Home);
        Assert.AreEqual(1, squad.On(HexKind.Wood).MeleeAttack);
        Assert.IsFalse(squad.On(HexKind.Stony).Home);
    }

    [TestMethod]
    public void SquadsOf_EmptyCulture_ReturnsEmptyAndLogsZeroCosts()
    {
        var (service, _, troops, logger) = Create(new TroopRolesConfig());
        troops.SoldiersOf("empty").Returns(Array.Empty<TroopFacts>());

        var squads = service.SquadsOf("empty");

        Assert.AreEqual(0, squads.Count);
        logger.Received(1).LogInfo("[BoardIsSet] roster of empty: 0 squads, 0 troops with no place on the board, cost 0 to 0");
    }

    [TestMethod]
    public void Named_CommaSeparatedIdsWithSpacesAndUnknowns_ReturnsMatchedSquadsInOrder()
    {
        var config = new TroopRolesConfig();
        config.Troops["a"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Troops["b"] = new TroopRoleRow(TroopRoleWeight.Light, TroopRoleFunction.Bowman);
        var (service, _, troops, _) = Create(config);
        troops.SoldiersOf("gondor").Returns(new[]
        {
            Troop("a", "gondor"),
            Troop("b", "gondor", weapons: new[] { new WeaponFacts(WeaponFamily.Bow, 1, DamageKind.Pierce) }),
        });

        var picked = service.Named("gondor", " b , unknown , a , b ");

        CollectionAssert.AreEqual(new[] { "b", "a", "b" }, picked.Select(s => s.TroopId).ToList());
    }

    [TestMethod]
    public void Draft_ValidRoster_IsTheDefaultDraftOfTheRosterWithTheGivenDice()
    {
        var config = new TroopRolesConfig();
        config.Troops["foot_1"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Troops["foot_2"] = new TroopRoleRow(TroopRoleWeight.Light, TroopRoleFunction.Line);
        config.Troops["bow_1"] = new TroopRoleRow(TroopRoleWeight.Light, TroopRoleFunction.Bowman);
        config.Troops["cav_1"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.MeleeCavalry);
        var (service, _, troops, _) = Create(config);
        troops.SoldiersOf("gondor").Returns(new[]
        {
            Troop("foot_1", "gondor", level: 10),
            Troop("foot_2", "gondor", level: 5),
            Troop("bow_1", "gondor", level: 10, weapons: new[] { new WeaponFacts(WeaponFamily.Bow, 1, DamageKind.Pierce) }),
            Troop("cav_1", "gondor", level: 10, mounted: true),
        });

        var army = service.Draft("gondor", new BoardDice(42u));
        var expected = new ArmyDraft(MusterRules.Default, BoardRules.Default.SquadsPerSide).Draw(service.SquadsOf("gondor"), new BoardDice(42u));

        Assert.IsTrue(army.Count > 1, $"a draft of {army.Count} squads is no army");
        CollectionAssert.AreEqual(expected.Select(s => s.TroopId).ToList(), army.Select(s => s.TroopId).ToList());
    }

    [TestMethod]
    public void Draft_EmptyRoster_ReturnsEmptyArmy()
    {
        var (service, _, troops, _) = Create(new TroopRolesConfig());
        troops.SoldiersOf("empty").Returns(Array.Empty<TroopFacts>());

        var army = service.Draft("empty", new BoardDice(1u));

        Assert.AreEqual(0, army.Count);
    }

    private static (BoardRosterService Service, TroopRoleDescriber Describer, IBoardTroopAdapter Troops, IModLogger Logger) Create(TroopRolesConfig config)
    {
        var troops = Substitute.For<IBoardTroopAdapter>();
        var configProvider = Substitute.For<ITroopRolesConfigProvider>();
        configProvider.GetConfig().Returns(config);
        var resolver = new TroopRoleResolver(configProvider, Substitute.For<IRaceManager>());
        var describer = new TroopRoleDescriber(resolver, new TroopRoleService(), new TroopRoleSettingsProvider());
        var logger = Substitute.For<IModLogger>();
        return (new BoardRosterService(troops, resolver, describer, logger), describer, troops, logger);
    }

    private static TroopFacts Troop(string id, string cultureId, int level = 10, bool mounted = false, WeaponFacts[]? weapons = null) => new()
    {
        Id = id,
        Name = id,
        CultureId = cultureId,
        RaceId = 0,
        Level = level,
        Mounted = mounted,
        ArmourSum = 50,
        Weapons = weapons ?? new[] { new WeaponFacts(WeaponFamily.OneHanded, 1, DamageKind.Cut) },
    };
}
