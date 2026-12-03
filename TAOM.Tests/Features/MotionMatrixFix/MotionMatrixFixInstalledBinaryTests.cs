using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.MissionPerf.AnimMemory;
using TAOM.Features.MotionMatrixFix;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.MotionMatrixFix;

/// <summary>
/// Runs the motion matrix signature against the installed <c>TaleWorlds.Native.dll</c> FILE (never process memory). A
/// failure after an engine bump is the prompt to re-derive the pattern (docs/features/motion-matrix-fix.md, "After an
/// engine bump"); in the game the fix would write nothing and say why in one line.
/// </summary>
[TestClass]
[TestCategory("LiveInstall")]
[TestCategory("BindingVerification")]
public class MotionMatrixFixInstalledBinaryTests
{
    /// <summary>Verified site per client build, keyed by TaleWorlds.Native.dll file length. Add a row at every engine bump;
    /// an unlisted build is Inconclusive rather than a silent pass.</summary>
    private static readonly Dictionary<long, (string Build, int SiteRva, int JumpEndRva)> KnownBuilds =
        new Dictionary<long, (string, int, int)>
        {
            [14219104] = ("v1.5.7", 0x61DE4, 0x61E0D),
        };

    private static readonly byte[] OriginalSite = { 0x89, 0xB3, 0xD0, 0x01, 0x00, 0x00, 0x45, 0x84, 0xF6, 0x74, 0x1E };

    [TestMethod]
    public void InstalledNativeDll_Pattern_MatchesOnceAndNeverInTheChangedShape()
    {
        var image = LoadInstalled(out _);
        var result = Resolve(image, out _, out _);

        Assert.AreEqual(1, result.MatchCount, "the pattern must be unique in .text");
        Assert.AreEqual(0, result.ChangedMatchCount, "an unpatched file never holds the new byte order");
        Assert.AreNotEqual(0, result.SiteRva);
    }

    [TestMethod]
    public void InstalledNativeDll_KnownBuild_SiteIsTheVerifiedRvaWithTheEnginesOwnBytes()
    {
        var image = LoadInstalled(out var length);
        if (!KnownBuilds.TryGetValue(length, out var expected))
            Assert.Inconclusive($"TaleWorlds.Native.dll is {length} bytes, which matches no verified build; add its row to KnownBuilds at the engine bump.");

        var result = Resolve(image, out var text, out var rawText);

        Assert.AreEqual(expected.SiteRva, result.SiteRva, expected.Build);
        var at = result.SiteRva - text.VirtualAddress;
        var actual = new byte[OriginalSite.Length];
        Array.Copy(rawText, at, actual, 0, actual.Length);
        CollectionAssert.AreEqual(OriginalSite, actual, "the 11 bytes the fix replaces are the engine's, byte for byte");
    }

    [TestMethod]
    public void InstalledNativeDll_KnownBuild_BothJumpsEndAtTheSameAddress()
    {
        var image = LoadInstalled(out var length);
        if (!KnownBuilds.TryGetValue(length, out var expected))
            Assert.Inconclusive($"TaleWorlds.Native.dll is {length} bytes, which matches no verified build; add its row to KnownBuilds at the engine bump.");
        var result = Resolve(image, out var text, out var rawText);

        var before = MiniDecode.Run(SiteBytes(rawText, text, result), result.SiteRva);
        var after = MiniDecode.Run(MotionMatrixFixSignature.ReplacementBytes, result.SiteRva);

        Assert.AreEqual(expected.JumpEndRva, before.JumpTarget, "the engine's jump");
        Assert.AreEqual(expected.JumpEndRva, after.JumpTarget, "the new jump");
    }

    [TestMethod]
    public void InstalledNativeDll_NewBytes_DecodeToTheSameThreeInstructionsInTheNewOrder()
    {
        var image = LoadInstalled(out _);
        var result = Resolve(image, out var text, out var rawText);

        var before = MiniDecode.Run(SiteBytes(rawText, text, result), result.SiteRva);
        var after = MiniDecode.Run(MotionMatrixFixSignature.ReplacementBytes, result.SiteRva);

        CollectionAssert.AreEqual(new[] { "mov [rbx+0x1D0],esi", "test r14b,r14b", "je" }, before.Instructions);
        CollectionAssert.AreEqual(new[] { "test r14b,r14b", "je", "mov [rbx+0x1D0],esi" }, after.Instructions);
    }

    private static byte[] SiteBytes(byte[] rawText, PeSection text, MotionMatrixFixMatch result)
    {
        var bytes = new byte[MotionMatrixFixSignature.SiteLength];
        Array.Copy(rawText, result.SiteRva - text.VirtualAddress, bytes, 0, bytes.Length);
        return bytes;
    }

