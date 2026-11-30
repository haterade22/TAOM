using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;

namespace TAOM.Features.AgentCapacity;

/// <summary>How a site's new field value follows from the capacity N (tools/native_agent_capacity/emit_resource.py).</summary>
internal enum AgentCapacityOp
{
    /// <summary>The new Mission allocation size.</summary>
    Alloc,
    /// <summary>The new offset of <c>old * scale</c> in the site's frame, divided by the scale.</summary>
    Remap,
    /// <summary><c>N + delta</c>.</summary>
    Count,
    /// <summary><c>N / k</c> (an unrolled loop's trip count).</summary>
    Div,
    /// <summary>The maximum of the agent id compression row: <c>(1 &lt;&lt; bits) + min - 1</c> for the bit length that holds N.</summary>
    CompMax,
    /// <summary>The bit count of the agent id compression row.</summary>
    CompBits,
}

/// <summary>Which object an offset is relative to: the Mission, or one pool, container or record array as <c>this</c>.</summary>
internal enum AgentCapacityFrame
{
    Mission,
    Pool,
    Cont,
    Recs,
}

internal sealed class AgentCapacitySite
{
    public AgentCapacitySite(int rva, int fieldOffset, int width, byte[] bytes, long oldValue, bool signed,
        AgentCapacityOp op, AgentCapacityFrame frame, int scale, int delta, int k, int min, int bits)
    {
        Rva = rva;
        FieldOffset = fieldOffset;
        Width = width;
        Bytes = bytes;
        OldValue = oldValue;
        Signed = signed;
        Op = op;
        Frame = frame;
        Scale = scale;
        Delta = delta;
        K = k;
        Min = min;
        Bits = bits;
    }

    /// <summary>Start of the instruction (or data row) the field sits in, relative to the module base.</summary>
    public int Rva { get; }

    /// <summary>Where the field starts inside <see cref="Bytes"/>.</summary>
    public int FieldOffset { get; }

    public int Width { get; }

    /// <summary>The whole instruction or data row as it is in the installed file.</summary>
    public byte[] Bytes { get; }

    public long OldValue { get; }
    public bool Signed { get; }
    public AgentCapacityOp Op { get; }
    public AgentCapacityFrame Frame { get; }
    public int Scale { get; }
    public int Delta { get; }
    public int K { get; }
    public int Min { get; }
    public int Bits { get; }
}

/// <summary>The v1.5.7 Mission layout numbers the segment remap needs (mission_layout.derive).</summary>
internal sealed class AgentCapacityLayout
{
    public int VanillaCapacity { get; set; }
    public long MissionSize { get; set; }
    public long PoolA { get; set; }
    public long PoolB { get; set; }
    public long Tail { get; set; }
    public long PoolStride { get; set; }
    public long PoolTable { get; set; }
    public long PoolCounter { get; set; }
    public long PoolSize { get; set; }
    public long RecBase { get; set; }
    public long RecStride { get; set; }
    public long RecTable { get; set; }
    public long RecCounter { get; set; }
    public long ContStride { get; set; }
    public long ContTable { get; set; }
    public long ContCounter { get; set; }
    public long ContSize { get; set; }
    public long ContC1 { get; set; }
    public long ContC2 { get; set; }
}

internal sealed class AgentCapacityBuild
{
    public AgentCapacityBuild(string sha256, long size, uint peTimestamp, uint sizeOfImage, AgentCapacityLayout layout,
        IReadOnlyList<AgentCapacitySite> sites, IReadOnlyList<KeyValuePair<int, int>> functionRanges)
    {
        Sha256 = sha256;
        Size = size;
        PeTimestamp = peTimestamp;
        SizeOfImage = sizeOfImage;
        Layout = layout;
        Sites = sites;
        FunctionRanges = functionRanges;
    }

    /// <summary>Lowercase hex SHA-256 of the whole <c>TaleWorlds.Native.dll</c> file.</summary>
    public string Sha256 { get; }

