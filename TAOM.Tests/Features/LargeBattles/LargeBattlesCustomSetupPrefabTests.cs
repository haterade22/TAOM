using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.LargeBattles;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.LargeBattles;

/// <summary>
/// The Custom Battle army size box is TAOM's own prefab. Its typed digits must hold the largest army a side can get
/// (three quarters of the slot slider's top), or a player cannot type the size the slider reaches.
/// </summary>
[TestClass]
public class LargeBattlesCustomSetupPrefabTests
{
    [TestMethod]
    public void ArmySizeBox_TakesEnoughDigitsForTheLargestSide()
    {
        var doc = XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "GUI", "PreFabs", "CustomBattle", "ArmyComposition.xml"));
        var box = doc.Descendants("IntegerInputTextWidget").Single(e => (string?)e.Attribute("IntText") == "@ArmySize");
        int largestSide = LargeBattlesSettingsProvider.MaxSlots * LargeBattleService.MaxSideShareNumerator
            / LargeBattleService.MaxSideShareDenominator;

        Assert.IsTrue(int.Parse((string)box.Attribute("MaxLength")!, CultureInfo.InvariantCulture)
            >= largestSide.ToString(CultureInfo.InvariantCulture).Length);
    }
}
