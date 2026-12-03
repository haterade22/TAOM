using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.MissionPerf.AnimMemory;
using TAOM.Features.MotionMatrixFix;
using TAOM.Tests.Features.LoadTimeStamps;
using TAOM.Tests.Features.MissionPerf.AnimMemory;

namespace TAOM.Tests.Features.MotionMatrixFix;

/// <summary>
/// The install decisions against a synthetic loaded image and a fake memory adapter: one [MotionMatrix] line and one
/// outcome call for each exit, PatchCode receives the scanned site bytes and the rewritten bytes, and neither a throwing
/// adapter, setting, logger nor outcome log escapes.
/// </summary>
[TestClass]
public class MotionMatrixFixServiceTests
{
    private const long Base = 0x7FF600000000;
    private const int TextRva = 0x1000;
    private const int BlockOffset = 0x40;
    private static readonly int SiteRva = TextRva + BlockOffset + MotionMatrixFixBytes.Before.Length;
    private const int TextSize = 0x400;

    private static readonly (string Name, int Va, int Size)[] Sections =
    {
        (".text", TextRva, TextSize),
        (".rdata", 0x2000, 0x100),
        (".data", 0x3000, 0x100),
    };

    private IMotionMatrixFixSettingsProvider _settings = null!;
    private ISkeletonBufferMemoryAdapter _memory = null!;
    private IDedicatedServerProvider _server = null!;
    private RecordingLogger _logger = null!;
    private RecordingOutcomeLog _outcomes = null!;
    private IEngineSignatureCacheAdapter _cacheFile = null!;
    private MotionMatrixFixService _sut = null!;
    private byte[] _text = null!;
    private byte[]? _headers;

    [TestInitialize]
    public void SetUp()
    {
        _settings = Substitute.For<IMotionMatrixFixSettingsProvider>();
        _settings.Enabled.Returns(true);
        _memory = Substitute.For<ISkeletonBufferMemoryAdapter>();
        _server = Substitute.For<IDedicatedServerProvider>();
        _logger = new RecordingLogger();
        _outcomes = new RecordingOutcomeLog();
        _cacheFile = Substitute.For<IEngineSignatureCacheAdapter>();

        _text = BuildText(MotionMatrixFixBytes.OriginalPatternBlock());
        _headers = SyntheticNativeImage.Headers(Sections);
        _memory.GetModuleBase("TaleWorlds.Native.dll").Returns(Base);
        _memory.Read(Arg.Any<long>(), Arg.Any<int>()).Returns(call => ReadImage(call.ArgAt<long>(0), call.ArgAt<int>(1)));
        _memory.PatchCode(Arg.Any<long>(), Arg.Any<byte[]>(), Arg.Any<byte[]>()).Returns(EngineCodePatchResult.Written);

        _sut = NewService();
    }

    private MotionMatrixFixService NewService() =>
        new MotionMatrixFixService(_settings, _memory, _server, _logger, new EngineSignatureCache(_cacheFile, _logger), _outcomes);

    private static byte[] BuildText(byte[] block, params int[] offsets) =>
        MotionMatrixFixBytes.TextWith(block, offsets.Length == 0 ? new[] { BlockOffset } : offsets);

    private byte[]? ReadImage(long address, int count)
    {
        if (address == Base && count == 4096) return _headers;
        var offset = address - (Base + TextRva);
        if (offset < 0 || offset + count > _text.Length) return null;
        var bytes = new byte[count];
        Array.Copy(_text, offset, bytes, 0, count);
        return bytes;
    }

    private void AssertNoEngineWrite() => _memory.DidNotReceiveWithAnyArgs().PatchCode(default, default!, default!);

    private void AssertNoOtherNativeWrite()
    {
        _memory.DidNotReceiveWithAnyArgs().AllocateNear(default, default, default);
        _memory.DidNotReceiveWithAnyArgs().Write(default, default!);
        _memory.DidNotReceiveWithAnyArgs().MakeExecutable(default, default);
        _memory.DidNotReceiveWithAnyArgs().Free(default);
    }

    private string TheOneLine(string level)
    {
        Assert.AreEqual(1, _logger.Lines.Count, "exactly one line expected, got: " + string.Join(" | ", _logger.Lines));
        StringAssert.StartsWith(_logger.Lines[0], level + " [MotionMatrix] ");
        return _logger.Lines[0];
    }

