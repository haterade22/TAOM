using System;
using System.Threading;
using BehaviorTreeWrapper;
using BehaviorTreeWrapper.AbstractDecoratorsListeners;
using BehaviorTreeWrapper.Decorators;
using BehaviorTreeWrapper.Tasks;
using BehaviorTrees;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Features.Warg;
using TAOM.Features.Warg.BehaviorTreeElements;

namespace TAOM.Tests.BehaviorTrees;

/// <summary>
/// The creature trees' timers run on mission time (<see cref="TreeClock"/>): they follow a pause and the mission's
/// speed, and wall time passing changes nothing.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TreeTimerTests
{
    private sealed class SetClock : IDisposable
    {
        public float Time;

        public SetClock()
        {
            TreeClock.Source = () => Time;
        }

        public void Dispose() => TreeClock.Source = null;
    }

    [TestMethod]
    public void SleepTask_FinishesWhenItsMissionSecondsAreOver_WithNoWallTimePassing()
    {
        using var clock = new SetClock();
        var task = new SleepTask(TimeSpan.FromSeconds(2));

        Assert.AreEqual(BTTaskStatus.Running, task.Execute());
        clock.Time = 1.5f;
        Assert.AreEqual(BTTaskStatus.Running, task.Execute());
        clock.Time = 2f;
        Assert.AreEqual(BTTaskStatus.Running, task.Execute(), "the comparison is strict: exactly the duration is not over");
        clock.Time = 2.5f;
        Assert.AreEqual(BTTaskStatus.FinishedWithTrue, task.Execute());
    }

    [TestMethod]
    public void SleepTask_StaysRunningWhileTheClockStandsStill_AlthoughWallTimePasses()
    {
        using var clock = new SetClock();
        var task = new SleepTask(TimeSpan.FromMilliseconds(30));

        task.Execute();
        Thread.Sleep(60);

        Assert.AreEqual(BTTaskStatus.Running, task.Execute());
    }

    [TestMethod]
    public void SleepTask_ASecondUseSleepsAgain()
    {
        using var clock = new SetClock();
        var task = new SleepTask(TimeSpan.FromSeconds(1));
        task.Execute();
        clock.Time = 2f;
        Assert.AreEqual(BTTaskStatus.FinishedWithTrue, task.Execute());

        Assert.AreEqual(BTTaskStatus.Running, task.Execute());
        clock.Time = 2.5f;
        Assert.AreEqual(BTTaskStatus.Running, task.Execute());
        clock.Time = 3.5f;
        Assert.AreEqual(BTTaskStatus.FinishedWithTrue, task.Execute());
    }

    [TestMethod]
    public void WaitNSecondsTickDecorator_PassesWhenItsMissionSecondsAreOver_WithNoWallTimePassing()
    {
        using var clock = new SetClock();
        var decorator = new WaitNSecondsTickDecorator(2);

        Assert.IsFalse(decorator.Evaluate());
        clock.Time = 1.5f;
        Assert.IsFalse(decorator.Evaluate());
        clock.Time = 2f;
        Assert.IsFalse(decorator.Evaluate(), "the comparison is strict: exactly the duration is not over");
        clock.Time = 2.5f;
        Assert.IsTrue(decorator.Evaluate());
    }

    [TestMethod]
    public void WaitNSecondsTickDecorator_StaysFalseWhileTheClockStandsStill_AlthoughWallTimePasses()
    {
        using var clock = new SetClock();
        var decorator = new WaitNSecondsTickDecorator(0.03);

        decorator.Evaluate();
        Thread.Sleep(60);

        Assert.IsFalse(decorator.Evaluate());
    }

    [TestMethod]
    public void WaitNSecondsTickDecorator_ASecondUseWaitsAgain()
    {
        using var clock = new SetClock();
        var decorator = new WaitNSecondsTickDecorator(1);
        decorator.Evaluate();
        clock.Time = 2f;
        Assert.IsTrue(decorator.Evaluate());

        Assert.IsFalse(decorator.Evaluate());
        clock.Time = 2.5f;
        Assert.IsFalse(decorator.Evaluate());
        clock.Time = 3.5f;
        Assert.IsTrue(decorator.Evaluate());
    }

    [TestMethod]
    public void WargCanNotFindEnemyDecorator_IsFalseBeforeTheTimerIsSet()
    {
        using var clock = new SetClock { Time = 100f };
        var decorator = new WargCanNotFindEnemyDecorator(6) { RageAttackStartTime = new BTBlackboardValue<float?>(null) };

        Assert.IsFalse(decorator.Evaluate());
    }

    [TestMethod]
    public void WargRageTimer_TimesOutAfterItsMissionSeconds_WithNoWallTimePassing()
    {
        using var clock = new SetClock { Time = 100f };
        var stamp = new BTBlackboardValue<float?>(null);
        var setTimer = new SetRageAttackTimer { RageAttackStartTime = stamp };
        var decorator = new WargCanNotFindEnemyDecorator(6) { RageAttackStartTime = stamp };

        setTimer.Execute();
        Assert.AreEqual(100f, stamp.GetValue());
        clock.Time = 105f;
        setTimer.Execute();
        Assert.AreEqual(100f, stamp.GetValue(), "the timer starts once per rage");
        Assert.IsFalse(decorator.Evaluate());
        clock.Time = 106f;
        Assert.IsFalse(decorator.Evaluate(), "the comparison is strict: exactly the wait is not over");
        clock.Time = 106.5f;
        Assert.IsTrue(decorator.Evaluate());
    }

    [DataTestMethod]
    [DataRow(100f, 107f)]
    [DataRow(null, null)]
    public void WargAttackTask_AnAttack_RestartsAnOpenRageTimerAndOpensNone(float? before, float? after)
    {
        using var clock = new SetClock { Time = 107f };
        var stamp = new BTBlackboardValue<float?>(before);
        var task = new WargAttackTask(Substitute.For<IMissionAdapterFactory>(), Substitute.For<IWargAttackService>())
        {
            Agent = new BTBlackboardValue<TaleWorlds.MountAndBlade.Agent>(null),
            RageAttackAmount = new BTBlackboardValue<int>(3),
            RageAttackStartTime = stamp,
        };

        task.Execute();

        Assert.AreEqual(after, stamp.GetValue());
    }

    // The engine adds each frame to the mission clock cut to 0.00001 s, and the listener adds the whole frame, so the clock is a hair
    // behind. A listener that looks once in the length of the wait looks too early and the rage lasts twice as long.
    [DataTestMethod]
    [DataRow(60)]
    [DataRow(144)]
    [DataRow(240)]
    public void WargRageTimer_LookedAtByItsTickListener_EndsWithinOneLookAfterItsWait(int framesASecond)
    {
        using var clock = new SetClock { Time = 100f };
        var stamp = new BTBlackboardValue<float?>(100f);
        var decorator = new WargCanNotFindEnemyDecorator(6) { RageAttackStartTime = stamp };
        decorator.CreateListener();
        double look = ((BannerlordBTTickListener)decorator.Listener).SecondsTillEvent;
        double frame = 1.0 / framesASecond, sinceLook = 0.0, missionTime = 100.0, passed = 0.0;

        var ended = false;
        while (!ended && passed < 20.0)
        {
            passed += frame;
            missionTime += Math.Floor(frame * 100000.0) / 100000.0;
            clock.Time = (float)missionTime;
            sinceLook += frame;
            if (sinceLook < look) continue;
            sinceLook = 0.0;
            ended = decorator.Evaluate();
        }

        Assert.IsTrue(passed > 6.0 && passed < 7.0, "the rage ended after " + passed + " s");
    }

    [TestMethod]
    public void WargRageTimer_DoesNotTimeOutWhileTheClockStandsStill_AlthoughWallTimePasses()
    {
        using var clock = new SetClock { Time = 100f };
        var stamp = new BTBlackboardValue<float?>(null);
        new SetRageAttackTimer { RageAttackStartTime = stamp }.Execute();
        var decorator = new WargCanNotFindEnemyDecorator(0.03) { RageAttackStartTime = stamp };

        Thread.Sleep(60);

        Assert.IsFalse(decorator.Evaluate());
    }
}
