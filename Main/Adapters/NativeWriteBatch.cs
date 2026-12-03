using System;

namespace TAOM.Adapters;

/// <summary>
/// Plain data for one write batch (docs/features/native-agent-capacity.md). <c>AgentCapacityBatchBuilder</c> fills every
/// array; the adapter only reads them, copies them in <c>Prepare</c> and checks every index there, so the thread
/// barrier's window needs no check of its own.
/// </summary>
public sealed class NativeWriteBatch
{
    /// <summary>Base address of the loaded module.</summary>
    public long ModuleBase;

    /// <summary>One entry per region (an instruction or data row), ascending by RVA; <see cref="RegionOffset"/> indexes <see cref="Before"/> and <see cref="After"/>.</summary>
    public int[] RegionRva = Array.Empty<int>();

    public int[] RegionLength = Array.Empty<int>();
    public int[] RegionOffset = Array.Empty<int>();

    /// <summary>The bytes every region must hold now, and the bytes it holds after the write, each concatenated.</summary>
    public byte[] Before = Array.Empty<byte>();

    public byte[] After = Array.Empty<byte>();

    /// <summary>Absolute page starts that hold a field byte, ascending, and the protection each gets (0x40 in .text, 0x04 in .rdata).</summary>
    public long[] PageAddress = Array.Empty<long>();

    public uint[] PageProtection = Array.Empty<uint>();

    /// <summary>Sorted, non-overlapping, half-open RVAs of the patched functions.</summary>
    public int[] RangeStart = Array.Empty<int>();

    public int[] RangeEnd = Array.Empty<int>();

    /// <summary>The .text span that holds every .text region, for the instruction cache flush.</summary>
    public long FlushAddress;

    public int FlushLength;
}
