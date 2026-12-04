using System;
using System.Linq;
using TaleWorlds.Engine;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade.GauntletUI.Mission;
using TaleWorlds.MountAndBlade.View.MissionViews;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Autorun;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>
/// The board on the ground and the pointer on the board: it colours the hexes by what the player can do and gives his clicks to <see cref="BoardSelection"/>. A left click chooses, walks or
/// attacks; the keys are <see cref="BoardKeys"/>. A rest of the pointer on a hex opens <see cref="BoardHexTooltip"/>. A fault turns the view off and says so once; the match plays on.
/// </summary>
public sealed class BoardFieldView : MissionView
{
    private const int PopupLines = 10;

    private BoardSession? _session;
    private BoardPainter? _painter;
    private BoardPointer? _pointer;
    private BoardHandPlayer? _hand;
    private MissionEscapeMenuView? _escape;
    private MissionGauntletOptionsUIHandler? _options;
    private readonly BoardHexTooltip _tooltip = new();
    private bool _drawn, _failed;
    private int _popupLines;

    internal BoardSelection? Selection { get; private set; }

    public override void OnMissionScreenTick(float dt)
    {
        base.OnMissionScreenTick(dt);
        if (_failed)
            return;

        try
        {
            _session ??= IoC.Resolve<BoardSession>();
            if (_session?.Match is not { } match || _session.Geometry is not { } board)
            {
                _tooltip.Hide();
                return;
            }

            Selection ??= new BoardSelection(_session);
            if (!_drawn)
            {
                _drawn = true;
                _pointer = new BoardPointer(MissionScreen, Mission.Scene, Input, board);
                _escape = Mission.GetMissionBehavior<MissionEscapeMenuView>();
                _options = Mission.GetMissionBehavior<MissionGauntletOptionsUIHandler>();
                _painter = BoardTiles.Create(Mission.Scene, board, match.Grid) is { } tiles ? new BoardPainter(_session, tiles) : null;
                var missing = BoardProps.Raise(Mission.Scene, board, match);
                if (missing.Count > 0)
                    IoC.Resolve<IModLogger>()?.LogError($"[BoardIsSet] the game has no mesh {string.Join(", ", missing)}");
                if (_painter == null)
                    IoC.Resolve<IModLogger>()?.LogError("[BoardIsSet] no ground material; the board has no tiles");
            }

            if (_hand == null && _pointer is { } pointer && BoardAutorunPlan.ArmedInThisProcess && _session.Setup is { WestAi: false, Look: false } && IoC.Resolve<BoardAutorunPlan>() is { ByHand: true } plan)
                _hand = new BoardHandPlayer(_session, Selection, IoC.Resolve<IBoardAutorunHost>(), IoC.Resolve<IModLogger>(), plan, pointer.PointAt, pointer.Check, pointer.OnScreen);
            if (_hand != null)
            {
                _hand.Tick(dt);
            }
            else
            {
                var under = MissionScreen.MouseVisible && !MenuOpen() ? _pointer?.Under(match) : null;
                Selection.Hover(under?.Hex, under?.Side);
                ReadKeys(Selection);
            }

            Selection.Tick();
            var near = Mission.GetMissionBehavior<BoardCameraView>() is { IsNear: true };
            if (_tooltip.Tick(dt, match, Selection, near) && _hand != null && Selection.Hovered is { } open && _popupLines++ < PopupLines)
                IoC.Resolve<IModLogger>()?.LogInfo($"[BoardIsSet][Hand] the popup opens over {open} ({match.Grid.KindAt(open)})");
            if (_painter != null)
                _painter.Paint(match, Selection, near);
        }
        catch (Exception ex)
        {
            _failed = true;
            _tooltip.Hide();
            IoC.Resolve<IModLogger>()?.LogError($"[BoardIsSet] the field view failed and is off: {ex}");
        }
    }

    public override void OnMissionScreenFinalize()
    {
        _tooltip.Hide();
        base.OnMissionScreenFinalize();
    }

    /// <summary>A menu over the field: the escape menu, the options or an inquiry. The pointer then hovers no hex, so no popup opens behind it.</summary>
    private bool MenuOpen() => _escape is { IsActive: true } || _options is { IsEnabled: true } || InformationManager.IsAnyInquiryActive();

    private void ReadKeys(BoardSelection selection)
    {
        if (BoardKeys.Pressed(InputKey.LeftMouseButton, Input) && selection.Hovered is { } hex)
            selection.Click(hex);
        if (BoardKeys.Pressed(BoardKeys.Next, Input))
            selection.Next();
        if (BoardKeys.Pressed(BoardKeys.Call, Input))
            selection.ToggleCall();
        if (BoardKeys.Pressed(BoardKeys.Guard, Input))
            selection.Guard(selection is { Squad: { } squad, Hovered: { } there } && there != squad.Hex ? squad.Hex.DirectionTo(there) : -1);
        if (BoardKeys.Pressed(BoardKeys.EndTurn, Input))
            selection.EndTurn();
    }

}
