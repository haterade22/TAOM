using System;

namespace TAOM.Adapters;

/// <summary>
/// The pure checks the thread barrier's window calls (docs/features/native-agent-capacity.md, "The call test"). Static,
/// allocation-free and exception-free for any input, because the window may not allocate, log or throw while other
/// threads are held. Tests call them directly.
/// </summary>
internal static class NativeBarrierRules
{
    private const int MaxCallLength = 7;

    /// <summary>True when <paramref name="rva"/> lies in one of the half-open ranges. The ranges are sorted and disjoint (binary search).</summary>
    internal static bool InRanges(int rva, int[] start, int[] end)
    {
        int lo = 0, hi = start.Length - 1;
        while (lo <= hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            if (rva < start[mid])
                hi = mid - 1;
            else if (rva >= end[mid])
                lo = mid + 1;
            else
                return true;
        }

        return false;
    }

    /// <summary>
    /// True when the code just before <paramref name="returnRva"/> is a call: <c>E8 rel32</c> at -5, or an <c>FF</c> byte at
    /// -2 to -7 whose next byte has reg field 2 (<c>call r/m64</c>, with or without a REX prefix). Over-inclusive on purpose:
    /// it never drops a true return address, and a false hit only costs a retry. <paramref name="code"/> starts at
    /// <paramref name="codeBaseRva"/>; bytes outside it count as no call.
    /// </summary>
    internal static bool EndsWithCall(byte[] code, int codeBaseRva, int returnRva)
    {
        long end = (long)returnRva - codeBaseRva;
        if (end < 0 || end > code.Length)
            return false;
        int e = (int)end;
        if (e >= 5 && code[e - 5] == 0xE8)
            return true;
        for (int back = 2; back <= MaxCallLength; back++)
        {
            int at = e - back;
            if (at < 0)
                break;
            if (code[at] == 0xFF && ((code[at + 1] >> 3) & 7) == 2)
                return true;
        }

        return false;
    }

    /// <summary>
    /// The index (in qwords) of the first 8-byte value in the first <paramref name="length"/> bytes of
    /// <paramref name="chunk"/> that is a return address into one of the ranges: it lies in a range and the code before it
    /// is a call. -1 when there is none. Whole qwords only.
    /// </summary>
    internal static int FindReturnInto(byte[] chunk, int length, long moduleBase, int[] start, int[] end,
        byte[] code, int codeBaseRva)
    {
        if (start.Length == 0)
            return -1;
        long low = moduleBase + start[0], high = moduleBase + end[end.Length - 1];
        int qwords = length >> 3;
        for (int i = 0; i < qwords; i++)
        {
            long v = BitConverter.ToInt64(chunk, i << 3);
            if (v < low || v >= high)
                continue;
            int rva = (int)(v - moduleBase);
            if (InRanges(rva, start, end) && EndsWithCall(code, codeBaseRva, rva))
                return i;
        }

        return -1;
    }
}
