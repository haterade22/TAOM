using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Adapters;
using TAOM.Features.AgentCapacity;
using TAOM.Features.MissionPerf.AnimMemory;
using static TAOM.Tests.Features.AgentCapacity.AgentCapacitySiteListParserTests;

namespace TAOM.Tests.Features.AgentCapacity;

/// <summary>The plan to the write batch the adapter takes: regions, pages, protections and the flush span.</summary>
[TestClass]
public class AgentCapacityBatchBuilderTests
{
    private const long Base = 0x7FF600000000L;

    /// <summary>The section table of the v1.5.7 TaleWorlds.Native.dll (read from its headers).</summary>
    private static readonly IReadOnlyList<PeSection> Sections = new[]
    {
        new PeSection(".text", 0x1000, 0xA2616C, 0x400, 0xA26200),
        new PeSection(".rodata", 0xA28000, 0x730, 0xA26600, 0x800),
        new PeSection(".rdata", 0xA29000, 0x2CE24E, 0xA26E00, 0x2CE400),
    };

    private static AgentCapacityPlan Shipped(int capacity)
    {
        Assert.IsTrue(AgentCapacitySiteListParser.TryParse(ShippedJson(), out var list, out var error), error);
        var r = AgentCapacityPlanner.Plan(list, new AgentCapacityImage(V157Sha), capacity);
        Assert.IsTrue(r.Ok, r.Detail);
        return r.Plan!;
    }

    private static AgentCapacityPlan Synthetic(params (int Rva, byte[] Before, byte[] After, int FieldOffset, int Width)[] rows) =>
        new("x", 4080,
            rows.Select(x => new AgentCapacityWrite(x.Rva, x.FieldOffset, x.Before.Skip(x.FieldOffset).Take(x.Width).ToArray(),
                x.After.Skip(x.FieldOffset).Take(x.Width).ToArray())).ToList(),
            rows.Select(x => new AgentCapacityRegion(x.Rva, x.Before, x.After)).ToList(),
            new[] { new KeyValuePair<int, int>(0x1000, 0x4000) });

    private static NativeWriteBatch Built(AgentCapacityPlan plan, out string? reason)
    {
        var b = AgentCapacityBatchBuilder.Build(plan, Base, Sections, out reason);
        Assert.IsNotNull(b, reason);
        return b!;
    }

    [TestMethod]
    public void Build_ShippedListAt8160_HasTheRegionsAscendingAndEachRegionCoveredOnce()
    {
        var plan = Shipped(8160);

        var b = Built(plan, out _);

        Assert.AreEqual(1670, b.RegionRva.Length);
        CollectionAssert.AreEqual(plan.Regions.Select(r => r.Rva).ToArray(), b.RegionRva);
        for (int i = 1; i < b.RegionRva.Length; i++)
            Assert.IsTrue(b.RegionRva[i] > b.RegionRva[i - 1]);
        Assert.AreEqual(plan.Regions.Sum(r => r.Before.Length), b.Before.Length);
        Assert.AreEqual(b.Before.Length, b.After.Length);
    }

    [TestMethod]
    public void Build_ShippedListAt8160_BeforeIsTheListsBytesAndAfterDiffersOnlyInFieldBytes()
    {
        var plan = Shipped(8160);
        var b = Built(plan, out _);
        var fieldBytes = new HashSet<int>(plan.Writes.SelectMany(w => Enumerable.Range(w.Address, w.NewFieldBytes.Length)));

        for (int i = 0; i < b.RegionRva.Length; i++)
        {
            var region = plan.Regions[i];
            Assert.AreEqual(region.Before.Length, b.RegionLength[i]);
            CollectionAssert.AreEqual(region.Before, b.Before.Skip(b.RegionOffset[i]).Take(b.RegionLength[i]).ToArray());
            CollectionAssert.AreEqual(region.After, b.After.Skip(b.RegionOffset[i]).Take(b.RegionLength[i]).ToArray());
            for (int k = 0; k < b.RegionLength[i]; k++)
                if (b.Before[b.RegionOffset[i] + k] != b.After[b.RegionOffset[i] + k])
                    Assert.IsTrue(fieldBytes.Contains(b.RegionRva[i] + k), $"byte at {b.RegionRva[i] + k:X} differs outside a field");
        }
    }

