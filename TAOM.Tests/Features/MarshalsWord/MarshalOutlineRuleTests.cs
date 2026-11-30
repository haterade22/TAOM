using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.MarshalsWord.Domain;

namespace TAOM.Tests.Features.MarshalsWord;

[TestClass]
public class MarshalOutlineRuleTests
{
    [DataTestMethod]
    [DataRow(false, true, true, false, false, DisplayName = "setting off: never, as before")]
    [DataRow(true, false, false, false, false, DisplayName = "setting on, no panel and no key")]
    [DataRow(true, true, false, false, true, DisplayName = "setting on with the panel")]
    [DataRow(true, false, true, false, true, DisplayName = "setting on with the indicators key")]
    [DataRow(false, false, false, true, true, DisplayName = "the Seat's command mouse live shows them with the setting off")]
    public void Show_FollowsTheSettingAndTheCommandMouse(bool setting, bool panel, bool indicators, bool commandMouse, bool expected) =>
        Assert.AreEqual(expected, MarshalOutlineRule.Show(setting, panel, indicators, commandMouse));
}
