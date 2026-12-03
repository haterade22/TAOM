using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.AgentCapacity;
using TAOM.Features.CoopInterop;
using static TAOM.Tests.Features.AgentCapacity.AgentCapacitySiteListParserTests;

namespace TAOM.Tests.Features.AgentCapacity;

/// <summary>Every call the fakes receive, in order, so a test can assert the order across adapters.</summary>
internal sealed class Journal
{
    public readonly List<string> Calls = new();

    public int Index(string call) => Calls.IndexOf(call);

    public int Count(string call) => Calls.Count(c => c == call);
}

internal sealed class FakeImage : INativeImageAdapter
{
    public long LoadedBase = World.Base;
    public string? Path = @"C:\game\bin\TaleWorlds.Native.dll";
    public byte[] Mapped = Array.Empty<byte>();
    public readonly Dictionary<string, byte[]> Files = new(StringComparer.OrdinalIgnoreCase);
    public Exception? ThrowOnBase;
    public int Calls;
    public int FileReads;

    public long GetModuleBase(string moduleFileName)
    {
        Calls++;
        if (ThrowOnBase != null)
            throw ThrowOnBase;
        return LoadedBase;
    }

    public string? GetModulePath(long moduleBase)
    {
        Calls++;
        return Path;
    }

    public byte[]? ReadMemory(long address, int count)
    {
        Calls++;
        var rva = address - World.Base;
        if (rva < 0 || rva + count > Mapped.Length)
            return null;
        return Mapped.Skip((int)rva).Take(count).ToArray();
    }

    public byte[]? ReadFile(string path)
    {
        Calls++;
        FileReads++;
        return Files.TryGetValue(path, out var bytes) ? bytes : null;
    }
}

internal sealed class FakeWriter : INativeCodeWriterAdapter
{
    private readonly Journal _journal;

    public FakeWriter(Journal journal) => _journal = journal;

    public bool PrepareResult = true;
    public string? PrepareReason;
    public Exception? ThrowOnPrepare;
    public int MakeWritableResult = -1;
    public readonly Queue<NativeBarrierOutcome> Outcomes = new();
    public int PagesNotRestored;
    public string? ReleaseWarning;
    public Exception? ThrowOnRelease;
    public readonly List<int> Pauses = new();
    public NativeWriteBatch? Batch;

    public bool Prepare(NativeWriteBatch batch, out string? reason)
    {
        _journal.Calls.Add("writer.Prepare");
        if (ThrowOnPrepare != null)
            throw ThrowOnPrepare;
        Batch = batch;
        reason = PrepareReason;
        return PrepareResult;
    }

    public int MakeWritable()
    {
        _journal.Calls.Add("writer.MakeWritable");
        return MakeWritableResult;
    }

    public NativeBarrierOutcome TryOnce()
    {
        _journal.Calls.Add("writer.TryOnce");
        return Outcomes.Count > 0 ? Outcomes.Dequeue() : new NativeBarrierOutcome(NativeBarrierResult.NotPrepared);
    }

    public void Pause(int milliseconds)
    {
        _journal.Calls.Add("writer.Pause");
        Pauses.Add(milliseconds);
    }

    public int RestoreProtection()
    {
        _journal.Calls.Add("writer.Restore");
        return PagesNotRestored;
    }

    public string? Release()
    {
        _journal.Calls.Add("writer.Release");
        if (ThrowOnRelease != null)
            throw ThrowOnRelease;
        return ReleaseWarning;
    }

    public int Touched => _journal.Calls.Count(c => c.StartsWith("writer.", StringComparison.Ordinal));
}

internal sealed class FakeMarker : IAgentCapacityMarkerAdapter
{
    private readonly Journal _journal;

    public FakeMarker(Journal journal) => _journal = journal;

    public string? Text;
    public bool WriteResult = true;
    public string? Written;

    public string? Read()
    {
        _journal.Calls.Add("marker.Read");
        return Text;
    }

    public bool Write(string text)
    {
        _journal.Calls.Add("marker.Write");
        Written = text;
        Text = text;
        return WriteResult;
    }

    public void Clear()
    {
        _journal.Calls.Add("marker.Clear");
        Text = null;
    }
}

internal sealed class FakeEnvironment : IAgentCapacityEnvironmentAdapter
{
    private readonly Journal _journal;