    [TestMethod]
    public void Build_ShippedListAt8160_Has137PagesIncludingBothPagesOfTheStraddlingField()
    {
        var b = Built(Shipped(8160), out _);

        Assert.AreEqual(137, b.PageAddress.Length);
        Assert.AreEqual(b.PageAddress.Length, b.PageProtection.Length);
        CollectionAssert.Contains(b.PageAddress, Base + 0x695000);
        CollectionAssert.Contains(b.PageAddress, Base + 0x696000);
        Assert.IsTrue(b.PageAddress.All(a => (a - Base) % 0x1000 == 0));
        Assert.AreEqual(b.PageAddress.Length, b.PageAddress.Distinct().Count());
    }

    [TestMethod]
    public void Build_ShippedListAt8160_RdataPageIsReadWriteAndEveryOtherPageExecuteReadWrite()
    {
        var b = Built(Shipped(8160), out _);

        for (int i = 0; i < b.PageAddress.Length; i++)
        {
            var rva = b.PageAddress[i] - Base;
            var expected = rva >= 0xA29000 ? 0x04u : 0x40u;
            Assert.AreEqual(expected, b.PageProtection[i], $"page {rva:X}");
        }

        Assert.AreEqual(1, b.PageProtection.Count(p => p == 0x04));
    }

    [TestMethod]
    public void Build_ShippedListAt8160_FlushSpanCoversEveryTextRegionAndNoRdataOne()
    {
        var b = Built(Shipped(8160), out _);
        var text = Enumerable.Range(0, b.RegionRva.Length).Where(i => b.RegionRva[i] < 0xA29000).ToList();
        var first = b.RegionRva[text.First()];
        var last = b.RegionRva[text.Last()] + b.RegionLength[text.Last()];

        Assert.AreEqual(Base + first, b.FlushAddress);
        Assert.AreEqual(last - first, b.FlushLength);
        Assert.IsTrue(b.RegionRva.Where(r => r >= 0xA29000).All(r => r >= last));
    }

    [TestMethod]
    public void Build_ShippedListAt8160_CarriesTheModuleBaseAndTheFunctionRanges()
    {
        var plan = Shipped(8160);
        var b = Built(plan, out _);

        Assert.AreEqual(Base, b.ModuleBase);
        CollectionAssert.AreEqual(plan.FunctionRanges.Select(r => r.Key).ToArray(), b.RangeStart);
        CollectionAssert.AreEqual(plan.FunctionRanges.Select(r => r.Value).ToArray(), b.RangeEnd);
    }

    [TestMethod]
    public void Build_RegionOutsideTextAndRdata_RefusesWithAReason()
    {
        var plan = Synthetic((0x10, new byte[] { 1, 2, 3, 4 }, new byte[] { 1, 9, 3, 4 }, 1, 1));

        var b = AgentCapacityBatchBuilder.Build(plan, Base, Sections, out var reason);

        Assert.IsNull(b);
        StringAssert.Contains(reason, "outside");
    }

    [TestMethod]
    public void Build_RegionRunningOffTheEndOfTheSection_Refuses()
    {
        var end = 0x1000 + 0xA2616C;
        var plan = Synthetic((end - 2, new byte[] { 1, 2, 3, 4 }, new byte[] { 1, 9, 3, 4 }, 1, 1));

        Assert.IsNull(AgentCapacityBatchBuilder.Build(plan, Base, Sections, out var reason));
        StringAssert.Contains(reason, "outside");
    }