    private string TheOneOutcome(string expectedResult)
    {
        Assert.AreEqual(1, _outcomes.Calls.Count, "exactly one outcome expected");
        var call = _outcomes.Calls[0];
        Assert.AreEqual(expectedResult, call.Result);
        Assert.AreEqual(MotionMatrixFixService.InstallCheckId, call.Id);
        Assert.AreEqual("", call.Key);
        return call.Detail;
    }

    [TestMethod]
    public void Install_PatternOnce_PassesScannedAndRewrittenBytesToPatchCodeWithoutASecondSiteRead()
    {
        var callDisplacement = new byte[] { 0x42, 0x24, 0x11, 0x09 };
        _text = BuildText(MotionMatrixFixBytes.OriginalPatternBlock(callDisplacement));
        var expected = MotionMatrixFixBytes.OriginalSite(callDisplacement);
        var rewritten = MotionMatrixFixBytes.ReplacementSite(callDisplacement);

        _sut.Install();

        _memory.Received(1).PatchCode(Base + SiteRva,
            Arg.Is<byte[]>(b => b.SequenceEqual(expected)),
            Arg.Is<byte[]>(b => b.SequenceEqual(rewritten)));
        _memory.DidNotReceive().Read(Base + SiteRva, Arg.Any<int>());
        AssertNoOtherNativeWrite();
    }

    [TestMethod]
    public void Install_Written_LogsOneOnLineAndOnePassOutcomeWithTheRva()
    {
        _sut.Install();

        var line = TheOneLine("INFO");
        StringAssert.StartsWith(line, "INFO [MotionMatrix] ON: ");
        StringAssert.Contains(line, "site=0x" + SiteRva.ToString("X"));
        Assert.AreEqual("site=0x" + SiteRva.ToString("X") + " scan=scanned", TheOneOutcome("pass"));
    }

    [TestMethod]
    public void Install_Twice_ScansWritesAndReportsOnce()
    {
        _sut.Install();
        _sut.Install();

        _memory.Received(1).GetModuleBase("TaleWorlds.Native.dll");
        _memory.ReceivedWithAnyArgs(1).PatchCode(default, default!, default!);
        Assert.AreEqual(1, _logger.Lines.Count);
        Assert.AreEqual(1, _outcomes.Calls.Count);
    }

    [TestMethod]
    public void Install_SecondLaunchOverTheSameCacheFile_AnswersFromTheCache()
    {
        string? stored = null;
        _cacheFile.ModuleFileStamp(Arg.Any<string>()).Returns("14219104|2026-11-10");
        _cacheFile.ReadCache(Arg.Any<int>()).Returns(_ => stored);
        _cacheFile.When(a => a.WriteCache(Arg.Any<string>())).Do(call => stored = call.Arg<string>());
        _sut.Install();
        _logger.Lines.Clear();
        _outcomes.Calls.Clear();

        NewService().Install();

        var line = TheOneLine("INFO");
        StringAssert.Contains(line, "scan=cached");
        StringAssert.Contains(line, "site=0x" + SiteRva.ToString("X"));
        Assert.AreEqual("site=0x" + SiteRva.ToString("X") + " scan=cached", TheOneOutcome("pass"));
        _memory.Received(2).PatchCode(Base + SiteRva, Arg.Any<byte[]>(), Arg.Any<byte[]>());
    }

