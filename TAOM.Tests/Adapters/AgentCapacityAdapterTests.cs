using System;
using System.IO;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Adapters;

namespace TAOM.Tests.Adapters;

/// <summary>
/// The parts of the agent capacity adapters that touch nothing live: the marker file, the module reads on a system
/// library, and the writer's refusals before it opens any window. The window itself suspends real threads and has no
/// unit test (docs/features/native-agent-capacity.md).
/// </summary>
[TestClass]
public class AgentCapacityAdapterTests
{
    private string _dir = "";

    [TestInitialize]
    public void MakeDirectory()
    {
        _dir = Path.Combine(Path.GetTempPath(), "taom-agentcap-" + Guid.NewGuid().ToString("N"));
    }

    [TestCleanup]
    public void RemoveDirectory()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, true);
    }

    [TestMethod]
    public void Marker_NoFile_ReadsNull()
    {
        Assert.IsNull(new AgentCapacityMarkerAdapter(_dir).Read());
    }

    [TestMethod]
    public void Marker_WriteThenRead_ReturnsTheTextAndClearRemovesIt()
    {
        var marker = new AgentCapacityMarkerAdapter(_dir);

        Assert.IsTrue(marker.Write("hash=abc n=8160"));
        Assert.AreEqual("hash=abc n=8160", marker.Read());
        marker.Clear();
        Assert.IsNull(marker.Read());
    }

    [TestMethod]
    public void Marker_WriteTwice_ReplacesTheText()
    {
        var marker = new AgentCapacityMarkerAdapter(_dir);

        marker.Write("first text that is longer");
        marker.Write("second");

        Assert.AreEqual("second", marker.Read());
    }

    [TestMethod]
    public void Marker_ClearWithNoFile_DoesNotThrow()
    {
        new AgentCapacityMarkerAdapter(_dir).Clear();
    }

    [TestMethod]
    public void Marker_DirectoryBlocksTheFile_WriteReturnsFalse()
    {
        var marker = new AgentCapacityMarkerAdapter(_dir);
        Directory.CreateDirectory(marker.FilePath);

        Assert.IsFalse(marker.Write("x"));
    }

    [TestMethod]
    public void Marker_FileThatCannotBeRead_CountsAsPresent()
    {
        var marker = new AgentCapacityMarkerAdapter(_dir);
        marker.Write("x");
        using var held = new FileStream(marker.FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        Assert.IsNotNull(marker.Read());
    }

    [TestMethod]
    public void Image_SystemLibrary_BaseHeadersAndPathCanBeRead()
    {
        var image = new NativeImageAdapter();

        var moduleBase = image.GetModuleBase("kernel32.dll");
        Assert.AreNotEqual(0L, moduleBase);
        var headers = image.ReadMemory(moduleBase, 2);
        Assert.IsNotNull(headers);
        Assert.AreEqual((byte)'M', headers![0]);
        Assert.AreEqual((byte)'Z', headers[1]);
        StringAssert.EndsWith(image.GetModulePath(moduleBase)!.ToLowerInvariant(), "kernel32.dll");
    }

    [TestMethod]
    public void Image_NotLoadedModule_BaseIsZeroAndPathIsNull()
    {
        var image = new NativeImageAdapter();

        Assert.AreEqual(0L, image.GetModuleBase("no-such-module-for-taom.dll"));
        Assert.IsNull(image.GetModulePath(0));
    }

    [TestMethod]
    public void Image_UnmappedAddressOrBadCount_ReadsNullInsteadOfFaulting()
    {
        var image = new NativeImageAdapter();

        Assert.IsNull(image.ReadMemory(0x10, 16));
        Assert.IsNull(image.ReadMemory(0, 16));
        Assert.IsNull(image.ReadMemory(image.GetModuleBase("kernel32.dll"), 0));
    }

    [TestMethod]
    public void Image_ReadFile_ReturnsBytesAndNullForAMissingFile()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "f.bin");
        File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
        var image = new NativeImageAdapter();

        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, image.ReadFile(path));
        Assert.IsNull(image.ReadFile(Path.Combine(_dir, "missing.bin")));
    }

    private static NativeWriteBatch ValidBatch() => new()
    {
        ModuleBase = 0x7FF600000000L,
        RegionRva = new[] { 0x2000, 0x3000 },
        RegionLength = new[] { 4, 4 },
        RegionOffset = new[] { 0, 4 },
        Before = new byte[8],
        After = new byte[8],
        PageAddress = new[] { 0x7FF600002000L },
        PageProtection = new[] { 0x40u },
        RangeStart = new[] { 0x2000 },
        RangeEnd = new[] { 0x2100 },
        FlushAddress = 0x7FF600002000L,
        FlushLength = 0x10,
    };

    [TestMethod]
    public void Writer_NotPrepared_EveryCallIsSafe()
    {
        var writer = new NativeCodeWriterAdapter();

        Assert.AreEqual(NativeBarrierResult.NotPrepared, writer.TryOnce().Result);
        Assert.AreEqual(0, writer.MakeWritable());
        Assert.AreEqual(0, writer.RestoreProtection());
        Assert.IsNull(writer.Release());
        Assert.IsNull(writer.Release());
        writer.Pause(0);
    }

    [TestMethod]
    public void Writer_PrepareOnABatchThatFailsValidation_ReturnsFalseWithAReasonAndOpensNothing()
    {
        var cases = new (string Name, Action<NativeWriteBatch> Break, string Reason)[]
        {
            ("module base", b => b.ModuleBase = 0, "module base"),
            ("no regions", b => b.RegionRva = Array.Empty<int>(), "region arrays"),
            ("length arrays", b => b.RegionLength = new[] { 4 }, "region arrays"),
            ("before and after", b => b.After = new byte[9], "Before and After"),
            ("region past the data", b => b.RegionLength = new[] { 4, 5 }, "out of range"),
            ("zero length", b => b.RegionLength = new[] { 0, 4 }, "out of range"),
            ("negative offset", b => b.RegionOffset = new[] { -1, 4 }, "out of range"),
            ("overlap", b => b.RegionRva = new[] { 0x2000, 0x2002 }, "overlaps"),
            ("page arrays", b => b.PageProtection = Array.Empty<uint>(), "page arrays"),
            ("unaligned page", b => b.PageAddress = new[] { 0x7FF600002010L }, "page aligned"),
            ("range arrays", b => b.RangeEnd = Array.Empty<int>(), "range arrays"),
            ("empty range", b => b.RangeEnd = new[] { 0x2000 }, "range 0"),
            ("flush", b => b.FlushLength = -1, "flush"),
        };

        foreach (var (name, apply, reason) in cases)
        {
            var batch = ValidBatch();
            apply(batch);
            var writer = new NativeCodeWriterAdapter();

            Assert.IsFalse(writer.Prepare(batch, out var why), name);
            StringAssert.Contains(why, reason, name);
            Assert.AreEqual(NativeBarrierResult.NotPrepared, writer.TryOnce().Result, name);
        }
    }

    [TestMethod]
    public void Writer_PrepareWithNoBatch_ReturnsFalse()
    {
        Assert.IsFalse(new NativeCodeWriterAdapter().Prepare(null!, out var why));
        Assert.IsNotNull(why);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    [TestCategory("BindingVerification")]
    public void Environment_ManagedCapacityCacheField_ExistsOnTheEngineType()
    {
        var field = typeof(TaleWorlds.MountAndBlade.DefaultBattleMissionAgentSpawnLogic).GetField(
            "_maxNumberOfAgentsForMissionCache", BindingFlags.NonPublic | BindingFlags.Static);

        Assert.IsNotNull(field);
        Assert.AreEqual(typeof(int), field!.FieldType);
    }
}
