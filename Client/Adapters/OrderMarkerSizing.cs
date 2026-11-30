using System.Collections.Generic;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.Screens;
using TaleWorlds.ScreenSystem;
using TAOM.Features.OrderFlagColour;

namespace TAOM.Client.Adapters;

/// <summary>
/// The camera position and soldier spacing one drawing of order markers is sized by (<see cref="OrderMarkerSize"/>). It is read once per
/// drawing: one native read of the combat camera's position, the one the Seat moves (SeatScreenAdapter), and the spacing of the selected
/// formations. Each marker then costs a distance and a clamp, in the SetFrame that already places it. The default sizes nothing: every
/// marker keeps its own size.
/// </summary>
internal readonly struct OrderMarkerSizing
{
    private readonly Vec3 _camera;
    private readonly float _cap;
    private readonly bool _known;

    private OrderMarkerSizing(Vec3 camera, float cap)
    {
        _camera = camera;
        _cap = cap;
        _known = true;
    }

    /// <summary>The scale of the marker at the ground point.</summary>
    internal float At(in Vec3 point) => _known ? OrderMarkerSize.Scale((point - _camera).Length, _cap) : 1f;

    /// <summary>Sized by the camera of the mission screen on top, for a pool that holds no screen.</summary>
    internal static OrderMarkerSizing FromTopScreen(IEnumerable<Formation>? formations) =>
        Read((ScreenManager.TopScreen as MissionScreen)?.CombatCamera, formations);

    /// <summary>Sized by the camera and the tightest spacing among the formations that have soldiers; no camera sizes nothing.</summary>
    internal static OrderMarkerSizing Read(Camera? camera, IEnumerable<Formation>? formations)
    {
        if (camera == null)
            return default;

        var file = float.NaN;
        var rank = float.NaN;
        if (formations != null)
        {
            foreach (var formation in formations)
            {
                if (formation.CountOfUnitsWithoutDetachedOnes <= 0)
                    continue;
                var diameter = formation.UnitDiameter;
                file = Smaller(file, diameter + formation.Interval);
                rank = Smaller(rank, diameter + formation.Distance);
            }
        }

        return new OrderMarkerSizing(camera.Position, OrderMarkerSize.Cap(file, rank));
    }

    internal static float Smaller(float current, float next) =>
        next > 0f && !float.IsInfinity(next) && (float.IsNaN(current) || next < current) ? next : current;
}
