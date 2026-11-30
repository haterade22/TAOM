using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TAOM.Features.MarshalsWord.Domain;

namespace TAOM.Features.MarshalsWord.Hooks;

/// <summary>
/// The engine half of keep-the-array and keep-the-shape (build-spec 6.1 and 6.3), called by <see cref="MarshalArrayPatch"/> alone: it reads the selected
/// companies into the pure solver, then writes the outputs that <c>OrderController.SimulateNewOrderWithPositionAndDirectionAux</c> would,
/// with public calls only, so vanilla's commit code still runs. It solves first and writes no output until everything has been built, so a
/// throw leaves vanilla untouched outputs. The preview runs it at 30 Hz with the mouse held (OrderTroopPlacer.cs:300, 799), so it writes
/// no log line.
/// </summary>
internal static class MarshalArrayLayout
{
    /// <summary>True when the last <see cref="TryTakeOver"/> on this thread met a drag and left it to vanilla's side-by-side line; the patch's postfix reads and clears it.</summary>
    [ThreadStatic]
    internal static bool DragLeftToVanilla;

    /// <summary>The companies of the drag left to vanilla, left to right along the line (<see cref="MarshalArraySolver.LineOrder"/>); the prefix hands them to vanilla in this order.</summary>
    [ThreadStatic]
    internal static List<Formation>? DragOrder;

    internal static bool TryTakeOver(IEnumerable<Formation> formations, Dictionary<Formation, Formation>? simulationFormations,
        WorldPosition lineBegin, WorldPosition lineEnd, bool wantFrames, out List<WorldPosition>? frames, bool wantChanges,
        out List<(Formation, int, float, WorldPosition, Vec2)>? changes, out bool isLineShort)
    {
        frames = null;
        changes = null;
        isLineShort = false;
        DragLeftToVanilla = false;
        DragOrder = null;

        var mission = Mission.Current;
        if (mission == null || mission.Mode == MissionMode.Deployment)
            return false;
        var group = formations.ToList();
        // Two or more need Keep the Array; one company alone needs Keep the Shape (and passes the shape test below).
        if (group.Count == 0 || (group.Count < 2 ? !MarshalHooks.KeepShape : !MarshalHooks.KeepArray))
            return false;
        if (!group.All(f => IsOurs(f, mission.PlayerTeam)))
            return false;

        // A line company alone is never taken: skip the solve, which would run every preview frame for nothing.
        if (group.Count == 1 && !MarshalShapeRules.MayTakeOne(ShapeOf(group[0]), MarshalHooks.KeepShape))
            return false;

        var read = group.Select(Read).ToArray();
        var bipedalRadius = ManagedParameters.Instance.GetManagedParameter(ManagedParametersEnum.BipedalRadius);
        var kind = MarshalArraySolver.Classify(read, lineBegin.AsVec2.x, lineBegin.AsVec2.y, lineEnd.AsVec2.x, lineEnd.AsVec2.y, bipedalRadius);
        if (kind == ArrayKind.Unusable)
            return false;
        if (MarshalShapeRules.LeavesDragToVanilla(kind, group.Count))
        {
            DragLeftToVanilla = true;
            DragOrder = MarshalArraySolver.LineOrder(read, lineBegin.AsVec2.x, lineBegin.AsVec2.y, lineEnd.AsVec2.x, lineEnd.AsVec2.y)
                .Select(i => group[i]).ToList();
            return false;
        }

        var solved = MarshalArraySolver.Solve(read, lineBegin.AsVec2.x, lineBegin.AsVec2.y, lineEnd.AsVec2.x,
            lineEnd.AsVec2.y, MarshalHooks.KeepWidthsHeld, bipedalRadius);
        if (!solved.Ok)
            return false;
        // A short line is a click, and vanilla already keeps a lone company's width.
        if (group.Count == 1 && !MarshalShapeRules.TakesOne(ShapeOf(group[0]), MarshalHooks.KeepShape, solved.IsLineShort))
            return false;

        var builtFrames = wantFrames ? new List<WorldPosition>(group.Sum(f => f.CountOfUnitsWithoutDetachedOnes)) : null;
        var builtChanges = wantChanges ? new List<(Formation, int, float, WorldPosition, Vec2)>() : null;
        for (var i = 0; i < group.Count; i++)
            Build(mission, group[i], simulationFormations?[group[i]], solved.Placements[i], lineBegin, builtFrames, builtChanges);

        frames = builtFrames;
        changes = builtChanges;
        isLineShort = solved.IsLineShort;
        return true;
    }

    /// <summary>
    /// Tells the session that a commit was laid out and asks for a march. The Move itself applies after the prefix returns
    /// (OrderController.cs:1574, 1588, 1596), so nothing compares with it yet; the march driver decides whether the request stands.
    /// </summary>
    internal static void AfterCommit(List<(Formation, int, float, WorldPosition, Vec2)> changes, bool isLineShort)
    {
        MarshalHooks.ReportArray(isLineShort, changes.Count);
        // One company has nothing to arrive together with: it walks to its place as vanilla's Move does. The Move applies after the prefix returns,
        // so Width is still the size before the order; the in-game check compares it with the size asked for.
        if (changes.Count == 1)
            MarshalHooks.ReportShape(changes[0].Item1.Width, changes[0].Item3, changes[0].Item2);
        if (changes.Count < 2)
            return;
        var targets = new List<MarchTarget>(changes.Count);
        foreach (var change in changes)
            targets.Add(new MarchTarget(change.Item1.Index, change.Item4.AsVec2.x, change.Item4.AsVec2.y));
        MarshalHooks.RequestMarch(targets);
    }

