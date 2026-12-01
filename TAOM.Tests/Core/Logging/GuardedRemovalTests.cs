using System;
using System.Threading;
using BehaviorTreeWrapper;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Core.Logging;
using TAOM.Features.AdvancedCombat;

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

    [TestMethod]
    public void Wrap_InlineAndDeferred_BothSwallowWithoutEscapingDrain()
    {
        MissionThreadGuard.ResetForTests();
        try
        {
            MissionThreadGuard.MarkMainThread();
            var queue = new DeferredCallbackQueue();
            var after = 0;

            queue.RunOrDefer("S", GuardedRemoval.Wrap("F", "S", () => throw new InvalidOperationException("inline")));

            var worker = new Thread(() =>
            {
                queue.RunOrDefer("S", GuardedRemoval.Wrap("F", "S", () => throw new InvalidOperationException("deferred")));
                queue.RunOrDefer("S", () => after++);
            });
            worker.Start();
            worker.Join();

            Assert.AreEqual(2, queue.Drain());
            Assert.AreEqual(1, after);
        }
        finally { MissionThreadGuard.ResetForTests(); }
    }
}
