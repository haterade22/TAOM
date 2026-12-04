using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Mode;

/// <summary>A reader of the shown events gets each one once, from the first it has not read, and never more than the session keeps.</summary>
[TestClass]
public class BoardSessionTests
{
    [TestMethod]
    public void Unread_SomeNewEvents_StartsAtTheFirstNew()
    {
        var session = Shown(10);
        var seen = 7;

        Assert.AreEqual(7, session.Unread(ref seen));
        Assert.AreEqual(10, seen);
    }

    [TestMethod]
    public void Unread_NothingNew_StartsAtTheEnd()
    {
        var session = Shown(5);
        var seen = 5;

        Assert.AreEqual(5, session.Unread(ref seen));
    }

    [TestMethod]
    public void Unread_MoreThanTheListHolds_StartsAtTheOldestKept()
    {
        var session = Shown(250);
        var seen = 0;

        Assert.AreEqual(0, session.Unread(ref seen));
        Assert.AreEqual(250, seen);
        Assert.IsTrue(session.Shown.Count < 250, "the session keeps only the newest");
    }

    [TestMethod]
    public void Unread_AfterTheSessionClosed_ReadsNoOldEvent()
    {
        var session = Shown(30);
        var seen = 30;
        session.Close();

        Assert.IsTrue(session.Unread(ref seen) >= session.Shown.Count);
        Assert.AreEqual(0, seen);
    }

    private static BoardSession Shown(int events)
    {
        var session = new BoardSession();
        for (var i = 0; i < events; i++)
            session.Show(new TurnBegan(1, BoardSide.West));
        return session;
    }
}
