using System;
using System.Collections.Generic;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Source.Missions;
using TaleWorlds.MountAndBlade.Source.Missions.Handlers.Logic;
using TaleWorlds.ObjectSystem;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet.Autorun;

namespace TAOM.Features.BoardIsSet.Hooks;

/// <summary>
/// Opens the mission of a board match. It is the Fords of War frame (docs/features/fords-of-war.md): a mission with no campaign and no player agent, two sides built from their
/// cultures, West the Defender and the player's. There is no team AI, no morale and no battle-end logic; the board's own director says when the match is over.
/// </summary>
internal sealed class BoardMissionLauncher
{
    private const string Season = "summer";
    private const int TimeOfDay = 11;

    private readonly BoardCatalog _catalog;
    private readonly BoardRosterService _rosters;
    private readonly BoardSession _session;
    private readonly BoardRunReport _report;
    private readonly IBoardMenuAdapter _menu;
    private readonly IModLogger _logger;

    public BoardMissionLauncher(BoardCatalog catalog, BoardRosterService rosters, BoardSession session, BoardRunReport report, IBoardMenuAdapter menu, IModLogger logger)
    {
        _catalog = catalog;
        _rosters = rosters;
        _session = session;
        _report = report;
        _menu = menu;
        _logger = logger;
    }

    /// <summary>True once the mission is open. Never throws; the log has the reason of a false.</summary>
    public bool Launch(BoardMatchSetup setup)
    {
        try
        {
            var map = _catalog.FindMap(setup.Scene) ?? (BoardAutorunPlan.ArmedInThisProcess ? new BoardMap(setup.Scene, setup.Scene, BoardCatalog.DefaultReach) : null);
            var west = MBObjectManager.Instance?.GetObject<BasicCultureObject>(setup.WestCulture);
            var east = MBObjectManager.Instance?.GetObject<BasicCultureObject>(setup.EastCulture);
            if (map == null || west == null || east == null)
            {
                _logger.LogError($"[BoardIsSet] the scene or a culture of {setup} is not in this game; nothing launched");
                return false;
            }

            var westSide = Combatant(west, BattleSideEnum.Defender, false);
            var eastSide = Combatant(east, BattleSideEnum.Attacker, west.StringId == east.StringId);
            var mission = MissionState.OpenNew(BoardIsSetMission.MissionName, Record(map.Scene), _ => new MissionBehavior[]
            {
                new MissionCombatantsLogic(null, westSide, westSide, eastSide, Mission.MissionTeamAITypeEnum.NoTeamAI, isPlayerSergeant: false),
                new AgentHumanAILogic(),
                new MissionHardBorderPlacer(),
                new MissionBoundaryPlacer(),
                new MissionOptionsComponent(),
                new BoardMissionLogic(setup, map, _rosters, _session, _report, _menu, _logger),
            });
            // A friendly mission ends on the engine's Leave key, Tab (Mission.cs:3767), and Tab is the board's next-squad key.
            mission.IsFriendlyMission = false;
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError($"[BoardIsSet] opening the mission failed: {ex}");
            return false;
        }
    }

    private static MissionInitializerRecord Record(string scene) => new(scene)
    {
        DoNotUseLoadingScreen = false,
        PlayingInCampaignMode = false,
        AtmosphereOnCampaign = BannerlordMissions.CreateAtmosphereInfoForMission(Season, TimeOfDay),
        SceneLevels = "",
        DecalAtlasGroup = 2,
    };

    private static CustomBattleCombatant Combatant(BasicCultureObject culture, BattleSideEnum side, bool swapColors)
    {
        var banner = new Banner(culture.Banner, culture.Color, culture.Color2);
        if (swapColors)
        {
            var primary = banner.GetPrimaryColor();
            banner.ChangePrimaryColor(banner.GetFirstIconColor());
            banner.ChangeIconColors(primary);
        }

        return new CustomBattleCombatant(culture.Name ?? new TextObject(culture.StringId), culture, banner) { Side = side };
    }
}
