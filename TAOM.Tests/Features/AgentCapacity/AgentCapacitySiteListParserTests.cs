using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using TAOM.Features.AgentCapacity;
using static TAOM.Tests.Infrastructure.RepoPaths;

namespace TAOM.Tests.Features.AgentCapacity;

/// <summary>
/// The site list ships as ModuleData/agent_capacity/native_agent_sites.json and the parser refuses a whole document
/// that breaks any rule: the patch writes engine code, so a half-right list is worse than none.
/// </summary>
[TestClass]
public class AgentCapacitySiteListParserTests
{
    internal const string V157Sha = "27df81f6a94555bed79d9bd9a61bf523b64066e5fdb0dd9ac69d9eded20bbc26";

    internal static string ShippedJson() =>
        File.ReadAllText(RepoPath("Main", "_Module", "ModuleData", "agent_capacity", "native_agent_sites.json"));

    /// <summary>A small valid document: the v1.5.7 layout and two sites (a count and a displacement).</summary>
    internal static JObject ValidDoc() => JObject.Parse(@"{
      ""format"": 1,
      ""builds"": [{
        ""sha256"": """ + V157Sha + @""", ""size"": 14219104, ""peTimestamp"": 1794309964, ""sizeOfImage"": 15544320,
        ""vanillaCapacity"": 2040, ""missionSize"": 18369344, ""poolA"": 11600, ""poolB"": 6478416, ""tail"": 17004856,
        ""pool"": {""stride"":3168,""table"":6462720,""counter"":6466800,""size"":6466816},
        ""rec"": {""base"":12945232,""stride"":560,""table"":14087632,""counter"":14091712},
        ""cont"": {""stride"":712,""table"":1452480,""counter"":1456560,""size"":1456568,""c1"":14091720,""c2"":15548288},
        ""functionRanges"": [[4096,4106]],
        ""sites"": [
          {""rva"":4096,""off"":1,""w"":4,""b"":""b8f8070000c3"",""old"":2040,""op"":""count"",""delta"":0},
          {""rva"":4104,""off"":2,""w"":4,""b"":""8b81384a1801"",""old"":18369080,""op"":""remap"",""frame"":""mission"",""scale"":1,""sg"":1}
        ]
      }]
    }");

    private static JObject Build(JObject doc) => (JObject)doc["builds"]![0]!;

    private static JObject Site(JObject doc, int i) => (JObject)Build(doc)["sites"]![i]!;

    private static string Refuse(JObject doc)
    {
        Assert.IsFalse(AgentCapacitySiteListParser.TryParse(doc.ToString(), out var list, out var error), "parsed");
        Assert.AreEqual(0, list.Builds.Count);
        Assert.IsFalse(string.IsNullOrEmpty(error));
        return error;
    }

    [TestMethod]
    public void TryParse_ShippedResource_HoldsTheV157BuildWith1673Sites()
    {
        Assert.IsTrue(AgentCapacitySiteListParser.TryParse(ShippedJson(), out var list, out var error), error);
        var build = list.Find(V157Sha);
        Assert.IsNotNull(build, "the engine build this feature was derived on must be in the shipped list");
        Assert.AreEqual(1673, build!.Sites.Count);
        Assert.AreEqual(14219104L, build.Size);
        Assert.AreEqual(0x6AF2FF4Cu, build.PeTimestamp);
        Assert.AreEqual(2040, build.Layout.VanillaCapacity);
        Assert.IsTrue(build.FunctionRanges.Count > 280, "every .pdata fragment of the 280 patched functions");
    }

    [TestMethod]
    public void TryParse_ShippedResource_EverySiteFieldLiesInsideItsInstruction()
    {
        AgentCapacitySiteListParser.TryParse(ShippedJson(), out var list, out _);
        foreach (var s in list.Find(V157Sha)!.Sites)
            Assert.IsTrue(s.FieldOffset + s.Width <= s.Bytes.Length, $"{s.Rva:X}");
    }

