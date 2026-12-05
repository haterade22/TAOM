using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.BattleHud;
using TAOM.Features.BattleHud.UI;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.BattleHud;

// Issue #1746: personal kill-feed lines for started role effects and the handler field bind.
[TestClass]
[TestCategory("RequiresGame")]
public class EffectFeedTextTests
{
    [ClassInitialize]
    public static void Init(TestContext _)
    {
        if (!GameAssemblies.EnsureLoaded())
            Assert.Inconclusive("Game install unavailable: " + string.Join("; ", GameAssemblies.Diagnostics));
    }

    [DataTestMethod]
    [DataRow(EffectMark.Bleed, "taom_effect_feed_bleed", "Bleed Delivered")]
    [DataRow(EffectMark.Puncture, "taom_effect_feed_puncture", "Puncture Delivered")]
    [DataRow(EffectMark.Poison, "taom_effect_feed_poison", "Poison Delivered")]
    [DataRow(EffectMark.Sunder, "taom_effect_feed_sunder", "Armour Dented")]
    [DataRow(EffectMark.Slow, "taom_effect_feed_slow", "Mount Slowed")]
    [DataRow(EffectMark.Suppress, "taom_effect_feed_suppress", "Suppressed")]
    [DataRow(EffectMark.Demoralize, "taom_effect_feed_demoralize", "Demoralised")]
    [DataRow(EffectMark.Unsteady, "taom_effect_feed_unsteady", "Unsteadied")]
    public void LineOf_LastingEffectMark_ReturnsExpectedKeyAndEnglish(EffectMark mark, string expectedKey, string expectedEnglish)
    {
        var textObject = EffectFeedText.TextObjectOf(mark);

        Assert.IsNotNull(textObject);
        Assert.AreEqual(expectedKey, textObject!.GetID());
        Assert.AreEqual(expectedEnglish, EffectFeedText.LineOf(mark));
    }

    [DataTestMethod]
    [DataRow(EffectMark.Stun)]
    [DataRow(EffectMark.Knockdown)]
    public void LineOf_ImmediateFeedbackMark_ReturnsNull(EffectMark mark)
    {
        Assert.IsNull(EffectFeedText.TextObjectOf(mark));
        Assert.IsNull(EffectFeedText.LineOf(mark));
    }

    [TestMethod]
    public void HeartenedLine_ReturnsExpectedKeyAndEnglish()
    {
        var textObject = EffectFeedText.HeartenedTextObject();

        Assert.IsNotNull(textObject);
        Assert.AreEqual("taom_effect_feed_heartened", textObject.GetID());
        Assert.AreEqual("Heartened", EffectFeedText.HeartenedLine());
    }

    [TestMethod]
    public void EffectFeedAdapter_DataSourceField_Binds()
    {
        Assert.IsNotNull(EffectFeedAdapter.BindDataSource(), "MissionGauntletKillNotificationSingleplayerUIHandler._dataSource moved: personal effect feed is off");
    }
}
