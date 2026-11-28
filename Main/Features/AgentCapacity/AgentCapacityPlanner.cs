using System;
using System.Collections.Generic;
using System.Linq;

namespace TAOM.Features.AgentCapacity;

/// <summary>Why the plan refuses to produce, or to accept, a patch. Nothing is written for any of them.</summary>
internal enum AgentCapacityRefusal
{
    None,

    /// <summary>No build in the site list has this SHA-256: the engine was updated (or is another binary) and the list was not regenerated.</summary>
    UnknownBuild,

    /// <summary>The hash matches but the file size, PE timestamp or SizeOfImage the caller read does not.</summary>
    ImageMismatch,

    CapacityNotMultipleOf120,
    CapacityOutOfRange,

    /// <summary>A new value does not fit its field.</summary>
    ValueDoesNotFit,

    /// <summary>The resource contradicts itself (an offset in no segment, a loop count that does not divide).</summary>
    ResourceInconsistent,

    /// <summary>The preflight found bytes that differ from the list.</summary>
    SiteMismatch,
}

/// <summary>The identity of the loaded or installed <c>TaleWorlds.Native.dll</c>. Fields left null are not compared.</summary>
internal sealed record AgentCapacityImage(string Sha256, long? Size = null, uint? PeTimestamp = null, uint? SizeOfImage = null);

/// <summary>One field rewrite: where it is, what must be there now, and what to write.</summary>
internal sealed class AgentCapacityWrite
{
    public AgentCapacityWrite(int siteRva, int fieldOffset, byte[] oldFieldBytes, byte[] newFieldBytes)
    {
        SiteRva = siteRva;
        FieldOffset = fieldOffset;
        OldFieldBytes = oldFieldBytes;
        NewFieldBytes = newFieldBytes;
    }

    /// <summary>Start of the instruction or data row the field sits in.</summary>
    public int SiteRva { get; }

    public int FieldOffset { get; }

    /// <summary>Address of the field to write, relative to the module base.</summary>
    public int Address => SiteRva + FieldOffset;

    /// <summary>The field bytes that must be at <see cref="Address"/> now.</summary>
    public byte[] OldFieldBytes { get; }

    public byte[] NewFieldBytes { get; }
}

/// <summary>
/// One instruction or data row with every field the plan rewrites in it (a data row can hold two): the bytes it must
/// have before the write and the bytes it has after.
/// </summary>
internal sealed class AgentCapacityRegion
{
    public AgentCapacityRegion(int rva, byte[] before, byte[] after)
    {
        Rva = rva;
        Before = before;
        After = after;
    }

    public int Rva { get; }
    public byte[] Before { get; }
    public byte[] After { get; }
}

/// <summary>The write batch for one capacity on one engine build.</summary>
internal sealed class AgentCapacityPlan
{
    public AgentCapacityPlan(string buildSha256, int capacity, long newMissionSize, bool isIdentity,
        IReadOnlyList<AgentCapacityWrite> writes, IReadOnlyList<AgentCapacityRegion> regions,
        IReadOnlyList<KeyValuePair<int, int>> functionRanges)
    {
        BuildSha256 = buildSha256;
        Capacity = capacity;
        NewMissionSize = newMissionSize;
        IsIdentity = isIdentity;
        Writes = writes;
        Regions = regions;
        FunctionRanges = functionRanges;
    }

    public string BuildSha256 { get; }
    public int Capacity { get; }
    public long NewMissionSize { get; }

    /// <summary>True when every new value equals the old one (the vanilla capacity): there is nothing to write.</summary>
    public bool IsIdentity { get; }

    /// <summary>One entry per field, in the list's order.</summary>
    public IReadOnlyList<AgentCapacityWrite> Writes { get; }

    /// <summary>One entry per instruction or data row, by RVA: what the preflight and the read-back compare.</summary>
    public IReadOnlyList<AgentCapacityRegion> Regions { get; }

    /// <summary>Half-open ranges of the patched functions, for the thread barrier.</summary>
    public IReadOnlyList<KeyValuePair<int, int>> FunctionRanges { get; }
}

internal sealed class AgentCapacityPlanResult
{
    private AgentCapacityPlanResult(AgentCapacityPlan? plan, AgentCapacityRefusal refusal, string detail)
    {
        Plan = plan;
        Refusal = refusal;
        Detail = detail;
    }