    [TestMethod]
    public void TryParse_ValidSmallDocument_Parses()
    {
        Assert.IsTrue(AgentCapacitySiteListParser.TryParse(ValidDoc().ToString(), out var list, out var error), error);
        var sites = list.Find(V157Sha)!.Sites;
        Assert.AreEqual(2, sites.Count);
        Assert.AreEqual(AgentCapacityOp.Count, sites[0].Op);
        Assert.AreEqual(AgentCapacityOp.Remap, sites[1].Op);
        Assert.IsTrue(sites[1].Signed);
        Assert.IsFalse(sites[0].Signed);
    }

    [TestMethod]
    public void Find_UppercaseHash_StillMatches()
    {
        AgentCapacitySiteListParser.TryParse(ValidDoc().ToString(), out var list, out _);
        Assert.IsNotNull(list.Find(V157Sha.ToUpperInvariant()));
    }

    [DataTestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("{not json")]
    [DataRow("[]")]
    public void TryParse_EmptyOrMalformedText_IsRefused(string? json)
    {
        Assert.IsFalse(AgentCapacitySiteListParser.TryParse(json, out var list, out var error));
        Assert.AreEqual(0, list.Builds.Count);
        Assert.IsFalse(string.IsNullOrEmpty(error));
    }

    [TestMethod]
    public void TryParse_UnsupportedFormat_IsRefused()
    {
        var doc = ValidDoc();
        doc["format"] = 2;
        StringAssert.Contains(Refuse(doc), "format");
    }

    [TestMethod]
    public void TryParse_SameBuildTwice_IsRefused()
    {
        var doc = ValidDoc();
        ((JArray)doc["builds"]!).Add(Build(doc).DeepClone());
        StringAssert.Contains(Refuse(doc), "twice");
    }

    [DataTestMethod]
    [DataRow("27df81f6")]
    [DataRow("27DF81F6A94555BED79D9BD9A61BF523B64066E5FDB0DD9AC69D9EDED20BBC26")]
    public void TryParse_HashNotLowercaseSha256_IsRefused(string sha)
    {
        var doc = ValidDoc();
        Build(doc)["sha256"] = sha;
        StringAssert.Contains(Refuse(doc), "sha256");
    }

    [TestMethod]
    public void TryParse_OldValueNotInTheBytes_IsRefused()
    {
        var doc = ValidDoc();
        Site(doc, 0)["old"] = 2041;
        StringAssert.Contains(Refuse(doc), "bytes hold");
    }

    [TestMethod]
    public void TryParse_FieldPastTheInstructionEnd_IsRefused()
    {
        var doc = ValidDoc();
        Site(doc, 0)["off"] = 4;
        StringAssert.Contains(Refuse(doc), "outside");
    }

    [DataTestMethod]
    [DataRow(3)]
    [DataRow(8)]
    [DataRow(0)]
    public void TryParse_FieldWidthNotOneTwoOrFour_IsRefused(int width)
    {
        var doc = ValidDoc();
        Site(doc, 0)["w"] = width;
        Refuse(doc);
    }

    [DataTestMethod]
    [DataRow("")]
    [DataRow("b8f8070000c")]
    [DataRow("B8F8070000C3")]
    [DataRow("zz")]
    public void TryParse_BytesNotLowercaseHex_IsRefused(string hex)
    {
        var doc = ValidDoc();
        Site(doc, 0)["b"] = hex;
        Refuse(doc);
    }

    [TestMethod]
    public void TryParse_UnknownOp_IsRefused()
    {
        var doc = ValidDoc();
        Site(doc, 0)["op"] = "shift";
        StringAssert.Contains(Refuse(doc), "unknown op");
    }

    [TestMethod]
    public void TryParse_UnknownFrame_IsRefused()
    {
        var doc = ValidDoc();
        Site(doc, 1)["frame"] = "heap";
        StringAssert.Contains(Refuse(doc), "unknown frame");
    }

    [DataTestMethod]
    [DataRow(0)]
    [DataRow(3)]
    [DataRow(16)]
    public void TryParse_RemapScaleOutsideOneTwoFourEight_IsRefused(int scale)
    {
        var doc = ValidDoc();
        Site(doc, 1)["scale"] = scale;
        StringAssert.Contains(Refuse(doc), "scale");
    }