    public long Size { get; }
    public uint PeTimestamp { get; }
    public uint SizeOfImage { get; }
    public AgentCapacityLayout Layout { get; }
    public IReadOnlyList<AgentCapacitySite> Sites { get; }

    /// <summary>Half-open <c>.pdata</c> ranges (start, end) of every patched function: no thread may be inside or return into them.</summary>
    public IReadOnlyList<KeyValuePair<int, int>> FunctionRanges { get; }
}

internal sealed class AgentCapacitySiteList
{
    public static readonly AgentCapacitySiteList Empty = new(new List<AgentCapacityBuild>());

    public AgentCapacitySiteList(IReadOnlyList<AgentCapacityBuild> builds) => Builds = builds;

    public IReadOnlyList<AgentCapacityBuild> Builds { get; }

    public AgentCapacityBuild? Find(string sha256)
    {
        foreach (var b in Builds)
            if (string.Equals(b.Sha256, sha256, StringComparison.OrdinalIgnoreCase))
                return b;
        return null;
    }
}

/// <summary>
/// Validating parser for <c>ModuleData/agent_capacity/native_agent_sites.json</c>. A document that fails any rule is
/// refused whole (the feature then stays off): a site list that is half right is worse than none, because the
/// patch writes engine code. Pure: it takes the file's text.
/// </summary>
internal static class AgentCapacitySiteListParser
{
    internal const int SupportedFormat = 1;

