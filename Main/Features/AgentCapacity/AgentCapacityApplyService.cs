using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using TAOM.Adapters;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.MissionPerf.AnimMemory;

namespace TAOM.Features.AgentCapacity;

/// <summary>
/// Applies the native agent capacity patch (docs/features/native-agent-capacity.md) once, at the first main menu: gates,
/// plan, preflight of the file and of memory, the write batch, the thread barrier with its retries, the recovery outcomes,
/// the breaker marker, and one outcome line. It holds no TaleWorlds type and touches no memory: every read and write goes
/// through the adapters, and the window that suspends threads is the writer adapter's. <see cref="Apply"/> never throws.
///
/// <para>Every gate is a positive requirement and a failure is one skip line with nothing read or written after it.
/// The setting is read before the engine file is hashed, so a player with the feature Off pays nothing.</para>
/// </summary>
public sealed class AgentCapacityApplyService
{
    internal const string ModuleName = "TaleWorlds.Native.dll";
    internal const int HeaderBytes = 4096;
    internal const int MaxAttempts = 5;
    internal const int PauseMs = 10;

    private readonly IAgentCapacitySettingsProvider _settings;
    private readonly IDedicatedServerProvider _server;
    private readonly ICoopPresenceProvider _coop;
    private readonly IAgentCapacityEnvironmentAdapter _environment;
    private readonly INativeImageAdapter _image;
    private readonly INativeCodeWriterAdapter _writer;
    private readonly IAgentCapacityMarkerAdapter _marker;
    private readonly IPathService _paths;
    private readonly IModLogger _logger;
    private readonly IOutcomeLog _outcomes;

    private bool _ran;
    private bool _markerTouched;

    public AgentCapacityApplyService(IAgentCapacitySettingsProvider settings, IDedicatedServerProvider server,
        ICoopPresenceProvider coop, IAgentCapacityEnvironmentAdapter environment, INativeImageAdapter image,
        INativeCodeWriterAdapter writer, IAgentCapacityMarkerAdapter marker, IPathService paths, IModLogger logger,
        IOutcomeLog outcomes)
    {
        _settings = settings;
        _server = server;
        _coop = coop;
        _environment = environment;
        _image = image;
        _writer = writer;
        _marker = marker;
        _paths = paths;
        _logger = logger;
        _outcomes = outcomes;
    }

    public void Apply()
    {
        if (_ran)
            return;
        _ran = true;
        try
        {
            ApplyCore();
        }
        catch (Exception e)
        {
            _logger.LogWarning(AgentCapacityLines.Failed("the change threw " + e.GetType().Name + ": " + e.Message));
            _outcomes.Fail(AgentCapacityLines.OutcomeId, "", AgentCapacityLines.Reason("exception"));
        }
    }

    private void ApplyCore()
    {
        if (!PassesGates(out var n, out var moduleBase, out var headers, out var sections))
            return;
        var image = ReadImageIdentity(moduleBase, headers!, sections!, out var fileBytes, out var hash);
        if (image == null)
            return;
        var plan = PlanFor(image, n);
        if (plan == null || !Preflight(plan, fileBytes!, sections!, moduleBase))
            return;
        var batch = AgentCapacityBatchBuilder.Build(plan, moduleBase, sections!, out var reason);
        if (batch == null)
        {
            Fail("batch", AgentCapacityLines.Failed("the write batch was refused: " + reason), warn: true);
            return;
        }

        var outcome = default(NativeBarrierOutcome);
        var clean = false;
        try
        {
            clean = !TryWriteBatch(batch, AgentCapacityLines.Marker(n, hash!.Substring(0, 16)), out outcome, out var attempts)
                || Report(outcome, attempts, n, batch);
        }
        finally
        {
            if (outcome.Result == NativeBarrierResult.Poisoned)
                ExitPoisoned(outcome.FirstFailedRva);
            if (clean)
                ClearMarker();
        }
    }

    /// <summary>
    /// Half the sites hold the new capacity: the process must end, whatever throws on the way. The marker stays, so the next
    /// launch takes the breaker skip.
    /// </summary>
    private void ExitPoisoned(int firstFailedRva)
    {
        _markerTouched = false;
        try
        {
            _logger.LogError(AgentCapacityLines.Poisoned(firstFailedRva));
            _outcomes.Fail(AgentCapacityLines.OutcomeId, "", AgentCapacityLines.Reason("poisoned"));
        }
        finally
        {
            _environment.ShowExitBox(AgentCapacityLines.ExitTitle, AgentCapacityLines.ExitText);
        }
    }

