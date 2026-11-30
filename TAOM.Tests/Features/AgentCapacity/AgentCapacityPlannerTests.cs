using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using TAOM.Features.AgentCapacity;
using static TAOM.Tests.Features.AgentCapacity.AgentCapacitySiteListParserTests;
using static TAOM.Tests.Infrastructure.RepoPaths;

namespace TAOM.Tests.Features.AgentCapacity;

/// <summary>
/// The pure plan: one write batch per capacity, the preflight against read bytes, and every refusal. The golden files
/// are the output of tools/native_agent_capacity/mission_sites.py on TaleWorlds.Native.dll 27df81f6a94555be (v1.5.7)
/// at each capacity; the plan evaluates the shipped resource's ops and must give the generator's bytes at every site.
/// </summary>
[TestClass]
public class AgentCapacityPlannerTests
{
    private static AgentCapacitySiteList Shipped()
    {
        Assert.IsTrue(AgentCapacitySiteListParser.TryParse(ShippedJson(), out var list, out var error), error);
        return list;
    }

    private static AgentCapacitySiteList Small(Action<JObject>? edit = null)
    {
        var doc = ValidDoc();
        edit?.Invoke(doc);
        Assert.IsTrue(AgentCapacitySiteListParser.TryParse(doc.ToString(), out var list, out var error), error);
        return list;
    }

    private static AgentCapacityPlan PlanOf(AgentCapacitySiteList list, int capacity)
    {
        var result = AgentCapacityPlanner.Plan(list, new AgentCapacityImage(V157Sha), capacity);
        Assert.IsTrue(result.Ok, result.Detail);
        return result.Plan!;
    }

    private static List<(int Rva, int Off, string NewBytes)> Golden(int capacity) =>
        File.ReadAllLines(RepoPath("TAOM.Tests", "Features", "AgentCapacity", "Golden", $"generator-sites-{capacity}.txt"))
            .Where(l => l.Length > 0 && l[0] != '#')
            .Select(l => l.Split(' '))
            .Select(p => (int.Parse(p[0], CultureInfo.InvariantCulture), int.Parse(p[1], CultureInfo.InvariantCulture), p[2]))
            .ToList();

    private static string Hex(byte[] b) => string.Concat(b.Select(x => x.ToString("x2", CultureInfo.InvariantCulture)));

    [DataTestMethod]
    [DataRow(2040)]
    [DataRow(4080)]
    [DataRow(6120)]
    [DataRow(8160)]
    [DataRow(12240)]
    [DataRow(16320)]
    [DataRow(20400)]
    public void Plan_ShippedList_MatchesTheGeneratorAtEverySite(int capacity)
    {
        var plan = PlanOf(Shipped(), capacity);
        var golden = Golden(capacity);

        Assert.AreEqual(1673, golden.Count);
        var actual = plan.Writes.OrderBy(w => w.SiteRva).ThenBy(w => w.FieldOffset)
            .Select(w => (w.SiteRva, w.FieldOffset, Hex(w.NewFieldBytes))).ToList();
        CollectionAssert.AreEqual(golden, actual);
    }

    [TestMethod]
    public void Plan_VanillaCapacity_IsIdentityAndChangesNoByte()
    {
        var plan = PlanOf(Shipped(), 2040);

        Assert.IsTrue(plan.Writes.All(w => w.NewFieldBytes.SequenceEqual(w.OldFieldBytes)));
    }

    [DataTestMethod]
    [DataRow(12240, 14)]
    [DataRow(16320, 14)]
    [DataRow(20400, 15)]
    public void Plan_RaisedChoice_GrowsTheMission8330BytesPerSlotAndWidensTheIdRow(int capacity, int bits)
    {
        var plan = PlanOf(Shipped(), capacity);
        var allocSize = 18369344L + 8330L * (capacity - 2040);

        Assert.AreEqual(1673, plan.Writes.Count);
        Assert.IsTrue(allocSize < int.MaxValue, $"Mission size {allocSize} fits a signed 32-bit displacement");
        Assert.IsTrue(plan.Writes.Any(w => BitConverter.ToInt32(w.NewFieldBytes, 0) == (int)allocSize),
            $"no write gives the Mission size {allocSize}");
        Assert.IsTrue(plan.Writes.Any(w => w.NewFieldBytes.Length == 4 && BitConverter.ToInt32(w.NewFieldBytes, 0) == bits
            && BitConverter.ToInt32(w.OldFieldBytes, 0) == 11), $"no compression row widened to {bits} bits");
    }

