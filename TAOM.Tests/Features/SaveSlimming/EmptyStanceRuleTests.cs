using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Features.SaveSlimming;

namespace TAOM.Tests.Features.SaveSlimming;

[TestClass]
public class EmptyStanceRuleTests
{
    private static readonly Dictionary<string, Action<IStanceView>> OneThingThatIsNotEmpty = new()
    {
        [nameof(IStanceView.IsPair)] = v => v.IsPair.Returns(false),
        [nameof(IStanceView.BothKingdoms)] = v => v.BothKingdoms.Returns(true),
        [nameof(IStanceView.IsNeutral)] = v => v.IsNeutral.Returns(false),
        [nameof(IStanceView.BehaviorPriority)] = v => v.BehaviorPriority.Returns(1),
        [nameof(IStanceView.HasWarStartDate)] = v => v.HasWarStartDate.Returns(true),
        [nameof(IStanceView.HasPeaceDeclarationDate)] = v => v.HasPeaceDeclarationDate.Returns(true),
        [nameof(IStanceView.TroopCasualties1)] = v => v.TroopCasualties1.Returns(1),
        [nameof(IStanceView.TroopCasualties2)] = v => v.TroopCasualties2.Returns(1),
        [nameof(IStanceView.ShipCasualties1)] = v => v.ShipCasualties1.Returns(1),
        [nameof(IStanceView.ShipCasualties2)] = v => v.ShipCasualties2.Returns(1),
        [nameof(IStanceView.SuccessfulSieges1)] = v => v.SuccessfulSieges1.Returns(1),
        [nameof(IStanceView.SuccessfulSieges2)] = v => v.SuccessfulSieges2.Returns(1),
        [nameof(IStanceView.SuccessfulRaids1)] = v => v.SuccessfulRaids1.Returns(1),
        [nameof(IStanceView.SuccessfulRaids2)] = v => v.SuccessfulRaids2.Returns(1),
        [nameof(IStanceView.SuccessfulTownSieges1)] = v => v.SuccessfulTownSieges1.Returns(1),
        [nameof(IStanceView.SuccessfulTownSieges2)] = v => v.SuccessfulTownSieges2.Returns(1),
        [nameof(IStanceView.TotalTribute)] = v => v.TotalTribute.Returns(-1),
        [nameof(IStanceView.DailyTribute)] = v => v.DailyTribute.Returns(-1),
        [nameof(IStanceView.DailyTributeInstallments)] = v => v.DailyTributeInstallments.Returns(1),
        [nameof(IStanceView.DefaultIsWar)] = v => v.DefaultIsWar.Returns(true),
    };

    public static IEnumerable<object[]> Things => OneThingThatIsNotEmpty.Keys.Select(name => new object[] { name });

    private static IStanceView EmptyLink()
    {
        var link = Substitute.For<IStanceView>();
        link.IsPair.Returns(true);
        link.IsNeutral.Returns(true);
        return link;
    }

    [TestMethod]
    public void IsEmpty_NeutralPairWithNothingInIt_IsTrue() => Assert.IsTrue(EmptyStanceRule.IsEmpty(EmptyLink()));

    [DataTestMethod]
    [DynamicData(nameof(Things))]
    public void IsEmpty_OneThingIsNotEmpty_IsFalse(string thing)
    {
        var link = EmptyLink();
        OneThingThatIsNotEmpty[thing](link);

        Assert.IsFalse(EmptyStanceRule.IsEmpty(link), thing);
    }

    [TestMethod]
    public void EveryPropertyOfALink_HasACaseAbove() =>
        CollectionAssert.AreEquivalent(
            typeof(IStanceView).GetProperties().Select(p => p.Name).ToList(), OneThingThatIsNotEmpty.Keys.ToList());

    [TestMethod]
    public void IsEmpty_LinkWithAValue_DoesNotAskTheDiplomacyModel()
    {
        var link = EmptyLink();
        link.TroopCasualties1.Returns(3);

        EmptyStanceRule.IsEmpty(link);

        _ = link.DidNotReceive().DefaultIsWar;
    }
}
