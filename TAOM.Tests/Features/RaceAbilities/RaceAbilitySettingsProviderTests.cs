using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features;
using TAOM.Features.RaceAbilities;

// The two MCM switches. TaomSettings.Instance is null in tests, so the public constructor pins the no-MCM
// fallbacks, which match the compiled MCM defaults; the internal constructor proves each getter reads its
// own setting through the cached object.

namespace TAOM.Tests.Features.RaceAbilities;

[TestClass]
public class RaceAbilitySettingsProviderTests
{
    [TestMethod]
    public void Getters_NoMcm_MatchTheCompiledDefaults()
    {
        var sut = new RaceAbilitySettingsProvider();
        var defaults = new TaomSettings();

        Assert.AreEqual(defaults.RaceAbilityWarCries, sut.WarCries, nameof(sut.WarCries));
        Assert.AreEqual(defaults.RaceAbilityGlowEffects, sut.Glow, nameof(sut.Glow));
        Assert.IsTrue(sut.WarCries);
        Assert.IsFalse(sut.Glow);
    }

    [TestMethod]
    public void Getters_ReadEachSettingThroughTheCachedObject()
    {
        var mcm = new TaomSettings();
        var sut = new RaceAbilitySettingsProvider(mcm);

        mcm.RaceAbilityWarCries = false;
        mcm.RaceAbilityGlowEffects = true;

        Assert.IsFalse(sut.WarCries, nameof(sut.WarCries));
        Assert.IsTrue(sut.Glow, nameof(sut.Glow));
    }
}