    [TestMethod]
    public void Plan_HighestCapacity_StillFitsEveryField()
    {
        var plan = PlanOf(Shipped(), AgentCapacityPlanner.MaxCapacity);

        Assert.AreEqual(1673, plan.Writes.Count);
    }

    [TestMethod]
    public void Plan_EveryWrite_AddressIsSiteRvaPlusFieldOffsetAndExpectsTheOldFieldBytes()
    {
        var plan = PlanOf(Small(), 4080);
        var count = plan.Writes.Single(w => w.SiteRva == 4096);

        Assert.AreEqual(4097, count.Address);
        Assert.AreEqual("f8070000", Hex(count.OldFieldBytes));
        Assert.AreEqual("f00f0000", Hex(count.NewFieldBytes));
        var region = plan.Regions.Single(x => x.Rva == 4096);
        Assert.AreEqual("b8f00f0000c3", Hex(region.After));
        Assert.AreEqual("b8f8070000c3", Hex(region.Before));
    }

    [TestMethod]
    public void Plan_ReturnsTheFunctionRangesForTheBarrier()
    {
        var plan = PlanOf(Small(), 4080);

        CollectionAssert.AreEqual(new[] { new KeyValuePair<int, int>(4096, 4106) }, plan.FunctionRanges.ToArray());
    }

    [DataTestMethod]
    [DataRow(4080)]
    [DataRow(12240)]
    [DataRow(16320)]
    [DataRow(20400)]
    public void Plan_UnknownHash_RefusesWithUnknownBuild(int capacity)
    {
        var r = AgentCapacityPlanner.Plan(Shipped(), new AgentCapacityImage(new string('0', 64)), capacity);

        Assert.IsFalse(r.Ok);
        Assert.AreEqual(AgentCapacityRefusal.UnknownBuild, r.Refusal);
        StringAssert.Contains(r.Detail, "0000000000000000 has no site list");
    }

    [TestMethod]
    public void Plan_EmptyList_RefusesWithUnknownBuild()
    {
        var r = AgentCapacityPlanner.Plan(AgentCapacitySiteList.Empty, new AgentCapacityImage(V157Sha), 4080);

        Assert.AreEqual(AgentCapacityRefusal.UnknownBuild, r.Refusal);
    }

    [DataTestMethod]
    [DataRow(14219105L, 0x6AF2FF4Cu, 15544320u)]
    [DataRow(14219104L, 0x6AF2FF4Du, 15544320u)]
    [DataRow(14219104L, 0x6AF2FF4Cu, 15544321u)]
    public void Plan_MatchingHashButOtherHeader_RefusesWithImageMismatch(long size, uint timestamp, uint sizeOfImage)
    {
        var r = AgentCapacityPlanner.Plan(Shipped(), new AgentCapacityImage(V157Sha, size, timestamp, sizeOfImage), 4080);

        Assert.AreEqual(AgentCapacityRefusal.ImageMismatch, r.Refusal);
    }

    [TestMethod]
    public void Plan_MatchingHashAndHeader_Succeeds()
    {
        var image = new AgentCapacityImage(V157Sha, 14219104L, 0x6AF2FF4Cu, 15544320u);

        Assert.IsTrue(AgentCapacityPlanner.Plan(Shipped(), image, 4080).Ok);
    }

    [DataTestMethod]
    [DataRow(4081)]
    [DataRow(2100)]
    [DataRow(4000)]
    [DataRow(2041)]
    [DataRow(12248)]
    [DataRow(16328)]
    [DataRow(20408)]
    [DataRow(20460)]
    public void Plan_CapacityNotAMultipleOf120_Refuses(int capacity)
    {
        var r = AgentCapacityPlanner.Plan(Shipped(), new AgentCapacityImage(V157Sha), capacity);

        Assert.AreEqual(AgentCapacityRefusal.CapacityNotMultipleOf120, r.Refusal);
    }

