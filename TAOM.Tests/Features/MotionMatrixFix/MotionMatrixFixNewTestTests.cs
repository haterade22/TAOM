using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.MotionMatrixFix;

namespace TAOM.Tests.Features.MotionMatrixFix;

/// <summary>
/// Executes the 28-byte "new" test block before and after the rewrite in a small exact-encoding interpreter.
/// Compares the resulting mesh flag byte after the engine's own <c>and cl, 0FEh; or cl, al</c> sequence across
/// all 256 flag-byte values, view flags with and without 0x20, and normal plus wrapped frame numbers and ages.
/// </summary>
[TestClass]
public class MotionMatrixFixNewTestTests
{
    private const int MeshStampOffset = 0x1D0;

    [TestMethod]
    public void ReplacementNewTest_MatchesOriginalWithFlag0x20_AndSetsNotNewWithoutIt()
    {
        var original = MotionMatrixFixBytes.OriginalNewTest;
        var replacement = MotionMatrixFixSignature.Rewrite(MotionMatrixFixBytes.OriginalSite())
            .Take(MotionMatrixFixBytes.OriginalNewTest.Length).ToArray();
        CollectionAssert.AreEqual(MotionMatrixFixBytes.ReplacementNewTest, replacement);

        var frames = new[] { 100u, 0u, 1u, 0xFFFFFFFFu };
        var ages = new[] { 0u, 1u, 2u, 0xFFFFFFFFu };
        var viewFlags = new byte[] { 0x00, 0x01, 0xDF, 0x20, 0x21, 0xFF };

        foreach (var frame in frames)
        foreach (var age in ages)
        {
            var stamp = unchecked(frame - age);
            foreach (var r14b in viewFlags)
            for (var cl = 0; cl <= 255; cl++)
            {
                var oldAl = NewTestInterpreter.Run(original, (byte)cl, frame, stamp, r14b);
                var newAl = NewTestInterpreter.Run(replacement, (byte)cl, frame, stamp, r14b);
                var oldResult = (byte)((cl & 0xFE) | oldAl);
                var newResult = (byte)((cl & 0xFE) | newAl);

                if ((r14b & 0x20) != 0)
                {
                    Assert.AreEqual(oldResult, newResult,
                        $"flag 0x20 mismatch: frame=0x{frame:X} age=0x{age:X} r14b=0x{r14b:X2} cl=0x{cl:X2}");
                }
                else
                {
                    Assert.AreEqual((byte)(cl & 0xFE), newResult,
                        $"non-0x20 view must clear bit 0: frame=0x{frame:X} age=0x{age:X} r14b=0x{r14b:X2} cl=0x{cl:X2}");
                }
            }
        }
    }

    [TestMethod]
    public void Interpreter_UnknownEncoding_Fails()
    {
        Assert.ThrowsException<AssertFailedException>(() =>
            NewTestInterpreter.Run(new byte[] { 0x90 }, 0, 0, 0, 0x20));
    }

