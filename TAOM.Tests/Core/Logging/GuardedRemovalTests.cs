using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Core.Logging;

namespace TAOM.Tests.Core.Logging;

[TestClass]
public class GuardedRemovalTests
{
    [TestMethod]
    public void ARunningBody_RunsOnce()
    {
        var calls = 0;
        GuardedRemoval.Run("F", "S", () => calls++);
        Assert.AreEqual(1, calls);
    }

    [TestMethod]
    public void AThrowingBody_DoesNotEscape()
    {
        GuardedRemoval.Run("F", "S", () => throw new InvalidOperationException("boom"));
    }
}