    /// <summary>Gates 1 to 9 of the design, cheapest first. Returns the capacity and the module headers when all are met.</summary>
    private bool PassesGates(out int n, out long moduleBase, out byte[]? headers, out IReadOnlyList<PeSection>? sections)
    {
        n = AgentCapacityChoice.Vanilla;
        moduleBase = 0;
        headers = null;
        sections = null;
        if (_server.IsDedicatedServer)
            return Skip("server", "this is a dedicated server");
        if (!_environment.IsSinglePlayerLaunch)
            return Skip("not-singleplayer", "this launch is not single player");
        if (_coop.IsCoopActive)
            return Skip("coop", "a co-op module is active");
        if (_environment.GameOrMissionExists)
            return Skip("game-exists", "a game or a mission already exists");

        var index = _settings.SelectedIndex;
        if (index == null)
            return Skip("setting-unreadable", "the setting could not be read yet");
        n = AgentCapacityChoice.CapacityFor(index.Value);
        if (n <= AgentCapacityChoice.Vanilla)
        {
            if (_marker.Read() != null)
                _marker.Clear();
            return SkipLine("setting-off", AgentCapacityLines.SettingOff);
        }

        if (_marker.Read() != null)
        {
            _marker.Clear();
            _logger.LogWarning(AgentCapacityLines.BreakerSkipped);
            _outcomes.Skip(AgentCapacityLines.OutcomeId, "", AgentCapacityLines.Reason("breaker"));
            _environment.ShowInquiry(AgentCapacityLines.BreakerTitle, AgentCapacityLines.BreakerText);
            return false;
        }

        if (_environment.IsManagedDebuggerAttached)
            return Skip("debugger", "a managed debugger is attached");

        moduleBase = _image.GetModuleBase(ModuleName);
        if (moduleBase == 0)
            return Skip("not-loaded", ModuleName + " is not loaded");
        headers = _image.ReadMemory(moduleBase, HeaderBytes);
        sections = headers == null ? null : PeSectionTable.Parse(headers);
        if (sections == null || PeSectionTable.Find(sections, ".text") == null || PeSectionTable.Find(sections, ".rdata") == null)
            return Skip("headers", "the engine module's headers could not be read");
        return true;
    }

    /// <summary>Gate 10: the file's SHA-256 and size, the loaded headers' timestamp and image size.</summary>
    private AgentCapacityImage? ReadImageIdentity(long moduleBase, byte[] headers, IReadOnlyList<PeSection> sections,
        out byte[]? fileBytes, out string? hash)
    {
        fileBytes = null;
        hash = null;
        var path = _image.GetModulePath(moduleBase);
        if (path == null || !TryReadHeaderIdentity(headers, out var timestamp, out var sizeOfImage))
        {
            Skip("headers", "the engine module's path or headers could not be read");
            return null;
        }

        fileBytes = _image.ReadFile(path);
        if (fileBytes == null)
        {
            Fail("file-mismatch", AgentCapacityLines.Failed("the engine file could not be read"), warn: true);
            return null;
        }

        hash = Sha256Hex(fileBytes);
        return new AgentCapacityImage(hash, fileBytes.Length, timestamp, sizeOfImage);
    }

    private AgentCapacityPlan? PlanFor(AgentCapacityImage image, int n)
    {
        var json = ReadResource();
        if (json == null || !AgentCapacitySiteListParser.TryParse(json, out var list, out _))
        {
            Fail("resource", AgentCapacityLines.Failed("the site list could not be read: " + (json == null ? "missing" : "invalid")),
                warn: true);
            return null;
        }

        var result = AgentCapacityPlanner.Plan(list, image, n);
        if (result.Ok)
            return result.Plan;
        if (result.Refusal == AgentCapacityRefusal.UnknownBuild)
            SkipLine("unknown-build", AgentCapacityLines.UnknownBuild(image.Sha256.Substring(0, 16)));
        else if (result.Refusal == AgentCapacityRefusal.ImageMismatch)
            SkipLine("image-mismatch", AgentCapacityLines.Off("the engine file does not match its site list: " + result.Detail));
        else
            Fail("plan-" + result.Refusal.ToString().ToLowerInvariant(), AgentCapacityLines.Failed(result.Detail), warn: true);
        return null;
    }

    private string? ReadResource()
    {
        var bytes = _image.ReadFile(Path.Combine(_paths.ModuleDataPath, "agent_capacity", "native_agent_sites.json"));
        if (bytes == null)
            return null;
        var skip = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
        return Encoding.UTF8.GetString(bytes, skip, bytes.Length - skip);
    }

