using System;
using System.Diagnostics;
using System.Runtime;
using TAOM.Adapters;
using static TAOM.Adapters.NativeCodeWriterNative;

namespace TAOM.Adapters;

public sealed partial class NativeCodeWriterAdapter
{
    /// <summary>Everything the window reads or writes: buffers made in Prepare, then the integers of one attempt.</summary>
    private sealed class State
    {
        public IntPtr Process;
        public long Base;
        public int RegionCount;
        public int[] RegionRva = Array.Empty<int>();
        public int[] RegionLength = Array.Empty<int>();
        public int[] RegionOffset = Array.Empty<int>();
        public byte[] Before = Array.Empty<byte>();
        public byte[] After = Array.Empty<byte>();
        public long BeforeAddress;
        public long AfterAddress;
        public byte[] Scratch = Array.Empty<byte>();
        public byte[] Chunk = Array.Empty<byte>();
        public int[] RangeStart = Array.Empty<int>();
        public int[] RangeEnd = Array.Empty<int>();
        public byte[] Code = Array.Empty<byte>();
        public int CodeBase;
        public long FlushAddress;
        public int FlushLength;
        public IntPtr[] Handles = Array.Empty<IntPtr>();
        public int[] Tids = Array.Empty<int>();
        public long[] Teb = Array.Empty<long>();
        public long Ctx;
        public long Tbi;
        public long Aux;
        public long BudgetTicks;

        /// <summary>One attempt.</summary>
        public long T0;
        public long Elapsed;
        public int Held;
        public int Reported;
        public int Passes;
        public NativeBarrierResult Result;
        public int BusyThreadId;
        public int BusyRva;
        public bool BusyOnStack;
        public int FirstFailedRva;
        public int Written;

        /// <summary>Set before the first write of an attempt: from then on a throw may leave a region half written.</summary>
        public bool WriteStarted;
        public long TebOfLastThread;
    }

    /// <summary>
    /// The code that runs while every other thread of the process is suspended. Rules (design: docs/features/
    /// native-agent-capacity.md, "What can freeze a managed suspender"): static methods only, so no interface or virtual
    /// dispatch; no allocation, no string, no boxing, no params, no LINQ, no lambda, no foreach over a non-array; no
    /// logging; no exception on purpose (memory goes through ReadProcessMemory and WriteProcessMemory, which return false
    /// instead of faulting, and every index was checked in Prepare); every thread this window suspended is resumed in one
    /// finally. Every method here is compiled by Prepare before the window opens, and every P/Invoke is bound.
    /// </summary>
    private static class Window
    {
        /// <summary>THREAD_SUSPEND_RESUME | THREAD_GET_CONTEXT | THREAD_QUERY_INFORMATION | SYNCHRONIZE</summary>
        internal const uint ThreadAccess = 0x2 | 0x8 | 0x40 | 0x100000;
        private const int StatusNoMoreEntries = unchecked((int)0x8000001A);
        private const uint SuspendFailed = 0xFFFFFFFF;

        /// <summary>x64 CONTEXT offsets and CONTEXT_CONTROL.</summary>
        internal const int ContextFlagsAt = 0x30;
        private const int ContextRspAt = 0x98;
        private const int ContextRipAt = 0xF8;
        internal const int ContextControl = 0x00100001;

        /// <summary>THREAD_BASIC_INFORMATION offsets; TEB StackBase and StackLimit.</summary>
        private const int InfoTebAt = 0x8;
        private const int InfoThreadIdAt = 0x18;
        internal const int InfoSize = 48;
        private const int TebStackAt = 0x8;

        internal static void Run(State s)
        {
            s.T0 = Stopwatch.GetTimestamp();
            s.Held = 0;
            s.Reported = 0;
            s.Passes = 0;
            s.BusyThreadId = 0;
            s.BusyRva = 0;
            s.BusyOnStack = false;
            s.FirstFailedRva = -1;
            s.Written = 0;
            s.WriteStarted = false;
            s.Result = NativeBarrierResult.NotPrepared;
            try
            {
                Open(s);
            }
            finally
            {
                ResumeAll(s);
            }

            s.Elapsed = Stopwatch.GetTimestamp() - s.T0;
        }

        private static void Open(State s)
        {
            if (GCSettings.LatencyMode != GCLatencyMode.NoGCRegion)
            {
                s.Result = NativeBarrierResult.GcRegionEnded;
                return;
            }

            if (Debugger.IsAttached)
            {
                s.Result = NativeBarrierResult.DebuggerAttached;
                return;
            }

            int self = (int)GetCurrentThreadId();
            if (Hold(s, self) && CheckHeldThreads(s) && CheckOwnStack(s, self) && !TimedOut(s))
                Apply(s);
        }

        private static bool Fail(State s, NativeBarrierResult result)
        {
            s.Result = result;
            return false;
        }

