using TAOM.Features.BlowDiagnostics.Domain;

namespace TAOM.Features.BlowDiagnostics;

// Durable `[BlowDiag]` stamps for the blow / death / siege-shot path. Toggle-gated (off by
// default) and shipped to capture an intermittent NATIVE AV that leaves no managed stack: the
// stamps go through IModLogger's durable (synchronous-flush) level so the LAST line on disk
// names the fatal blow even when the process is killed mid-frame. See docs/features/blow-diagnostics.md.
public interface IBlowDiagnosticService
{
    // Read by the hot-path Harmony prefixes BEFORE they extract any fields, so a disabled
    // build costs one bool read per blow.
    bool IsEnabled { get; }

    void LogBlow(BlowDiagRecord record);
    void LogDeath(BlowDiagRecord record);
    void LogSiegeShot(string missileItemId, string side);

    // Cleaving Blows: the two skills a fatal hit read, to show whether the victim's reads 0 once his weapon has dropped.
    void LogCleaveFatalSkill(int attackerSkill, int victimSkill);

    /// <summary>
    /// Troll Strikes: one line per seam a listed troll's swing reaches (momentum, damage, shield, knock verdicts), to read the
    /// engine's crush-through sequence off a test battle.
    /// </summary>
    void LogTrollStrike(string detail);
}
