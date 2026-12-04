using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet;

namespace TAOM.Tests.Features.BoardIsSet.Mode;

/// <summary>Parsing board.json maps, kingdoms, reach limits and malformed rows.</summary>
[TestClass]
public class BoardCatalogTests
{
    [TestMethod]
    public void Parse_ValidJson_ReadsMapsKingdomsAndDefaultNamesWithNoWarnings()
    {
        const string json = @"{
            ""maps"": [
                { ""scene"": ""pelennor"", ""name"": ""{=PEL}Pelennor"", ""reach"": 180 },
                { ""scene"": ""osgiliath"" }
            ],
            ""kingdoms"": [
                { ""culture"": ""gondor"", ""name"": ""{=GON}Gondor"" },
                { ""culture"": ""mordor"" }
            ]
        }";
        var warnings = new List<string>();

        var (maps, kingdoms) = BoardCatalog.Parse(json, warnings.Add);

        Assert.AreEqual(0, warnings.Count);
        Assert.AreEqual(2, maps.Count);
        Assert.AreEqual(new BoardMap("pelennor", "{=PEL}Pelennor", 180f), maps[0]);
        Assert.AreEqual(new BoardMap("osgiliath", "osgiliath", BoardCatalog.DefaultReach), maps[1]);
        Assert.AreEqual(2, kingdoms.Count);
        Assert.AreEqual(new BoardChoice("gondor", "{=GON}Gondor"), kingdoms[0]);
        Assert.AreEqual(new BoardChoice("mordor", "mordor"), kingdoms[1]);
    }

    [TestMethod]
    public void Parse_DuplicateNamelessOrNonObjectRows_SkipsEachWithOneWarning()
    {
        const string json = @"{
            ""maps"": [
                { ""scene"": ""ford"", ""name"": ""Ford"" },
                { ""scene"": ""ford"", ""name"": ""Duplicate"" },
                { ""name"": ""No Scene"" },
                { ""scene"": ""   "" },
                42
            ],
            ""kingdoms"": [
                { ""culture"": ""rohan"", ""name"": ""Rohan"" },
                { ""culture"": ""rohan"", ""name"": ""Duplicate"" },
                { ""name"": ""No Culture"" }
            ]
        }";
        var warnings = new List<string>();

        var (maps, kingdoms) = BoardCatalog.Parse(json, warnings.Add);

        Assert.AreEqual(1, maps.Count);
        Assert.AreEqual("Ford", maps[0].Name);
        Assert.AreEqual(1, kingdoms.Count);
        Assert.AreEqual("Rohan", kingdoms[0].Label);
        Assert.AreEqual(6, warnings.Count);
    }

    [TestMethod]
    public void Parse_AFieldThatIsTurned_SaysSo_AndAValueThatIsNoTrueOrFalseIsWarnedOf()
    {
        const string json = @"{ ""maps"": [ { ""scene"": ""isen"", ""turned"": true }, { ""scene"": ""meadow"", ""turned"": false }, { ""scene"": ""hills"" }, { ""scene"": ""odd"", ""turned"": ""yes"" } ], ""kingdoms"": [] }";
        var warnings = new List<string>();

        var (maps, _) = BoardCatalog.Parse(json, warnings.Add);

        CollectionAssert.AreEqual(new[] { true, false, false, false }, maps.Select(m => m.Turned).ToArray());
        Assert.AreEqual(1, warnings.Count, string.Join(" | ", warnings));
        StringAssert.Contains(warnings[0], "odd");
    }

    [TestMethod]
    public void Parse_ReachOutOfRangeOrWrongType_FallsBackToDefaultReachWithWarning()
    {
        const string json = @"{
            ""maps"": [
                { ""scene"": ""zero"", ""reach"": 0 },
                { ""scene"": ""max"", ""reach"": 400 },
                { ""scene"": ""neg"", ""reach"": -1 },
                { ""scene"": ""huge"", ""reach"": 401 },
                { ""scene"": ""text"", ""reach"": ""far"" },
                { ""scene"": ""nil"", ""reach"": null }
            ],
            ""kingdoms"": []
        }";
        var warnings = new List<string>();

        var (maps, _) = BoardCatalog.Parse(json, warnings.Add);

        Assert.AreEqual(6, maps.Count);
        Assert.AreEqual(0f, maps[0].Reach, 1e-4f);
        Assert.AreEqual(400f, maps[1].Reach, 1e-4f);
        Assert.AreEqual(BoardCatalog.DefaultReach, maps[2].Reach, 1e-4f);
        Assert.AreEqual(BoardCatalog.DefaultReach, maps[3].Reach, 1e-4f);
        Assert.AreEqual(BoardCatalog.DefaultReach, maps[4].Reach, 1e-4f);
        Assert.AreEqual(BoardCatalog.DefaultReach, maps[5].Reach, 1e-4f);
        Assert.AreEqual(4, warnings.Count);
    }

    [TestMethod]
    public void Parse_MissingListsOrNonObjectRoot_ReturnsEmptyListsAndWarns()
    {
        var emptyWarnings = new List<string>();
        var (mapsFromEmpty, kingdomsFromEmpty) = BoardCatalog.Parse("{}", emptyWarnings.Add);

        Assert.AreEqual(0, mapsFromEmpty.Count);
        Assert.AreEqual(0, kingdomsFromEmpty.Count);
        Assert.AreEqual(2, emptyWarnings.Count);

        var arrayWarnings = new List<string>();
        var (mapsFromArray, kingdomsFromArray) = BoardCatalog.Parse("[]", arrayWarnings.Add);

        Assert.AreEqual(0, mapsFromArray.Count);
        Assert.AreEqual(0, kingdomsFromArray.Count);
        Assert.AreEqual(2, arrayWarnings.Count);
    }
}
