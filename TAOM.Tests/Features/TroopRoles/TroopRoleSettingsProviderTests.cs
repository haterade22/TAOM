using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features;
using TAOM.Features.TroopRoles;

// The MCM switch. TaomSettings.Instance is null in tests, so the public constructor pins the no-MCM fallback,
// which matches the compiled MCM default; the internal constructor proves the getter reads the setting through
// the cached object. HotPathSettingsProvidersTests holds the lazy accessor to its pattern.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class TroopRoleSettingsProviderTests
{
    [TestMethod]
    public void Enabled_NoMcm_MatchesTheCompiledDefault()
    {
        var sut = new TroopRoleSettingsProvider();

        Assert.AreEqual(new TaomSettings().EnableTroopRoles, sut.Enabled);
        Assert.IsTrue(sut.Enabled);
    }

    [TestMethod]
    public void Enabled_ReadsTheSettingThroughTheCachedObject()
    {
        var mcm = new TaomSettings();
        var sut = new TroopRoleSettingsProvider(mcm);

        mcm.EnableTroopRoles = false;

        Assert.IsFalse(sut.Enabled);
    }

    // The command trial's roles step turns both switches on in memory for its run (#1649), so a saved off cannot fail it.
    [TestMethod]
    public void TrialOn_WinsOverASavedOff_ForBothSwitches_AndGivesTheSavedValueBack()
    {
        var mcm = new TaomSettings { EnableTroopRoles = false, EnablePlayerRoleFormations = false };
        var sut = new TroopRoleSettingsProvider(mcm);
        Assert.IsFalse(sut.Enabled);
        Assert.IsFalse(sut.PlayerFormationsEnabled);
        try
        {
            TroopRoleSettingsProvider.TrialOn = true;

            Assert.IsTrue(sut.Enabled);
            Assert.IsTrue(sut.PlayerFormationsEnabled);
        }
        finally
        {
            TroopRoleSettingsProvider.TrialOn = false;
        }

        Assert.IsFalse(sut.Enabled);
        Assert.IsFalse(sut.PlayerFormationsEnabled);
    }

    [TestMethod]
    public void TrialOn_IsOffByDefault()
    {
        Assert.IsFalse(TroopRoleSettingsProvider.TrialOn);
    }

    [TestMethod]
    public void PlayerFormationsEnabled_NoMcm_MatchesTheCompiledDefault()
    {
        var sut = new TroopRoleSettingsProvider();

        Assert.AreEqual(new TaomSettings().EnablePlayerRoleFormations, sut.PlayerFormationsEnabled);
        Assert.IsTrue(sut.PlayerFormationsEnabled);
    }

    [TestMethod]
    public void PlayerFormationsEnabled_ReadsTheSettingThroughTheCachedObject()
    {
        var mcm = new TaomSettings();
        var sut = new TroopRoleSettingsProvider(mcm);

        mcm.EnablePlayerRoleFormations = false;

        Assert.IsFalse(sut.PlayerFormationsEnabled);
        Assert.IsTrue(sut.Enabled, "the two switches are independent");
    }

    [TestMethod]
    public void RoleEffectsEnabled_NoMcm_MatchesTheCompiledDefault()
    {
        var sut = new TroopRoleSettingsProvider();

        Assert.AreEqual(new TaomSettings().EnableRoleEffects, sut.RoleEffectsEnabled);
        Assert.IsTrue(sut.RoleEffectsEnabled);
    }

    [TestMethod]
    public void RoleEffectsEnabled_ReadsTheSettingThroughTheCachedObject_AndATrialTurnsItOn()
    {
        var mcm = new TaomSettings { EnableRoleEffects = false };
        var sut = new TroopRoleSettingsProvider(mcm);

        Assert.IsFalse(sut.RoleEffectsEnabled);
        Assert.IsTrue(sut.Enabled, "the roles stay on without the effects");
        try
        {
            TroopRoleSettingsProvider.TrialOn = true;

            Assert.IsTrue(sut.RoleEffectsEnabled);
        }
        finally
        {
            TroopRoleSettingsProvider.TrialOn = false;
        }
    }

    // The control of the thousand-soldier comparison (#1649) turns every switch off in memory for its run, whatever is saved and whatever TrialOn says.
    [TestMethod]
    public void TrialOff_WinsOverASavedOn_AndOverTrialOn_ForEverySwitch_AndGivesTheSavedValueBack()
    {
        var sut = new TroopRoleSettingsProvider(new TaomSettings());
        Assert.IsTrue(sut.Enabled);
        try
        {
            TroopRoleSettingsProvider.TrialOff = true;
            TroopRoleSettingsProvider.TrialOn = true;

            Assert.IsFalse(sut.Enabled);
            Assert.IsFalse(sut.AiSpearBraceEnabled);
            Assert.IsFalse(sut.PlayerFormationsEnabled);
            Assert.IsFalse(sut.RoleEffectsEnabled);
        }
        finally
        {
            TroopRoleSettingsProvider.TrialOff = false;
            TroopRoleSettingsProvider.TrialOn = false;
        }

        Assert.IsTrue(sut.Enabled);
        Assert.IsTrue(sut.AiSpearBraceEnabled);
        Assert.IsTrue(sut.PlayerFormationsEnabled);
        Assert.IsTrue(sut.RoleEffectsEnabled);
    }
}
