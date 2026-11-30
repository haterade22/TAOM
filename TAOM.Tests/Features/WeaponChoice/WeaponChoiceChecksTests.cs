using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.WeaponChoice;

namespace TAOM.Tests.Features.WeaponChoice;

/// <summary>The charge check line: pass, fail and each skip reason (#1666).</summary>
[TestClass]
public class WeaponChoiceChecksTests
{
    private readonly IOutcomeLog _log = Substitute.For<IOutcomeLog>();

    [TestMethod]
    public void Charge_NoOnset_SkipsWithNoCharge()
    {
        WeaponChoiceChecks.Charge(_log, "m1", faulted: false, enabled: true, onsets: 0, orders: 0, sampled: 0, held: 0);

        _log.Received(1).Skip(WeaponChoiceChecks.ChargeId, "m1", "reason=no-charge onsets=0 orders=0 sampled=0 held=0");
    }

    [TestMethod]
    public void Charge_NoOnsetWithTheSwitchOff_SkipsWithSettingOff()
    {
        WeaponChoiceChecks.Charge(_log, "m1", faulted: false, enabled: false, onsets: 0, orders: 0, sampled: 0, held: 0);

        _log.Received(1).Skip(WeaponChoiceChecks.ChargeId, "m1", "reason=setting-off onsets=0 orders=0 sampled=0 held=0");
    }

    [TestMethod]
    public void Charge_TheBehaviourStoppedOnAnError_FailsWhateverTheCounts()
    {
        WeaponChoiceChecks.Charge(_log, "m1", faulted: true, enabled: true, onsets: 1, orders: 12, sampled: 10, held: 10);

        _log.Received(1).Fail(WeaponChoiceChecks.ChargeId, "m1", "reason=behaviour-error onsets=1 orders=12 sampled=10 held=10");
        _log.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
    }

    [TestMethod]
    public void Charge_OnsetButNobodyHeldASidearm_Skips()
    {
        WeaponChoiceChecks.Charge(_log, "m1", false, true, 2, 0, 0, 0);

        _log.Received(1).Skip(WeaponChoiceChecks.ChargeId, "m1", "reason=no-sidearm-in-hand onsets=2 orders=0 sampled=0 held=0");
    }

    [TestMethod]
    public void Charge_NobodyLivedToTheSample_Skips()
    {
        WeaponChoiceChecks.Charge(_log, "m1", false, true, 1, 10, 0, 0);

        _log.Received(1).Skip(WeaponChoiceChecks.ChargeId, "m1", "reason=none-sampled onsets=1 orders=10 sampled=0 held=0");
    }

    [TestMethod]
    public void Charge_SixtyPercentHeld_Passes()
    {
        WeaponChoiceChecks.Charge(_log, "m1", false, true, 1, 12, 10, 6);

        _log.Received(1).Pass(WeaponChoiceChecks.ChargeId, "m1", "onsets=1 orders=12 sampled=10 held=6");
        _log.DidNotReceiveWithAnyArgs().Fail(default!, default!, default!);
    }

    [TestMethod]
    public void Charge_BelowSixtyPercentHeld_Fails()
    {
        WeaponChoiceChecks.Charge(_log, "m1", false, true, 1, 12, 10, 5);

        _log.Received(1).Fail(WeaponChoiceChecks.ChargeId, "m1", "onsets=1 orders=12 sampled=10 held=5");
        _log.DidNotReceiveWithAnyArgs().Pass(default!, default!, default!);
    }
}
