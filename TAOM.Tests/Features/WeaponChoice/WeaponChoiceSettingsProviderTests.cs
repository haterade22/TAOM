using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features;
using TAOM.Features.WeaponChoice;

namespace TAOM.Tests.Features.WeaponChoice;

/// <summary>
/// The MCM values of Weapon Choice (#1666): each slider is read through when it is inside its range
/// and reads as its compiled default when it is not a number or outside it (a settings file edited
/// by hand, the dedicated server's JSON).
/// </summary>
[TestClass]
public class WeaponChoiceSettingsProviderTests
{
    private static WeaponChoiceSettingsProvider Provider(TaomSettings settings) => new(settings);

    [TestMethod]
    public void Defaults_MatchTheCompiledTuningAndBothSwitchesAreOn()
    {
        var provider = Provider(new TaomSettings());

        Assert.IsTrue(provider.IsSituationEnabled);
        Assert.IsTrue(provider.IsChargeEnabled);
        Assert.AreEqual(WeaponChoiceTuning.DefaultSkillFavor, provider.Tuning.SkillFavor);
        Assert.AreEqual(WeaponChoiceTuning.DefaultSiegePolearmFavor, provider.Tuning.SiegePolearmFavor);
        Assert.AreEqual(WeaponChoiceTuning.DefaultChargePolearmFavor, provider.Tuning.ChargePolearmFavor);
    }

    [TestMethod]
    public void Switches_AreReadThrough()
    {
        var provider = Provider(new TaomSettings { WeaponFavorBySituation = false, PolearmsAgainstCavalry = false });

        Assert.IsFalse(provider.IsSituationEnabled);
        Assert.IsFalse(provider.IsChargeEnabled);
    }

    [TestMethod]
    public void Tuning_ValuesInsideTheirRanges_AreReadThrough()
    {
        var tuning = Provider(new TaomSettings { WeaponSkillFavor = 2f, SiegePolearmFavor = 0.25f, ChargePolearmFavor = 3.5f }).Tuning;

        Assert.AreEqual(2f, tuning.SkillFavor);
        Assert.AreEqual(0.25f, tuning.SiegePolearmFavor);
        Assert.AreEqual(3.5f, tuning.ChargePolearmFavor);
    }

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(0.99f)]
    [DataRow(3.01f)]
    public void Tuning_BadSkillFavour_IsTheDefault(float bad)
        => Assert.AreEqual(WeaponChoiceTuning.DefaultSkillFavor, Provider(new TaomSettings { WeaponSkillFavor = bad }).Tuning.SkillFavor);

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.NegativeInfinity)]
    [DataRow(0f)]
    [DataRow(0.09f)]
    [DataRow(1.01f)]
    public void Tuning_BadSiegeFavour_IsTheDefault(float bad)
        => Assert.AreEqual(WeaponChoiceTuning.DefaultSiegePolearmFavor,
            Provider(new TaomSettings { SiegePolearmFavor = bad }).Tuning.SiegePolearmFavor);

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(0.99f)]
    [DataRow(4.01f)]
    public void Tuning_BadChargeFavour_IsTheDefault(float bad)
        => Assert.AreEqual(WeaponChoiceTuning.DefaultChargePolearmFavor,
            Provider(new TaomSettings { ChargePolearmFavor = bad }).Tuning.ChargePolearmFavor);

    [TestMethod]
    public void WithoutMcm_ReadsTheCompiledDefaults()
    {
        var provider = new WeaponChoiceSettingsProvider();

        Assert.AreEqual(new TaomSettings().WeaponFavorBySituation, provider.IsSituationEnabled);
        Assert.AreEqual(new TaomSettings().PolearmsAgainstCavalry, provider.IsChargeEnabled);
        Assert.AreEqual(new TaomSettings().WeaponSkillFavor, provider.Tuning.SkillFavor);
        Assert.AreEqual(new TaomSettings().SiegePolearmFavor, provider.Tuning.SiegePolearmFavor);
        Assert.AreEqual(new TaomSettings().ChargePolearmFavor, provider.Tuning.ChargePolearmFavor);
    }
}
