using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.MissionPerf.AnimMemory;
using TAOM.Features.MotionMatrixFix;
using TAOM.Tests.Features.MissionPerf.AnimMemory;

namespace TAOM.Tests.Features.MotionMatrixFix;

/// <summary>
/// The signature on synthetic code: one match gives the site and its scanned bytes, none or two give no address, a single
/// changed byte anywhere outside the four wildcard bytes is a miss, a change inside the four wildcard bytes still matches,
/// Rewrite replaces only the two changed blocks and leaves the rest untouched, and the changed shape is recognised as
/// another module's work without being searched when the original already matched.
/// </summary>
[TestClass]
public class MotionMatrixFixSignatureTests
{
    private const int TextRva = 0x1000;

    [TestMethod]
    public void Resolve_PatternOnce_ReturnsOneMatchAtTheNewTestWithTheSiteBytes()
    {
        var result = MotionMatrixFixSignature.Resolve(
            MotionMatrixFixBytes.TextWith(MotionMatrixFixBytes.OriginalPatternBlock(), 0x40), TextRva);

        Assert.AreEqual(1, result.MatchCount);
        Assert.AreEqual(TextRva + 0x40 + MotionMatrixFixBytes.Before.Length, result.SiteRva);
        Assert.AreEqual(0, result.ChangedMatchCount);
        CollectionAssert.AreEqual(MotionMatrixFixBytes.OriginalSite(), result.SiteBytes);
    }

    [TestMethod]
    public void Resolve_NoPattern_ReturnsZeroMatchesAndNoAddress()
    {
        var result = MotionMatrixFixSignature.Resolve(MotionMatrixFixBytes.TextWith(new byte[] { 0x90 }), TextRva);

        Assert.AreEqual(0, result.MatchCount);
        Assert.AreEqual(0, result.SiteRva);
        Assert.AreEqual(0, result.SiteBytes.Length);
        Assert.AreEqual(0, result.ChangedMatchCount);
    }

    [TestMethod]
    public void Resolve_PatternTwice_ReturnsTwoMatchesAndNoAddress()
    {
        var result = MotionMatrixFixSignature.Resolve(
            MotionMatrixFixBytes.TextWith(MotionMatrixFixBytes.OriginalPatternBlock(), 0x40, 0x200), TextRva);

        Assert.AreEqual(2, result.MatchCount);
        Assert.AreEqual(0, result.SiteRva, "an ambiguous site must give no address to write to");
        Assert.AreEqual(0, result.SiteBytes.Length);
    }

    [TestMethod]
    public void Resolve_PatternAtTheEndOfCode_IsFound()
    {
        var block = MotionMatrixFixBytes.OriginalPatternBlock();
        var text = new byte[0x80 + block.Length];
        Array.Copy(block, 0, text, 0x80, block.Length);

        Assert.AreEqual(1, MotionMatrixFixSignature.Resolve(text, TextRva).MatchCount);
    }

    [TestMethod]
    public void Resolve_AnyFixedByteChanged_IsAMiss_AndAnyWildcardByteChanged_StillMatches()
    {
        var block = MotionMatrixFixBytes.OriginalPatternBlock();
        var wildcardStart = MotionMatrixFixBytes.CallDisplacementOffsetInPattern;
        var wildcardEnd = wildcardStart + 4;

        for (var i = 0; i < block.Length; i++)
        {
            var near = (byte[])block.Clone();
            near[i] ^= 0x01;

            var result = MotionMatrixFixSignature.Resolve(MotionMatrixFixBytes.TextWith(near, 0x40), TextRva);

            if (i >= wildcardStart && i < wildcardEnd)
            {
                Assert.AreEqual(1, result.MatchCount, "wildcard byte " + i + " must still match");
                Assert.AreEqual(TextRva + 0x40 + MotionMatrixFixBytes.Before.Length, result.SiteRva, "wildcard byte " + i);
                Assert.AreEqual(near[i], result.SiteBytes[i - MotionMatrixFixBytes.Before.Length], "scanned wildcard byte " + i);
            }
            else
            {
                Assert.AreEqual(0, result.MatchCount, "a change at fixed byte " + i + " of the pattern still matched");
                Assert.AreEqual(0, result.SiteRva, "fixed byte " + i);
            }
        }
    }

    [TestMethod]
    public void Resolve_SiteAloneWithoutNeighbours_IsNotAMatch()
    {
        Assert.AreEqual(0, MotionMatrixFixSignature.Resolve(
            MotionMatrixFixBytes.TextWith(MotionMatrixFixBytes.OriginalSite(), 0x40), TextRva).MatchCount);
    }

    [TestMethod]
    public void Resolve_FunctionMovedToAnotherOffset_StillMatchesAtTheNewAddress()
    {
        var block = MotionMatrixFixBytes.OriginalPatternBlock();
        var a = MotionMatrixFixSignature.Resolve(MotionMatrixFixBytes.TextWith(block, 0x40), TextRva);
        var b = MotionMatrixFixSignature.Resolve(MotionMatrixFixBytes.TextWith(block, 0x2F3), TextRva + 0x30);

        Assert.AreEqual(1, a.MatchCount);
        Assert.AreEqual(1, b.MatchCount);
        Assert.AreEqual(TextRva + 0x30 + 0x2F3 + MotionMatrixFixBytes.Before.Length, b.SiteRva);
    }

