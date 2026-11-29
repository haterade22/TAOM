using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.AgentCapacity;
using static TAOM.Tests.Features.AgentCapacity.AgentCapacitySiteListParserTests;

namespace TAOM.Tests.Features.AgentCapacity;

[TestClass]
public class AgentCapacityChoiceTests
{
    [DataTestMethod]
    [DataRow(0, 2040)]
    [DataRow(1, 4080)]
    [DataRow(2, 6120)]
    [DataRow(3, 8160)]
    [DataRow(4, 12240)]
    [DataRow(5, 16320)]
    [DataRow(6, 20400)]
    public void CapacityFor_EachIndex_GivesItsCapacity(int index, int expected)
    {
        Assert.AreEqual(expected, AgentCapacityChoice.CapacityFor(index));
    }

    [DataTestMethod]
    [DataRow(-1)]
    [DataRow(7)]
    [DataRow(int.MinValue)]
    [DataRow(int.MaxValue)]
    public void CapacityFor_IndexOutOfRange_GivesTheVanillaCapacity(int index)
    {
        Assert.AreEqual(2040, AgentCapacityChoice.CapacityFor(index));
    }

    [TestMethod]
    public void CapacityFor_EveryChoice_IsAcceptedByThePlan()
    {
        Assert.IsTrue(AgentCapacitySiteListParser.TryParse(ShippedJson(), out var list, out var error), error);
        for (int index = 0; index <= 6; index++)
        {
            var n = AgentCapacityChoice.CapacityFor(index);
            var result = AgentCapacityPlanner.Plan(list, new AgentCapacityImage(V157Sha), n);
            Assert.IsTrue(result.Ok, $"index {index} gives {n}: {result.Detail}");
        }
    }
}
