using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Adapters;

namespace TAOM.Tests.Features.AgentCapacity;

/// <summary>The pure checks the thread barrier's window calls: range search, the call test, the chunk scan.</summary>
[TestClass]
public class NativeBarrierRulesTests
{
    private static readonly int[] Start = { 0x1000, 0x2000, 0x3000 };
    private static readonly int[] End = { 0x1100, 0x2200, 0x3050 };

    [DataTestMethod]
    [DataRow(0x1000, true)]
    [DataRow(0x10FF, true)]
    [DataRow(0x1100, false)]
    [DataRow(0x0FFF, false)]
    [DataRow(0x1800, false)]
    [DataRow(0x2000, true)]
    [DataRow(0x21FF, true)]
    [DataRow(0x2200, false)]
    [DataRow(0x304F, true)]
    [DataRow(0x3050, false)]
    [DataRow(0x9999, false)]
    [DataRow(int.MinValue, false)]
    [DataRow(int.MaxValue, false)]
    public void InRanges_HalfOpenRanges_StartInsideEndOutside(int rva, bool expected)
    {
        Assert.AreEqual(expected, NativeBarrierRules.InRanges(rva, Start, End));
    }

    [TestMethod]
    public void InRanges_EmptyList_IsAlwaysFalse()
    {
        Assert.IsFalse(NativeBarrierRules.InRanges(0x1000, new int[0], new int[0]));
    }

    [TestMethod]
    public void InRanges_SingleRange_Works()
    {
        Assert.IsTrue(NativeBarrierRules.InRanges(5, new[] { 5 }, new[] { 6 }));
        Assert.IsFalse(NativeBarrierRules.InRanges(6, new[] { 5 }, new[] { 6 }));
        Assert.IsFalse(NativeBarrierRules.InRanges(4, new[] { 5 }, new[] { 6 }));
    }

    private const int CodeBase = 0x1000;

    /// <summary>A code array of 0x100 filler bytes (0xCC) with <paramref name="bytes"/> placed so that they end at <paramref name="returnRva"/>.</summary>
    private static byte[] CodeEndingAt(int returnRva, params byte[] bytes)
    {
        var code = new byte[0x100];
        for (int i = 0; i < code.Length; i++)
            code[i] = 0xCC;
        Array.Copy(bytes, 0, code, returnRva - CodeBase - bytes.Length, bytes.Length);
        return code;
    }

    [DataTestMethod]
    [DataRow("E8 10 20 30 40")]
    [DataRow("FF D0")]
    [DataRow("41 FF D0")]
    [DataRow("FF 15 10 20 30 40")]
    [DataRow("FF 50 08")]
    [DataRow("FF 90 10 20 30 40")]
    [DataRow("FF 14 24")]
    [DataRow("41 FF 14 C7")]
    public void EndsWithCall_EachCallForm_IsAccepted(string hex)
    {
        var code = CodeEndingAt(CodeBase + 0x80, Bytes(hex));

        Assert.IsTrue(NativeBarrierRules.EndsWithCall(code, CodeBase, CodeBase + 0x80), hex);
    }

    [DataTestMethod]
    [DataRow("FF 20")]
    [DataRow("FF E0")]
    [DataRow("FF 25 10 20 30 40")]
    [DataRow("C3")]
    [DataRow("90 90")]
    [DataRow("E9 10 20 30 40")]
    public void EndsWithCall_JumpsReturnsAndPlainBytes_AreRejected(string hex)
    {
        var code = CodeEndingAt(CodeBase + 0x80, Bytes(hex));

        Assert.IsFalse(NativeBarrierRules.EndsWithCall(code, CodeBase, CodeBase + 0x80), hex);
    }

    [TestMethod]
    public void EndsWithCall_AllFillerBytes_IsRejected()
    {
        Assert.IsFalse(NativeBarrierRules.EndsWithCall(CodeEndingAt(CodeBase + 0x80), CodeBase, CodeBase + 0x80));
    }

    [TestMethod]
    public void EndsWithCall_NearTheStartOfTheCopy_DoesNotReadBeforeIt()
    {
        var code = new byte[0x20];

        Assert.IsFalse(NativeBarrierRules.EndsWithCall(code, CodeBase, CodeBase + 2));
        Assert.IsFalse(NativeBarrierRules.EndsWithCall(code, CodeBase, CodeBase));
        Assert.IsFalse(NativeBarrierRules.EndsWithCall(code, CodeBase, CodeBase - 1));
    }

    [TestMethod]
    public void EndsWithCall_AtTheStartOfTheCopyExactly_Works()
    {
        var code = new byte[0x20];
        code[0] = 0xE8;

        Assert.IsTrue(NativeBarrierRules.EndsWithCall(code, CodeBase, CodeBase + 5));
    }

    [TestMethod]
    public void EndsWithCall_ReturnAddressPastTheCopy_IsRejected()
    {
        Assert.IsFalse(NativeBarrierRules.EndsWithCall(new byte[0x20], CodeBase, CodeBase + 0x21));
    }

