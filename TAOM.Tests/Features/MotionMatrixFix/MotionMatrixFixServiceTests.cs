using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Features.CoopInterop;
using TAOM.Features.MissionPerf.AnimMemory;
using TAOM.Features.MotionMatrixFix;
using TAOM.Tests.Features.LoadTimeStamps;
using TAOM.Tests.Features.MissionPerf.AnimMemory;

namespace TAOM.Tests.Features.MotionMatrixFix;

/// <summary>
/// The install decisions against a synthetic loaded image and a fake memory adapter: one line for each outcome, nothing
/// written unless the pattern matched exactly once and the bytes are still the engine's, and each result of the one
/// code write told apart.
/// </summary>
[TestClass]
public class MotionMatrixFixServiceTests
{
    private const long Base = 0x7FF600000000;
    private const int TextRva = 0x1000;
    private const int BlockOffset = 0x40;
    private const int SiteRva = TextRva + BlockOffset + 7;
    private const int TextSize = 0x400;

    private static readonly byte[] Before = { 0x80, 0xA3, 0xFD, 0x00, 0x00, 0x00, 0xFE };

    private static readonly byte[] Original =
    {
        0x89, 0xB3, 0xD0, 0x01, 0x00, 0x00, 0x45, 0x84, 0xF6, 0x74, 0x1E,
    };

    private static readonly byte[] Replacement =
    {
        0x45, 0x84, 0xF6, 0x74, 0x24, 0x89, 0xB3, 0xD0, 0x01, 0x00, 0x00,
    };

    private static readonly byte[] After =
    {
        0x44, 0x0F, 0x11, 0x8B, 0x60, 0x01, 0x00, 0x00,
        0x44, 0x0F, 0x11, 0x83, 0x70, 0x01, 0x00, 0x00,
        0x0F, 0x11, 0xBB, 0x80, 0x01, 0x00, 0x00,
        0x0F, 0x11, 0xB3, 0x90, 0x01, 0x00, 0x00,
    };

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
        _cacheFile = Substitute.For<IEngineSignatureCacheAdapter>();

        _text = BuildText(Site(Original));
        _headers = SyntheticNativeImage.Headers(Sections);
        _memory.GetModuleBase("TaleWorlds.Native.dll").Returns(Base);
        _memory.Read(Arg.Any<long>(), Arg.Any<int>()).Returns(call => ReadImage(call.ArgAt<long>(0), call.ArgAt<int>(1)));
        _memory.PatchCode(Arg.Any<long>(), Arg.Any<byte[]>(), Arg.Any<byte[]>()).Returns(EngineCodePatchResult.Written);

