namespace TAOM.Adapters;

/// <summary>Read side of a loaded native module (ADR-007). Never writes. May allocate.</summary>
public interface INativeImageAdapter
{
    /// <summary>Base address of a module already loaded in this process, or 0 (<c>GetModuleHandleW</c>).</summary>
    long GetModuleBase(string moduleFileName);

    /// <summary>The path the loader mapped the module from (<c>GetModuleFileNameW</c>); null on failure.</summary>
    string? GetModulePath(long moduleBase);

    /// <summary>A copy of <paramref name="count"/> bytes at <paramref name="address"/> through <c>ReadProcessMemory</c>; null on a short or failed read, never a fault.</summary>
    byte[]? ReadMemory(long address, int count);

    /// <summary>The whole file; null on any IO error.</summary>
    byte[]? ReadFile(string path);
}
