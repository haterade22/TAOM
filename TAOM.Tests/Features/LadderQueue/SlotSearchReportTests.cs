using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.LadderQueue;

namespace TAOM.Tests.Features.LadderQueue;

[TestClass]
public class SlotSearchReportTests
{
    private readonly IModLogger _logger = Substitute.For<IModLogger>();

    [TestMethod]
    public void Note_SearchBelowTheLimit_WritesNothing()
    {
        new SlotSearchReport(_logger).Note(SlotSearchReport.FirstReportCalls - 1d, 90);

        _logger.DidNotReceive().LogInfo(Arg.Any<string>());
    }

    [TestMethod]
    public void Note_SlowSearch_WritesTheEngineCallsAndTheSlotsScored()
    {
        new SlotSearchReport(_logger).Note(123_456_789d, 301);

        _logger.Received(1).LogInfo("[LadderQueue] slow slot search avoided: engine_calls=123456789 slots_scored=301");
    }

    [TestMethod]
    public void Note_SimilarSearchesAfterTheFirst_WriteOneLine()
    {
        var report = new SlotSearchReport(_logger);

        for (int i = 0; i < 50; i++)
            report.Note(SlotSearchReport.FirstReportCalls * (1d + i / 10d), 200);

        _logger.Received(1).LogInfo(Arg.Any<string>());
    }

    [DataTestMethod]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    public void Note_CountThatIsNoNumber_WritesNothingAndKeepsTheLimit(double engineCalls)
    {
        var report = new SlotSearchReport(_logger);

        report.Note(engineCalls, 200);
        _logger.DidNotReceive().LogInfo(Arg.Any<string>());
        report.Note(SlotSearchReport.FirstReportCalls, 200);

        _logger.Received(1).LogInfo(Arg.Any<string>());
    }

    [TestMethod]
    public void Note_SearchTenTimesWorse_WritesASecondLine()
    {
        var report = new SlotSearchReport(_logger);

        report.Note(SlotSearchReport.FirstReportCalls, 200);
        report.Note(SlotSearchReport.FirstReportCalls * 10d, 300);

        _logger.Received(2).LogInfo(Arg.Any<string>());
    }
}