    [DataTestMethod]
    [DataRow(1920)]
    [DataRow(0)]
    [DataRow(-120)]
    [DataRow(32880)]
    public void Plan_CapacityBelowVanillaOrAboveTheLinkTableLimit_Refuses(int capacity)
    {
        var r = AgentCapacityPlanner.Plan(Shipped(), new AgentCapacityImage(V157Sha), capacity);

        Assert.AreEqual(AgentCapacityRefusal.CapacityOutOfRange, r.Refusal);
    }

    [TestMethod]
    public void Plan_NewValueTooWideForItsField_RefusesWithValueDoesNotFit()
    {
        var list = Small(d =>
        {
            var s = (JObject)d["builds"]![0]!["sites"]![0]!;
            s["w"] = 1;
            s["b"] = "b0f8c3";
            s["old"] = 0xF8;
            s["delta"] = -1;
        });

        var r = AgentCapacityPlanner.Plan(list, new AgentCapacityImage(V157Sha), 4080);

        Assert.AreEqual(AgentCapacityRefusal.ValueDoesNotFit, r.Refusal);
        StringAssert.Contains(r.Detail, "1000");
    }

    [TestMethod]
    public void Plan_OffsetInNoSegment_RefusesWithResourceInconsistent()
    {
        var list = Small(d =>
        {
            var s = (JObject)d["builds"]![0]!["sites"]![1]!;
            s["old"] = 0x100;
            s["b"] = "8b8100010000";
        });

        var r = AgentCapacityPlanner.Plan(list, new AgentCapacityImage(V157Sha), 4080);

        Assert.AreEqual(AgentCapacityRefusal.ResourceInconsistent, r.Refusal);
        StringAssert.Contains(r.Detail, "1008");
    }

    [TestMethod]
    public void Plan_PoolASlotOffset_DoesNotMove()
    {
        var list = Small(d =>
        {
            var s = (JObject)d["builds"]![0]!["sites"]![1]!;
            s["old"] = 0x2D50;
            s["b"] = "8b81502d0000";
        });

        var plan = PlanOf(list, 8160);

        Assert.AreEqual("502d0000", Hex(plan.Writes.Single(w => w.SiteRva == 4104).NewFieldBytes));
    }

    [DataTestMethod]
    [DataRow("b8f8070000c3", 2, 4, 3271557127L, "overlap")]
    [DataRow("b8f8070000c4", 5, 1, 196L, "bytes")]
    public void Plan_TwoFieldsAtOneRva_OverlappingOrWithOtherRowBytes_RefusesWithResourceInconsistent(
        string bytes, int off, int width, long old, string word)
    {
        var list = Small(d =>
        {
            var sites = (JArray)d["builds"]![0]!["sites"]!;
            sites.Add(new JObject
            {
                ["rva"] = 4096, ["off"] = off, ["w"] = width, ["b"] = bytes, ["old"] = old, ["op"] = "div", ["k"] = 24,
            });
        });

        var r = AgentCapacityPlanner.Plan(list, new AgentCapacityImage(V157Sha), 4080);

        Assert.AreEqual(AgentCapacityRefusal.ResourceInconsistent, r.Refusal);
        StringAssert.Contains(r.Detail, word);
    }

    [TestMethod]
    public void Plan_CountWithScale8_WritesEightTimesTheCapacity()
    {
        var list = Small(d => ((JObject)d["builds"]![0]!["sites"]![0]!)["scale"] = 8);

        var plan = PlanOf(list, 4080);

        Assert.AreEqual(8 * 4080, BitConverter.ToInt32(plan.Writes.Single(w => w.SiteRva == 4096).NewFieldBytes, 0));
    }

