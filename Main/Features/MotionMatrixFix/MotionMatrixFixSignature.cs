using System;
using TAOM.Features.MissionPerf.AnimMemory;
using TAOM.Features.SkeletonBuffer;

namespace TAOM.Features.MotionMatrixFix;

/// <summary>
/// Locates, by byte pattern and never by a fixed offset, the part of the mesh draw routine in <c>TaleWorlds.Native.dll</c>
/// that decides whether a mesh is new and stamps it with the frame number
/// (docs/reference/engine/dynamic-shadows-and-posed-meshes.md, "An engine fault: old motion vectors"). Two blocks in it change:
/// the test for "new" and the stamp. The pattern runs from the load of the view's flags and the frame number, through both
/// blocks, to the last store of the previous-frame matrix, so a match is that routine and no other. Its only wildcard is the
/// four-byte distance of a call, which a rebuild moves. Every other byte is an opcode, a register or a field offset.
/// Pure: it scans and rewrites byte arrays. Parsing and searching are <see cref="ClipBudgetSignature"/>'s.
/// </summary>
internal static class MotionMatrixFixSignature
{
    internal const string ModuleName = SkeletonBufferSignature.ModuleName;

    /// <summary><c>movzx r14d, byte [rdi+1BE8h]; mov esi, [rax+28Ch]</c>: the view's flags and the frame number.</summary>
    private const string Before = "44 0F B6 B7 E8 1B 00 00 8B B0 8C 02 00 00";

    /// <summary>In every view: new when a reset was asked for (<c>cl</c> bit 0) or the stamp is neither this frame nor the last one.</summary>
    private const string OriginalNewTest =
        "F6 C1 01 75 15 8B 93 D0 01 00 00 3B D6 74 07 8D 46 FF 3B D0 75 04 33 C0 EB 02 B0 01";

    /// <summary>
    /// <c>mov eax, esi; sub eax, [rbx+1D0h]; cmp eax, 1; seta al; or al, cl; test r14b, 20h; jne +6; xor eax, eax; nop</c>: the same
    /// answer in a view with flag 0x20, and "not new" in every other view.
    /// </summary>
    private const string ReplacementNewTest =
        "8B C6 2B 83 D0 01 00 00 83 F8 01 0F 97 C0 0A C1 41 F6 C6 20 75 06 33 C0 0F 1F 40 00";

    private const string Between =
        "0F 28 75 B0 80 E1 FE 0F 28 7D A0 0A C8 44 0F 28 45 90 44 0F 28 4D 80 88 8B FD 00 00 00 41 80 E6 20 74 23 F6 C1 01 74 1E " +
        "44 0F 11 8B 60 01 00 00 44 0F 11 83 70 01 00 00 0F 11 BB 80 01 00 00 0F 11 B3 90 01 00 00 " +
        "4D 8B CC 4C 89 7C 24 20 4C 8D 45 80 48 8B D3 48 8B CF E8 ?? ?? ?? ?? 80 A3 FD 00 00 00 FE";

    /// <summary><c>mov [rbx+1D0h], esi; test r14b, r14b; je +1Eh</c>: every view stamps, then only flag 0x20 stores the matrix.</summary>
    private const string OriginalStamp = "89 B3 D0 01 00 00 45 84 F6 74 1E";

    /// <summary><c>test r14b, r14b; je +24h; mov [rbx+1D0h], esi</c>: the same three instructions, the stamp last. Both jumps end at the same address.</summary>
    private const string ReplacementStamp = "45 84 F6 74 24 89 B3 D0 01 00 00";

    private const string After =
        "44 0F 11 8B 60 01 00 00 44 0F 11 83 70 01 00 00 0F 11 BB 80 01 00 00 0F 11 B3 90 01 00 00";

    internal const string Pattern =
        Before + " " + OriginalNewTest + " " + Between + " " + OriginalStamp + " " + After;

    /// <summary>The same routine with both blocks changed: what another module's identical fix leaves.</summary>
    internal const string ChangedPattern =
        Before + " " + ReplacementNewTest + " " + Between + " " + ReplacementStamp + " " + After;

    private static readonly int SiteOffset = Parse(Before).Length;

    /// <summary>From the first byte of the "new" test to the last byte of the stamp block: what one write replaces.</summary>
    internal static readonly int SiteLength = Parse(OriginalNewTest + " " + Between + " " + OriginalStamp).Length;

    internal static int[] Parse(string pattern) => ClipBudgetSignature.Parse(pattern);

    /// <summary>
    /// Scans <paramref name="text"/> (the module's code, mapped at <paramref name="textRva"/>). The site is set only for
    /// exactly one match. The changed byte order is searched for only when the original matched nowhere.
    /// </summary>
    internal static MotionMatrixFixMatch Resolve(byte[] text, int textRva) =>
        Resolve(text, textRva, SignatureScanSession.Disabled);

    /// <summary>The same search, answering from <paramref name="scan"/>'s address cache where the bytes at a remembered address still match.</summary>
    internal static MotionMatrixFixMatch Resolve(byte[] text, int textRva, SignatureScanSession scan)
    {
        var found = scan.Find("motionmatrix.stamp", text, Parse(Pattern), 2);
        if (found.Count != 1)
        {
            var changed = found.Count == 0 ? scan.FindPlain(text, Parse(ChangedPattern), 2).Count : 0;
            return new MotionMatrixFixMatch(found.Count, 0, Array.Empty<byte>(), changed);
        }
        var site = new byte[SiteLength];
        Array.Copy(text, found[0] + SiteOffset, site, 0, site.Length);
        return new MotionMatrixFixMatch(1, textRva + found[0] + SiteOffset, site, 0);
    }

    /// <summary>The site's bytes with both blocks changed and everything between them, the call's distance included, as it was.</summary>
    internal static byte[] Rewrite(byte[] site)
    {
        var changed = (byte[])site.Clone();
        var stamp = ToBytes(ReplacementStamp);
        ToBytes(ReplacementNewTest).CopyTo(changed, 0);
        stamp.CopyTo(changed, changed.Length - stamp.Length);
        return changed;
    }

    private static byte[] ToBytes(string hex) => Array.ConvertAll(Parse(hex), b => (byte)b);
}

/// <summary>What <see cref="MotionMatrixFixSignature.Resolve(byte[], int)"/> found: the match counts and, for one match, the site.</summary>
internal sealed class MotionMatrixFixMatch
{
    internal MotionMatrixFixMatch(int matchCount, int siteRva, byte[] siteBytes, int changedMatchCount)
    {
        MatchCount = matchCount;
        SiteRva = siteRva;
        SiteBytes = siteBytes;
        ChangedMatchCount = changedMatchCount;
    }

    internal int MatchCount { get; }

    /// <summary>The RVA of the first byte of the "new" test; 0 unless the pattern matched exactly once.</summary>
    internal int SiteRva { get; }

    /// <summary>The engine's own bytes of the site, as scanned; empty unless the pattern matched exactly once.</summary>
    internal byte[] SiteBytes { get; }

    /// <summary>How many times the changed byte order was found; searched only when <see cref="MatchCount"/> is 0.</summary>
    internal int ChangedMatchCount { get; }
}