    /// <summary>
    /// A drag that vanilla laid out side by side was still a commit of Marshal's Word: log it and ask for the march (arrive together), as
    /// <see cref="AfterCommit"/> does for a click. The preview reports nothing.
    /// </summary>
    internal static void AfterVanillaDrag(bool wantChanges, List<(Formation, int, float, WorldPosition, Vec2)>? changes)
    {
        DragOrder = null;
        if (!DragLeftToVanilla)
            return;
        DragLeftToVanilla = false;
        if (wantChanges && changes != null && changes.Count > 0)
            AfterCommit(changes, isLineShort: false);
    }

    internal static void ClearDragState()
    {
        DragLeftToVanilla = false;
        DragOrder = null;
    }

    // Every company must be the player's and orderable by the player. The commit's BeforeSetOrder lifts a company that has a player owner
    // off AI control (OrderController.cs:724-727), the preview does not run it, so the test reads the state both see (6.1).
    private static bool IsOurs(Formation f, Team? playerTeam) =>
        f.Team == playerTeam && !(f.IsAIControlled && f.PlayerOwner == null) && f.CountOfUnitsWithoutDetachedOnes > 0;

    /// <summary>One company as the solver sees it, read on the main thread; the field trial plans its drags from the same reading.</summary>
    internal static ArrayCompany Read(Formation f)
    {
        var place = PlaceOf(f);
        return new ArrayCompany(f.Index, place.x, place.y, f.Width, f.MinimumWidth, f.MaximumWidth, f.Depth, f.CountOfUnitsWithoutDetachedOnes,
            MarshalShapeRules.KeepsWidth(ShapeOf(f), MarshalHooks.KeepShape), f.Direction.x, f.Direction.y);
    }

    private static ArrayShape ShapeOf(Formation f) => f.ArrangementOrder.OrderEnum switch
    {
        ArrangementOrder.ArrangementOrderEnum.Column => ArrayShape.Column,
        ArrangementOrder.ArrangementOrderEnum.Circle => ArrayShape.Circle,
        ArrangementOrder.ArrangementOrderEnum.Square => ArrayShape.Square,
        ArrangementOrder.ArrangementOrderEnum.Skein => ArrayShape.Skein,
        _ => ArrayShape.Line,
    };

    private static Vec2 PlaceOf(Formation f) =>
        f.OrderPositionIsValid && f.GetReadonlyMovementOrderReference().MovementState == MovementOrder.MovementStateEnum.Hold ? f.OrderPosition : f.CurrentPosition;

    private static bool IsColumn(Formation f) => f.ArrangementOrder.OrderEnum == ArrangementOrder.ArrangementOrderEnum.Column;

    private static void Build(Mission mission, Formation f, Formation? simulation, ArrayPlacement placement, WorldPosition lineBegin,
        List<WorldPosition>? frames, List<(Formation, int, float, WorldPosition, Vec2)>? changes)
    {
        // A column's custom width must be its own, or the long line branch transposes it (6.3). A kept circle, square or skein carries its
        // own width through the solver (the placement width is the company's width), so FormOrder.cs:116-146 rebuilds the size it already has.
        var width = IsColumn(f) ? f.Arrangement.FlankWidth : placement.Width;
        // A kept circle's width is nudged so the engine's float round trip keeps every file (MarshalShapeRules.CircleWidthNudge).
        if (MarshalShapeRules.KeepsWidth(ShapeOf(f), MarshalHooks.KeepShape))
            width = MarshalShapeRules.WidthToSet(ShapeOf(f), width);
        var direction = new Vec2(placement.DirX, placement.DirY);
        var position = mission.GetStraightPathToTarget(new Vec2(placement.X, placement.Y), lineBegin);

        // Vanilla replaces the simulation copy inside the fit function only (OrderController.cs:1336-1339) and runs the frames on the dictionary's
        // copy (:1329, :1410), which syncs its spacing (Formation.cs:3121). A replacement kept for the frames would cost a new Formation per company
        // on every preview frame, so the fit test alone gets it.
        var fit = simulation != null && simulation.UnitSpacing != f.UnitSpacing ? new Formation(null, -1) : simulation;

        // Vanilla's DecreaseUnitSpacingAndWidthIfNotAllUnitsFit (1334-1357), over the public overload that Patch92 scopes.
        var reduction = 0;
        var unitIndex = f.CountOfUnitsWithoutDetachedOnes - 1;
        var actualWidth = width;
        do
        {
            f.GetUnitPositionWithIndexAccordingToNewOrder(fit, unitIndex, in position, in direction, width, f.UnitSpacing - reduction,
                out var last, out _, out actualWidth);
            if (last.HasValue)
                break;
            reduction++;
        }
        while (f.UnitSpacing - reduction >= 0);
        reduction = Math.Min(reduction, f.UnitSpacing);
        if (reduction > 0)
            width = actualWidth;

        if (frames != null)
        {
            for (var index = 0; index < f.CountOfUnitsWithoutDetachedOnes; index++)
            {
                f.GetUnitPositionWithIndexAccordingToNewOrder(simulation, index, in position, in direction, width, f.UnitSpacing - reduction,
                    out var unitPosition, out _);
                if (unitPosition.HasValue)
                    frames.Add(unitPosition.Value);
            }
        }

        changes?.Add((f, reduction, width, position, direction));
    }
}
