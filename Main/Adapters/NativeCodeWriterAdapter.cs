using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;

namespace TAOM.Adapters;

/// <summary>
/// Writes a <see cref="NativeWriteBatch"/> into the loaded engine module while every other thread is held
/// (docs/features/native-agent-capacity.md). This file is everything outside the window: validating the batch, buffers,
/// binding and compiling, the no-garbage-collection region, page protection and release. The window itself, the code that
/// runs while other threads are suspended, is <see cref="Window"/> in <c>NativeCodeWriterAdapter.Window.cs</c>.
///
/// <para>Why so much is done here: a thread suspended by the OS may hold the loader, JIT or heap lock, and a garbage
/// collection that starts while a managed thread is suspended never finishes. So <c>Prepare</c> binds every P/Invoke
/// (<c>Marshal.PrelinkAll</c>), compiles every window method (<c>RuntimeHelpers.PrepareMethod</c>), allocates every buffer,
/// checks every index, and only then opens a no-GC region; the window allocates nothing, logs nothing and throws nothing.</para>
/// </summary>
public sealed partial class NativeCodeWriterAdapter : INativeCodeWriterAdapter
{
    /// <summary>The window's time budget for holding, checking and scanning threads. After the first write no timeout applies.</summary>
    internal const int WindowBudgetMs = 250;

    internal const int MaxThreads = 4096;
    internal const int MaxPasses = 5;
    internal const long NoGcBytes = 32L * 1024 * 1024;

    private const int PageSize = 0x1000;
    private const int ChunkSize = 65536;
    private const int ContextSize = 0x4D0;
    private const int InformationSize = 64;
    private const int AuxSize = 64;

    /// <summary>The call test reads up to 7 bytes before a return address, so the code copy starts a little before the first range.</summary>
    private const int CodeMargin = 8;

    private State? _state;
    private IntPtr _memory = IntPtr.Zero;
    private GCHandle _beforePin, _afterPin;
    private bool _noGcRegion;
    private long[] _pageAddress = Array.Empty<long>();
    private uint[] _pageProtection = Array.Empty<uint>();
    private uint[] _oldProtection = Array.Empty<uint>();
    private int _pagesChanged;

    public bool Prepare(NativeWriteBatch batch, out string? reason)
    {
        ReleaseCore();
        try
        {
            reason = Validate(batch) ?? Build(batch);
            if (reason == null)
                return true;
        }
        catch (Exception e)
        {
            reason = "preparing the writer threw " + e.GetType().Name + ": " + e.Message;
        }

        ReleaseCore();
        return false;
    }

    public int MakeWritable()
    {
        if (_state == null)
            return 0;
        _pagesChanged = 0;
        for (int i = 0; i < _pageAddress.Length; i++)
        {
            uint old;
            if (NativeCodeWriterNative.VirtualProtect(new IntPtr(_pageAddress[i]), new IntPtr(PageSize), _pageProtection[i], out old) == 0)
            {
                RestoreProtection();
                return i;
            }

            _oldProtection[i] = old;
            _pagesChanged = i + 1;
        }

        return -1;
    }

    /// <summary>The window cannot throw by construction; if it did after a write began, engine code may be half changed, so that is reported as poisoned.</summary>
    public NativeBarrierOutcome TryOnce()
    {
        var s = _state;
        if (s == null)
            return new NativeBarrierOutcome(NativeBarrierResult.NotPrepared);
        try
        {
            Window.Run(s);
        }
        catch (Exception)
        {
            return new NativeBarrierOutcome(s.WriteStarted ? NativeBarrierResult.Poisoned : NativeBarrierResult.ThreadError,
                s.Reported, s.Passes, s.BusyThreadId, s.BusyRva, s.BusyOnStack, s.FirstFailedRva, s.Written,
                Stopwatch.GetTimestamp() - s.T0);
        }

        return new NativeBarrierOutcome(s.Result, s.Reported, s.Passes, s.BusyThreadId, s.BusyRva, s.BusyOnStack,
            s.FirstFailedRva, s.Written, s.Elapsed);
    }

    public void Pause(int milliseconds) => Thread.Sleep(milliseconds);

    public int RestoreProtection()
    {
        int failed = 0;
        for (int i = _pagesChanged - 1; i >= 0; i--)
        {
            uint ignored;
            if (NativeCodeWriterNative.VirtualProtect(new IntPtr(_pageAddress[i]), new IntPtr(PageSize), _oldProtection[i], out ignored) == 0)
                failed++;
        }

        _pagesChanged = 0;
        return failed;
    }

    public string? Release() => ReleaseCore();