    /// <summary>Step 11: the whole instruction or data row of every site, in the file and then in memory, before anything is allocated.</summary>
    private bool Preflight(AgentCapacityPlan plan, byte[] fileBytes, IReadOnlyList<PeSection> sections, long moduleBase)
    {
        var file = AgentCapacityPlanner.Compare(plan, (rva, length) => ReadFromFile(fileBytes, sections, rva, length),
            AgentCapacityCompare.Before);
        if (!file.Ok)
        {
            Fail("file-mismatch", AgentCapacityLines.SitesDiffer(file.Mismatches, file.Sites, "the file", file.FirstMismatchRva),
                warn: true);
            return false;
        }

        var memory = AgentCapacityPlanner.Compare(plan, (rva, length) => _image.ReadMemory(moduleBase + rva, length),
            AgentCapacityCompare.Before);
        if (!memory.Ok)
        {
            Fail("memory-mismatch", AgentCapacityLines.SitesDiffer(memory.Mismatches, memory.Sites, "memory", memory.FirstMismatchRva),
                warn: true);
            return false;
        }

        return true;
    }

    private static byte[]? ReadFromFile(byte[] file, IReadOnlyList<PeSection> sections, int rva, int length)
    {
        foreach (var section in sections)
        {
            if (!section.Contains(rva, length))
                continue;
            long inSection = (long)rva - section.VirtualAddress;
            long offset = (long)section.PointerToRawData + inSection;
            if (inSection + length > section.SizeOfRawData || offset + length > file.Length)
                return null;
            var bytes = new byte[length];
            Array.Copy(file, offset, bytes, 0, length);
            return bytes;
        }

        return null;
    }

    /// <summary>
    /// Steps 4 to 6: prepare, make the pages writable, mark, try the barrier up to <see cref="MaxAttempts"/> times, and
    /// always restore the pages, release the writer and remove the marker. True when a window ran (its last outcome is
    /// returned); false when a stage before it failed, which has already logged its own outcome.
    /// </summary>
    private bool TryWriteBatch(NativeWriteBatch batch, string markerText, out NativeBarrierOutcome outcome, out int attempts)
    {
        outcome = default;
        attempts = 0;
        try
        {
            if (!_writer.Prepare(batch, out var why))
            {
                Fail("prepare", AgentCapacityLines.Failed("the writer could not be prepared: " + why), warn: true);
                return false;
            }

            var failedPage = _writer.MakeWritable();
            if (failedPage != -1)
            {
                Fail("protect", AgentCapacityLines.Failed($"page {failedPage} could not be made writable"), warn: true);
                return false;
            }

            _markerTouched = true;
            if (!_marker.Write(markerText))
            {
                Fail("marker", AgentCapacityLines.Failed("the breaker marker could not be written"), warn: true);
                return false;
            }

            while (attempts < MaxAttempts)
            {
                attempts++;
                outcome = _writer.TryOnce();
                if (!IsRetryable(outcome.Result))
                    break;
                if (attempts < MaxAttempts)
                    _writer.Pause(PauseMs);
            }

            return true;
        }
        finally
        {
            var notRestored = _writer.RestoreProtection();
            var warning = _writer.Release();
            if (notRestored > 0)
                _logger.LogWarning(AgentCapacityLines.PagesNotRestored(notRestored));
            if (warning != null)
                _logger.LogWarning(AgentCapacityLines.AdapterWarning(warning));
        }
    }

    /// <summary>Only a window that stopped before its first write for a passing reason is retried. A ended no-GC region is not: Prepare ran once and is not redone.</summary>
    private static bool IsRetryable(NativeBarrierResult result) =>
        result == NativeBarrierResult.Busy || result == NativeBarrierResult.ThreadError || result == NativeBarrierResult.TimedOut;

    /// <summary>Removes the breaker marker once, if this run wrote one. It runs after the outcome is logged, so a hang in the first call into the patched engine code still leaves the marker.</summary>
    private void ClearMarker()
    {
        if (!_markerTouched)
            return;
        _markerTouched = false;
        _marker.Clear();
    }

