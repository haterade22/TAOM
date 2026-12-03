using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.ScreenSystem;
using TAOM.Core.Infrastructure;

namespace TAOM.Client.Features.MapWarmup;

/// <summary>Reads campaign map state and prepares methods from already-loaded assemblies with <see cref="RuntimeHelpers.PrepareMethod(RuntimeMethodHandle)"/> (docs/features/map-warmup.md).</summary>
internal sealed class MapWarmupHost : IMapWarmupHost
{
    internal const string ListFile = "map_warmup.txt";

    private const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
    private const BindingFlags DeclaredInstance = Declared & ~BindingFlags.Static;

    private readonly IPathService _paths;
    private Dictionary<string, Assembly>? _assemblies;

    public MapWarmupHost(IPathService paths) => _paths = paths;

    public bool IsMapFrame => Campaign.Current != null
        && Game.Current?.GameStateManager?.ActiveState is MapState
        && ScreenManager.TopScreen is MapScreen;

    public bool IsLoadingWindowActive => LoadingWindow.IsLoadingWindowActive;

    // Stop for Stop, FastForwardStop and a stoppable speed while the party waits: where Campaign.TickMapTime adds no time (Campaign.cs:860-890).
    public bool IsCampaignTimeStopped => Campaign.Current?.GetSimplifiedTimeControlMode() == CampaignTimeControlMode.Stop;

    public double NowMs => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;

    public IReadOnlyList<string> ReadList()
    {
        var path = _paths.ModuleDataPath + ListFile;
        return File.Exists(path) ? File.ReadAllLines(path) : new string[0];
    }

    public int Prepare(WarmupEntry entry) =>
        PrepareOverloads(Resolve(entry), m => RuntimeHelpers.PrepareMethod(m.MethodHandle));

    internal static int PrepareOverloads(IEnumerable<MethodBase> overloads, Action<MethodBase> prepare)
    {
        var prepared = 0;
        foreach (var method in overloads)
        {
            if (method.IsAbstract || method.ContainsGenericParameters)
                continue;
            try
            {
                prepare(method);
                prepared++;
            }
            catch (TypeInitializationException)
            {
                throw;
            }
            catch (Exception)
            {
                // swallow-ok: one overload the runtime refuses must not stop the other overloads of the same name.
            }
        }
        return prepared;
    }

    /// <summary>Every overload the entry names, or none when its assembly is not loaded or its type or method is gone. Prepares nothing.</summary>
    internal IReadOnlyList<MethodBase> Resolve(WarmupEntry entry)
    {
        var type = FindType(entry);
        return type == null ? new MethodBase[0] : Overloads(type, entry.MethodName).ToArray();
    }

    private Type? FindType(WarmupEntry entry)
    {
        _assemblies ??= LoadedAssemblies();
        return _assemblies.TryGetValue(entry.Assembly, out var assembly) ? assembly.GetType(entry.TypeName, false) : null;
    }

    private static IEnumerable<MethodBase> Overloads(Type type, string name)
    {
        if (name == ".ctor")
            return type.GetConstructors(DeclaredInstance);
        return type.GetMethods(Declared).Where(m => m.Name == name);
    }

    // A mod can carry its own copy of an engine assembly (Coop does), so the first loaded copy of a simple name wins.
    private static Dictionary<string, Assembly> LoadedAssemblies()
    {
        var byName = new Dictionary<string, Assembly>(StringComparer.Ordinal);
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            var name = assembly.IsDynamic ? null : assembly.GetName().Name;
            if (name != null && !byName.ContainsKey(name))
                byName.Add(name, assembly);
        }
        return byName;
    }
}
