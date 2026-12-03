using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.GarrisonStrength;

/// <summary>
/// The wiring that only a started game runs: the postfix body, its argument and the two campaign events. Every other line of the
/// feature has a behaviour test on bare engine objects (GarrisonModelBoundaryTests, GarrisonWeightsTests, GarrisonStrengthWiringTests).
/// </summary>
[TestClass]
public class GarrisonStrengthBoundaryStatementTests
{
    private const string Feature = "Main/Features/GarrisonStrength/";

    [DataTestMethod]
    [DataRow("Hooks/FactionHelper_SettlementFoodPotentialEffectOnGarrisonSizeConstant_Patch.cs", "if (weights == null) return;")]
    [DataRow("Hooks/FactionHelper_SettlementFoodPotentialEffectOnGarrisonSizeConstant_Patch.cs", "__result = weights.Scale(settlement, __result);")]
    [DataRow("GarrisonStrengthModule.cs", "FactionHelper_SettlementFoodPotentialEffectOnGarrisonSizeConstant_Patch.Initialize(enabled ? resolver.Resolve<GarrisonWeights>() : null);")]
    [DataRow("GarrisonStrengthLifecycleBehavior.cs", "CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, _table.Clear);")]
    [DataRow("GarrisonStrengthLifecycleBehavior.cs", "CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, OnSettlementOwnerChanged);")]
    public void EngineBoundary_HoldsTheWholeStatement(string file, string statement)
    {
        var source = Regex.Replace(RepoPaths.ReadSource(Feature + file, stripComments: true), @"\s+", " ");

        StringAssert.Contains(source, statement);
    }

    [DataTestMethod]
    [DataRow("GarrisonStrengthService.cs")]
    [DataRow("GarrisonWeightTable.cs")]
    [DataRow("GarrisonStrengthConfigProvider.cs")]
    public void ThePureTypes_NameNoEngineObject(string file)
    {
        var source = RepoPaths.ReadSource(Feature + file, stripComments: true);

        foreach (var banned in new[] { "Settlement", "MobileParty", "Campaign.", "CampaignTime", "Hero", "Town", "PartyBase" })
            Assert.IsFalse(Regex.IsMatch(source, @"\b" + Regex.Escape(banned)), file + " names " + banned);
    }
}