        _sut = NewService();
    }

    private MotionMatrixFixService NewService() =>
        new MotionMatrixFixService(_settings, _memory, _server, _logger, new EngineSignatureCache(_cacheFile, _logger));

    private static byte[] Site(byte[] site) => Before.Concat(site).Concat(After).ToArray();

    private static byte[] BuildText(byte[] block, params int[] offsets)
    {
        var text = new byte[TextSize];
        for (var i = 0; i < text.Length; i++) text[i] = 0xCC;
        foreach (var offset in offsets.DefaultIfEmpty(BlockOffset))
            Array.Copy(block, 0, text, offset, block.Length);
        return text;
    }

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

    [TestMethod]
    public void Install_PatternOnceAndBytesMatch_WritesTheReplacementOnceAtTheSite()
    {
        _sut.Install();

        _memory.Received(1).PatchCode(Base + SiteRva, Arg.Is<byte[]>(b => b.SequenceEqual(Original)),
            Arg.Is<byte[]>(b => b.SequenceEqual(Replacement)));
        AssertNoOtherNativeWrite();
    }

    [TestMethod]
    public void Install_Written_LogsOneOnLineWithTheRva()
    {
        _sut.Install();

        var line = TheOneLine("INFO");
        StringAssert.StartsWith(line, "INFO [MotionMatrix] ON: ");
        StringAssert.Contains(line, "site=0x" + SiteRva.ToString("X"));
    }

    [TestMethod]
    public void Install_Twice_ScansAndWritesOnce()
    {
        _sut.Install();
        _sut.Install();

        _memory.Received(1).GetModuleBase("TaleWorlds.Native.dll");
        _memory.ReceivedWithAnyArgs(1).PatchCode(default, default!, default!);
        Assert.AreEqual(1, _logger.Lines.Count);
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

        NewService().Install();

        var line = TheOneLine("INFO");
        StringAssert.Contains(line, "scan=cached");
        StringAssert.Contains(line, "site=0x" + SiteRva.ToString("X"));
        _memory.Received(2).PatchCode(Base + SiteRva, Arg.Any<byte[]>(), Arg.Any<byte[]>());
    }

    [TestMethod]
    public void Install_SettingOff_TouchesNoMemoryAndLogsWhy()
    {
        _settings.Enabled.Returns(false);

        _sut.Install();

        _memory.DidNotReceiveWithAnyArgs().GetModuleBase(default!);
        _memory.DidNotReceiveWithAnyArgs().Read(default, default);
        AssertNoEngineWrite();
        var line = TheOneLine("INFO");
        StringAssert.Contains(line, "OFF: setting off (MCM Dynamic Shadow Motion Fix)");
    }

    [TestMethod]
    public void Install_DedicatedServer_TouchesNoMemoryAndLogsWhy()
    {
        _server.IsDedicatedServer.Returns(true);

        _sut.Install();

        _memory.DidNotReceiveWithAnyArgs().GetModuleBase(default!);
        _memory.DidNotReceiveWithAnyArgs().Read(default, default);
        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("INFO"), "OFF: dedicated server");
    }

    [TestMethod]
    public void Install_DedicatedServerAndSettingOff_SaysDedicatedServer()
    {
        _server.IsDedicatedServer.Returns(true);
        _settings.Enabled.Returns(false);

        _sut.Install();

        StringAssert.Contains(TheOneLine("INFO"), "dedicated server");
    }

    [TestMethod]
    public void Install_ModuleNotLoaded_WritesNothingAndLogsWhy()
    {
        _memory.GetModuleBase("TaleWorlds.Native.dll").Returns(0L);

        _sut.Install();

        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("WARN"), "OFF: TaleWorlds.Native.dll is not loaded");
    }

    [TestMethod]
    public void Install_HeadersUnreadable_WritesNothingAndLogsWhy()
    {
        _headers = null;

        _sut.Install();

        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("WARN"), "OFF: could not read the module headers");
    }

    [TestMethod]
    public void Install_HeadersDoNotParse_WritesNothingAndLogsWhy()
    {
        _headers = new byte[4096];

        _sut.Install();

        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("WARN"), "OFF: the module's PE headers did not parse");
    }

    [TestMethod]
    public void Install_NoTextSection_WritesNothingAndLogsWhy()
    {
        _headers = SyntheticNativeImage.Headers((".rdata", 0x2000, 0x100));

        _sut.Install();

        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("WARN"), "OFF: no .text section");
    }

    [TestMethod]
    public void Install_TextUnreadable_WritesNothingAndLogsWhy()
    {
        _memory.Read(Base + TextRva, TextSize).Returns((byte[]?)null);

        _sut.Install();

        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("WARN"), "OFF: could not read the .text section");
    }

    [TestMethod]
    public void Install_PatternNotFound_WritesNothingAndLogsNotFound()
    {
        _text = BuildText(new byte[] { 0x90 });

        _sut.Install();

        AssertNoEngineWrite();
        var line = TheOneLine("WARN");
        StringAssert.Contains(line, "OFF: not found");
        StringAssert.Contains(line, "differs from the one it was written for");
    }

    [TestMethod]
    public void Install_OneByteOfTheNeighbourhoodDiffers_IsNotFoundAndWritesNothing()
    {
        var near = Site(Original);
        near[near.Length - 1] ^= 0x01;
        _text = BuildText(near);

        _sut.Install();

        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("WARN"), "OFF: not found");
    }

    [TestMethod]
    public void Install_PatternTwice_WritesNothingAndLogsFoundTwice()
    {
        _text = BuildText(Site(Original), BlockOffset, 0x200);

        _sut.Install();

        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("WARN"), "OFF: found twice");
    }

    [TestMethod]
    public void Install_NewByteOrderAlreadyThere_WritesNothingAndSaysAnotherModuleChangedIt()
    {
        _text = BuildText(Site(Replacement));

        _sut.Install();

        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("INFO"), "OFF: already changed by another module");
    }

    [TestMethod]
    public void Install_BytesAtTheSiteChangedAfterTheScan_WritesNothingAndLogsBytesDiffer()
    {
        var changed = (byte[])Original.Clone();
        changed[0] = 0x90;
        _memory.Read(Base + SiteRva, Original.Length).Returns(changed);

        _sut.Install();

        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("WARN"), "OFF: bytes differ");
    }

    [TestMethod]
    public void Install_SiteUnreadableBeforeTheWrite_WritesNothingAndLogsBytesDiffer()
    {
        _memory.Read(Base + SiteRva, Original.Length).Returns((byte[]?)null);

        _sut.Install();

        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("WARN"), "OFF: bytes differ");
    }

    [TestMethod]
    public void Install_PatchCodeNotWritten_LogsWriteFailedAndEngineLeftUnchanged()
    {
        _memory.PatchCode(Arg.Any<long>(), Arg.Any<byte[]>(), Arg.Any<byte[]>()).Returns(EngineCodePatchResult.NotWritten);

        _sut.Install();

        var line = TheOneLine("WARN");
        StringAssert.Contains(line, "OFF: write failed");
        StringAssert.Contains(line, "left unchanged");
    }

    [TestMethod]
    public void Install_PatchCodeUnknown_LogsStateUnconfirmedAsAnError()
    {
        _memory.PatchCode(Arg.Any<long>(), Arg.Any<byte[]>(), Arg.Any<byte[]>()).Returns(EngineCodePatchResult.Unknown);

        _sut.Install();

        var line = TheOneLine("ERROR");
        StringAssert.Contains(line, "OFF: state unconfirmed");
        StringAssert.Contains(line, "Restart the game");
    }

    [TestMethod]
    public void Install_PatchCodeThrows_LogsStateUnconfirmedWithTheExceptionAndDoesNotThrow()
    {
        _memory.PatchCode(Arg.Any<long>(), Arg.Any<byte[]>(), Arg.Any<byte[]>()).Returns(_ => throw new InvalidOperationException("boom"));

        _sut.Install();

        var line = TheOneLine("ERROR");
        StringAssert.Contains(line, "OFF: state unconfirmed");
        StringAssert.Contains(line, "InvalidOperationException: boom");
    }

    [TestMethod]
    public void Install_ModuleBaseLookupThrows_LogsOffAndDoesNotThrow()
    {
        _memory.GetModuleBase(Arg.Any<string>()).Returns(_ => throw new InvalidOperationException("no module"));

        _sut.Install();

        AssertNoEngineWrite();
        var line = TheOneLine("WARN");
        StringAssert.Contains(line, "OFF: the install threw InvalidOperationException: no module");
    }

    [TestMethod]
    public void Install_SettingsReadThrows_LogsOffAndDoesNotThrow()
    {
        _settings.Enabled.Returns(_ => throw new InvalidOperationException("mcm"));

        _sut.Install();

        AssertNoEngineWrite();
        StringAssert.Contains(TheOneLine("WARN"), "OFF: the install threw InvalidOperationException: mcm");
    }

    [TestMethod]
    public void Install_LoggerThrows_StillWritesAndDoesNotThrow()
    {
        _logger.OnLog = _ => throw new InvalidOperationException("log");

        _sut.Install();

        _memory.ReceivedWithAnyArgs(1).PatchCode(default, default!, default!);
    }
}
