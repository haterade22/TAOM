using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace TAOM.Tests.Core;

/// <summary>
/// A comment inside a settlement's <c>Components</c> reaches the engine's object loader as a component without a type. The
/// throw is swallowed, so that settlement and every later one are never ready and vanish from the map
/// (docs/modding/settlements.md "Gotchas"). Validators accept the file. The live TAOM_Map file is not in git, so only a
/// live read sees the fault; inconclusive on a machine without the module.
/// </summary>
[TestClass]
[TestCategory("LiveInstall")]
public class SettlementCommentLiveDataTests
{
    /// <summary>The settlements that hold a comment anywhere under their own element.</summary>
    internal static List<string> WithInnerComment(XDocument settlements) =>
        settlements.Root!.Elements("Settlement")
            .Where(s => s.DescendantNodes().OfType<XComment>().Any())
            .Select(s => (string?)s.Attribute("id") ?? "(no id)").ToList();

    [DataTestMethod]
    [DataRow("<S><!-- a --><Settlement id='x'><Components><Town/></Components></Settlement><!-- b --></S>", "")]
    [DataRow("<S><Settlement id='x'><Components><!-- a --><Town/></Components></Settlement><Settlement id='y'/></S>", "x")]
    [DataRow("<S><Settlement id='x'><Components><Town><!-- a --></Town></Components></Settlement></S>", "x")]
    public void WithInnerComment_NamesOnlyTheSettlementThatHoldsOne(string xml, string expected)
    {
        Assert.AreEqual(expected, string.Join(",", WithInnerComment(XDocument.Parse(xml))));
    }

    [TestMethod]
    public void NoLiveSettlement_HoldsAComment()
    {
        string? env = Environment.GetEnvironmentVariable("BANNERLORD_GAME_DIR");
        string game = string.IsNullOrWhiteSpace(env) ? @"E:\Steam\steamapps\common\Mount & Blade II Bannerlord" : env!;
        string path = Path.Combine(game, "Modules", "TAOM_Map", "ModuleData", "settlements.xml");
        if (!File.Exists(path))
            Assert.Inconclusive("TAOM_Map not installed on this machine; the live settlements cannot be checked here.");
        var settlements = XDocument.Load(path);
        Assert.IsTrue(settlements.Root!.Elements("Settlement").Count() > 500, "the settlement scan reads nothing");

        var wrong = WithInnerComment(settlements);

        Assert.AreEqual(0, wrong.Count, "Move the comment between two settlements. Directly under <Components> the game drops this settlement and every later one; the gate allows none inside a settlement: "
            + string.Join(", ", wrong));
    }
}
