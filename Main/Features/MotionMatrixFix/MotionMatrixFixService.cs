using System;
using System.Diagnostics;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.MissionPerf.AnimMemory;

namespace TAOM.Features.MotionMatrixFix;

/// <summary>
/// Installs the dynamic shadow motion fix (docs/features/motion-matrix-fix.md): with Shadow Type "Static and Dynamic" every
/// view stamps a mesh with the frame number, but only views that also store the matrix (scene views and reflections, flag
/// 0x20) write its previous-frame matrix, so a soldier who left the picture comes back with a fresh stamp and an old matrix.
/// The fix rewrites two blocks in one 139-byte write (39 changed bytes): views without flag 0x20 neither stamp the mesh nor
/// mark it as new, while views with flag 0x20 keep the engine's behaviour. The order is fixed: find the bytes in the
/// IN-MEMORY code, then one <see cref="ISkeletonBufferMemoryAdapter.PatchCode"/>, which compares first and reads back.
/// Nothing is written unless the pattern matched once (counted by a full scan of this engine file, or confirmed at the
/// cached address from an earlier full scan of the same file).
///
/// <para>Main thread, once, at the first main menu: the engine joins all mesh registration of a frame before the next
/// application tick, and this hook runs inside that tick, so no thread is inside the patched bytes while they change.
/// Every exit writes one <c>[MotionMatrix]</c> line and one <see cref="IOutcomeLog"/> line through a single helper.
/// <see cref="Install"/> never throws.</para>
/// </summary>
public sealed class MotionMatrixFixService : IMotionMatrixFixService
{
    public const string InstallCheckId = "taom.motion-matrix.install";

    internal const int HeaderBytes = 4096;

    private readonly IMotionMatrixFixSettingsProvider _settings;
    private readonly ISkeletonBufferMemoryAdapter _memory;
    private readonly IDedicatedServerProvider _server;
    private readonly IModLogger _logger;
    private readonly EngineSignatureCache _cache;
    private readonly IOutcomeLog _outcomes;

    private bool _ran;

    public MotionMatrixFixService(IMotionMatrixFixSettingsProvider settings, ISkeletonBufferMemoryAdapter memory,
        IDedicatedServerProvider server, IModLogger logger, EngineSignatureCache cache, IOutcomeLog outcomes)
    {
        _settings = settings;
        _memory = memory;
        _server = server;
        _logger = logger;
        _cache = cache;
        _outcomes = outcomes;
    }

    public void Install()
    {
        if (_ran) return;
        _ran = true;
        try
        {
            InstallCore();
        }
        catch (Exception ex)
        {
            Fail("the install threw " + ex.GetType().Name + ": " + ex.Message, "install-threw");
        }
    }

    private void InstallCore()
    {
        if (_server.IsDedicatedServer)
        {
            Skip(MotionMatrixFixLines.DedicatedServer, "dedicated-server");
            return;
        }
        if (!_settings.Enabled)
        {
            Skip(MotionMatrixFixLines.SettingOff, "setting-off");
            return;
        }

        var scan = Stopwatch.StartNew();
        var moduleBase = _memory.GetModuleBase(MotionMatrixFixSignature.ModuleName);
        if (moduleBase == 0)
        {
            Fail(MotionMatrixFixSignature.ModuleName + " is not loaded in this process", "module-not-loaded");
            return;
        }

        var headers = _memory.Read(moduleBase, HeaderBytes);
        if (headers == null)
        {
            Fail("could not read the module headers", "headers-unreadable");
            return;
        }
        var sections = PeSectionTable.Parse(headers);
        if (sections == null)
        {
            Fail("the module's PE headers did not parse", "headers-invalid");
            return;
        }
        var text = PeSectionTable.Find(sections, ".text");
        if (text == null)
        {
            Fail("no .text section in the module headers", "no-text-section");
            return;
        }

        var code = _memory.Read(moduleBase + text.VirtualAddress, text.VirtualSize);
        if (code == null)
        {
            Fail("could not read the .text section", "text-unreadable");
            return;
        }
        var session = _cache.Begin(MotionMatrixFixSignature.ModuleName, headers, text.VirtualAddress, text.VirtualSize);
        var found = MotionMatrixFixSignature.Resolve(code, text.VirtualAddress, session);
        session.Complete();
        var scanMs = scan.Elapsed.TotalMilliseconds;

        if (found.MatchCount == 0)
        {
            if (found.ChangedMatchCount > 0)
                Skip(MotionMatrixFixLines.AlreadyChanged, "already-changed");
            else
                Fail(MotionMatrixFixLines.NotFound, "not-found");
            return;
        }
        if (found.MatchCount != 1)
        {
            Fail(MotionMatrixFixLines.FoundTwice, "found-twice");
            return;
        }

        var site = moduleBase + found.SiteRva;
        var replacement = MotionMatrixFixSignature.Rewrite(found.SiteBytes);

        var result = EngineCodePatchResult.Unknown;
        var detail = "the write failed and the original bytes could not be read back";
        try
        {
            result = _memory.PatchCode(site, found.SiteBytes, replacement);
        }
        catch (Exception ex)
        {
            detail = ex.GetType().Name + ": " + ex.Message;
        }
        switch (result)
        {
            case EngineCodePatchResult.Written:
                Pass(found.SiteRva, scanMs, session.Path);
                break;
            case EngineCodePatchResult.NotWritten:
                Fail(MotionMatrixFixLines.WriteFailed, "write-failed");
                break;
            default:
                FailError(MotionMatrixFixLines.StateUnconfirmed(detail), "state-unconfirmed");
                break;
        }
    }

    private void Pass(int siteRva, double scanMs, string scanPath) =>
        Report(_logger.LogInfo, MotionMatrixFixLines.On(siteRva, scanMs, scanPath),
            _outcomes.Pass, MotionMatrixFixLines.PassDetail(siteRva, scanPath));

    private void Skip(string lineReason, string token) =>
        Report(_logger.LogInfo, MotionMatrixFixLines.Off(lineReason), _outcomes.Skip, "reason=" + token);

    private void Fail(string lineReason, string token) =>
        Report(_logger.LogWarning, MotionMatrixFixLines.Off(lineReason), _outcomes.Fail, "reason=" + token);

    private void FailError(string lineReason, string token) =>
        Report(_logger.LogError, MotionMatrixFixLines.Off(lineReason), _outcomes.Fail, "reason=" + token);

    private static void Report(Action<string> level, string line, Action<string, string, string> outcome, string detail)
    {
        Safely(() => level(line));
        Safely(() => outcome(InstallCheckId, "", detail));
    }

    private static void Safely(Action write)
    {
        try { write(); }
        catch
        {
            // swallow-ok: diagnostic output must never break or escape Install
        }
    }
}
