using System;
using System.Collections.Generic;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TAOM.Features.AdvancedCombat;

namespace TAOM.Tests.Features.AdvancedCombat;

/// <summary>The grid's yes-or-no scans with the state by value, so that a test can write it in place. Allocates nothing itself.</summary>
internal static class SpatialGridScans
{
    internal static bool Any<T, TState>(Dictionary<(int, int), SpatialGrid.Cell<T>> cells, Vec3 center, float radius, float cellSize,
        Func<T, Vec3> positionOf, SpatialGrid.ScanTest<T, TState> test, TState state, uint wantedMask = SpatialGrid.AllTeams) =>
        SpatialGrid.AnyInRadius(cells, center, radius, cellSize, positionOf, test, ref state, wantedMask);

    internal static bool AnyAgent<TState>(this SpatialGrid grid, Vec3 center, float radius, SpatialGrid.ScanTest<Agent, TState> test, TState state) =>
        grid.AnyAgentInRadius(center, radius, test, ref state);
}