        private static bool TimedOut(State s)
        {
            if (Stopwatch.GetTimestamp() - s.T0 <= s.BudgetTicks)
                return false;
            s.Result = NativeBarrierResult.TimedOut;
            return true;
        }

        private static bool Busy(State s, int threadId, int rva, bool onStack)
        {
            s.BusyThreadId = threadId;
            s.BusyRva = rva;
            s.BusyOnStack = onStack;
            s.Result = NativeBarrierResult.Busy;
            return false;
        }

        /// <summary>Step 2: suspend every other thread; repeat while a pass finds new ones.</summary>
        private static bool Hold(State s, int self)
        {
            for (int pass = 1; pass <= MaxPasses; pass++)
            {
                s.Passes = pass;
                int added = 0;
                IntPtr cursor = IntPtr.Zero;
                bool cursorHeld = false;
                for (; ; )
                {
                    IntPtr next;
                    int status = NtGetNextThread(s.Process, cursor, ThreadAccess, 0, 0, out next);
                    if (cursor != IntPtr.Zero && !cursorHeld)
                        CloseHandle(cursor);
                    cursor = IntPtr.Zero;
                    cursorHeld = false;
                    if (status == StatusNoMoreEntries)
                        break;
                    if (status < 0)
                        return Fail(s, NativeBarrierResult.ThreadError);

                    cursor = next;
                    if (TimedOut(s))
                    {
                        CloseHandle(cursor);
                        return false;
                    }

                    int threadId = QueryThread(s, cursor);
                    if (threadId < 0)
                    {
                        CloseHandle(cursor);
                        return Fail(s, NativeBarrierResult.ThreadError);
                    }

                    if (threadId == self || IsHeld(s, threadId))
                        continue;
                    if (s.Held >= MaxThreads)
                    {
                        CloseHandle(cursor);
                        return Fail(s, NativeBarrierResult.TooManyThreads);
                    }

                    if (SuspendThread(cursor) == SuspendFailed)
                    {
                        if (WaitForSingleObject(cursor, 0) == 0)
                            continue;
                        CloseHandle(cursor);
                        return Fail(s, NativeBarrierResult.ThreadError);
                    }

                    s.Handles[s.Held] = cursor;
                    s.Tids[s.Held] = threadId;
                    s.Teb[s.Held] = s.TebOfLastThread;
                    s.Held++;
                    s.Reported = s.Held;
                    cursorHeld = true;
                    added++;
                }

                if (added == 0)
                    return true;
            }

            return Fail(s, NativeBarrierResult.ThreadError);
        }

        private static unsafe int QueryThread(State s, IntPtr handle)
        {
            if (NtQueryInformationThread(handle, 0, new IntPtr(s.Tbi), InfoSize, IntPtr.Zero) < 0)
                return -1;
            byte* info = (byte*)s.Tbi;
            s.TebOfLastThread = *(long*)(info + InfoTebAt);
            return (int)*(long*)(info + InfoThreadIdAt);
        }

        private static bool IsHeld(State s, int threadId)
        {
            for (int i = 0; i < s.Held; i++)
                if (s.Tids[i] == threadId)
                    return true;
            return false;
        }

        /// <summary>Step 3: no held thread may be inside a patched function or return into one.</summary>
        private static unsafe bool CheckHeldThreads(State s)
        {
            byte* ctx = (byte*)s.Ctx;
            for (int i = 0; i < s.Held; i++)
            {
                if (TimedOut(s))
                    return false;
                *(int*)(ctx + ContextFlagsAt) = ContextControl;
                if (GetThreadContext(s.Handles[i], new IntPtr(s.Ctx)) == 0)
                    return Fail(s, NativeBarrierResult.ThreadError);

                long rsp = *(long*)(ctx + ContextRspAt);
                long ripRva = *(long*)(ctx + ContextRipAt) - s.Base;
                if (ripRva >= 0 && ripRva <= int.MaxValue && NativeBarrierRules.InRanges((int)ripRva, s.RangeStart, s.RangeEnd))
                    return Busy(s, s.Tids[i], (int)ripRva, false);

                if (s.Teb[i] == 0 || ReadProcessMemoryTo(s.Process, new IntPtr(s.Teb[i] + TebStackAt), new IntPtr(s.Aux),
                        new IntPtr(16), IntPtr.Zero) == 0)
                    return Fail(s, NativeBarrierResult.ThreadError);
                long stackBase = *(long*)s.Aux;
                long stackLimit = *(long*)(s.Aux + 8);
                if (!(stackLimit <= rsp && rsp < stackBase))
                    return Fail(s, NativeBarrierResult.ThreadError);
                if (!ScanStack(s, rsp, stackBase, s.Tids[i]))
                    return false;
            }

            return true;
        }