    [DataTestMethod]
    [DataRow(2040, 11, 2046)]
    [DataRow(4080, 12, 4094)]
    [DataRow(8160, 13, 8190)]
    [DataRow(12240, 14, 16382)]
    [DataRow(16320, 14, 16382)]
    [DataRow(20400, 15, 32766)]
    public void Plan_CompressionRow_TakesTheBitLengthThatHoldsTheCapacity(int capacity, int bits, int max)
    {
        var list = Small(d =>
        {
            var sites = (JArray)d["builds"]![0]!["sites"]!;
            sites.Add(JObject.Parse(@"{""rva"":20480,""off"":4,""w"":4,""b"":""fffffffffe0700000b000000"",""old"":2046,""op"":""compMax"",""min"":-1,""bits"":11}"));
            sites.Add(JObject.Parse(@"{""rva"":20480,""off"":8,""w"":4,""b"":""fffffffffe0700000b000000"",""old"":11,""op"":""compBits"",""min"":-1,""bits"":11}"));
        });

        var plan = PlanOf(list, capacity);

        Assert.AreEqual(max, BitConverter.ToInt32(plan.Writes.Single(w => w.Address == 20484).NewFieldBytes, 0));
        Assert.AreEqual(bits, BitConverter.ToInt32(plan.Writes.Single(w => w.Address == 20488).NewFieldBytes, 0));
    }

    [DataTestMethod]
    [DataRow(4080, 408)]
    [DataRow(8160, 816)]
    public void Plan_UnrolledLoopCount_IsCapacityOverTheUnrollFactor(int capacity, int expected)
    {
        var list = Small(d =>
        {
            var s = (JObject)d["builds"]![0]!["sites"]![0]!;
            s["op"] = "div";
            s["k"] = 10;
            s["b"] = "bacc000000c3";
            s["old"] = 204;
        });

        var plan = PlanOf(list, capacity);

        Assert.AreEqual(expected, BitConverter.ToInt32(plan.Writes[0].NewFieldBytes, 0));
    }

    [TestMethod]
    public void Plan_FoldedIndexSite_IsTheScaledOffsetOverTheScale()
    {
        var list = Small(d =>
        {
            var s = (JObject)d["builds"]![0]!["sites"]![1]!;
            s["old"] = 0x207F21;
            s["b"] = "4881c7217f2000";
            s["off"] = 3;
            s["scale"] = 8;
        });

        var plan = PlanOf(list, 4080);

        long expected = (0x103F908L + 8330L * 2040) / 8;
        Assert.AreEqual(expected, BitConverter.ToInt32(plan.Writes.Single(w => w.SiteRva == 4104).NewFieldBytes, 0));
    }

    // ---- preflight

    private static Func<int, int, byte[]?> ReaderOf(AgentCapacityPlan plan, bool after)
    {
        var map = plan.Regions.ToDictionary(x => x.Rva, x => after ? x.After : x.Before);
        return (rva, len) => map.TryGetValue(rva, out var b) && b.Length == len ? (byte[])b.Clone() : null;
    }

    [TestMethod]
    public void Compare_BytesEqualToTheList_IsOk()
    {
        var plan = PlanOf(Shipped(), 4080);

        var pre = AgentCapacityPlanner.Compare(plan, ReaderOf(plan, after: false), AgentCapacityCompare.Before);

        Assert.IsTrue(pre.Ok);
        Assert.AreEqual(1672, pre.Sites);
        Assert.AreEqual(-1, pre.FirstMismatchRva);
    }

    [TestMethod]
    public void Compare_OneChangedByteInsideARow_CountsOneMismatchAtThatRva()
    {
        var plan = PlanOf(Small(), 4080);
        var read = ReaderOf(plan, after: false);

        var pre = AgentCapacityPlanner.Compare(plan, (rva, len) =>
        {
            var b = read(rva, len)!;
            if (rva == 4104)
                b[0] ^= 0xFF;
            return b;
        }, AgentCapacityCompare.Before);

        Assert.AreEqual(1, pre.Mismatches);
        Assert.AreEqual(4104, pre.FirstMismatchRva);
        Assert.IsFalse(pre.Ok);
    }

    [TestMethod]
    public void Compare_ChangeOutsideTheFieldButInsideTheInstruction_IsStillAMismatch()
    {
        var plan = PlanOf(Small(), 4080);
        var read = ReaderOf(plan, after: false);

        var pre = AgentCapacityPlanner.Compare(plan, (rva, len) =>
        {
            var b = read(rva, len)!;
            if (rva == 4096)
                b[5] = 0x90;
            return b;
        }, AgentCapacityCompare.Before);

        Assert.AreEqual(1, pre.Mismatches);
        Assert.AreEqual(4096, pre.FirstMismatchRva);
    }

