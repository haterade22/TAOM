using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.SiegeClock;

namespace TAOM.Tests.Features.SiegeClock;

[TestClass]
public class SiegeClockShippedConfigTests
{
    [TestMethod]
    public void ShippedFile_LoadsWithoutAWarning_AndHoldsTheDecidedValues()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TAOM.sln")))
            dir = dir.Parent;
        var moduleData = Path.Combine(dir!.FullName, "Main", "_Module", "ModuleData");
        Assert.IsTrue(File.Exists(Path.Combine(moduleData, "configs", "siege_clock.json")));
        var paths = Substitute.For<IPathService>();
        paths.ModuleDataPath.Returns(moduleData);
        var logger = Substitute.For<IModLogger>();

        var c = new SiegeClockConfigProvider(paths, logger).GetConfig();

        Assert.IsTrue(c.StarveClock);
        Assert.AreEqual(0.25f, c.TownSiegeRation, 0.0001f);
        Assert.AreEqual(900, c.TownFoodStockBonus);
        Assert.AreEqual(0.7f, c.BesiegerSiegeForage, 0.0001f);
        Assert.AreEqual(3f, c.StormCaution, 0.0001f);
        Assert.AreEqual(21, c.StormCautionDaysCastle);
        Assert.AreEqual(42, c.StormCautionDaysTown);
        Assert.AreEqual(10, c.StormEarliestDayCastle);
        Assert.AreEqual(0.06f, c.AiWallHitFactor, 0.0001f);
        logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }
}
