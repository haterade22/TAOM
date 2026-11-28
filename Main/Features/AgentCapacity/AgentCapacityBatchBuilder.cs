using System;
using System.Collections.Generic;
using TAOM.Adapters;
using TAOM.Features.MissionPerf.AnimMemory;

namespace TAOM.Features.AgentCapacity;

/// <summary>
/// Turns the plan into the <see cref="NativeWriteBatch"/> the writer adapter takes. Pure. It refuses a plan whose region
/// lies outside <c>.text</c> and <c>.rdata</c>, or overlaps the one before it, or whose function ranges are not sorted:
/// the adapter's window trusts every array this builds.
/// </summary>
internal static class AgentCapacityBatchBuilder
{
    internal const int PageSize = 0x1000;
    internal const uint ProtectReadWrite = 0x04;
    internal const uint ProtectExecuteReadWrite = 0x40;

    public static NativeWriteBatch? Build(AgentCapacityPlan plan, long moduleBase, IReadOnlyList<PeSection> sections,
        out string? reason)
    {
        reason = null;
        var text = PeSectionTable.Find(sections, ".text");
        var rdata = PeSectionTable.Find(sections, ".rdata");
        if (text == null || rdata == null)
        {
            reason = "the module has no .text or no .rdata section";
            return null;
        }

        var regions = plan.Regions;
        int count = regions.Count, total = 0;
        for (int i = 0; i < count; i++)
        {
            var region = regions[i];
            int length = region.Before.Length;
            if (length <= 0 || region.After.Length != length)
            {
                reason = $"region {region.Rva:X} has a bad length";
                return null;
            }

            if (!text.Contains(region.Rva, length) && !rdata.Contains(region.Rva, length))
            {
                reason = $"region {region.Rva:X} lies outside .text and .rdata";
                return null;
            }

            if (i > 0 && (long)regions[i - 1].Rva + regions[i - 1].Before.Length > region.Rva)
            {
                reason = $"regions {regions[i - 1].Rva:X} and {region.Rva:X} overlap or are not ascending";
                return null;
            }

            total += length;
        }

        var pages = new SortedDictionary<long, uint>();
        foreach (var write in plan.Writes)
        {
            int width = write.NewFieldBytes.Length;
            uint protection;
            if (text.Contains(write.Address, width))
                protection = ProtectExecuteReadWrite;
            else if (rdata.Contains(write.Address, width))
                protection = ProtectReadWrite;
            else
            {
                reason = $"field {write.Address:X} lies outside .text and .rdata";
                return null;
            }

            for (long page = write.Address / PageSize; page <= ((long)write.Address + width - 1) / PageSize; page++)
                pages[page * PageSize] = protection;
        }

        var ranges = plan.FunctionRanges;
        int[] rangeStart = new int[ranges.Count], rangeEnd = new int[ranges.Count];
        for (int i = 0; i < ranges.Count; i++)
        {
            rangeStart[i] = ranges[i].Key;
            rangeEnd[i] = ranges[i].Value;
            if (rangeEnd[i] <= rangeStart[i] || (i > 0 && rangeStart[i] < rangeEnd[i - 1]))
            {
                reason = $"function ranges are not sorted and disjoint at {rangeStart[i]:X}";
                return null;
            }
        }

        if (ranges.Count == 0)
        {
            reason = "the plan has no function ranges, so the barrier would protect nothing";
            return null;
        }

        foreach (var region in regions)
        {
            if (text.Contains(region.Rva, region.Before.Length) && !NativeBarrierRules.InRanges(region.Rva, rangeStart, rangeEnd))
            {
                reason = $"code region {region.Rva:X} lies outside every function range";
                return null;
            }
        }

        var batch = new NativeWriteBatch
        {
            ModuleBase = moduleBase,
            RegionRva = new int[count],
            RegionLength = new int[count],
            RegionOffset = new int[count],
            Before = new byte[total],
            After = new byte[total],
            RangeStart = rangeStart,
            RangeEnd = rangeEnd,
        };
        int offset = 0, flushStart = int.MaxValue, flushEnd = 0;
        for (int i = 0; i < count; i++)
        {
            var region = regions[i];
            batch.RegionRva[i] = region.Rva;
            batch.RegionLength[i] = region.Before.Length;
            batch.RegionOffset[i] = offset;
            Array.Copy(region.Before, 0, batch.Before, offset, region.Before.Length);
            Array.Copy(region.After, 0, batch.After, offset, region.After.Length);
            offset += region.Before.Length;
            if (text.Contains(region.Rva, region.Before.Length))
            {
                flushStart = Math.Min(flushStart, region.Rva);
                flushEnd = Math.Max(flushEnd, region.Rva + region.Before.Length);
            }
        }

        batch.PageAddress = new long[pages.Count];
        batch.PageProtection = new uint[pages.Count];
        int p = 0;
        foreach (var page in pages)
        {
            batch.PageAddress[p] = moduleBase + page.Key;
            batch.PageProtection[p] = page.Value;
            p++;
        }

        if (flushEnd > flushStart)
        {
            batch.FlushAddress = moduleBase + flushStart;
            batch.FlushLength = flushEnd - flushStart;
        }

        return batch;
    }
}
