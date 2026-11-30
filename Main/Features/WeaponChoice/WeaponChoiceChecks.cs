using System.Globalization;
using TAOM.Core.Logging;

namespace TAOM.Features.WeaponChoice;

/// <summary>
/// Weapon Choice's in-game check line (#1666, docs/features/ingame-verdicts.md), read by
/// tools/ingame_verdict.py through tools/ingame_checks/1666.toml. Plain counts in, so every branch
/// has a unit test. The key is the mission's serial, so each battle writes its own line.
/// </summary>
public static class WeaponChoiceChecks
{
    public const string ChargeId = "taom.weaponchoice.charge";

    /// <summary>The share of ordered soldiers that must still hold the polearm at the sample time.</summary>
    public const int HeldPercentToPass = 60;

    /// <summary>
    /// At the end of a field battle. <paramref name="orders"/> soldiers held a sidearm and were told
    /// to draw the polearm; <paramref name="sampled"/> of them were alive, with their formation
    /// still under the charge, when the sample time came, and <paramref name="held"/> of those held
    /// a polearm then. It fails when the engine took the spear back out of most hands (the order
    /// then only costs the soldiers a draw), and when the behaviour stopped on an error.
    /// </summary>
    public static void Charge(IOutcomeLog log, string key, bool faulted, bool enabled, long onsets, long orders, long sampled, long held)
    {
        var detail = string.Format(CultureInfo.InvariantCulture, "onsets={0} orders={1} sampled={2} held={3}",
            onsets, orders, sampled, held);
        if (faulted)
            log.Fail(ChargeId, key, "reason=behaviour-error " + detail);
        else if (onsets == 0)
            log.Skip(ChargeId, key, (enabled ? "reason=no-charge " : "reason=setting-off ") + detail);
        else if (orders == 0)
            log.Skip(ChargeId, key, "reason=no-sidearm-in-hand " + detail);
        else if (sampled == 0)
            log.Skip(ChargeId, key, "reason=none-sampled " + detail);
        else if (held * 100 >= sampled * HeldPercentToPass)
            log.Pass(ChargeId, key, detail);
        else
            log.Fail(ChargeId, key, detail);
    }
}