    [TestMethod]
    public void TryParse_CountDeltaBeyondOne_IsRefused()
    {
        var doc = ValidDoc();
        Site(doc, 0)["delta"] = 2;
        StringAssert.Contains(Refuse(doc), "delta");
    }

    [TestMethod]
    public void TryParse_CountWithScale8_ParsesTheScale()
    {
        var doc = ValidDoc();
        Site(doc, 0)["scale"] = 8;
        Assert.IsTrue(AgentCapacitySiteListParser.TryParse(doc.ToString(), out var list, out var error), error);
        Assert.AreEqual(8, list.Find(V157Sha)!.Sites[0].Scale);
    }

    [TestMethod]
    public void TryParse_CountWithoutScale_DefaultsToOne()
    {
        AgentCapacitySiteListParser.TryParse(ValidDoc().ToString(), out var list, out _);
        Assert.AreEqual(1, list.Find(V157Sha)!.Sites[0].Scale);
    }

    [DataTestMethod]
    [DataRow(3)]
    [DataRow(0)]
    [DataRow(16)]
    public void TryParse_CountScaleNotOneTwoFourOrEight_IsRefused(int scale)
    {
        var doc = ValidDoc();
        Site(doc, 0)["scale"] = scale;
        StringAssert.Contains(Refuse(doc), "scale");
    }

    [DataTestMethod]
    [DataRow(7)]
    [DataRow(1)]
    [DataRow(0)]
    public void TryParse_DivisorNotADivisorOf120_IsRefused(int k)
    {
        var doc = ValidDoc();
        var s = Site(doc, 0);
        s["op"] = "div";
        s["k"] = k;
        StringAssert.Contains(Refuse(doc), "k ");
    }

    [TestMethod]
    public void TryParse_CompressionSiteWithoutBits_IsRefused()
    {
        var doc = ValidDoc();
        Site(doc, 0)["op"] = "compBits";
        Refuse(doc);
    }

    [TestMethod]
    public void TryParse_SameSiteTwice_IsRefused()
    {
        var doc = ValidDoc();
        ((JArray)Build(doc)["sites"]!).Add(Site(doc, 0).DeepClone());
        StringAssert.Contains(Refuse(doc), "twice");
    }

    [TestMethod]
    public void TryParse_NoSites_IsRefused()
    {
        var doc = ValidDoc();
        Build(doc)["sites"] = new JArray();
        StringAssert.Contains(Refuse(doc), "no sites");
    }

    [TestMethod]
    public void TryParse_EmptyFunctionRange_IsRefused()
    {
        var doc = ValidDoc();
        Build(doc)["functionRanges"] = JArray.Parse("[[10,10]]");
        StringAssert.Contains(Refuse(doc), "function range");
    }

    [DataTestMethod]
    [DataRow("pool", "table")]
    [DataRow("rec", "counter")]
    [DataRow("cont", "table")]
    public void TryParse_TableNotCapacityTimesStride_IsRefused(string group, string field)
    {
        var doc = ValidDoc();
        var g = (JObject)Build(doc)[group]!;
        g[field] = (long)g[field]! + 16;
        StringAssert.Contains(Refuse(doc), "follow capacity");
    }

    [TestMethod]
    public void TryParse_VanillaCapacityNotAMultipleOf120_IsRefused()
    {
        var doc = ValidDoc();
        Build(doc)["vanillaCapacity"] = 2041;
        StringAssert.Contains(Refuse(doc), "120");
    }

    [TestMethod]
    public void TryParse_MissingBuildsArray_IsRefused()
    {
        var doc = ValidDoc();
        doc.Remove("builds");
        StringAssert.Contains(Refuse(doc), "builds");
    }

    [TestMethod]
    public void TryParse_FieldHoldingAString_IsRefused()
    {
        var doc = ValidDoc();
        Build(doc)["size"] = "big";
        Refuse(doc);
    }
}
