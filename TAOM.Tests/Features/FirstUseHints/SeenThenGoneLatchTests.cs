using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.FirstUseHints;

namespace TAOM.Tests.Features.FirstUseHints;

/// <summary>#882: a page hint is complete when the player has seen the page and then closed it.</summary>
[TestClass]
public class SeenThenGoneLatchTests
{
    [TestMethod]
    public void Update_NeverSeen_IsNotComplete()
    {
        var latch = new SeenThenGoneLatch();

        Assert.IsFalse(latch.Update(false));
        Assert.IsFalse(latch.Update(false));
    }

    [TestMethod]
    public void Update_StillOpen_IsNotComplete()
    {
        var latch = new SeenThenGoneLatch();

        Assert.IsFalse(latch.Update(true));
        Assert.IsFalse(latch.Update(true));
    }

    [TestMethod]
    public void Update_SeenThenClosed_IsComplete()
    {
        var latch = new SeenThenGoneLatch();
        latch.Update(true);

        Assert.IsTrue(latch.Update(false));
    }

    [TestMethod]
    public void Reset_AfterSeen_NeedsANewSighting()
    {
        var latch = new SeenThenGoneLatch();
        latch.Update(true);

        latch.Reset();

        Assert.IsFalse(latch.Update(false));
    }
}