    private static class NewTestInterpreter
    {
        internal static byte Run(byte[] code, byte cl, uint esiFrame, uint meshStamp, byte r14b)
        {
            var eax = 0x555555AAu;
            var edx = 0xAAAAAAAAu;
            var zf = false;
            var cf = false;
            var ip = 0;
            var steps = 0;

            while (ip < code.Length)
            {
                Assert.IsTrue(++steps <= 64, "block did not terminate");

                if (IsTestClImm8(code, ip))
                {
                    zf = (cl & code[ip + 2]) == 0;
                    cf = false;
                    ip += 3;
                }
                else if (IsJneRel8(code, ip))
                {
                    ip = !zf ? ip + 2 + (sbyte)code[ip + 1] : ip + 2;
                }
                else if (IsJeRel8(code, ip))
                {
                    ip = zf ? ip + 2 + (sbyte)code[ip + 1] : ip + 2;
                }
                else if (IsJmpRel8(code, ip))
                {
                    ip = ip + 2 + (sbyte)code[ip + 1];
                }
                else if (IsMovEdxFromRbxDisp32(code, ip))
                {
                    Assert.AreEqual(MeshStampOffset, BitConverter.ToInt32(code, ip + 2));
                    edx = meshStamp;
                    ip += 6;
                }
                else if (IsCmpEdxEsi(code, ip))
                {
                    zf = edx == esiFrame;
                    cf = edx < esiFrame;
                    ip += 2;
                }
                else if (IsLeaEaxFromRsiDisp8(code, ip))
                {
                    eax = unchecked(esiFrame + (uint)(sbyte)code[ip + 2]);
                    ip += 3;
                }
                else if (IsCmpEdxEax(code, ip))
                {
                    zf = edx == eax;
                    cf = edx < eax;
                    ip += 2;
                }
                else if (IsXorEaxEax(code, ip))
                {
                    eax = 0;
                    zf = true;
                    cf = false;
                    ip += 2;
                }
                else if (IsMovAlImm8(code, ip))
                {
                    eax = (eax & 0xFFFFFF00u) | code[ip + 1];
                    ip += 2;
                }
                else if (IsMovEaxEsi(code, ip))
                {
                    eax = esiFrame;
                    ip += 2;
                }
                else if (IsSubEaxFromRbxDisp32(code, ip))
                {
                    Assert.AreEqual(MeshStampOffset, BitConverter.ToInt32(code, ip + 2));
                    cf = eax < meshStamp;
                    eax = unchecked(eax - meshStamp);
                    zf = eax == 0;
                    ip += 6;
                }
                else if (IsCmpEaxSignExtendedImm8(code, ip))
                {
                    var rhs = unchecked((uint)(sbyte)code[ip + 2]);
                    zf = eax == rhs;
                    cf = eax < rhs;
                    ip += 3;
                }
                else if (IsSetaAl(code, ip))
                {
                    eax = (eax & 0xFFFFFF00u) | (!cf && !zf ? 1u : 0u);
                    ip += 3;
                }
                else if (IsOrAlCl(code, ip))
                {
                    var low = (byte)((eax & 0xFFu) | cl);
                    eax = (eax & 0xFFFFFF00u) | low;
                    zf = low == 0;
                    cf = false;
                    ip += 2;
                }
                else if (IsTestR14bImm8(code, ip))
                {
                    zf = (r14b & code[ip + 3]) == 0;
                    cf = false;
                    ip += 4;
                }
                else if (IsNop4(code, ip))
                {
                    ip += 4;
                }
                else
                {
                    Assert.Fail("unknown encoding 0x" + code[ip].ToString("X2") + " at offset " + ip);
                }

                Assert.IsTrue(ip >= 0 && ip <= code.Length, "branch left the block to offset " + ip);
            }

            return (byte)(eax & 0xFFu);
        }

        private static bool IsTestClImm8(byte[] b, int ip) => ip + 3 <= b.Length && b[ip] == 0xF6 && b[ip + 1] == 0xC1;
        private static bool IsJneRel8(byte[] b, int ip) => ip + 2 <= b.Length && b[ip] == 0x75;
        private static bool IsJeRel8(byte[] b, int ip) => ip + 2 <= b.Length && b[ip] == 0x74;
        private static bool IsJmpRel8(byte[] b, int ip) => ip + 2 <= b.Length && b[ip] == 0xEB;
        private static bool IsMovEdxFromRbxDisp32(byte[] b, int ip) => ip + 6 <= b.Length && b[ip] == 0x8B && b[ip + 1] == 0x93;
        private static bool IsCmpEdxEsi(byte[] b, int ip) => ip + 2 <= b.Length && b[ip] == 0x3B && b[ip + 1] == 0xD6;
        private static bool IsLeaEaxFromRsiDisp8(byte[] b, int ip) => ip + 3 <= b.Length && b[ip] == 0x8D && b[ip + 1] == 0x46;
        private static bool IsCmpEdxEax(byte[] b, int ip) => ip + 2 <= b.Length && b[ip] == 0x3B && b[ip + 1] == 0xD0;
        private static bool IsXorEaxEax(byte[] b, int ip) => ip + 2 <= b.Length && b[ip] == 0x33 && b[ip + 1] == 0xC0;
        private static bool IsMovAlImm8(byte[] b, int ip) => ip + 2 <= b.Length && b[ip] == 0xB0;
        private static bool IsMovEaxEsi(byte[] b, int ip) => ip + 2 <= b.Length && b[ip] == 0x8B && b[ip + 1] == 0xC6;
        private static bool IsSubEaxFromRbxDisp32(byte[] b, int ip) => ip + 6 <= b.Length && b[ip] == 0x2B && b[ip + 1] == 0x83;
        private static bool IsCmpEaxSignExtendedImm8(byte[] b, int ip) => ip + 3 <= b.Length && b[ip] == 0x83 && b[ip + 1] == 0xF8;
        private static bool IsSetaAl(byte[] b, int ip) => ip + 3 <= b.Length && b[ip] == 0x0F && b[ip + 1] == 0x97 && b[ip + 2] == 0xC0;
        private static bool IsOrAlCl(byte[] b, int ip) => ip + 2 <= b.Length && b[ip] == 0x0A && b[ip + 1] == 0xC1;
        private static bool IsTestR14bImm8(byte[] b, int ip) => ip + 4 <= b.Length && b[ip] == 0x41 && b[ip + 1] == 0xF6 && b[ip + 2] == 0xC6;
        private static bool IsNop4(byte[] b, int ip) => ip + 4 <= b.Length && b[ip] == 0x0F && b[ip + 1] == 0x1F && b[ip + 2] == 0x40 && b[ip + 3] == 0x00;
    }
}
