using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;

// The support function of #1652 slice 7: the name the data files use, and that the enum is the one list every table is checked against. A support
// troop stands with the line (the shipped slot rows are the data's; PlayerFormationConfigTests checks the shipped file has them).

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class SupportFunctionTests
{
    [TestMethod]
    public void Support_HasItsDataFileName()
    {
        Assert.IsTrue(TroopRoleNames.TryFunction("support", out var function));
        Assert.AreEqual(TroopRoleFunction.Support, function);
        Assert.AreEqual("support", TroopRoleNames.NameOf(TroopRoleFunction.Support));
    }

    [TestMethod]
    public void Support_IsATroopFunction_NotAHeroFunction()
    {
        var troopFunctions = Enum.GetValues(typeof(TroopRoleFunction)).Cast<TroopRoleFunction>()
            .Where(f => f != TroopRoleFunction.Commander && f != TroopRoleFunction.Captain)
            .ToList();

        CollectionAssert.Contains(troopFunctions, TroopRoleFunction.Support);
        Assert.AreEqual(22, troopFunctions.Count, "the ten kit functions, support, beast, machinery, charioteer and the eight of #1671 (#1670 slice 3; the guard and the cataphract merged in #1691): a new function needs its slot rows (or the reason it has none), its name and its describer text");
    }

    [TestMethod]
    public void Support_DoesNotChangeTheNamesOfTheOthers()
    {
        Assert.AreEqual("line", TroopRoleNames.NameOf(TroopRoleFunction.Line));
        Assert.AreEqual("horse_archer", TroopRoleNames.NameOf(TroopRoleFunction.HorseArcher));
        Assert.AreEqual("commander", TroopRoleNames.NameOf(TroopRoleFunction.Commander));
        Assert.AreEqual("captain", TroopRoleNames.NameOf(TroopRoleFunction.Captain));
    }

    [TestMethod]
    public void Support_IsNotGivenByAnyKit_ItIsAnOverrideNameOnly()
    {
        // The kit tool (tools/troop_roles.py) never produces it: a kit has no support signal. The C# side only knows the name.
        Assert.IsFalse(TroopRoleNames.TryFunction("Support", out _), "names are exact");
        Assert.IsFalse(TroopRoleNames.TryFunction("supporter", out _));
    }
}