    public static bool TryParse(string? json, out AgentCapacitySiteList list, out string error)
    {
        list = AgentCapacitySiteList.Empty;
        error = "";
        if (string.IsNullOrWhiteSpace(json))
        {
            error = "the site list is empty";
            return false;
        }

        try
        {
            var root = JObject.Parse(json!);
            if (Int(root, "format", "document") != SupportedFormat)
                throw new FormatException($"format {Int(root, "format", "document")} is not supported");
            var arr = root["builds"] as JArray ?? throw new FormatException("builds is missing");
            var builds = new List<AgentCapacityBuild>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var token in arr)
            {
                var build = ParseBuild(token as JObject ?? throw new FormatException("a build is not an object"));
                if (!seen.Add(build.Sha256))
                    throw new FormatException($"build {build.Sha256} appears twice");
                builds.Add(build);
            }

            list = new AgentCapacitySiteList(builds);
            return true;
        }
        catch (Exception e) when (e is FormatException || e is Newtonsoft.Json.JsonException || e is InvalidCastException
                                  || e is OverflowException || e is ArgumentException)
        {
            error = e.Message;
            return false;
        }
    }

    private static AgentCapacityBuild ParseBuild(JObject o)
    {
        var sha = Str(o, "sha256", "build");
        if (sha.Length != 64 || !IsLowerHex(sha))
            throw new FormatException($"sha256 {sha} is not 64 lowercase hex digits");
        var where = "build " + sha.Substring(0, 16);
        var layout = new AgentCapacityLayout
        {
            VanillaCapacity = Int(o, "vanillaCapacity", where),
            MissionSize = Long(o, "missionSize", where),
            PoolA = Long(o, "poolA", where),
            PoolB = Long(o, "poolB", where),
            Tail = Long(o, "tail", where),
        };
        var pool = Obj(o, "pool", where);
        layout.PoolStride = Long(pool, "stride", where);
        layout.PoolTable = Long(pool, "table", where);
        layout.PoolCounter = Long(pool, "counter", where);
        layout.PoolSize = Long(pool, "size", where);
        var rec = Obj(o, "rec", where);
        layout.RecBase = Long(rec, "base", where);
        layout.RecStride = Long(rec, "stride", where);
        layout.RecTable = Long(rec, "table", where);
        layout.RecCounter = Long(rec, "counter", where);
        var cont = Obj(o, "cont", where);
        layout.ContStride = Long(cont, "stride", where);
        layout.ContTable = Long(cont, "table", where);
        layout.ContCounter = Long(cont, "counter", where);
        layout.ContSize = Long(cont, "size", where);
        layout.ContC1 = Long(cont, "c1", where);
        layout.ContC2 = Long(cont, "c2", where);
        ValidateLayout(layout, where);

        var ranges = new List<KeyValuePair<int, int>>();
        foreach (var r in o["functionRanges"] as JArray ?? throw new FormatException($"{where}: functionRanges is missing"))
        {
            var pair = r as JArray;
            if (pair == null || pair.Count != 2)
                throw new FormatException($"{where}: a function range is not a pair");
            int start = (int)pair[0], end = (int)pair[1];
            if (start < 0 || end <= start)
                throw new FormatException($"{where}: function range {start}..{end} is empty or negative");
            ranges.Add(new KeyValuePair<int, int>(start, end));
        }

        var sites = new List<AgentCapacitySite>();
        var keys = new HashSet<long>();
        foreach (var s in o["sites"] as JArray ?? throw new FormatException($"{where}: sites is missing"))
        {
            var site = ParseSite(s as JObject ?? throw new FormatException($"{where}: a site is not an object"), where);
            if (!keys.Add(((long)site.Rva << 8) | (uint)site.FieldOffset))
                throw new FormatException($"{where}: site {site.Rva:X}+{site.FieldOffset} appears twice");
            sites.Add(site);
        }

        if (sites.Count == 0)
            throw new FormatException($"{where}: no sites");
        return new AgentCapacityBuild(sha, Long(o, "size", where), (uint)Long(o, "peTimestamp", where),
            (uint)Long(o, "sizeOfImage", where), layout, sites, ranges);
    }

    private static void ValidateLayout(AgentCapacityLayout l, string where)
    {
        if (l.VanillaCapacity <= 0 || l.VanillaCapacity % 120 != 0)
            throw new FormatException($"{where}: vanillaCapacity {l.VanillaCapacity} is not a positive multiple of 120");
        if (l.PoolStride <= 0 || l.RecStride <= 0 || l.ContStride <= 0)
            throw new FormatException($"{where}: a stride is not positive");
        if (l.PoolTable != l.VanillaCapacity * l.PoolStride || l.PoolCounter != l.PoolTable + 2L * l.VanillaCapacity)
            throw new FormatException($"{where}: the pool table and counter do not follow capacity x stride");
        if (l.RecTable != l.RecBase + l.VanillaCapacity * l.RecStride || l.RecCounter != l.RecTable + 2L * l.VanillaCapacity)
            throw new FormatException($"{where}: the record table and counter do not follow capacity x stride");
        if (l.ContTable != l.VanillaCapacity * l.ContStride || l.ContCounter != l.ContTable + 2L * l.VanillaCapacity)
            throw new FormatException($"{where}: the container table and counter do not follow capacity x stride");
        if (l.PoolB <= l.PoolA || l.Tail >= l.MissionSize)
            throw new FormatException($"{where}: pool B or the tail is out of order");
    }

    private static AgentCapacitySite ParseSite(JObject s, string where)
    {
        int rva = Int(s, "rva", where), off = Int(s, "off", where), w = Int(s, "w", where);
        var bytes = FromHex(Str(s, "b", where));
        long old = Long(s, "old", where);
        string at = $"{where} site {rva:X}";
        if (rva < 0 || (w != 1 && w != 2 && w != 4))
            throw new FormatException($"{at}: rva or field width is invalid");
        if (off < 0 || off + w > bytes.Length)
            throw new FormatException($"{at}: the field lies outside the instruction bytes");
        long fromBytes = 0;
        for (int i = w - 1; i >= 0; i--)
            fromBytes = (fromBytes << 8) | bytes[off + i];
        if (fromBytes != old)
            throw new FormatException($"{at}: the bytes hold {fromBytes} but old is {old}");
        var op = ParseOp(Str(s, "op", at), at);
        var frame = AgentCapacityFrame.Mission;
        int scale = 1, delta = 0, k = 1, min = 0, bits = 0;
        switch (op)
        {
            case AgentCapacityOp.Remap:
                frame = ParseFrame(Str(s, "frame", at), at);
                scale = Int(s, "scale", at);
                if (scale != 1 && scale != 2 && scale != 4 && scale != 8)
                    throw new FormatException($"{at}: scale {scale} is not 1, 2, 4 or 8");
                break;
            case AgentCapacityOp.Count:
                delta = Int(s, "delta", at);
                if (delta < -1 || delta > 1)
                    throw new FormatException($"{at}: delta {delta} is not -1, 0 or 1");
                scale = s["scale"] == null ? 1 : Int(s, "scale", at);
                if (scale != 1 && scale != 2 && scale != 4 && scale != 8)
                    throw new FormatException($"{at}: scale {scale} is not 1, 2, 4 or 8");
                break;
            case AgentCapacityOp.Div:
                k = Int(s, "k", at);
                if (k < 2 || 120 % k != 0)
                    throw new FormatException($"{at}: k {k} does not divide 120");
                break;
            case AgentCapacityOp.CompMax:
            case AgentCapacityOp.CompBits:
                min = Int(s, "min", at);
                bits = Int(s, "bits", at);
                if (bits < 1 || bits > 30)
                    throw new FormatException($"{at}: bits {bits} is out of range");
                break;
        }

        return new AgentCapacitySite(rva, off, w, bytes, old, s["sg"] != null && (int)s["sg"]! == 1, op, frame, scale,
            delta, k, min, bits);
    }

    private static AgentCapacityOp ParseOp(string v, string at) => v switch
    {
        "alloc" => AgentCapacityOp.Alloc,
        "remap" => AgentCapacityOp.Remap,
        "count" => AgentCapacityOp.Count,
        "div" => AgentCapacityOp.Div,
        "compMax" => AgentCapacityOp.CompMax,
        "compBits" => AgentCapacityOp.CompBits,
        _ => throw new FormatException($"{at}: unknown op {v}"),
    };

    private static AgentCapacityFrame ParseFrame(string v, string at) => v switch
    {
        "mission" => AgentCapacityFrame.Mission,
        "pool" => AgentCapacityFrame.Pool,
        "cont" => AgentCapacityFrame.Cont,
        "recs" => AgentCapacityFrame.Recs,
        _ => throw new FormatException($"{at}: unknown frame {v}"),
    };

    private static bool IsLowerHex(string s)
    {
        foreach (var c in s)
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')))
                return false;
        return true;
    }

    internal static byte[] FromHex(string hex)
    {
        if (hex.Length == 0 || hex.Length % 2 != 0 || !IsLowerHex(hex))
            throw new FormatException($"bytes \"{hex}\" are not an even run of lowercase hex digits");
        var result = new byte[hex.Length / 2];
        for (int i = 0; i < result.Length; i++)
            result[i] = byte.Parse(hex.Substring(2 * i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return result;
    }

    private static JObject Obj(JObject o, string key, string where) =>
        o[key] as JObject ?? throw new FormatException($"{where}: {key} is missing");

    private static string Str(JObject o, string key, string where) =>
        o[key]?.Type == JTokenType.String ? (string)o[key]! : throw new FormatException($"{where}: {key} is missing or not text");

    private static long Long(JObject o, string key, string where) =>
        o[key]?.Type == JTokenType.Integer ? (long)o[key]! : throw new FormatException($"{where}: {key} is missing or not a whole number");

    private static int Int(JObject o, string key, string where)
    {
        long v = Long(o, key, where);
        if (v < int.MinValue || v > int.MaxValue)
            throw new FormatException($"{where}: {key} {v} does not fit 32 bits");
        return (int)v;
    }
}
