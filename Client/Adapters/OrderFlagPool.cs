using System.Collections.Generic;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TAOM.Features.OrderFlagColour;

namespace TAOM.Client.Adapters;

/// <summary>
/// A pool of order flags, built as <c>OrderTroopPlacer.AddOrderPositionEntity</c> builds one (v1.5.7 OrderTroopPlacer.cs:507-511): an empty entity
/// in the scene, not affected by the season, holding a copy of the <c>order_flag_small</c> metamesh (a metamesh, not a prefab), hidden until it is
/// placed. <see cref="OrderFlagTint.Apply"/> then swaps the metamesh for the neon green arrowhead, as Patch181 does for the base game's own
/// markers, and each flag is turned to the facing its caller gives (a zero facing keeps the identity rotation).
/// </summary>
internal sealed class OrderFlagPool
{
    private readonly Mission _mission;
    private readonly List<GameEntity> _pool = new();
    private int _shown;

    internal OrderFlagPool(Mission mission) => _mission = mission;

    /// <summary>How many flags are shown now.</summary>
    internal int Shown => _shown;

    /// <summary>
    /// Shows one flag at each point, turned to the facing at the same index (a zero facing keeps the identity rotation's forward) and sized by
    /// its camera distance, and hides the rest.
    /// </summary>
    internal void Show(IReadOnlyList<Vec3> points, IReadOnlyList<Vec2> facings, OrderMarkerSizing sizing)
    {
        for (var i = 0; i < points.Count; i++)
        {
            var entity = FlagAt(i);
            var facing = i < facings.Count ? facings[i] : Vec2.Zero;
            if (!OrderArrowhead.TryUnit(facing.x, facing.y, out var x, out var y))
            {
                x = 0f;
                y = 1f;
            }

            var frame = OrderMarkerFacing.Frame(points[i], x, y, sizing.At(points[i]));
            entity.SetFrame(ref frame);
            entity.SetVisibilityExcludeParents(visible: true);
        }

        for (var i = points.Count; i < _shown; i++)
            _pool[i].SetVisibilityExcludeParents(visible: false);
        _shown = points.Count;
    }

    internal void Hide() => Show(System.Array.Empty<Vec3>(), System.Array.Empty<Vec2>(), default);

    /// <summary>Forgets the entities with no native call: the scene goes with the mission.</summary>
    internal void Drop()
    {
        _pool.Clear();
        _shown = 0;
    }

    private GameEntity FlagAt(int index)
    {
        while (_pool.Count <= index)
        {
            var entity = GameEntity.CreateEmpty(_mission.Scene);
            entity.EntityFlags |= EntityFlags.NotAffectedBySeason;
            entity.AddComponent(MetaMesh.GetCopy("order_flag_small"));
            entity.SetVisibilityExcludeParents(visible: false);
            OrderFlagTint.Apply(entity);
            _pool.Add(entity);
        }

        return _pool[index];
    }
}