    public AgentCapacityPlan? Plan { get; }
    public AgentCapacityRefusal Refusal { get; }
    public string Detail { get; }
    public bool Ok => Plan != null;

    public static AgentCapacityPlanResult Success(AgentCapacityPlan plan) => new(plan, AgentCapacityRefusal.None, "");

    public static AgentCapacityPlanResult Refused(AgentCapacityRefusal refusal, string detail) => new(null, refusal, detail);
}

/// <summary>What <see cref="AgentCapacityPlanner.Compare"/> checks the bytes against.</summary>
internal enum AgentCapacityCompare
{
    /// <summary>The whole instruction or data row equals the list (before the write; also for the file on disk).</summary>
    Before,

    /// <summary>The row equals the list with the new field value in it (the read-back after the write).</summary>
    After,
}

internal sealed class AgentCapacityPreflight
{
    public AgentCapacityPreflight(int sites, int mismatches, int firstMismatchRva)
    {
        Sites = sites;
        Mismatches = mismatches;
        FirstMismatchRva = firstMismatchRva;
    }

    public int Sites { get; }
    public int Mismatches { get; }

    /// <summary>The first (lowest) site whose bytes differ or could not be read; -1 when none.</summary>
    public int FirstMismatchRva { get; }

    public bool Ok => Mismatches == 0;
}

/// <summary>
/// The pure core of the native agent capacity patch (docs/features/native-agent-capacity.md): from the generated site
/// list, the identity of <c>TaleWorlds.Native.dll</c> and a capacity N it produces the write batch, compares read bytes
/// with it, and says why it refuses. It holds no TaleWorlds type and touches no memory; the adapter that reads and
/// writes the engine image comes later.
///
/// The preflight compares whole instructions, not only the fields. That also covers the anchors the layout rests on:
/// the allocation size, the pool constructor counts and <c>mov eax, 0x7F8; ret</c> of
/// <c>IMBAgent.GetMaximumNumberOfAgents</c> are sites of the list.
/// </summary>
internal static class AgentCapacityPlanner
{
    /// <summary>N is a multiple of 120: 8 for 16-byte field alignment, 3 and 10 for two unrolled reset loops.</summary>
    internal const int CapacityStep = 120;

    /// <summary>The two link tables are 16-bit: slot ids and the terminal link C + 1 must fit.</summary>
    internal const int MaxCapacity = 32760;

    public static AgentCapacityPlanResult Plan(AgentCapacitySiteList list, AgentCapacityImage image, int capacity)
    {
        var build = list.Find(image.Sha256);
        if (build == null)
            return AgentCapacityPlanResult.Refused(AgentCapacityRefusal.UnknownBuild,
                $"TaleWorlds.Native.dll {Short(image.Sha256)} has no site list");
        var mismatch = ImageMismatch(build, image);
        if (mismatch != null)
            return AgentCapacityPlanResult.Refused(AgentCapacityRefusal.ImageMismatch, mismatch);
        if (capacity % CapacityStep != 0)
            return AgentCapacityPlanResult.Refused(AgentCapacityRefusal.CapacityNotMultipleOf120,
                $"capacity {capacity} is not a multiple of {CapacityStep}");
        if (capacity < build.Layout.VanillaCapacity || capacity > MaxCapacity)
            return AgentCapacityPlanResult.Refused(AgentCapacityRefusal.CapacityOutOfRange,
                $"capacity {capacity} is outside {build.Layout.VanillaCapacity}..{MaxCapacity}");

        var map = SegmentMap.Build(build.Layout, capacity);
        var writes = new List<AgentCapacityWrite>(build.Sites.Count);
        var regions = new Dictionary<int, AgentCapacityRegion>();
        bool identity = true;
        foreach (var site in build.Sites)
        {
            if (!TryEvaluate(site, map, capacity, out long value, out string why))
                return AgentCapacityPlanResult.Refused(AgentCapacityRefusal.ResourceInconsistent,
                    $"site {site.Rva:X}: {why}");
            long limit = 1L << (8 * site.Width - (site.Signed ? 1 : 0));
            if (value < 0 || value >= limit)
                return AgentCapacityPlanResult.Refused(AgentCapacityRefusal.ValueDoesNotFit,
                    $"site {site.Rva:X}: new value {value} does not fit {site.Width} bytes");
            identity &= value == site.OldValue;
            var newBytes = ToBytes(value, site.Width);
            writes.Add(new AgentCapacityWrite(site.Rva, site.FieldOffset,
                Slice(site.Bytes, site.FieldOffset, site.Width), newBytes));
            if (!regions.TryGetValue(site.Rva, out var region))
                regions[site.Rva] = region = new AgentCapacityRegion(site.Rva, site.Bytes, (byte[])site.Bytes.Clone());
            Array.Copy(newBytes, 0, region.After, site.FieldOffset, site.Width);
        }

        return AgentCapacityPlanResult.Success(new AgentCapacityPlan(build.Sha256, capacity, map.MissionSize,
            identity, writes, regions.Values.OrderBy(x => x.Rva).ToList(), build.FunctionRanges));
    }