    private static string? Validate(NativeWriteBatch? b)
    {
        if (b == null)
            return "no batch";
        if (b.ModuleBase == 0)
            return "the module base is 0";
        int n = b.RegionRva.Length;
        if (n == 0 || b.RegionLength.Length != n || b.RegionOffset.Length != n)
            return "the region arrays are empty or differ in length";
        if (b.Before.Length != b.After.Length)
            return "Before and After differ in length";
        for (int i = 0; i < n; i++)
        {
            if (b.RegionRva[i] < 0 || b.RegionLength[i] <= 0 || b.RegionOffset[i] < 0
                || (long)b.RegionOffset[i] + b.RegionLength[i] > b.Before.Length)
                return $"region {i} is out of range";
            if (i > 0 && (long)b.RegionRva[i - 1] + b.RegionLength[i - 1] > b.RegionRva[i])
                return $"region {i} overlaps the one before it or is out of order";
        }

        if (b.PageAddress.Length != b.PageProtection.Length)
            return "the page arrays differ in length";
        for (int i = 0; i < b.PageAddress.Length; i++)
            if (b.PageAddress[i] <= 0 || b.PageAddress[i] % PageSize != 0)
                return $"page {i} is not page aligned";
        if (b.RangeStart.Length != b.RangeEnd.Length)
            return "the range arrays differ in length";
        if (b.RangeStart.Length == 0)
            return "there are no function ranges, so the barrier would protect nothing";
        for (int i = 0; i < b.RangeStart.Length; i++)
            if (b.RangeStart[i] < 0 || b.RangeEnd[i] <= b.RangeStart[i] || (i > 0 && b.RangeStart[i] < b.RangeEnd[i - 1]))
                return $"range {i} is empty or out of order";
        if (b.FlushLength <= 0)
            return "the flush span is empty";
        long flushStart = b.FlushAddress - b.ModuleBase, flushEnd = flushStart + b.FlushLength;
        for (int i = 0; i < n; i++)
            if (b.RegionRva[i] >= flushStart && b.RegionRva[i] < flushEnd
                && !NativeBarrierRules.InRanges(b.RegionRva[i], b.RangeStart, b.RangeEnd))
                return $"code region {i} lies outside every function range";
        return null;
    }

    /// <summary>
    /// Allocates and binds everything, then opens the no-garbage-collection region last, because it begins at once (it may
    /// run one blocking collection to secure its budget). One unmanaged block holds the CONTEXT, aligned by hand to 16
    /// bytes, the thread information buffer and a small read buffer.
    /// </summary>
    private string? Build(NativeWriteBatch b)
    {
        if (Debugger.IsAttached)
            return "a managed debugger is attached";
        if (NativeCodeWriterNative.IsDebuggerPresent() != 0)
            return "a native debugger is attached";

        var s = new State
        {
            Process = NativeCodeWriterNative.GetCurrentProcess(),
            Base = b.ModuleBase,
            RegionCount = b.RegionRva.Length,
            RegionRva = (int[])b.RegionRva.Clone(),
            RegionLength = (int[])b.RegionLength.Clone(),
            RegionOffset = (int[])b.RegionOffset.Clone(),
            Before = (byte[])b.Before.Clone(),
            After = (byte[])b.After.Clone(),
            RangeStart = (int[])b.RangeStart.Clone(),
            RangeEnd = (int[])b.RangeEnd.Clone(),
            FlushAddress = b.FlushAddress,
            FlushLength = b.FlushLength,
            Chunk = new byte[ChunkSize],
            Handles = new IntPtr[MaxThreads],
            Tids = new int[MaxThreads],
            Teb = new long[MaxThreads],
            BudgetTicks = Stopwatch.Frequency * WindowBudgetMs / 1000,
        };
        int longest = 0;
        for (int i = 0; i < s.RegionCount; i++)
            longest = Math.Max(longest, s.RegionLength[i]);
        s.Scratch = new byte[longest];

        if (s.RangeStart.Length > 0)
        {
            s.CodeBase = Math.Max(0, s.RangeStart[0] - CodeMargin);
            s.Code = new byte[s.RangeEnd[s.RangeEnd.Length - 1] - s.CodeBase];
            if (NativeCodeWriterNative.ReadProcessMemory(s.Process, new IntPtr(s.Base + s.CodeBase), s.Code,
                    new IntPtr(s.Code.Length), IntPtr.Zero) == 0)
                return "the engine code could not be read for the call test";
        }

        _memory = Marshal.AllocHGlobal(ContextSize + InformationSize + AuxSize + 16);
        long aligned = ((long)_memory + 15) & ~15L;
        s.Ctx = aligned;
        s.Tbi = aligned + ContextSize;
        s.Aux = s.Tbi + InformationSize;

        Marshal.PrelinkAll(typeof(NativeCodeWriterNative));
        WarmUpNativeCalls(s);
        PrepareWindowMethods();

        _beforePin = GCHandle.Alloc(s.Before, GCHandleType.Pinned);
        s.BeforeAddress = (long)_beforePin.AddrOfPinnedObject();
        _afterPin = GCHandle.Alloc(s.After, GCHandleType.Pinned);
        s.AfterAddress = (long)_afterPin.AddrOfPinnedObject();

        _pageAddress = (long[])b.PageAddress.Clone();
        _pageProtection = (uint[])b.PageProtection.Clone();
        _oldProtection = new uint[_pageAddress.Length];
        _pagesChanged = 0;

        if (!GC.TryStartNoGCRegion(NoGcBytes))
            return "the runtime would not start a no-garbage-collection region";
        _noGcRegion = true;
        _state = s;
        return null;
    }

