using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.BoardIsSet;

/// <summary>The squads a kingdom can field: its soldiers, each with the role the Troop Roles data gives it. Read again for each match, because the game they come from is a new one.</summary>
internal sealed class BoardRosterService : IBoardRosters
{
    private readonly IBoardTroopAdapter _troops;
    private readonly TroopRoleResolver _roles;
    private readonly TroopRoleDescriber _describer;
    private readonly IModLogger _logger;
    private readonly PieceFactory _factory = new(MusterRules.Default);

    public BoardRosterService(IBoardTroopAdapter troops, TroopRoleResolver roles, TroopRoleDescriber describer, IModLogger logger)
    {
        _describer = describer;
        _troops = troops;
        _roles = roles;
        _logger = logger;
    }

    public IReadOnlyList<PieceStats> SquadsOf(string cultureId)
    {
        var squads = new List<PieceStats>();
        var without = 0;
        foreach (var troop in _troops.SoldiersOf(cultureId))
        {
            var profile = _roles.Resolve(troop.Id, troop.CultureId, troop.RaceId);
            if (PieceFactory.CanMuster(profile))
                squads.Add(_factory.Create(troop, profile, _describer.FunctionText(profile.Function).ToString(), ground => TraitsOn(troop, ground)));
            else
                without++;
        }

        _logger.LogInfo($"[BoardIsSet] roster of {cultureId}: {squads.Count} squads, {without} troops with no place on the board, cost {(squads.Count == 0 ? 0 : squads.Min(s => s.Cost))} to {(squads.Count == 0 ? 0 : squads.Max(s => s.Cost))}");
        return squads;
    }

    private TroopTraits TraitsOn(TroopFacts troop, GroundCondition ground) =>
        _roles.Resolve(troop.Id, troop.CultureId, troop.RaceId, new MissionConditions(LightCondition.None, WeatherCondition.None, ground, false)).Traits;

    public IReadOnlyList<PieceStats> Named(string cultureId, string troopIds)
    {
        var roster = SquadsOf(cultureId);
        return troopIds.Split(',').Select(id => roster.FirstOrDefault(s => s.TroopId == id.Trim())).OfType<PieceStats>().ToList();
    }

    public IReadOnlyList<PieceStats> Draft(string cultureId, BoardDice dice) =>
        new ArmyDraft(MusterRules.Default, BoardRules.Default.SquadsPerSide).Draw(SquadsOf(cultureId), dice);

}