    [TestMethod]
    public void Resolve_ChangedShapeAlreadyThere_IsReportedAsChangedAndNotAsAMatch()
    {
        var result = MotionMatrixFixSignature.Resolve(
            MotionMatrixFixBytes.TextWith(MotionMatrixFixBytes.ChangedPatternBlock(new byte[] { 0x99, 0x88, 0x77, 0x66 }), 0x40),
            TextRva);

        Assert.AreEqual(0, result.MatchCount);
        Assert.AreEqual(1, result.ChangedMatchCount);
        Assert.AreEqual(0, result.SiteRva);
        Assert.AreEqual(0, result.SiteBytes.Length);
    }

    [TestMethod]
    public void Resolve_OriginalAndChangedBothPresent_DoesNotSearchChangedShapeAndKeepsCachePathCached()
    {
        var text = MotionMatrixFixBytes.TextWith(MotionMatrixFixBytes.OriginalPatternBlock(), 0x40);
        var changed = MotionMatrixFixBytes.ChangedPatternBlock();
        Array.Copy(changed, 0, text, 0x200, changed.Length);

        var uncached = MotionMatrixFixSignature.Resolve(text, TextRva);
        Assert.AreEqual(1, uncached.MatchCount);
        Assert.AreEqual(0, uncached.ChangedMatchCount, "changed shape must not be searched when the original matched");

        string? stored = null;
        var cacheFile = Substitute.For<IEngineSignatureCacheAdapter>();
        cacheFile.ModuleFileStamp(Arg.Any<string>()).Returns("14219104|2026-11-10");
        cacheFile.ReadCache(Arg.Any<int>()).Returns(_ => stored);
        cacheFile.When(a => a.WriteCache(Arg.Any<string>())).Do(call => stored = call.Arg<string>());
        var cache = new EngineSignatureCache(cacheFile, Substitute.For<IModLogger>());
        var headers = SyntheticNativeImage.Headers((".text", TextRva, text.Length));

        var first = cache.Begin(MotionMatrixFixSignature.ModuleName, headers, TextRva, text.Length);
        MotionMatrixFixSignature.Resolve(text, TextRva, first);
        first.Complete();

        var second = cache.Begin(MotionMatrixFixSignature.ModuleName, headers, TextRva, text.Length);
        var cached = MotionMatrixFixSignature.Resolve(text, TextRva, second);

        Assert.AreEqual(1, cached.MatchCount);
        Assert.AreEqual(0, cached.ChangedMatchCount);
        Assert.AreEqual("cached", second.Path, "a cache hit must not trigger a plain scan for the changed shape");
    }

    [TestMethod]
    public void Resolve_ChangedShapeWithOtherNeighbours_IsNotCountedAsChanged()
    {
        var other = MotionMatrixFixBytes.Before.Concat(MotionMatrixFixBytes.ReplacementSite()).Concat(new byte[] { 0x90 }).ToArray();

        Assert.AreEqual(0, MotionMatrixFixSignature.Resolve(MotionMatrixFixBytes.TextWith(other, 0x40), TextRva).ChangedMatchCount);
    }

    [TestMethod]
    public void PatternAndSite_HaveTheExpectedLengths()
    {
        Assert.AreEqual(139, MotionMatrixFixSignature.SiteLength);
        Assert.AreEqual(183, MotionMatrixFixSignature.Parse(MotionMatrixFixSignature.Pattern).Length);
        Assert.AreEqual(183, MotionMatrixFixSignature.Parse(MotionMatrixFixSignature.ChangedPattern).Length);
    }

    [TestMethod]
    public void Rewrite_ChangesOnlyTheTwoBlocksAndPreservesEverythingBetweenThemAndInput()
    {
        var callDisplacement = new byte[] { 0xAA, 0xBB, 0xCC, 0xDD };
        var site = MotionMatrixFixBytes.OriginalSite(callDisplacement);
        var snapshot = (byte[])site.Clone();

        var rewritten = MotionMatrixFixSignature.Rewrite(site);

        CollectionAssert.AreEqual(snapshot, site, "Rewrite must not mutate the scanned site array");
        CollectionAssert.AreEqual(MotionMatrixFixBytes.ReplacementSite(callDisplacement), rewritten);
        CollectionAssert.AreEqual(
            site.Skip(MotionMatrixFixBytes.OriginalNewTest.Length).Take(MotionMatrixFixBytes.Between.Length).ToArray(),
            rewritten.Skip(MotionMatrixFixBytes.ReplacementNewTest.Length).Take(MotionMatrixFixBytes.Between.Length).ToArray(),
            "the 100 bytes between the two blocks, including the call distance, must be preserved");
    }

    [TestMethod]
    public void Rewrite_StampBlock_IsTheTestAndJumpMovedBeforeTheStoreWithTheJumpSixLonger()
    {
        var original = MotionMatrixFixBytes.OriginalSite().Skip(MotionMatrixFixBytes.StampOffsetInSite).ToArray();
        var replacement = MotionMatrixFixSignature.Rewrite(MotionMatrixFixBytes.OriginalSite())
            .Skip(MotionMatrixFixBytes.StampOffsetInSite).ToArray();

        CollectionAssert.AreEqual(original.Skip(6).Take(3).ToArray(), replacement.Take(3).ToArray(), "test r14b, r14b");
        Assert.AreEqual(0x74, replacement[3], "je rel8");
        Assert.AreEqual(original[10] + 6, replacement[4], "the jump passes the 6-byte store as well");
        CollectionAssert.AreEqual(original.Take(6).ToArray(), replacement.Skip(5).ToArray(), "mov [rbx+1D0h], esi");
    }
}
