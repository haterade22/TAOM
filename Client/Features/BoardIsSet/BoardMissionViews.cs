using System.Collections.Generic;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Source.Missions;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.MountAndBlade.View.MissionViews;
using TAOM.Features.BoardIsSet;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>
/// The views of a board match: the Fords of War list (its remarks say which vanilla views need a main agent and are left out) with the board's own camera and field. The options
/// handler reads the mission's <c>MissionOptionsComponent</c> unguarded, so it is listed only with one. Every static method here must carry <c>[ViewMethod]</c>.
/// </summary>
[ViewCreatorModule]
public static class BoardMissionViews
{
    [ViewMethod(BoardIsSetMission.MissionName)]
    public static MissionView[] OpenBoardViews(Mission mission)
    {
        var views = new List<MissionView>
        {
            ViewCreator.CreateMissionSingleplayerEscapeMenu(false),
            new BoardCameraView(),
            new BoardFieldView(),
            new BoardHudView(),
        };
        if (mission.GetMissionBehavior<MissionOptionsComponent>() != null)
            views.Add(ViewCreator.CreateOptionsUIHandler());
        return views.ToArray();
    }
}
