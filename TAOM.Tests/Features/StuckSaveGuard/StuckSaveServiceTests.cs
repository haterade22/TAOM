using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.StuckSaveGuard;

namespace TAOM.Tests.Features.StuckSaveGuard;

[TestClass]
public class StuckSaveServiceTests
{
    private IModLogger _logger = null!;
    private IOutcomeLog _outcomes = null!;
    private IPendingSaveAdapter _save = null!;
    private StuckSaveService _service = null!;

    [TestInitialize]
    public void Setup()
    {
        _logger = Substitute.For<IModLogger>();
        _save = Substitute.For<IPendingSaveAdapter>();
        _outcomes = Substitute.For<IOutcomeLog>();
        _service = new StuckSaveService(_outcomes, _logger);
    }

    [DataTestMethod]
    [DataRow(PendingSaveState.NotAwaiting)]
    [DataRow(PendingSaveState.Writing)]
    [DataRow(PendingSaveState.Unknown)]
    public void EndIfStuck_SaveCanStillFinish_LeavesItAlone(PendingSaveState state)
    {
        _save.ReadState().Returns(state);

        Assert.IsFalse(_service.EndIfStuck(_save, new InvalidOperationException("x")));

        _save.DidNotReceive().EndAsFailed();
        _logger.DidNotReceiveWithAnyArgs().LogError(default!);
        _outcomes.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
    }

    [DataTestMethod]
    [DataRow(PendingSaveState.NoWrite)]
    [DataRow(PendingSaveState.WriteFaulted)]
    public void EndIfStuck_NothingCanFinishIt_EndsItAsFailedOnceAndLogs(PendingSaveState state)
    {
        _save.ReadState().Returns(state);

        Assert.IsTrue(_service.EndIfStuck(_save, null));

        _save.Received(1).EndAsFailed();
        _logger.Received(1).LogError(Arg.Is<string>(m => m.Contains(state.ToString())));
        _outcomes.Received(1).Pass("taom.stuck-save.ended", state.ToString(), $"state={state}");
    }

    [TestMethod]
    public void EndIfStuck_WithAnException_LogsItsTypeAndMessage()
    {
        _save.ReadState().Returns(PendingSaveState.NoWrite);

        _service.EndIfStuck(_save, new InvalidOperationException("listener broke"));

        _logger.Received(1).LogError(Arg.Is<string>(m =>
            m.Contains("InvalidOperationException") && m.Contains("listener broke")));
    }

    [TestMethod]
    public void EndIfStuck_WriteFaulted_LogsTheWritesOwnException()
    {
        _save.ReadState().Returns(PendingSaveState.WriteFaulted);
        _save.ReadWriteFault().Returns(new InvalidOperationException("serializer broke"));

        _service.EndIfStuck(_save, null);

        _logger.Received(1).LogError(Arg.Is<string>(m => m.Contains("serializer broke")));
        Received.InOrder(() =>
        {
            _save.ReadWriteFault();
            _save.EndAsFailed();
        });
    }

    [DataTestMethod]
    [DataRow(PendingSaveState.WriteFaulted, "the file write was cancelled")]
    [DataRow(PendingSaveState.NoWrite, "Unable to create save game data")]
    public void EndIfStuck_NoExceptionAnywhere_LogsWhereToLook(PendingSaveState state, string expected)
    {
        _save.ReadState().Returns(state);

        _service.EndIfStuck(_save, null);

        _logger.Received(1).LogError(Arg.Is<string>(m => m.Contains(expected)));
    }

    [TestMethod]
    public void EndIfStuck_EndingThrows_WritesNoPass()
    {
        _save.ReadState().Returns(PendingSaveState.NoWrite);
        _save.When(s => s.EndAsFailed()).Do(_ => throw new InvalidOperationException("listener"));

        Assert.ThrowsException<InvalidOperationException>(() => _service.EndIfStuck(_save, null));

        _outcomes.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
    }
}
