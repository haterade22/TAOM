using System;
using System.Diagnostics;
using System.Linq;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.MissionPerf.AnimMemory;

namespace TAOM.Features.MotionMatrixFix;

/// <summary>
/// Installs the dynamic shadow motion fix (docs/features/motion-matrix-fix.md): with Shadow Type "Static and Dynamic" every
/// view stamps a mesh with the frame number but only the main view stores its previous-frame matrix, so a soldier who left
/// the picture comes back with a fresh stamp and an old matrix. The fix swaps 11 bytes so only the main view stamps. The
/// order is fixed: find the bytes in the IN-MEMORY code, read them again, then one <see cref="ISkeletonBufferMemoryAdapter.PatchCode"/>,
/// which compares first and reads back. Nothing is written unless the pattern matched exactly once.
///
/// <para>Main thread, once, at the first main menu: nothing is drawing meshes then, so no thread can be inside the 11 bytes
/// while they change. Everything is logged as one <c>[MotionMatrix]</c> line, <c>ON</c> or <c>OFF: &lt;reason&gt;</c>.
/// <see cref="Install"/> never throws.</para>
/// </summary>
public sealed class MotionMatrixFixService : IMotionMatrixFixService
{
    internal const int HeaderBytes = 4096;

    private readonly IMotionMatrixFixSettingsProvider _settings;
    private readonly ISkeletonBufferMemoryAdapter _memory;
    private readonly IDedicatedServerProvider _server;
    private readonly IModLogger _logger;
    private readonly EngineSignatureCache _cache;

    private bool _ran;

    public MotionMatrixFixService(IMotionMatrixFixSettingsProvider settings, ISkeletonBufferMemoryAdapter memory,
        IDedicatedServerProvider server, IModLogger logger, EngineSignatureCache cache)
    {
        _settings = settings;
        _memory = memory;
        _server = server;
        _logger = logger;
        _cache = cache;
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
            Warn("the install threw " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private void InstallCore()
    {
        if (_server.IsDedicatedServer)
        {
            Say(_logger.LogInfo, MotionMatrixFixLines.Off(MotionMatrixFixLines.DedicatedServer));
            return;
        }
        if (!_settings.Enabled)
        {
            Say(_logger.LogInfo, MotionMatrixFixLines.Off(MotionMatrixFixLines.SettingOff));
            return;
        }

        var scan = Stopwatch.StartNew();
        var moduleBase = _memory.GetModuleBase(MotionMatrixFixSignature.ModuleName);
        if (moduleBase == 0)
        {
            Warn(MotionMatrixFixSignature.ModuleName + " is not loaded in this process");
            return;
        }

        var headers = _memory.Read(moduleBase, HeaderBytes);
        if (headers == null)
        {
            Warn("could not read the module headers");
            return;
        }
        var sections = PeSectionTable.Parse(headers);
        if (sections == null)
        {
            Warn("the module's PE headers did not parse");
            return;
        }
        var text = PeSectionTable.Find(sections, ".text");
        if (text == null)
        {
            Warn("no .text section in the module headers");
            return;
        }

        // The in-memory code, not the file: that is what the write lands in, and another module's change shows here.
        var code = _memory.Read(moduleBase + text.VirtualAddress, text.VirtualSize);
        if (code == null)
        {
            Warn("could not read the .text section");
            return;
        }
        var session = _cache.Begin(MotionMatrixFixSignature.ModuleName, headers, text.VirtualAddress, text.VirtualSize);
        var found = MotionMatrixFixSignature.Resolve(code, text.VirtualAddress, session);
        session.Complete();
        var scanMs = scan.Elapsed.TotalMilliseconds;

        if (found.MatchCount == 0)
        {
            if (found.ChangedMatchCount > 0)
                Say(_logger.LogInfo, MotionMatrixFixLines.Off(MotionMatrixFixLines.AlreadyChanged));
            else
                Warn(MotionMatrixFixLines.NotFound);
            return;
        }
        if (found.MatchCount != 1)
        {
            Warn(MotionMatrixFixLines.FoundTwice);
            return;
        }

        var site = moduleBase + found.SiteRva;
        var now = _memory.Read(site, MotionMatrixFixSignature.SiteLength);
        if (now == null || !now.SequenceEqual(MotionMatrixFixSignature.OriginalBytes))
        {
            Warn(MotionMatrixFixLines.BytesDiffer(found.SiteRva));
            return;
        }

        var result = EngineCodePatchResult.Unknown;
        var detail = "the write failed and the original bytes could not be read back";
        try
        {
            result = _memory.PatchCode(site, MotionMatrixFixSignature.OriginalBytes, MotionMatrixFixSignature.ReplacementBytes);
        }
        catch (Exception ex)
        {
            detail = ex.GetType().Name + ": " + ex.Message;
        }
        switch (result)
        {
            case EngineCodePatchResult.Written:
                Say(_logger.LogInfo, MotionMatrixFixLines.On(found.SiteRva, scanMs, session.Path));
                break;
            case EngineCodePatchResult.NotWritten:
                Warn(MotionMatrixFixLines.WriteFailed);
                break;
            default:
                Say(_logger.LogError, MotionMatrixFixLines.Off(MotionMatrixFixLines.StateUnconfirmed(detail)));
                break;
        }
    }

    private void Warn(string reason) => Say(_logger.LogWarning, MotionMatrixFixLines.Off(reason));

    /// <summary>One log line; a failing logger costs only the line.</summary>
    private static void Say(Action<string> level, string line)
    {
        try { level(line); }
        catch { /* diagnostic only */ }
    }
}
