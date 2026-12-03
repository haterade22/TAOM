using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Core.Domain;

namespace TAOM.Tests.Core.Domain;

/// <summary>FNV-1a over a string id, shared by Encounter Lines, Garrison Swap and Realms' claim schedule.</summary>
[TestClass]
public class StableHashTests
{
    [TestMethod]
    public void Of_SameIdTwice_GivesTheSameNumber()
        => Assert.AreEqual(StableHash.Of("lord_1_1"), StableHash.Of("lord_1_1"));

    [TestMethod]
    public void Of_EmptyAndNull_AreTheFnvOffsetBasis()
    {
        Assert.AreEqual(2166136261u, StableHash.Of(""), "FNV-1a offset basis for the empty string");
        Assert.AreEqual(StableHash.Of(""), StableHash.Of(null));
    }

    [TestMethod]
    public void Of_KnownFnv1aInputs_GiveTheirPublishedHashes()
    {
        Assert.AreEqual(0xE40C292Cu, StableHash.Of("a"));
        Assert.AreEqual(0xBF9CF968u, StableHash.Of("foobar"));
    }

    [TestMethod]
    public void Of_DifferentIds_GiveDifferentNumbers()
        => Assert.AreNotEqual(StableHash.Of("clan_empire_1"), StableHash.Of("clan_empire_2"));
}
