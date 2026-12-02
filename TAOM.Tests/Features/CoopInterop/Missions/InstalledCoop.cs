using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.CoopInterop.Missions;

/// <summary>The installed BannerlordCoop DLLs, loaded with the folder their own references (Autofac and others) sit in.</summary>
internal sealed class InstalledCoop : IDisposable
{
    private readonly ResolveEventHandler _resolver;

    private InstalledCoop(string folder)
    {
        _resolver = (_, args) =>
        {
            var path = Path.Combine(folder, new AssemblyName(args.Name).Name + ".dll");
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        };
        AppDomain.CurrentDomain.AssemblyResolve += _resolver;
        Assemblies = new[] { "Common.dll", "GameInterface.dll", "Missions.dll" }
            .Select(name => Path.Combine(folder, name))
            .Where(File.Exists)
            .Select(Assembly.LoadFrom)
            .ToArray();
    }

    internal Assembly[] Assemblies { get; }

    internal static InstalledCoop? Load(out string? skipReason)
    {
        skipReason = GameAssemblies.EnsureLoaded() ? null : "Game assemblies not loaded: " + string.Join("; ", GameAssemblies.Diagnostics);
        if (skipReason != null)
            return null;
        var folder = Path.Combine(GameAssemblies.GameDir, "Modules", "Coop", "bin", GameAssemblies.BinFolder);
        if (Directory.Exists(folder))
            return new InstalledCoop(folder);
        skipReason = "BannerlordCoop is not installed under " + folder;
        return null;
    }

    public void Dispose() => AppDomain.CurrentDomain.AssemblyResolve -= _resolver;
}
