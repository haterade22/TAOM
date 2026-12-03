using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.GarrisonStrength;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.GarrisonStrength;

[TestClass]
public class GarrisonStrengthShippedConfigTests
{
    private static string ShippedPath => RepoPaths.RepoPath("Main", "_Module", "ModuleData", "configs", "garrison_strength.json");

    private static GarrisonStrengthConfig LoadShipped(IModLogger logger)
    {
        var paths = Substitute.For<IPathService>();
        paths.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        return new GarrisonStrengthConfigProvider(paths, logger).GetConfig();
    }

    [TestMethod]
    public void ShippedFile_Exists_LoadsWithoutAWarningOrError_AndSwitchesTheFeatureOn()
    {
        Assert.IsTrue(File.Exists(ShippedPath));
        var logger = Substitute.For<IModLogger>();

        var config = LoadShipped(logger);

        Assert.IsTrue(config.Enabled);
        logger.DidNotReceive().LogWarning(Arg.Any<string>());
        logger.DidNotReceive().LogError(Arg.Any<string>());
    }

    [TestMethod]
    public void ShippedFile_HoldsTheCompiledDefaults_ForEveryKeyButEnabled()
    {
        var shipped = LoadShipped(Substitute.For<IModLogger>());
        var defaults = new GarrisonStrengthConfig();

        foreach (var property in typeof(GarrisonStrengthConfig).GetProperties().Where(p => p.Name != nameof(GarrisonStrengthConfig.Enabled)))
            Assert.AreEqual(property.GetValue(defaults), property.GetValue(shipped), property.Name);
    }

    [TestMethod]
    public void ShippedFile_NamesEveryConfigKey_AndNothingElse()
    {
        var keys = JObject.Parse(File.ReadAllText(ShippedPath)).Properties().Select(p => p.Name).ToList();
        var expected = typeof(GarrisonStrengthConfig).GetProperties().Select(p => char.ToLowerInvariant(p.Name[0]) + p.Name.Substring(1)).ToList();

        CollectionAssert.AreEquivalent(expected, keys);
    }

    [TestMethod]
    public void TheCompiledDefaults_AreEveryRangeInTheProvider_SoAMissingKeyNeverWarns()
    {
        var logger = Substitute.For<IModLogger>();
        var paths = Substitute.For<IPathService>();
        var dir = Path.Combine(Path.GetTempPath(), "TAOM_GarrisonStrength_" + Path.GetRandomFileName());
        Directory.CreateDirectory(Path.Combine(dir, "configs"));
        try
        {
            File.WriteAllText(Path.Combine(dir, "configs", "garrison_strength.json"), "{ \"enabled\": true }");
            paths.ModuleDataPath.Returns(dir);

            new GarrisonStrengthConfigProvider(paths, logger).GetConfig();

            logger.DidNotReceive().LogWarning(Arg.Any<string>());
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