    /// <summary>
    /// One harmless real call of each P/Invoke the window uses while threads are held, so none runs for the first time
    /// there. Each acts on this thread's own pseudo handle, on the buffer it just made, or on a thread handle it opens and
    /// closes, and its result is ignored. <c>SuspendThread</c> has no harmless call and is only bound (PrelinkAll).
    /// </summary>
    private static void WarmUpNativeCalls(State s)
    {
        var self = new IntPtr(-2);
        var aux = new IntPtr(s.Aux);
        NativeCodeWriterNative.GetCurrentThreadId();
        NativeCodeWriterNative.IsDebuggerPresent();
        NativeCodeWriterNative.GetCurrentThreadStackLimits(out _, out _);
        NativeCodeWriterNative.ReadProcessMemoryTo(s.Process, aux, aux, new IntPtr(8), IntPtr.Zero);
        NativeCodeWriterNative.WriteProcessMemory(s.Process, aux, aux, new IntPtr(8), IntPtr.Zero);
        NativeCodeWriterNative.FlushInstructionCache(s.Process, aux, new IntPtr(8));
        NativeCodeWriterNative.WaitForSingleObject(self, 0);
        NativeCodeWriterNative.ResumeThread(self);
        unsafe
        {
            *(int*)((byte*)s.Ctx + Window.ContextFlagsAt) = Window.ContextControl;
        }

        NativeCodeWriterNative.GetThreadContext(self, new IntPtr(s.Ctx));
        if (NativeCodeWriterNative.NtGetNextThread(s.Process, IntPtr.Zero, Window.ThreadAccess, 0, 0, out var thread) >= 0)
        {
            NativeCodeWriterNative.NtQueryInformationThread(thread, 0, new IntPtr(s.Tbi), Window.InfoSize, IntPtr.Zero);
            NativeCodeWriterNative.CloseHandle(thread);
        }
    }

    /// <summary>Compiles every method the window runs, so no JIT or type load happens while another thread holds a lock.</summary>
    private static void PrepareWindowMethods()
    {
        const BindingFlags all = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        foreach (var type in new[] { typeof(Window), typeof(NativeBarrierRules) })
        foreach (var method in type.GetMethods(all))
            if (!method.IsAbstract && !method.ContainsGenericParameters)
                RuntimeHelpers.PrepareMethod(method.MethodHandle);

        PrepareMethod(typeof(BitConverter).GetMethod(nameof(BitConverter.ToInt64), new[] { typeof(byte[]), typeof(int) }));
        PrepareMethod(typeof(Stopwatch).GetMethod(nameof(Stopwatch.GetTimestamp)));
        PrepareMethod(typeof(GCSettings).GetProperty(nameof(GCSettings.LatencyMode))?.GetGetMethod());
        PrepareMethod(typeof(Debugger).GetProperty(nameof(Debugger.IsAttached))?.GetGetMethod());
    }

    private static void PrepareMethod(MethodBase? method)
    {
        if (method != null)
            RuntimeHelpers.PrepareMethod(method.MethodHandle);
    }

    private string? ReleaseCore()
    {
        string? warning = null;
        if (_noGcRegion)
        {
            _noGcRegion = false;
            try
            {
                if (GCSettings.LatencyMode == GCLatencyMode.NoGCRegion)
                    GC.EndNoGCRegion();
                else
                    warning = "a garbage collection ran during the change";
            }
            catch (InvalidOperationException)
            {
                warning = "a garbage collection ran during the change";
            }
        }

        if (_beforePin.IsAllocated)
            _beforePin.Free();
        if (_afterPin.IsAllocated)
            _afterPin.Free();
        if (_memory != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(_memory);
            _memory = IntPtr.Zero;
        }

        _state = null;
        return warning;
    }
}
