using System;
using TAOM.Features.CultureDoctrine.Domain;
using TaleWorlds.Core;

namespace TAOM.Features.CultureDoctrine.Hooks;

/// <summary>
/// What code outside the feature shares with the doctrine's formation routing (#1649), as static seams so CultureDoctrine
/// never names another feature, as <c>StaminaHooks.RoleMultipliers</c> does for Stamina. <see cref="FunctionOf"/> is set
/// by the feature that owns troop roles and read by <see cref="FormationRoutingSubscriber"/> for each troop a doctrine
/// routes by function. <see cref="Scope"/> narrows what the subscriber reads, on the calling thread only: the Troop Roles
/// spawn models set it around the engine's own spawn model and around their own questions (<see cref="RoutingScope"/>).
/// <see cref="Subscribed"/> is true while a mission has the subscriber attached, so a spawn model can skip its routing
/// questions when no doctrine routes anything.
/// </summary>
public static class FormationRoutingHooks
{
    [ThreadStatic]
    private static RoutingScope _scope;

    /// <summary>The troop's role function as a name, or null for a hero, a troop with no role and a character that is not there. Asked once per spawned troop by the spawn models, and again by the engine on every unit transfer (<c>Formation.AddUnit</c> and <c>RemoveUnit</c> call <c>GetAgentTroopClass</c>, Formation.cs:2302, :2345) from team AI code. The function table it reads is immutable after load, so any thread may ask.</summary>
    internal static Func<BasicCharacterObject?, string?>? FunctionOf { get; set; }

    /// <summary>Per thread; <see cref="RoutingScope.Full"/> until a caller narrows it, and it must put it back in a finally.</summary>
    public static RoutingScope Scope
    {
        get => _scope;
        set => _scope = value;
    }

    private static volatile bool _subscribed;

    /// <summary>True from <c>Subscribe</c> to <c>Unsubscribe</c> of the mission's routing handler.</summary>
    public static bool Subscribed
    {
        get => _subscribed;
        internal set => _subscribed = value;
    }
}