    /// <summary>
    /// Compares the bytes <paramref name="read"/> returns for each site's whole row (by RVA and length) with the plan.
    /// A null result counts as a mismatch. The plan is never partly accepted: any mismatch means write nothing.
    /// </summary>
    public static AgentCapacityPreflight Compare(AgentCapacityPlan plan, Func<int, int, byte[]?> read,
        AgentCapacityCompare mode)
    {
        int mismatches = 0, first = -1;
        foreach (var region in plan.Regions)
        {
            var expected = mode == AgentCapacityCompare.Before ? region.Before : region.After;
            var actual = read(region.Rva, expected.Length);
            if (actual != null && actual.Length == expected.Length && expected.SequenceEqual(actual))
                continue;
            mismatches++;
            if (first < 0 || region.Rva < first)
                first = region.Rva;
        }

        return new AgentCapacityPreflight(plan.Regions.Count, mismatches, first);
    }

    /// <summary>The refusal a failed preflight maps to, with the log text the design names (first RVA and count).</summary>
    public static AgentCapacityPlanResult RefuseOn(AgentCapacityPreflight preflight) =>
        AgentCapacityPlanResult.Refused(AgentCapacityRefusal.SiteMismatch,
            $"{preflight.Mismatches} of {preflight.Sites} sites differ, first at RVA {preflight.FirstMismatchRva:X}");

    private static string? ImageMismatch(AgentCapacityBuild build, AgentCapacityImage image)
    {
        if (image.Size.HasValue && image.Size.Value != build.Size)
            return $"file size {image.Size.Value} differs from {build.Size}";
        if (image.PeTimestamp.HasValue && image.PeTimestamp.Value != build.PeTimestamp)
            return $"PE timestamp {image.PeTimestamp.Value:X} differs from {build.PeTimestamp:X}";
        if (image.SizeOfImage.HasValue && image.SizeOfImage.Value != build.SizeOfImage)
            return $"SizeOfImage {image.SizeOfImage.Value:X} differs from {build.SizeOfImage:X}";
        return null;
    }

    private static string Short(string sha) => sha.Length > 16 ? sha.Substring(0, 16) : sha;

    private static byte[] Slice(byte[] src, int start, int length)
    {
        var r = new byte[length];
        Array.Copy(src, start, r, 0, length);
        return r;
    }

    private static byte[] ToBytes(long value, int width)
    {
        var b = new byte[width];
        for (int i = 0; i < width; i++)
            b[i] = (byte)(value >> (8 * i));
        return b;
    }

    private static bool TryEvaluate(AgentCapacitySite site, SegmentMap map, int n,
        out long value, out string why)
    {
        why = "";
        value = 0;
        switch (site.Op)
        {
            case AgentCapacityOp.Alloc:
                value = map.MissionSize;
                return true;
            case AgentCapacityOp.Remap:
                long moved;
                if (!map.TryRemap(site.Frame, site.OldValue * site.Scale, out moved))
                {
                    why = $"offset {site.OldValue * site.Scale:X} is in no segment of frame {site.Frame}";
                    return false;
                }

                if (moved % site.Scale != 0)
                {
                    why = $"new offset {moved:X} is not a multiple of the scale {site.Scale}";
                    return false;
                }

                value = moved / site.Scale;
                return true;
            case AgentCapacityOp.Count:
                value = n + site.Delta;
                return true;
            case AgentCapacityOp.Div:
                if (n % site.K != 0)
                {
                    why = $"capacity {n} is not a multiple of {site.K}";
                    return false;
                }

                value = n / site.K;
                return true;
            case AgentCapacityOp.CompMax:
            case AgentCapacityOp.CompBits:
                int bits = Math.Max(site.Bits, BitLength((long)n - 1 - site.Min));
                value = site.Op == AgentCapacityOp.CompBits ? bits : (1L << bits) + site.Min - 1;
                return true;
            default:
                why = "unknown op";
                return false;
        }
    }

