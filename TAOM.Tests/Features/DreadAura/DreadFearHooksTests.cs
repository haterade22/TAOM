using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.DreadAura.Hooks;

// The seam through which another feature scales a target's dread drain (#1652 slice 4): a delegate this feature never fills itself, so with
// none set the drain is as it was. The pulse multiplies the drain by FactorOf(target.Character); a delegate that answers a value no
// factor can be (not a number, below zero, above two) is a delegate that is wrong, and the drain is left as it was.

namespace TAOM.Tests.Features.DreadAura;

[TestClass]
public class DreadFearHooksTests
{
    [TestCleanup]
    public void Restore() => DreadFearHooks.FearFactorOf = null;

    [TestMethod]
    public void FactorOf_WithNoDelegate_IsOne()
    {
        DreadFearHooks.FearFactorOf = null;

        Assert.AreEqual(1f, DreadFearHooks.FactorOf(null));
    }

    [DataTestMethod]
    [DataRow(0f)]
    [DataRow(0.4f)]
    [DataRow(1f)]
    [DataRow(2f)]
    public void FactorOf_ADelegateAnswer_InsideZeroToTwo_IsUsed(float answer)
    {
        DreadFearHooks.FearFactorOf = _ => answer;

        Assert.AreEqual(answer, DreadFearHooks.FactorOf(null));
    }

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(-0.1f)]
    [DataRow(2.01f)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    public void FactorOf_ADelegateAnswerThatNoFactorCanBe_IsOne(float answer)
    {
        DreadFearHooks.FearFactorOf = _ => answer;

        Assert.AreEqual(1f, DreadFearHooks.FactorOf(null));
    }

    [TestMethod]
    public void FactorOf_AsksTheDelegateOncePerCall()
    {
        var seen = new System.Collections.Generic.List<object?>();
        DreadFearHooks.FearFactorOf = character =>
        {
            seen.Add(character);
            return 0.5f;
        };

        Assert.AreEqual(0.5f, DreadFearHooks.FactorOf(null));
        Assert.AreEqual(1, seen.Count);
    }
}