        /// <summary>Step 4: the calling thread's own stack, from a local up to its high limit.</summary>
        private static unsafe bool CheckOwnStack(State s, int self)
        {
            IntPtr low, high;
            GetCurrentThreadStackLimits(out low, out high);
            int marker = 0;
            long sp = (long)&marker;
            if (!(sp >= (long)low && sp < (long)high))
                return Fail(s, NativeBarrierResult.ThreadError);
            return ScanStack(s, sp, (long)high, self);
        }

        /// <summary>A qword counts only when it lies in a patched function and the code before it is a call.</summary>
        private static bool ScanStack(State s, long from, long to, int threadId)
        {
            long address = (from + 7) & ~7L;
            while (address < to)
            {
                if (TimedOut(s))
                    return false;
                long remaining = to - address;
                int count = (remaining > ChunkSize ? ChunkSize : (int)remaining) & ~7;
                if (count <= 0)
                    break;
                if (ReadProcessMemory(s.Process, new IntPtr(address), s.Chunk, new IntPtr(count), IntPtr.Zero) == 0)
                    return Fail(s, NativeBarrierResult.ThreadError);
                int hit = NativeBarrierRules.FindReturnInto(s.Chunk, count, s.Base, s.RangeStart, s.RangeEnd, s.Code, s.CodeBase);
                if (hit >= 0)
                    return Busy(s, threadId, (int)(BitConverter.ToInt64(s.Chunk, hit << 3) - s.Base), true);
                address += count;
            }

            return true;
        }

        /// <summary>Steps 6 to 9: preflight again, write, verify, recover, flush.</summary>
        private static void Apply(State s)
        {
            for (int i = 0; i < s.RegionCount; i++)
            {
                if (!Matches(s, i, false))
                {
                    s.FirstFailedRva = s.RegionRva[i];
                    s.Result = NativeBarrierResult.PreflightChanged;
                    return;
                }
            }

            if (TimedOut(s))
                return;
            bool ok = true;
            s.WriteStarted = true;
            for (int i = 0; i < s.RegionCount; i++)
            {
                if (!WriteRegion(s, i, true))
                {
                    NoteFailure(s, i);
                    ok = false;
                    break;
                }

                s.Written++;
            }

            if (ok)
                ok = VerifyAll(s, true);
            if (ok)
                s.Result = NativeBarrierResult.Written;
            else if (Rewrite(s, false))
                s.Result = NativeBarrierResult.RolledBack;
            else if (Rewrite(s, true))
                s.Result = NativeBarrierResult.RolledForward;
            else
                s.Result = NativeBarrierResult.Poisoned;

            if (s.FlushLength > 0)
                FlushInstructionCache(s.Process, new IntPtr(s.FlushAddress), new IntPtr(s.FlushLength));
        }

        private static void NoteFailure(State s, int region)
        {
            if (s.FirstFailedRva < 0)
                s.FirstFailedRva = s.RegionRva[region];
        }

        private static bool WriteRegion(State s, int region, bool toAfter)
        {
            long source = (toAfter ? s.AfterAddress : s.BeforeAddress) + s.RegionOffset[region];
            return WriteProcessMemory(s.Process, new IntPtr(s.Base + s.RegionRva[region]), new IntPtr(source),
                new IntPtr(s.RegionLength[region]), IntPtr.Zero) != 0;
        }

        /// <summary>True when the region in memory equals its Before bytes (or its After bytes). A failed read is no match.</summary>
        private static bool Matches(State s, int region, bool toAfter)
        {
            int length = s.RegionLength[region];
            if (ReadProcessMemory(s.Process, new IntPtr(s.Base + s.RegionRva[region]), s.Scratch, new IntPtr(length), IntPtr.Zero) == 0)
                return false;
            byte[] data = toAfter ? s.After : s.Before;
            int offset = s.RegionOffset[region];
            for (int k = 0; k < length; k++)
                if (s.Scratch[k] != data[offset + k])
                    return false;
            return true;
        }

        private static bool VerifyAll(State s, bool toAfter)
        {
            for (int i = 0; i < s.RegionCount; i++)
            {
                if (!Matches(s, i, toAfter))
                {
                    NoteFailure(s, i);
                    return false;
                }
            }

            return true;
        }

        /// <summary>Recovery: write the target bytes to every region that is not already equal to them, then verify all.</summary>
        private static bool Rewrite(State s, bool toAfter)
        {
            for (int i = 0; i < s.RegionCount; i++)
                if (!Matches(s, i, toAfter))
                    WriteRegion(s, i, toAfter);
            return VerifyAll(s, toAfter);
        }

        /// <summary>Step 10: one resume for each thread this attempt suspended, and every handle closed.</summary>
        private static void ResumeAll(State s)
        {
            s.Reported = s.Held;
            for (int i = 0; i < s.Held; i++)
            {
                ResumeThread(s.Handles[i]);
                CloseHandle(s.Handles[i]);
            }

            s.Held = 0;
        }
    }
}
