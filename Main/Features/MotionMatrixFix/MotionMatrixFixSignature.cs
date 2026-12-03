using TAOM.Features.MissionPerf.AnimMemory;
using TAOM.Features.SkeletonBuffer;

namespace TAOM.Features.MotionMatrixFix;

/// <summary>
/// Locates, by byte pattern and never by a fixed offset, the 11 bytes in <c>TaleWorlds.Native.dll</c> where the mesh draw
/// routine stamps a mesh with the frame number (docs/reference/engine/dynamic-shadows-and-posed-meshes.md, "An engine
/// fault: old motion vectors"). The pattern is the 11 bytes with the instruction before them (<c>and byte [rbx+0FDh], 0FEh</c>)
/// and the four stores of the previous-frame matrix after them, so a match is that routine and no other. It holds no
/// wildcard: every byte is an opcode, a register or a field offset of the mesh, and none is an address a rebuild would move.
/// Pure: it scans a byte array. Parsing and searching are <see cref="ClipBudgetSignature"/>'s.
/// </summary>
internal static class MotionMatrixFixSignature
{
    internal const string ModuleName = SkeletonBufferSignature.ModuleName;

    internal const int SiteLength = 11;

    private const string Before = "80 A3 FD 00 00 00 FE";

    private const string After =
        "44 0F 11 8B 60 01 00 00 44 0F 11 83 70 01 00 00 0F 11 BB 80 01 00 00 0F 11 B3 90 01 00 00";

    /// <summary><c>mov [rbx+1D0h], esi; test r14b, r14b; je +1Eh</c>: the stamp, then the test of the main view's flag.</summary>
    private const string OriginalSite = "89 B3 D0 01 00 00 45 84 F6 74 1E";

    /// <summary><c>test r14b, r14b; je +24h; mov [rbx+1D0h], esi</c>: the same three instructions, the stamp last. Both jumps end at the same address.</summary>
    private const string ReplacementSite = "45 84 F6 74 24 89 B3 D0 01 00 00";

    private const int SiteOffset = 7;

    internal const string Pattern = Before + " " + OriginalSite + " " + After;

    /// <summary>The same neighbourhood with the new byte order: what another module's identical fix leaves.</summary>
    internal const string ChangedPattern = Before + " " + ReplacementSite + " " + After;

    internal static readonly byte[] OriginalBytes = ToBytes(OriginalSite);

    internal static readonly byte[] ReplacementBytes = ToBytes(ReplacementSite);

    internal static int[] Parse(string pattern) => ClipBudgetSignature.Parse(pattern);

    /// <summary>
    /// Scans <paramref name="text"/> (the module's code, mapped at <paramref name="textRva"/>). The site is set only for
    /// exactly one match. The new byte order is searched for only when the original matched nowhere.
    /// </summary>
    internal static MotionMatrixFixMatch Resolve(byte[] text, int textRva) =>
        Resolve(text, textRva, SignatureScanSession.Disabled);

    /// <summary>The same search, answering from <paramref name="scan"/>'s address cache where the bytes at a remembered address still match.</summary>
    internal static MotionMatrixFixMatch Resolve(byte[] text, int textRva, SignatureScanSession scan)
    {
        var found = scan.Find("motionmatrix.stamp", text, Parse(Pattern), 2);
        if (found.Count == 1)
            return new MotionMatrixFixMatch(1, textRva + found[0] + SiteOffset, 0);
        var changed = found.Count == 0 ? scan.FindPlain(text, Parse(ChangedPattern), 2).Count : 0;
        return new MotionMatrixFixMatch(found.Count, 0, changed);
    }

    private static byte[] ToBytes(string hex)
    {
        var tokens = Parse(hex);
        var bytes = new byte[tokens.Length];
        for (var i = 0; i < tokens.Length; i++)
            bytes[i] = (byte)tokens[i];
        return bytes;
    }
}

/// <summary>What <see cref="MotionMatrixFixSignature.Resolve(byte[], int)"/> found: the match counts and, for one match, the site.</summary>
internal sealed class MotionMatrixFixMatch
{
    internal MotionMatrixFixMatch(int matchCount, int siteRva, int changedMatchCount)
    {
        MatchCount = matchCount;
        SiteRva = siteRva;
        ChangedMatchCount = changedMatchCount;
    }

    internal int MatchCount { get; }

    /// <summary>The RVA of the 11 bytes; 0 unless the pattern matched exactly once.</summary>
    internal int SiteRva { get; }

    /// <summary>How many times the new byte order was found; searched only when <see cref="MatchCount"/> is 0.</summary>
    internal int ChangedMatchCount { get; }
}