    [TestMethod]
    public void Compare_UnreadableSite_CountsAsMismatch()
    {
        var plan = PlanOf(Small(), 4080);

        var pre = AgentCapacityPlanner.Compare(plan, (rva, len) => null, AgentCapacityCompare.Before);

        Assert.AreEqual(2, pre.Mismatches);
        Assert.AreEqual(4096, pre.FirstMismatchRva);
    }

    [TestMethod]
    public void Compare_ShortRead_CountsAsMismatch()
    {
        var plan = PlanOf(Small(), 4080);
        var read = ReaderOf(plan, after: false);

        var pre = AgentCapacityPlanner.Compare(plan, (rva, len) => read(rva, len)!.Take(len - 1).ToArray(),
            AgentCapacityCompare.Before);

        Assert.AreEqual(2, pre.Mismatches);
    }

    [TestMethod]
    public void Compare_FirstMismatch_IsTheLowestRvaNotTheFirstInTheList()
    {
        var plan = PlanOf(Small(), 4080);

        var pre = AgentCapacityPlanner.Compare(plan, (rva, len) => new byte[len], AgentCapacityCompare.Before);

        Assert.AreEqual(2, pre.Mismatches);
        Assert.AreEqual(4096, pre.FirstMismatchRva);
    }

    [TestMethod]
    public void Compare_AskedForTheRowLengthOfEachSite()
    {
        var plan = PlanOf(Small(), 4080);
        var asked = new List<(int, int)>();

        AgentCapacityPlanner.Compare(plan, (rva, len) => { asked.Add((rva, len)); return null; },
            AgentCapacityCompare.Before);

        CollectionAssert.AreEquivalent(new[] { (4096, 6), (4104, 6) }, asked);
    }

    [TestMethod]
    public void Compare_AfterWriteReadBack_AcceptsTheNewBytesAndRefusesTheOld()
    {
        var plan = PlanOf(Small(), 4080);

        var ok = AgentCapacityPlanner.Compare(plan, ReaderOf(plan, after: true), AgentCapacityCompare.After);
        var untouched = AgentCapacityPlanner.Compare(plan, ReaderOf(plan, after: false), AgentCapacityCompare.After);

        Assert.IsTrue(ok.Ok);
        Assert.AreEqual(2, untouched.Mismatches);
    }

    [TestMethod]
    public void Compare_IdentityPlan_BeforeAndAfterAreTheSameBytes()
    {
        var plan = PlanOf(Shipped(), 2040);

        Assert.IsTrue(AgentCapacityPlanner.Compare(plan, ReaderOf(plan, after: false), AgentCapacityCompare.After).Ok);
    }

    [TestMethod]
    public void Plan_DataRowWithTwoFields_IsOneRegionWithBothFieldsApplied()
    {
        var list = Small(d =>
        {
            var sites = (JArray)d["builds"]![0]!["sites"]!;
            sites.Add(JObject.Parse(@"{""rva"":20480,""off"":4,""w"":4,""b"":""fffffffffe0700000b000000"",""old"":2046,""op"":""compMax"",""min"":-1,""bits"":11}"));
            sites.Add(JObject.Parse(@"{""rva"":20480,""off"":8,""w"":4,""b"":""fffffffffe0700000b000000"",""old"":11,""op"":""compBits"",""min"":-1,""bits"":11}"));
        });

        var plan = PlanOf(list, 8160);

        Assert.AreEqual(4, plan.Writes.Count);
        Assert.AreEqual(3, plan.Regions.Count);
        Assert.AreEqual("fffffffffe1f00000d000000", Hex(plan.Regions.Single(x => x.Rva == 20480).After));
        Assert.IsTrue(AgentCapacityPlanner.Compare(plan, ReaderOf(plan, after: true), AgentCapacityCompare.After).Ok);
        Assert.IsTrue(AgentCapacityPlanner.Compare(plan, ReaderOf(plan, after: false), AgentCapacityCompare.Before).Ok);
    }
}
