using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Adapters;

/// <summary>What The Board Is Set asks about the ground of a mission. The engine half is <c>BoardGroundAdapter</c>.</summary>
internal interface IBoardGroundAdapter
{
    /// <summary>The middle of the field the mission is fought on: the middle of its boundary, else of the scene.</summary>
    GroundPoint Middle();

    /// <summary>The height of the walkable ground, or null where nobody can stand: off the navmesh, in the water or outside the field.</summary>
    float? StandingHeightAt(GroundPoint point);
}