    private const long ModuleBase = 0x7FF600000000L;

    private static byte[] ChunkOf(params long[] qwords)
    {
        var chunk = new byte[qwords.Length * 8];
        for (int i = 0; i < qwords.Length; i++)
            Array.Copy(BitConverter.GetBytes(qwords[i]), 0, chunk, i * 8, 8);
        return chunk;
    }

    private static byte[] CallCode()
    {
        // Calls end at 0x1010 and 0x2020; every other byte is filler.
        var code = new byte[0x3000 - CodeBase];
        for (int i = 0; i < code.Length; i++)
            code[i] = 0xCC;
        code[0x1010 - 5 - CodeBase] = 0xE8;
        code[0x2020 - 2 - CodeBase] = 0xFF;
        code[0x2020 - 1 - CodeBase] = 0xD0;
        return code;
    }

    [TestMethod]
    public void FindReturnInto_CallShapedReturnInsideARange_ReturnsItsQwordIndex()
    {
        var chunk = ChunkOf(0, 7, ModuleBase + 0x1010, 99);

        Assert.AreEqual(2, NativeBarrierRules.FindReturnInto(chunk, chunk.Length, ModuleBase, Start, End, CallCode(), CodeBase));
    }

    [TestMethod]
    public void FindReturnInto_ReturnAddressAtTheLastQword_IsFound()
    {
        var chunk = ChunkOf(1, 2, 3, ModuleBase + 0x2020);

        Assert.AreEqual(3, NativeBarrierRules.FindReturnInto(chunk, chunk.Length, ModuleBase, Start, End, CallCode(), CodeBase));
    }

    [TestMethod]
    public void FindReturnInto_LengthShorterThanTheArray_IgnoresTheRest()
    {
        var chunk = ChunkOf(1, ModuleBase + 0x1010);

        Assert.AreEqual(-1, NativeBarrierRules.FindReturnInto(chunk, 8, ModuleBase, Start, End, CallCode(), CodeBase));
        Assert.AreEqual(1, NativeBarrierRules.FindReturnInto(chunk, 16, ModuleBase, Start, End, CallCode(), CodeBase));
    }

    [TestMethod]
    public void FindReturnInto_ValueInTheModuleButOutsideEveryRange_IsIgnored()
    {
        var chunk = ChunkOf(ModuleBase + 0x1500, ModuleBase + 0x2800, ModuleBase + 0x9000);

        Assert.AreEqual(-1, NativeBarrierRules.FindReturnInto(chunk, chunk.Length, ModuleBase, Start, End, CallCode(), CodeBase));
    }

    [TestMethod]
    public void FindReturnInto_RangeStartNotPrecededByACall_IsIgnored()
    {
        var chunk = ChunkOf(ModuleBase + 0x1000, ModuleBase + 0x2000, ModuleBase + 0x3000);

        Assert.AreEqual(-1, NativeBarrierRules.FindReturnInto(chunk, chunk.Length, ModuleBase, Start, End, CallCode(), CodeBase));
    }

    [TestMethod]
    public void FindReturnInto_ValuesOutsideTheModule_AreIgnored()
    {
        var chunk = ChunkOf(0x1010, long.MaxValue, long.MinValue, ModuleBase - 1, ModuleBase + 0x1010 + 0x100000000L, -1);

        Assert.AreEqual(-1, NativeBarrierRules.FindReturnInto(chunk, chunk.Length, ModuleBase, Start, End, CallCode(), CodeBase));
    }

    [TestMethod]
    public void FindReturnInto_FirstOfTwoHits_IsReturned()
    {
        var chunk = ChunkOf(ModuleBase + 0x2020, ModuleBase + 0x1010);

        Assert.AreEqual(0, NativeBarrierRules.FindReturnInto(chunk, chunk.Length, ModuleBase, Start, End, CallCode(), CodeBase));
    }

    [TestMethod]
    public void FindReturnInto_EmptyRanges_FindsNothing()
    {
        var chunk = ChunkOf(ModuleBase + 0x1010);

        Assert.AreEqual(-1, NativeBarrierRules.FindReturnInto(chunk, chunk.Length, ModuleBase, new int[0], new int[0], CallCode(), CodeBase));
    }

    [TestMethod]
    public void FindReturnInto_LengthNotAMultipleOfEight_ReadsWholeQwordsOnly()
    {
        var chunk = ChunkOf(5, ModuleBase + 0x1010);

        Assert.AreEqual(-1, NativeBarrierRules.FindReturnInto(chunk, 15, ModuleBase, Start, End, CallCode(), CodeBase));
    }

    private static byte[] Bytes(string hex)
    {
        var parts = hex.Split(' ');
        var r = new byte[parts.Length];
        for (int i = 0; i < r.Length; i++)
            r[i] = Convert.ToByte(parts[i], 16);
        return r;
    }
}
