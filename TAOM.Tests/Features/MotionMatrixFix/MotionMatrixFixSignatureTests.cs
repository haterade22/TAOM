using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.MotionMatrixFix;

namespace TAOM.Tests.Features.MotionMatrixFix;

/// <summary>
/// The signature on synthetic code: one match gives the site, none or two give no address, a single changed byte in any
/// part of the pattern is a miss, and the new byte order is recognised as another module's work, never as a match.
/// The bytes here are typed out from the v1.5.7 file, not read from the production constants.
/// </summary>
[TestClass]
public class MotionMatrixFixSignatureTests
{
    private const int TextRva = 0x1000;

    private static readonly byte[] Before = { 0x80, 0xA3, 0xFD, 0x00, 0x00, 0x00, 0xFE };

    private static readonly byte[] Original =
    {
        0x89, 0xB3, 0xD0, 0x01, 0x00, 0x00, 0x45, 0x84, 0xF6, 0x74, 0x1E,
    };

    private static readonly byte[] Changed =
    {
        0x45, 0x84, 0xF6, 0x74, 0x24, 0x89, 0xB3, 0xD0, 0x01, 0x00, 0x00,
    };

    private static readonly byte[] After =
    {
        0x44, 0x0F, 0x11, 0x8B, 0x60, 0x01, 0x00, 0x00,
        0x44, 0x0F, 0x11, 0x83, 0x70, 0x01, 0x00, 0x00,
        0x0F, 0x11, 0xBB, 0x80, 0x01, 0x00, 0x00,
        0x0F, 0x11, 0xB3, 0x90, 0x01, 0x00, 0x00,
    };

    private static byte[] Site(byte[] site) => Before.Concat(site).Concat(After).ToArray();

    private static byte[] TextWith(byte[] block, params int[] offsets)
    {
        var text = new byte[0x400];
        for (var i = 0; i < text.Length; i++) text[i] = 0xCC;
        foreach (var offset in offsets)
            Array.Copy(block, 0, text, offset, block.Length);
        return text;
    }

    [TestMethod]
    public void Resolve_PatternOnce_ReturnsOneMatchAtTheElevenBytes()
    {
        var result = MotionMatrixFixSignature.Resolve(TextWith(Site(Original), 0x40), TextRva);

        Assert.AreEqual(1, result.MatchCount);
        Assert.AreEqual(TextRva + 0x40 + Before.Length, result.SiteRva);
        Assert.AreEqual(0, result.ChangedMatchCount);
    }

    [TestMethod]
    public void Resolve_NoPattern_ReturnsZeroMatchesAndNoAddress()
    {
        var result = MotionMatrixFixSignature.Resolve(TextWith(new byte[] { 0x90 }), TextRva);

        Assert.AreEqual(0, result.MatchCount);
        Assert.AreEqual(0, result.SiteRva);
        Assert.AreEqual(0, result.ChangedMatchCount);
    }

    [TestMethod]
    public void Resolve_PatternTwice_ReturnsTwoMatchesAndNoAddress()
    {
        var result = MotionMatrixFixSignature.Resolve(TextWith(Site(Original), 0x40, 0x200), TextRva);

        Assert.AreEqual(2, result.MatchCount);
        Assert.AreEqual(0, result.SiteRva, "an ambiguous site must give no address to write to");
    }

    [TestMethod]
    public void Resolve_PatternAtTheEndOfCode_IsFound()
    {
        var block = Site(Original);
        var text = new byte[0x80 + block.Length];
        Array.Copy(block, 0, text, 0x80, block.Length);

        Assert.AreEqual(1, MotionMatrixFixSignature.Resolve(text, TextRva).MatchCount);
    }

    [TestMethod]
    public void Resolve_AnyOneByteOfThePatternChanged_IsNotAMatch()
    {
        var block = Site(Original);
        for (var i = 0; i < block.Length; i++)
        {
            var near = (byte[])block.Clone();
            near[i] ^= 0x01;

            var result = MotionMatrixFixSignature.Resolve(TextWith(near, 0x40), TextRva);

            Assert.AreEqual(0, result.MatchCount, "a change at byte " + i + " of the pattern still matched");
            Assert.AreEqual(0, result.SiteRva, "byte " + i);
        }
    }

    [TestMethod]
    public void Resolve_ElevenBytesAloneWithoutTheirNeighbours_IsNotAMatch()
    {
        Assert.AreEqual(0, MotionMatrixFixSignature.Resolve(TextWith(Original, 0x40), TextRva).MatchCount);
    }

    [TestMethod]
    public void Resolve_FunctionMovedToAnotherOffset_StillMatchesAtTheNewAddress()
    {
        var a = MotionMatrixFixSignature.Resolve(TextWith(Site(Original), 0x40), TextRva);
        var b = MotionMatrixFixSignature.Resolve(TextWith(Site(Original), 0x2F3), TextRva + 0x30);

        Assert.AreEqual(1, a.MatchCount);
        Assert.AreEqual(1, b.MatchCount);
        Assert.AreEqual(TextRva + 0x30 + 0x2F3 + Before.Length, b.SiteRva);
    }

    [TestMethod]
    public void Resolve_NewByteOrderAlreadyThere_IsReportedAsChangedAndNotAsAMatch()
    {
        var result = MotionMatrixFixSignature.Resolve(TextWith(Site(Changed), 0x40), TextRva);

        Assert.AreEqual(0, result.MatchCount);
        Assert.AreEqual(1, result.ChangedMatchCount);
        Assert.AreEqual(0, result.SiteRva);
    }

    [TestMethod]
    public void Resolve_OriginalPresent_DoesNotLookForTheChangedShape()
    {
        var result = MotionMatrixFixSignature.Resolve(TextWith(Site(Original), 0x40), TextRva);

        Assert.AreEqual(0, result.ChangedMatchCount);
    }

    [TestMethod]
    public void Resolve_NewByteOrderWithOtherNeighbours_IsNotCountedAsChanged()
    {
        var other = Before.Concat(Changed).Concat(new byte[] { 0x90 }).ToArray();

        Assert.AreEqual(0, MotionMatrixFixSignature.Resolve(TextWith(other, 0x40), TextRva).ChangedMatchCount);
    }

    [TestMethod]
    public void Bytes_OriginalAndReplacement_AreTheElevenBytesOfTheReport()
    {
        CollectionAssert.AreEqual(Original, MotionMatrixFixSignature.OriginalBytes);
        CollectionAssert.AreEqual(Changed, MotionMatrixFixSignature.ReplacementBytes);
        Assert.AreEqual(11, MotionMatrixFixSignature.SiteLength);
    }

    [TestMethod]
    public void Bytes_Replacement_IsTheTestAndJumpMovedBeforeTheStoreWithTheJumpSixLonger()
    {
        var original = MotionMatrixFixSignature.OriginalBytes;
        var replacement = MotionMatrixFixSignature.ReplacementBytes;

        CollectionAssert.AreEqual(original.Skip(6).Take(3).ToArray(), replacement.Take(3).ToArray(), "test r14b, r14b");
        Assert.AreEqual(0x74, replacement[3], "je rel8");
        Assert.AreEqual(original[10] + 6, replacement[4], "the jump passes the 6-byte store as well");
        CollectionAssert.AreEqual(original.Take(6).ToArray(), replacement.Skip(5).ToArray(), "mov [rbx+1D0h], esi");
    }
}
