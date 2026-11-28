using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace TAOM.Adapters;

/// <summary>
/// Reads a loaded native module through kernel32. <c>ReadProcessMemory</c> returns false for an unmapped page instead
/// of faulting, which is why it is used here and not <c>Marshal.Copy</c>. It has no write method of any kind.
/// </summary>
public sealed class NativeImageAdapter : INativeImageAdapter
{
    private const int MaxPath = 32768;

    [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern IntPtr GetModuleHandleW(string lpModuleName);

    [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint GetModuleFileNameW(IntPtr hModule, StringBuilder lpFilename, uint nSize);

    public long GetModuleBase(string moduleFileName) => GetModuleHandleW(moduleFileName).ToInt64();

    public string? GetModulePath(long moduleBase)
    {
        if (moduleBase == 0)
            return null;
        var path = new StringBuilder(MaxPath);
        return GetModuleFileNameW(new IntPtr(moduleBase), path, MaxPath) == 0 ? null : path.ToString();
    }

    public byte[]? ReadMemory(long address, int count)
    {
        if (address == 0 || count <= 0)
            return null;
        var buffer = new byte[count];
        var ok = NativeCodeWriterNative.ReadProcessMemory(NativeCodeWriterNative.GetCurrentProcess(), new IntPtr(address),
            buffer, new IntPtr(count), IntPtr.Zero);
        return ok != 0 ? buffer : null;
    }

    public byte[]? ReadFile(string path)
    {
        try
        {
            return File.ReadAllBytes(path);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException
                                  || e is NotSupportedException)
        {
            return null;
        }
    }
}
