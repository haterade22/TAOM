using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Features;
using TAOM.Features.CampaignStartOptions;
using TAOM.Features.WarOfTheRingMomentum;
using TAOM.Features.WarOfTheRingMomentum.Models;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.WarOfTheRingMomentum;

/// <summary>MCM is stood in by <see cref="CountingMcm"/>, which holds no settings until a test registers them.</summary>
[TestClass]
public class MomentumSettingsProviderTests
{
    private static MomentumSettingsProvider Provider(int jsonDays)
    {
        var config = Substitute.For<IMomentumConfigProvider>();
        config.GetConfig().Returns(new MomentumConfig { MinimumWarDaysForVictory = jsonDays });
        return new MomentumSettingsProvider(config, Substitute.For<ICampaignStartOptions>());
    }

    [TestMethod]
    public void MinimumWarDaysForVictory_NoMcm_FollowsTheJson()
    {
        using var mcm = new CountingMcm();

        Assert.AreEqual(42, Provider(42).MinimumWarDaysForVictory);
    }

    [TestMethod]
    [DataRow(-5, 0)]
    [DataRow(0, 0)]
    [DataRow(168, 168)]
    [DataRow(MomentumConfigProvider.MaxMinimumWarDays + 1, MomentumConfigProvider.MaxMinimumWarDays)]
    public void MinimumWarDaysForVictory_Mcm_WinsOverTheJsonAndIsClamped(int saved, int expected)
    {
        using var mcm = new CountingMcm();
        mcm.Register(new TaomSettings { MomentumMinWarDaysForVictory = saved });

        Assert.AreEqual(expected, Provider(42).MinimumWarDaysForVictory);
    }
}