    public FakeEnvironment(Journal journal) => _journal = journal;

    public bool SinglePlayer = true;
    public bool GameExists;
    public bool Debugger;
    public int? Cache;
    public int EngineValue;
    public int PropertyReads;
    public int Clears;
    public string? Inquiry;
    public string? ExitBox;
    public int PropertyTouches;
    public Exception? ThrowOnRead;

    public bool IsSinglePlayerLaunch
    {
        get
        {
            PropertyTouches++;
            return SinglePlayer;
        }
    }

    public bool GameOrMissionExists
    {
        get
        {
            PropertyTouches++;
            return GameExists;
        }
    }

    public bool IsManagedDebuggerAttached
    {
        get
        {
            PropertyTouches++;
            return Debugger;
        }
    }

    public int? ReadManagedCapacityCache() => Cache;

    public bool ClearManagedCapacityCache()
    {
        Clears++;
        Cache = 0;
        return true;
    }

    public int ReadManagedCapacity()
    {
        PropertyReads++;
        _journal.Calls.Add("env.ReadManagedCapacity");
        if (ThrowOnRead != null)
            throw ThrowOnRead;
        if (Cache is null or 0)
            Cache = EngineValue;
        return Cache.Value;
    }

    public void ShowInquiry(string title, string text)
    {
        _journal.Calls.Add("env.ShowInquiry");
        Inquiry = text;
    }

    public void ShowExitBox(string title, string text)
    {
        _journal.Calls.Add("env.ShowExitBox");
        ExitBox = text;
    }
}

internal sealed class FakeLogger : IModLogger
{
    public readonly List<(string Level, string Message)> Lines = new();

    public void LogInfo(string message) => Lines.Add(("info", message));

    public void LogDebug(string message) => Lines.Add(("debug", message));

    public void LogWarning(string message) => Lines.Add(("warning", message));

    public Exception? ThrowOnError;

    public void LogError(string message)
    {
        Lines.Add(("error", message));
        if (ThrowOnError != null)
            throw ThrowOnError;
    }

    public string? LogFilePath => null;

    public void Dispose()
    {
    }

    public bool Has(string level, string message) => Lines.Contains((level, message));
}

/// <summary>
/// A small synthetic engine: a fake <c>TaleWorlds.Native.dll</c> file, the same bytes mapped at <see cref="Base"/>, its
/// headers, a site list with two sites built for it, and every adapter faked. The service runs against it exactly as in
/// the game, except that nothing real is read or written.
/// </summary>
internal sealed class World
{
    public const long Base = 0x7FF600000000L;
    public const uint Timestamp = 0x6AF2FF4C;
    public const uint ImageSize = 0x3000;
    public const string ModuleData = @"C:\mod\ModuleData";
    public static readonly string ResourcePath = Path.Combine(ModuleData, "agent_capacity", "native_agent_sites.json");

    public static readonly byte[] CountSite = { 0xB8, 0xF8, 0x07, 0x00, 0x00, 0xC3 };
    public static readonly byte[] DisplacementSite = { 0x8B, 0x81, 0x38, 0x4A, 0x18, 0x01 };

    public readonly Journal Journal = new();
    public readonly FakeImage Image;
    public readonly FakeWriter Writer;
    public readonly FakeMarker Marker;
    public readonly FakeEnvironment Environment;
    public readonly FakeLogger Logger = new();
    public readonly IAgentCapacitySettingsProvider Settings = Substitute.For<IAgentCapacitySettingsProvider>();
    public readonly IDedicatedServerProvider Server = Substitute.For<IDedicatedServerProvider>();
    public readonly ICoopPresenceProvider Coop = Substitute.For<ICoopPresenceProvider>();
    public readonly IPathService Paths = Substitute.For<IPathService>();
    public readonly IOutcomeLog Outcomes = Substitute.For<IOutcomeLog>();

    public byte[] File = new byte[0x1500];
    public byte[] Mapped = new byte[ImageSize];
    public JObject Doc = ValidDoc();
    public string?[] SectionNames = { ".text", ".rdata" };