    /// <summary>
    /// Step 7 and 8: the managed check after a write, and the one outcome line. False when the marker must stay: a write
    /// whose managed check failed, or a poisoned engine (<see cref="ExitPoisoned"/> ends the process).
    /// </summary>
    private bool Report(NativeBarrierOutcome o, int attempts, int n, NativeWriteBatch batch)
    {
        switch (o.Result)
        {
            case NativeBarrierResult.Written:
                return PassAfterManagedCheck(o, attempts, n, batch, rolledForward: false);
            case NativeBarrierResult.RolledForward:
                return PassAfterManagedCheck(o, attempts, n, batch, rolledForward: true);
            case NativeBarrierResult.Poisoned:
                return false;
            case NativeBarrierResult.RolledBack:
                Fail("rolled-back", AgentCapacityLines.RolledBack(o.FirstFailedRva), warn: true);
                break;
            case NativeBarrierResult.Busy:
                Fail("busy", AgentCapacityLines.BusyOnAllAttempts(attempts, o), warn: true);
                break;
            case NativeBarrierResult.ThreadError:
                Fail("thread-error", AgentCapacityLines.BarrierFailed(attempts, o), warn: true);
                break;
            case NativeBarrierResult.TimedOut:
                Fail("timed-out", AgentCapacityLines.BarrierFailed(attempts, o), warn: true);
                break;
            case NativeBarrierResult.GcRegionEnded:
                Fail("gc-region-ended", AgentCapacityLines.BarrierFailed(attempts, o), warn: true);
                break;
            case NativeBarrierResult.DebuggerAttached:
                Fail("debugger", AgentCapacityLines.Failed("a debugger was attached when the window opened"), warn: true);
                break;
            case NativeBarrierResult.TooManyThreads:
                Fail("too-many-threads", AgentCapacityLines.BarrierFailedOnce(o), warn: true);
                break;
            case NativeBarrierResult.PreflightChanged:
                Fail("preflight-changed", AgentCapacityLines.PreflightChanged(o.FirstFailedRva), warn: true);
                break;
            default:
                Fail("prepare", AgentCapacityLines.Failed("the writer was not prepared"), warn: true);
                break;
        }

        return true;
    }

    /// <summary>
    /// After a write the managed side must read N. A cache that holds another non-zero value is cleared first; the property
    /// then runs the patched engine function, an independent signal that also fills the cache with N.
    /// </summary>
    private bool PassAfterManagedCheck(NativeBarrierOutcome o, int attempts, int n, NativeWriteBatch batch, bool rolledForward)
    {
        var cache = _environment.ReadManagedCapacityCache();
        if (cache.HasValue && cache.Value != 0 && cache.Value != n)
            _environment.ClearManagedCapacityCache();
        var managed = _environment.ReadManagedCapacity();
        if (rolledForward)
            _logger.LogWarning(AgentCapacityLines.OnRolledForward(n, o.FirstFailedRva));
        else
            _logger.LogInfo(AgentCapacityLines.On(n, batch.RegionRva.Length, batch.PageAddress.Length, o, attempts));
        if (managed != n)
        {
            _logger.LogWarning(AgentCapacityLines.ManagedMismatch(managed, n));
            _outcomes.Fail(AgentCapacityLines.OutcomeId, "", AgentCapacityLines.Reason("managed-mismatch"));
            return false;
        }

        _outcomes.Pass(AgentCapacityLines.OutcomeId, "",
            AgentCapacityLines.PassDetail(n, batch.RegionRva.Length, batch.PageAddress.Length, o, attempts, managed));
        return true;
    }

    private bool Skip(string reason, string words) => SkipLine(reason, AgentCapacityLines.Off(words));

    private bool SkipLine(string reason, string line)
    {
        _logger.LogInfo(line);
        _outcomes.Skip(AgentCapacityLines.OutcomeId, "", AgentCapacityLines.Reason(reason));
        return false;
    }

    private void Fail(string reason, string line, bool warn)
    {
        if (warn)
            _logger.LogWarning(line);
        else
            _logger.LogInfo(line);
        _outcomes.Fail(AgentCapacityLines.OutcomeId, "", AgentCapacityLines.Reason(reason));
    }

    /// <summary>The PE TimeDateStamp and SizeOfImage of a header block (validated by <see cref="PeSectionTable.Parse"/> first).</summary>
    internal static bool TryReadHeaderIdentity(byte[] headers, out uint timestamp, out uint sizeOfImage)
    {
        timestamp = 0;
        sizeOfImage = 0;
        if (headers.Length < 0x40)
            return false;
        var lfanew = BitConverter.ToInt32(headers, 0x3C);
        const int sizeOfImageAt = 24 + 56;
        if (lfanew <= 0 || (long)lfanew + sizeOfImageAt + 4 > headers.Length)
            return false;
        timestamp = BitConverter.ToUInt32(headers, lfanew + 8);
        sizeOfImage = BitConverter.ToUInt32(headers, lfanew + sizeOfImageAt);
        return true;
    }

    internal static string Sha256Hex(byte[] bytes)
    {
        using var sha = SHA256.Create();
        return string.Concat(sha.ComputeHash(bytes).Select(b => b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture)));
    }
}
