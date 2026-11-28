using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Tests.Features.SeatOfSeeing;

/// <summary>The strip asks for its claim twice a frame (screen manager, then the click shield); both asks must agree.</summary>
[TestClass]
public class CompanyCardPressTrackerTests
{
    [TestMethod]
    public void Claims_FieldDragReleasedOverCard_BothAsksOfTheReleaseFrameAnswerNoClaim()
    {
        var tracker = new CompanyCardPressTracker();
        tracker.Claims(1f, overCard: false, buttonDown: true);
        tracker.Claims(1f, overCard: false, buttonDown: true);
        tracker.Claims(2f, overCard: true, buttonDown: true);

        var first = tracker.Claims(3f, overCard: true, buttonDown: false);
        var second = tracker.Claims(3f, overCard: true, buttonDown: false);

        Assert.IsFalse(first);
        Assert.IsFalse(second);
    }

    [TestMethod]
    public void Claims_NextFrameAfterTheRelease_ClaimsAgain()
    {
        var tracker = new CompanyCardPressTracker();
        tracker.Claims(1f, false, true);
        tracker.Claims(2f, true, false);

        Assert.IsTrue(tracker.Claims(3f, true, false));
    }

    [TestMethod]
    public void Claims_PressBeganOnStrip_ClaimsOnEveryAsk()
    {
        var tracker = new CompanyCardPressTracker();

        Assert.IsTrue(tracker.Claims(1f, true, true));
        Assert.IsTrue(tracker.Claims(1f, true, true));
        Assert.IsTrue(tracker.Claims(2f, true, false));
        Assert.IsTrue(tracker.Claims(2f, true, false));
    }
}