    public World()
    {
        Image = new FakeImage();
        Writer = new FakeWriter(Journal);
        Marker = new FakeMarker(Journal);
        Environment = new FakeEnvironment(Journal);
        Settings.SelectedIndex.Returns((int?)1);
        Paths.ModuleDataPath.Returns(ModuleData);
        Environment.EngineValue = 4080;
        Writer.Outcomes.Enqueue(Written());
    }

    public static NativeBarrierOutcome Written(int threads = 7, int passes = 2, long ticks = 0) =>
        new(NativeBarrierResult.Written, threads, passes, elapsedTicks: ticks == 0 ? System.Diagnostics.Stopwatch.Frequency / 100 : ticks);

    public static NativeBarrierOutcome Result(NativeBarrierResult result, int firstFailedRva = -1) =>
        new(result, threadsHeld: 3, passes: 2, busyThreadId: 77, busyRva: 0x1004, busyOnStack: true, firstFailedRva: firstFailedRva);

    public byte[] Headers() => BuildHeaders(SectionNames);

    /// <summary>Builds the file, the mapped image and the site list from the current fields. Call after the tweaks to them.</summary>
    public World Ready()
    {
        Array.Copy(Headers(), 0, File, 0, 0x400);
        Array.Copy(CountSite, 0, File, 0x400, CountSite.Length);
        Array.Copy(DisplacementSite, 0, File, 0x408, DisplacementSite.Length);
        Array.Copy(Headers(), 0, Mapped, 0, 0x1000);
        Array.Copy(CountSite, 0, Mapped, 0x1000, CountSite.Length);
        Array.Copy(DisplacementSite, 0, Mapped, 0x1008, DisplacementSite.Length);

        var build = (JObject)Doc["builds"]![0]!;
        build["size"] = File.Length;
        build["peTimestamp"] = Timestamp;
        build["sizeOfImage"] = ImageSize;
        Image.Mapped = Mapped;
        return Resync();
    }

    /// <summary>Re-hashes the file into the list row and republishes the file and the list; call after changing either.</summary>
    public World Resync()
    {
        ((JObject)Doc["builds"]![0]!)["sha256"] = AgentCapacityApplyService.Sha256Hex(File);
        Image.Files[Image.Path!] = File;
        Image.Files[ResourcePath] = Encoding.UTF8.GetBytes(Doc.ToString());
        return this;
    }

    public AgentCapacityApplyService Service() => new(Settings, Server, Coop, Environment, Image, Writer, Marker, Paths,
        Logger, Outcomes);

    public string FileHash16() => AgentCapacityApplyService.Sha256Hex(File).Substring(0, 16);

    public World SettingIndex(int? index)
    {
        Settings.SelectedIndex.Returns(index);
        return this;
    }

    /// <summary>A PE header block with the given section names: .text at 0x1000 (0x1000 long), the second at 0x2000, and so on.</summary>
    public static byte[] BuildHeaders(string?[] names)
    {
        var h = new byte[0x1000];
        h[0] = (byte)'M';
        h[1] = (byte)'Z';
        BitConverter.GetBytes(0x80).CopyTo(h, 0x3C);
        h[0x80] = (byte)'P';
        h[0x81] = (byte)'E';
        BitConverter.GetBytes((ushort)0x8664).CopyTo(h, 0x84);
        BitConverter.GetBytes((ushort)names.Length).CopyTo(h, 0x86);
        BitConverter.GetBytes(Timestamp).CopyTo(h, 0x88);
        BitConverter.GetBytes((ushort)0xF0).CopyTo(h, 0x94);
        BitConverter.GetBytes((ushort)0x20B).CopyTo(h, 0x98);
        BitConverter.GetBytes(ImageSize).CopyTo(h, 0x80 + 24 + 56);
        for (int i = 0; i < names.Length; i++)
        {
            var entry = 0x80 + 24 + 0xF0 + 40 * i;
            Encoding.ASCII.GetBytes(names[i] ?? "").CopyTo(h, entry);
            BitConverter.GetBytes(i == 0 ? 0x1000 : 0x100).CopyTo(h, entry + 8);
            BitConverter.GetBytes(0x1000 * (i + 1)).CopyTo(h, entry + 12);
            BitConverter.GetBytes(i == 0 ? 0x1000 : 0x100).CopyTo(h, entry + 16);
            BitConverter.GetBytes(i == 0 ? 0x400 : 0x1400).CopyTo(h, entry + 20);
        }

        return h;
    }
}
