using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.MapWarmup;

namespace TAOM.Tests.Features.MapWarmup;

[TestClass]
public class WarmupListParserTests
{
    [TestMethod]
    public void Parse_FourTabSeparatedFields_ReturnsTheEntry()
    {
        var entries = WarmupListParser.Parse(new[] { "TaleWorlds.Core\tTaleWorlds.Core.Game\tInitialize\t9.50" });

        Assert.AreEqual(1, entries.Count);
        Assert.AreEqual("TaleWorlds.Core", entries[0].Assembly);
        Assert.AreEqual("TaleWorlds.Core.Game", entries[0].TypeName);
        Assert.AreEqual("Initialize", entries[0].MethodName);
        Assert.AreEqual(9.5, entries[0].Ms, 1e-9);
    }

    [TestMethod]
    public void Parse_KeepsTheFileOrder()
    {
        var entries = WarmupListParser.Parse(new[] { "A\tT\tSmall\t1.00", "A\tT\tBig\t9.00" });

        CollectionAssert.AreEqual(new[] { "Small", "Big" }, entries.Select(e => e.MethodName).ToArray());
    }

    [TestMethod]
    public void Parse_CommentAndBlankLines_AreSkipped()
    {
        var entries = WarmupListParser.Parse(new[] { "# header", "", "   ", "A\tT\tM\t1.00" });

        Assert.AreEqual(1, entries.Count);
    }

    [TestMethod]
    public void Parse_TooFewFields_SkipsTheLine()
    {
        Assert.AreEqual(0, WarmupListParser.Parse(new[] { "A\tT\tM" }).Count);
    }

    [TestMethod]
    public void Parse_MsNotANumber_SkipsTheLine()
    {
        Assert.AreEqual(0, WarmupListParser.Parse(new[] { "A\tT\tM\tfast" }).Count);
    }

    [TestMethod]
    public void Parse_EmptyField_SkipsTheLine()
    {
        Assert.AreEqual(0, WarmupListParser.Parse(new[] { "A\t\tM\t1.00", "\tT\tM\t1.00", "A\tT\t\t1.00" }).Count);
    }

    [TestMethod]
    public void Parse_NegativeOrNonFiniteMs_SkipsTheLine()
    {
        Assert.AreEqual(0, WarmupListParser.Parse(new[] { "A\tT\tM\t-1.00", "A\tT\tM\tNaN", "A\tT\tM\tInfinity" }).Count);
    }

    [TestMethod]
    public void Parse_TrailingCarriageReturn_IsIgnored()
    {
        var entries = WarmupListParser.Parse(new[] { "A\tT\tM\t1.00\r" });

        Assert.AreEqual(1, entries.Count);
        Assert.AreEqual(1.0, entries[0].Ms, 1e-9);
    }

    [TestMethod]
    public void Parse_ConstructorAndNestedType_KeepTheirNames()
    {
        var entries = WarmupListParser.Parse(new[] { "TAOM\tTAOM.Outer+Inner\t.ctor\t0.20" });

        Assert.AreEqual("TAOM.Outer+Inner", entries[0].TypeName);
        Assert.AreEqual(".ctor", entries[0].MethodName);
    }

    [TestMethod]
    public void Parse_CultureWithADecimalComma_StillReadsADecimalPoint()
    {
        var saved = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");

            var entries = WarmupListParser.Parse(new[] { "A\tT\tM\t9.50" });

            Assert.AreEqual(9.5, entries[0].Ms, 1e-9);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = saved;
        }
    }

    [TestMethod]
    public void Parse_NoLines_ReturnsAnEmptyList()
    {
        Assert.AreEqual(0, WarmupListParser.Parse(new string[0]).Count);
    }

    [TestMethod]
    public void ToString_NamesTypeAndMethod()
    {
        var entry = WarmupListParser.Parse(new[] { "A\tNs.Type\tRun\t1.00" })[0];

        Assert.AreEqual("Ns.Type.Run", entry.ToString());
    }
}
