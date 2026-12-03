namespace TAOM.Client.Features.MapWarmup;

/// <summary>One line of map_warmup.txt: a method name to compile, and the ms it cost on the map in the recordings.</summary>
internal sealed class WarmupEntry
{
    public WarmupEntry(string assembly, string typeName, string methodName, double ms)
    {
        Assembly = assembly;
        TypeName = typeName;
        MethodName = methodName;
        Ms = ms;
    }

    /// <summary>The assembly's simple name, as <c>Assembly.GetName().Name</c> gives it.</summary>
    public string Assembly { get; }

    /// <summary>The full type name, a nested type joined with <c>+</c>, as <c>Assembly.GetType</c> takes it.</summary>
    public string TypeName { get; }

    /// <summary>The method name; <c>.ctor</c> for a constructor. Every overload is compiled.</summary>
    public string MethodName { get; }

    public double Ms { get; }

    public override string ToString() => TypeName + "." + MethodName;
}
