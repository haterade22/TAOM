using System;
using System.Runtime.InteropServices;
using System.Security;

namespace TAOM.Adapters;

/// <summary>
/// The P/Invokes the thread barrier's window uses, and nothing else. Every argument is a blittable scalar or a blittable
/// array, every return is an integer (no <c>bool</c>, no string, no <c>SetLastError</c>), and the class suppresses the
/// security stack walk: so a call neither allocates, binds late, nor takes a lock the held threads may own. The adapter
/// binds them all with <c>Marshal.PrelinkAll</c> before the window opens. Each is a thin syscall wrapper (design:
/// docs/features/native-agent-capacity.md, "What can freeze a managed suspender").
/// </summary>
[SuppressUnmanagedCodeSecurity]
internal static class NativeCodeWriterNative
{
    [DllImport("kernel32", ExactSpelling = true)]
    internal static extern IntPtr GetCurrentProcess();

    /// <summary>Non-zero when a native (or mixed) debugger is attached; <c>Debugger.IsAttached</c> sees only a managed one.</summary>
    [DllImport("kernel32", ExactSpelling = true)]
    internal static extern int IsDebuggerPresent();

    [DllImport("kernel32", ExactSpelling = true)]
    internal static extern uint GetCurrentThreadId();

    /// <summary>The previous suspend count, or 0xFFFFFFFF on failure.</summary>
    [DllImport("kernel32", ExactSpelling = true)]
    internal static extern uint SuspendThread(IntPtr thread);

    [DllImport("kernel32", ExactSpelling = true)]
    internal static extern uint ResumeThread(IntPtr thread);

    /// <summary>Non-zero on success. <paramref name="context"/> must be 16-byte aligned.</summary>
    [DllImport("kernel32", ExactSpelling = true)]
    internal static extern int GetThreadContext(IntPtr thread, IntPtr context);

    [DllImport("kernel32", ExactSpelling = true)]
    internal static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

    [DllImport("kernel32", ExactSpelling = true)]
    internal static extern int CloseHandle(IntPtr handle);

    /// <summary>Non-zero when all <paramref name="size"/> bytes were read; false (never a fault) for an unmapped page.</summary>
    [DllImport("kernel32", ExactSpelling = true)]
    internal static extern int ReadProcessMemory(IntPtr process, IntPtr address, byte[] buffer, IntPtr size, IntPtr bytesRead);

    [DllImport("kernel32", EntryPoint = "ReadProcessMemory", ExactSpelling = true)]
    internal static extern int ReadProcessMemoryTo(IntPtr process, IntPtr address, IntPtr buffer, IntPtr size, IntPtr bytesRead);

    [DllImport("kernel32", ExactSpelling = true)]
    internal static extern int WriteProcessMemory(IntPtr process, IntPtr address, IntPtr buffer, IntPtr size, IntPtr bytesWritten);

    [DllImport("kernel32", ExactSpelling = true)]
    internal static extern int FlushInstructionCache(IntPtr process, IntPtr address, IntPtr size);

    [DllImport("kernel32", ExactSpelling = true)]
    internal static extern void GetCurrentThreadStackLimits(out IntPtr lowLimit, out IntPtr highLimit);

    [DllImport("kernel32", ExactSpelling = true)]
    internal static extern int VirtualProtect(IntPtr address, IntPtr size, uint newProtect, out uint oldProtect);

    /// <summary>NTSTATUS. Returns an open handle for the thread after <paramref name="thread"/> (0 starts the walk); 0x8000001A when there is none.</summary>
    [DllImport("ntdll", ExactSpelling = true)]
    internal static extern int NtGetNextThread(IntPtr process, IntPtr thread, uint desiredAccess, uint handleAttributes,
        uint flags, out IntPtr newThread);

    /// <summary>NTSTATUS.</summary>
    [DllImport("ntdll", ExactSpelling = true)]
    internal static extern int NtQueryInformationThread(IntPtr thread, int informationClass, IntPtr information,
        int informationLength, IntPtr returnLength);
}