    private static int BitLength(long v)
    {
        int bits = 0;
        for (; v > 0; v >>= 1)
            bits++;
        return bits;
    }

    /// <summary>
    /// Where each moved region of the Mission (and of a pool, container or record array as <c>this</c>) goes for
    /// capacity N. A port of <c>mission_layout.segments</c>; the golden tests pin it to the generator's output.
    /// </summary>
    private sealed class SegmentMap
    {
        private readonly Dictionary<AgentCapacityFrame, List<Segment>> _frames = new();

        public long MissionSize { get; private set; }

        public static SegmentMap Build(AgentCapacityLayout l, int n)
        {
            long poolSize = Align(n * l.PoolStride + 2L * n + 8, 16);
            long a = l.PoolA, b = a + poolSize, r = b + poolSize;
            long contSize = n * l.ContStride + 2L * n + 8;
            long c1 = r + n * l.RecStride + 2L * n + 8, c2 = c1 + contSize, tail = c2 + contSize;
            var map = new SegmentMap { MissionSize = tail + (l.MissionSize - l.Tail) };

            var mission = new List<Segment>();
            mission.AddRange(Three(a, a, n, l.PoolStride, l.PoolTable, l.PoolCounter, l.PoolSize, keepFirst: true));
            mission.AddRange(Three(l.PoolB, b, n, l.PoolStride, l.PoolTable, l.PoolCounter, l.PoolSize));
            mission.AddRange(Three(l.RecBase, r, n, l.RecStride, l.RecTable - l.RecBase, l.RecCounter - l.RecBase,
                l.RecCounter - l.RecBase + 8));
            mission.AddRange(Three(l.ContC1, c1, n, l.ContStride, l.ContTable, l.ContCounter, l.ContSize));
            mission.AddRange(Three(l.ContC2, c2, n, l.ContStride, l.ContTable, l.ContCounter, l.ContSize));
            mission.Add(new Segment(l.Tail, l.MissionSize + 1, tail, false));
            map._frames[AgentCapacityFrame.Mission] = mission;
            map._frames[AgentCapacityFrame.Pool] = Three(0, 0, n, l.PoolStride, l.PoolTable, l.PoolCounter, l.PoolSize + 1);
            map._frames[AgentCapacityFrame.Cont] = Three(0, 0, n, l.ContStride, l.ContTable, l.ContCounter, l.ContSize + 1);
            map._frames[AgentCapacityFrame.Recs] = Three(0, 0, n, l.RecStride, l.RecTable - l.RecBase,
                l.RecCounter - l.RecBase, l.RecCounter - l.RecBase + 9);
            return map;
        }

        public bool TryRemap(AgentCapacityFrame frame, long offset, out long moved)
        {
            foreach (var s in _frames[frame])
            {
                if (offset < s.OldStart || offset >= s.OldEnd)
                    continue;
                moved = s.KeepInPlace ? offset : s.NewStart + (offset - s.OldStart);
                return true;
            }

            moved = 0;
            return false;
        }

        /// <summary>Slots, link table and counters of one slot container, each moved by what is added before it.</summary>
        private static List<Segment> Three(long oldStart, long newStart, int n, long stride, long table, long counter,
            long size, bool keepFirst = false) =>
            new()
            {
                new Segment(oldStart, oldStart + table, newStart, keepFirst),
                new Segment(oldStart + table, oldStart + counter, newStart + n * stride, false),
                new Segment(oldStart + counter, oldStart + size, newStart + n * stride + 2L * n, false),
            };

        private static long Align(long v, long a) => (v + a - 1) & ~(a - 1);
    }

    private readonly struct Segment
    {
        public Segment(long oldStart, long oldEnd, long newStart, bool keepInPlace)
        {
            OldStart = oldStart;
            OldEnd = oldEnd;
            NewStart = newStart;
            KeepInPlace = keepInPlace;
        }

        public long OldStart { get; }
        public long OldEnd { get; }
        public long NewStart { get; }

        /// <summary>Pool A's own slots never move, so Agent pointers stay valid.</summary>
        public bool KeepInPlace { get; }
    }
}