    /// <summary>
    /// The new order puts a different byte at each address inside the 11, so a branch that lands inside them would break.
    /// No rel32 call or jump in the code targets such an address. Short jumps need a decoder and are not covered here.
    /// </summary>
    [TestMethod]
    public void InstalledNativeDll_NoLongBranchLandsInsideTheElevenBytes()
    {
        var image = LoadInstalled(out _);
        var result = Resolve(image, out var text, out var rawText);
        var first = result.SiteRva + 1;
        var last = result.SiteRva + MotionMatrixFixSignature.SiteLength - 1;
        var offenders = new List<string>();

        for (var i = 0; i < rawText.Length - 6; i++)
        {
            int opcodeLength;
            if (rawText[i] == 0xE8 || rawText[i] == 0xE9) opcodeLength = 1;
            else if (rawText[i] == 0x0F && rawText[i + 1] >= 0x80 && rawText[i + 1] <= 0x8F) opcodeLength = 2;
            else continue;
            var target = (long)text.VirtualAddress + i + opcodeLength + 4 + BitConverter.ToInt32(rawText, i + opcodeLength);
            if (target >= first && target <= last)
                offenders.Add("0x" + (text.VirtualAddress + i).ToString("X"));
        }

        CollectionAssert.AreEqual(new string[0], offenders, "long branches into the middle of the patched bytes: " + string.Join(", ", offenders));
    }

    private static byte[] LoadInstalled(out long length)
    {
        var dir = GameAssemblies.ResolveGameDir(
            Environment.GetEnvironmentVariable("BANNERLORD_OVERRIDE_DIR"),
            Environment.GetEnvironmentVariable("BANNERLORD_GAME_DIR"),
            GameAssemblies.BuiltGameFolder);
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            Assert.Inconclusive("No Bannerlord install folder resolved (BANNERLORD_OVERRIDE_DIR, BANNERLORD_GAME_DIR, built GameFolder).");
        var path = Path.Combine(dir!, "bin", "Win64_Shipping_Client", "TaleWorlds.Native.dll");
        if (!File.Exists(path))
            Assert.Inconclusive($"TaleWorlds.Native.dll not found at {path}.");
        var bytes = File.ReadAllBytes(path);
        length = bytes.LongLength;
        return bytes;
    }

    private static MotionMatrixFixMatch Resolve(byte[] image, out PeSection text, out byte[] rawText)
    {
        var headers = new byte[4096];
        Array.Copy(image, headers, Math.Min(headers.Length, image.Length));
        var sections = PeSectionTable.Parse(headers);
        Assert.IsNotNull(sections, "the installed DLL's PE headers did not parse");
        text = PeSectionTable.Find(sections!, ".text")!;
        Assert.IsNotNull(text);

        var rawLength = Math.Min(text.VirtualSize, text.SizeOfRawData);
        rawText = new byte[rawLength];
        Array.Copy(image, text.PointerToRawData, rawText, 0, rawLength);
        return MotionMatrixFixSignature.Resolve(rawText, text.VirtualAddress);
    }

    /// <summary>Reads exactly the three encodings of the site (a 32-bit store, a byte test, a short jump) and fails on any other byte.</summary>
    private static class MiniDecode
    {
        internal sealed class Decoded
        {
            internal string[] Instructions = Array.Empty<string>();
            internal int JumpTarget;
        }

        internal static Decoded Run(byte[] bytes, int startRva)
        {
            var result = new Decoded();
            var list = new List<string>();
            var at = 0;
            while (at < bytes.Length)
            {
                if (bytes[at] == 0x89 && bytes[at + 1] == 0xB3)
                {
                    // 89 /r with ModRM B3: mod 10 (disp32), reg 110 (esi), rm 011 (rbx).
                    list.Add("mov [rbx+0x" + BitConverter.ToInt32(bytes, at + 2).ToString("X") + "],esi");
                    at += 6;
                }
                else if (bytes[at] == 0x45 && bytes[at + 1] == 0x84 && bytes[at + 2] == 0xF6)
                {
                    // REX.RB, 84 /r, ModRM F6: mod 11, reg 110, rm 110: both r14b.
                    list.Add("test r14b,r14b");
                    at += 3;
                }
                else if (bytes[at] == 0x74)
                {
                    list.Add("je");
                    result.JumpTarget = startRva + at + 2 + (sbyte)bytes[at + 1];
                    at += 2;
                }
                else
                {
                    Assert.Fail("byte 0x" + bytes[at].ToString("X2") + " at offset " + at + " is not one of the three instructions of the site");
                }
            }
            result.Instructions = list.ToArray();
            return result;
        }
    }
}