    [TestMethod]
    public void Install_SettingOff_TouchesNoMemoryAndSkips()
    {
        _settings.Enabled.Returns(false);

        _sut.Install();

        _memory.DidNotReceiveWithAnyArgs().GetModuleBase(default!);
        _memory.DidNotReceiveWithAnyArgs().Read(default, default);
        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("INFO"), "OFF: setting off (MCM Dynamic Shadow Motion Fix)");
        Assert.AreEqual("reason=setting-off", TheOneOutcome("skip"));
    }

    [TestMethod]
    public void Install_DedicatedServer_TouchesNoMemoryAndSkips()
    {
        _server.IsDedicatedServer.Returns(true);

        _sut.Install();

        _memory.DidNotReceiveWithAnyArgs().GetModuleBase(default!);
        _memory.DidNotReceiveWithAnyArgs().Read(default, default);
        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("INFO"), "OFF: dedicated server");
        Assert.AreEqual("reason=dedicated-server", TheOneOutcome("skip"));
    }

    [TestMethod]
    public void Install_DedicatedServerAndSettingOff_SaysDedicatedServer()
    {
        _server.IsDedicatedServer.Returns(true);
        _settings.Enabled.Returns(false);

        _sut.Install();

        StringAssert.Contains(TheOneLine("INFO"), "dedicated server");
        Assert.AreEqual("reason=dedicated-server", TheOneOutcome("skip"));
    }

    [TestMethod]
    public void Install_ModuleNotLoaded_WritesNothingAndFails()
    {
        _memory.GetModuleBase("TaleWorlds.Native.dll").Returns(0L);

        _sut.Install();

        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("WARN"), "OFF: TaleWorlds.Native.dll is not loaded");
        Assert.AreEqual("reason=module-not-loaded", TheOneOutcome("fail"));
    }

    [TestMethod]
    public void Install_HeadersUnreadable_WritesNothingAndFails()
    {
        _headers = null;

        _sut.Install();

        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("WARN"), "OFF: could not read the module headers");
        Assert.AreEqual("reason=headers-unreadable", TheOneOutcome("fail"));
    }

    [TestMethod]
    public void Install_HeadersDoNotParse_WritesNothingAndFails()
    {
        _headers = new byte[4096];

        _sut.Install();

        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("WARN"), "OFF: the module's PE headers did not parse");
        Assert.AreEqual("reason=headers-invalid", TheOneOutcome("fail"));
    }

    [TestMethod]
    public void Install_NoTextSection_WritesNothingAndFails()
    {
        _headers = SyntheticNativeImage.Headers((".rdata", 0x2000, 0x100));

        _sut.Install();

        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("WARN"), "OFF: no .text section");
        Assert.AreEqual("reason=no-text-section", TheOneOutcome("fail"));
    }

    [TestMethod]
    public void Install_TextUnreadable_WritesNothingAndFails()
    {
        _memory.Read(Base + TextRva, TextSize).Returns((byte[]?)null);

        _sut.Install();

        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("WARN"), "OFF: could not read the .text section");
        Assert.AreEqual("reason=text-unreadable", TheOneOutcome("fail"));
    }

    [TestMethod]
    public void Install_PatternNotFound_WritesNothingAndFails()
    {
        _text = BuildText(new byte[] { 0x90 });

        _sut.Install();

        AssertNoEngineWrite();
        var line = TheOneLine("WARN");
        StringAssert.Contains(line, "OFF: not found");
        StringAssert.Contains(line, "differs from the one it was written for");
        Assert.AreEqual("reason=not-found", TheOneOutcome("fail"));
    }

    [TestMethod]
    public void Install_OneByteOfTheNeighbourhoodDiffers_IsNotFoundAndFails()
    {
        var near = MotionMatrixFixBytes.OriginalPatternBlock();
        near[near.Length - 1] ^= 0x01;
        _text = BuildText(near);

        _sut.Install();

        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("WARN"), "OFF: not found");
        Assert.AreEqual("reason=not-found", TheOneOutcome("fail"));
    }

    [TestMethod]
    public void Install_PatternTwice_WritesNothingAndFails()
    {
        _text = BuildText(MotionMatrixFixBytes.OriginalPatternBlock(), BlockOffset, 0x200);

        _sut.Install();

        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("WARN"), "OFF: found twice");
        Assert.AreEqual("reason=found-twice", TheOneOutcome("fail"));
    }

    [TestMethod]
    public void Install_ChangedShapeAlreadyThere_WritesNothingAndSkips()
    {
        _text = BuildText(MotionMatrixFixBytes.ChangedPatternBlock());

        _sut.Install();

        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("INFO"), "OFF: already changed by another module");
        Assert.AreEqual("reason=already-changed", TheOneOutcome("skip"));
    }

    [TestMethod]
    public void Install_PatchCodeNotWritten_LogsWriteFailedAndFails()
    {
        _memory.PatchCode(Arg.Any<long>(), Arg.Any<byte[]>(), Arg.Any<byte[]>()).Returns(EngineCodePatchResult.NotWritten);

        _sut.Install();

        var line = TheOneLine("WARN");
        StringAssert.Contains(line, "OFF: write failed");
        StringAssert.Contains(line, "the bytes changed after the scan");
        StringAssert.Contains(line, "left unchanged");
        Assert.AreEqual("reason=write-failed", TheOneOutcome("fail"));
    }

    [TestMethod]
    public void Install_PatchCodeUnknown_LogsStateUnconfirmedAsAnErrorAndFails()
    {
        _memory.PatchCode(Arg.Any<long>(), Arg.Any<byte[]>(), Arg.Any<byte[]>()).Returns(EngineCodePatchResult.Unknown);

        _sut.Install();

        var line = TheOneLine("ERROR");
        StringAssert.Contains(line, "OFF: state unconfirmed");
        StringAssert.Contains(line, "Restart the game");
        Assert.AreEqual("reason=state-unconfirmed", TheOneOutcome("fail"));
    }

    [TestMethod]
    public void Install_PatchCodeThrows_LogsStateUnconfirmedWithTheExceptionAndFails()
    {
        _memory.PatchCode(Arg.Any<long>(), Arg.Any<byte[]>(), Arg.Any<byte[]>()).Returns(_ => throw new InvalidOperationException("boom"));

        _sut.Install();

        var line = TheOneLine("ERROR");
        StringAssert.Contains(line, "OFF: state unconfirmed");
        StringAssert.Contains(line, "InvalidOperationException: boom");
        Assert.AreEqual("reason=state-unconfirmed", TheOneOutcome("fail"));
    }

    [TestMethod]
    public void Install_ModuleBaseLookupThrows_LogsOffAndFailsWithoutThrowing()
    {
        _memory.GetModuleBase(Arg.Any<string>()).Returns(_ => throw new InvalidOperationException("no module"));

        _sut.Install();

        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("WARN"), "OFF: the install threw InvalidOperationException: no module");
        Assert.AreEqual("reason=install-threw", TheOneOutcome("fail"));
    }

    [TestMethod]
    public void Install_SettingsReadThrows_LogsOffAndFailsWithoutThrowing()
    {
        _settings.Enabled.Returns(_ => throw new InvalidOperationException("mcm"));

        _sut.Install();

        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("WARN"), "OFF: the install threw InvalidOperationException: mcm");
        Assert.AreEqual("reason=install-threw", TheOneOutcome("fail"));
    }

    [TestMethod]
    public void Install_LoggerThrows_StillWritesRecordsOutcomeAndDoesNotThrow()
    {
        _logger.OnLog = _ => throw new InvalidOperationException("log");

        _sut.Install();

        _memory.ReceivedWithAnyArgs(1).PatchCode(default, default!, default!);
        Assert.AreEqual("site=0x" + SiteRva.ToString("X") + " scan=scanned", TheOneOutcome("pass"));
    }

    [TestMethod]
    public void Install_OutcomeLogThrows_StillWritesLogsLineAndDoesNotThrow()
    {
        _outcomes.OnCall = () => throw new InvalidOperationException("outcome");

        _sut.Install();

        _memory.ReceivedWithAnyArgs(1).PatchCode(default, default!, default!);
        StringAssert.StartsWith(TheOneLine("INFO"), "INFO [MotionMatrix] ON: ");
    }

    private sealed class RecordingOutcomeLog : IOutcomeLog
    {
        public List<(string Result, string Id, string Key, string Detail)> Calls { get; } = new();
        public Action? OnCall { get; set; }

        public void Pass(string id, string key, string detail) => Record("pass", id, key, detail);
        public void Fail(string id, string key, string detail) => Record("fail", id, key, detail);
        public void Skip(string id, string key, string detail) => Record("skip", id, key, detail);
        public OutcomeCounter Counter(string id) => throw new NotSupportedException();
        public void Swallowed(string feature, string site, Exception ex) => throw new NotSupportedException();
        public void WriteSummary(string reason) => throw new NotSupportedException();

        private void Record(string result, string id, string key, string detail)
        {
            OnCall?.Invoke();
            Calls.Add((result, id, key, detail));
        }
    }
}
