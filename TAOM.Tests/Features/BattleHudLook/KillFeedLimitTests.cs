using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BattleHudLook.UI;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade.ViewModelCollection.HUD.KillFeed.General;

namespace TAOM.Tests.Features.BattleHudLook;

/// <summary>The kill feed keeps its newest rows alone, so that it ends in the top third of the screen and never meets the effect bar.</summary>
[TestClass]
public class KillFeedLimitTests
{
    private const int ScreenHeight = 1080;

    private static MBBindingList<string> Rows(int count)
    {
        var rows = new MBBindingList<string>();
        for (var i = 0; i < count; i++)
            rows.Add("death " + i);
        return rows;
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void ElevenRows_TheOldestGoes_TheNewestStay()
    {
        var rows = Rows(KillFeedLimitMixin.MaxRows + 1);
        KillFeedLimitMixin.DropOldest(rows);
        Assert.AreEqual(KillFeedLimitMixin.MaxRows, rows.Count);
        Assert.AreEqual("death 1", rows.First());
        Assert.AreEqual("death 10", rows.Last());
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void AFeedInsideTheLimit_IsLeftAlone()
    {
        foreach (var count in new[] { 0, 1, KillFeedLimitMixin.MaxRows })
        {
            var rows = Rows(count);
            KillFeedLimitMixin.DropOldest(rows);
            Assert.AreEqual(count, rows.Count);
        }
    }

    [TestMethod]
    public void TheMixin_RunsAfterEachDeath()
    {
        var attribute = typeof(KillFeedLimitMixin).GetCustomAttribute<ViewModelMixinAttribute>()!;
        Assert.AreEqual("OnAgentRemoved", attribute.RefreshMethodName);
        Assert.AreEqual(1, typeof(SPGeneralKillNotificationVM).GetMethods().Count(m => m.Name == "OnAgentRemoved"));
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void TheRows_EndInTheTopThirdOfTheScreen()
    {
        string? env = Environment.GetEnvironmentVariable("BANNERLORD_GAME_DIR");
        var game = string.IsNullOrWhiteSpace(env) ? @"E:\Steam\steamapps\common\Mount & Blade II Bannerlord" : env;
        var path = Path.Combine(game, "Modules", "Native", "GUI", "Prefabs", "Mission", "SingleplayerKillfeed.xml");
        if (!File.Exists(path)) Assert.Inconclusive(path + " is not installed on this machine.");
        var doc = new XmlDocument();
        doc.Load(path);
        var feed = (XmlElement)doc.SelectSingleNode("//SingleplayerGeneralKillFeedWidget")!;
        var row = (XmlElement)feed.SelectSingleNode("ItemTemplate/SingleplayerGeneralKillFeedItemWidget")!;
        Assert.AreEqual("", feed.GetAttribute("VerticalPaddingAmount"), "3 is the widget's default");
        var end = int.Parse(feed.GetAttribute("MarginTop")) + KillFeedLimitMixin.MaxRows * (int.Parse(row.GetAttribute("SuggestedHeight")) + 3);
        Assert.IsTrue(end <= ScreenHeight / 3, "the feed ends at " + end);
    }
}