    [TestMethod]
    public void Build_OverlappingRegions_Refuses()
    {
        var plan = Synthetic(
            (0x2000, new byte[] { 1, 2, 3, 4 }, new byte[] { 1, 9, 3, 4 }, 1, 1),
            (0x2002, new byte[] { 1, 2, 3, 4 }, new byte[] { 1, 2, 9, 4 }, 2, 1));

        Assert.IsNull(AgentCapacityBatchBuilder.Build(plan, Base, Sections, out var reason));
        StringAssert.Contains(reason, "overlap");
    }

    [TestMethod]
    public void Build_FieldStraddlingAPage_ListsBothPages()
    {
        var plan = Synthetic((0x2FFE, new byte[] { 1, 2, 3, 4 }, new byte[] { 9, 9, 9, 9 }, 0, 4));

        var b = Built(plan, out _);

        CollectionAssert.AreEqual(new[] { Base + 0x2000, Base + 0x3000 }, b.PageAddress);
    }

    [TestMethod]
    public void Build_PagesComeFromTheWholeRegionRange_BecauseTheWindowWritesTheWholeRow()
    {
        // The row starts on page 0x2000 and its only field lies on page 0x3000; the window writes the whole row, so both pages open.
        var before = new byte[0x20];
        var after = (byte[])before.Clone();
        after[0x12] = 7;
        var plan = Synthetic((0x2FF0, before, after, 0x12, 1));

        var b = Built(plan, out _);

        CollectionAssert.AreEqual(new[] { Base + 0x2000, Base + 0x3000 }, b.PageAddress);
    }

    [TestMethod]
    public void Build_UnsortedFunctionRanges_Refuses()
    {
        var plan = Synthetic((0x2000, new byte[] { 1, 2, 3, 4 }, new byte[] { 1, 9, 3, 4 }, 1, 1));
        var bad = new AgentCapacityPlan(plan.BuildSha256, 4080, plan.Writes, plan.Regions,
            new[] { new KeyValuePair<int, int>(0x2000, 0x2100), new KeyValuePair<int, int>(0x1000, 0x1100) });

        Assert.IsNull(AgentCapacityBatchBuilder.Build(bad, Base, Sections, out var reason));
        StringAssert.Contains(reason, "ranges");
    }

    [TestMethod]
    public void Build_NoTextOrRdataSection_Refuses()
    {
        var plan = Synthetic((0x2000, new byte[] { 1, 2, 3, 4 }, new byte[] { 1, 9, 3, 4 }, 1, 1));

        Assert.IsNull(AgentCapacityBatchBuilder.Build(plan, Base, new[] { new PeSection(".data", 0x1000, 0x1000, 0, 0) }, out var reason));
        StringAssert.Contains(reason, ".text");
    }

    [TestMethod]
    public void Build_NoFunctionRanges_Refuses()
    {
        var plan = Synthetic((0x2000, new byte[] { 1, 2, 3, 4 }, new byte[] { 1, 9, 3, 4 }, 1, 1));
        var bare = new AgentCapacityPlan(plan.BuildSha256, 4080, plan.Writes, plan.Regions,
            new List<KeyValuePair<int, int>>());

        Assert.IsNull(AgentCapacityBatchBuilder.Build(bare, Base, Sections, out var reason));
        StringAssert.Contains(reason, "no function ranges");
    }

    [TestMethod]
    public void Build_CodeRegionOutsideEveryRange_Refuses()
    {
        var plan = Synthetic((0x2000, new byte[] { 1, 2, 3, 4 }, new byte[] { 1, 9, 3, 4 }, 1, 1));
        var elsewhere = new AgentCapacityPlan(plan.BuildSha256, 4080, plan.Writes, plan.Regions,
            new[] { new KeyValuePair<int, int>(0x1000, 0x1100) });

        Assert.IsNull(AgentCapacityBatchBuilder.Build(elsewhere, Base, Sections, out var reason));
        StringAssert.Contains(reason, "outside every function range");
    }
}
