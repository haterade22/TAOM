using System;
using TAOM.Features.CareerSystem;
using TAOM.Features.CareerSystem.Hooks;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.CampaignSystem;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// What a career adds to the hits of the men it leads (#1690 slice 5), read from the career book and the careers block of troop_roles.json. A hero who has a career gets his theme's hero share; a
/// soldier of the party that hero leads gets the theme's troops share, found by the reading TroopDamage uses (<see cref="CareerTroopHooks.TryResolveTroop"/>: the origin's party, never a companion, a
/// lord of the army or a garrison). Asked once for each man, from OnAgentBuild and on the main thread: the origin is set before it runs (Mission.cs lines 4213 and 4391, v1.5.7; in OnAgentCreated, line 4082, it is still null), and the
/// party's troop tables are filled by the main thread, so no hit ever asks it. The rules of which theme a career takes are <see cref="CareerEffectsConfig"/>'s; this class only reads the engine and the
/// book. A fault gives that man no share, and only the first one is logged. <see cref="ShareOf"/> is boundary code, game-tested (ADR-008): a campaign hero and a party cannot be built in a test.
/// </summary>
public sealed class CareerShareReader
{
    private readonly TroopRoleResolver _resolver;
    private readonly ICareerDataService _data;
    private readonly ICareerArchetypeService _archetypes;
    private readonly ICareerRegistry _registry;
    private readonly IModLogger _logger;
    private bool _faulted;

    public CareerShareReader(TroopRoleResolver resolver, ICareerDataService data, ICareerArchetypeService archetypes, ICareerRegistry registry, IModLogger logger)
    {
        _resolver = resolver;
        _data = data;
        _archetypes = archetypes;
        _registry = registry;
        _logger = logger;
    }

    /// <summary>The share of this man's hits: null when the block has no rows, when no career leads him, or on a fault.</summary>
    internal TroopTraits? ShareOf(Agent agent)
    {
        if (!_resolver.Careers.HasRows)
            return null;
        try
        {
            if (agent.IsHero)
                return Themes((agent.Character as CharacterObject)?.HeroObject?.StringId).Hero?.Hero;
            return CareerTroopHooks.TryResolveTroop(agent, out var leader, out _) ? Themes(leader).Troops?.Troops : null;
        }
        catch (Exception ex)
        {
            if (!_faulted)
            {
                _faulted = true;
                _logger.LogError("[TroopRoles] the career share of a man could not be read, so his hits carry none; a further fault is not logged: " + ex);
            }
            return null;
        }
    }

    /// <summary>The two shares of one hero's career, for the career screen: the hero's own and his soldiers'. Null for a hero with no career, or no theme, and for a career of an old save that the game no longer has.</summary>
    public (TroopTraits? Hero, TroopTraits? Troops) SharesOf(string heroId)
    {
        var themes = Themes(heroId);
        return (themes.Hero?.Hero, themes.Troops?.Troops);
    }

    private (CareerTheme? Hero, CareerTheme? Troops) Themes(string? heroId)
    {
        var config = _resolver.Careers;
        var careerId = string.IsNullOrEmpty(heroId) ? null : _data.GetCareerStringId(heroId!);
        if (!config.HasRows || string.IsNullOrEmpty(careerId) || !(_registry.GetCareer(careerId!) is { } career))
            return (null, null);
        var archetype = _archetypes.TryGetArchetype(careerId!, out var found) ? found.ToString() : null;
        return (config.HeroTheme(careerId!, archetype), config.TroopsTheme(archetype, career.EligibleCultureIds));
    }
}
