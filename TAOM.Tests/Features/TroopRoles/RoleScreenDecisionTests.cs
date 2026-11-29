using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Hooks;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// Patch178 (#1649): the three Order of Battle prefixes share one answer for each screen instance, so a fault in the first
/// question cannot leave one prefix running vanilla while another skips.
/// </summary>
[TestClass]
public class RoleScreenDecisionTests
{
    [TestMethod]
    public void IsActive_ActivityCheckHolds_ReturnsTrue()
    {
        Assert.IsTrue(RoleScreenDecision.IsActive(new object(), () => true));
    }

    [TestMethod]
    public void IsActive_ActivityCheckIsFalse_ReturnsFalse()
    {
        Assert.IsFalse(RoleScreenDecision.IsActive(new object(), () => false));
    }

    [TestMethod]
    public void IsActive_ActivityCheckThrows_ReturnsFalse()
    {
        Assert.IsFalse(RoleScreenDecision.IsActive(new object(), () => throw new InvalidOperationException("boom")));
    }

    [TestMethod]
    public void IsActive_SameScreenAsksAgain_KeepsTheFirstAnswer()
    {
        var screen = new object();
        var answers = 0;

        Assert.IsTrue(RoleScreenDecision.IsActive(screen, () => { answers++; return true; }));
        Assert.IsTrue(RoleScreenDecision.IsActive(screen, () => { answers++; return false; }));
        Assert.AreEqual(1, answers, "the check runs once per screen");
    }

    [TestMethod]
    public void IsActive_FirstQuestionThrew_LaterPrefixesStayVanillaToo()
    {
        var screen = new object();

        Assert.IsFalse(RoleScreenDecision.IsActive(screen, () => throw new InvalidOperationException("boom")));
        Assert.IsFalse(RoleScreenDecision.IsActive(screen, () => true), "a later prefix must not skip over saved classes");
    }

    [TestMethod]
    public void IsActive_AnotherScreen_AsksAgain()
    {
        Assert.IsFalse(RoleScreenDecision.IsActive(new object(), () => false));
        Assert.IsTrue(RoleScreenDecision.IsActive(new object(), () => true));
    }

    [TestMethod]
    public void IsActive_NoScreen_ReturnsFalse()
    {
        Assert.IsFalse(RoleScreenDecision.IsActive(null, () => true));
    }

    [TestMethod]
    public void SaveLayoutPrefix_NoRuntime_RunsVanilla()
    {
        var previous = SpawnAssignmentHooks.Runtime;
        try
        {
            SpawnAssignmentHooks.Runtime = null;

            Assert.IsTrue(Patch178_SaveLayout.Prefix(new object()));
        }
        finally
        {
            SpawnAssignmentHooks.Runtime = previous;
        }
    }
}
