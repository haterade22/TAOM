using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.FirstUseHints;

namespace TAOM.Tests.Features.FirstUseHints;

/// <summary>#882: the battle hint counts its time on screen within one battle.</summary>
[TestClass]
public class OnScreenTimerTests
{
    private static readonly object BattleA = new();
    private static readonly object BattleB = new();

    [TestMethod]
    public void Mark_SameScope_CountsFromTheFirstMark()
    {
        var timer = new OnScreenTimer();

        timer.Mark(BattleA, 10f);
        timer.Mark(BattleA, 25f);

        Assert.AreEqual(15f, timer.Seconds, 0.001f);
    }

    [TestMethod]
    public void Mark_NewScope_StartsTheCountAgain()
    {
        var timer = new OnScreenTimer();
        timer.Mark(BattleA, 10f);
        timer.Mark(BattleA, 50f);

        timer.Mark(BattleB, 60f);
        Assert.AreEqual(0f, timer.Seconds, 0.001f);

        timer.Mark(BattleB, 70f);
        Assert.AreEqual(10f, timer.Seconds, 0.001f);
    }

    [TestMethod]
    public void Reset_SameScopeAgain_StartsTheCountAgain()
    {
        var timer = new OnScreenTimer();
        timer.Mark(BattleA, 10f);
        timer.Mark(BattleA, 40f);

        timer.Reset();
        Assert.AreEqual(0f, timer.Seconds, 0.001f);

        timer.Mark(BattleA, 45f);
        Assert.AreEqual(0f, timer.Seconds, 0.001f);
    }
}
