using System;
using TAOM.Core.Logging;

namespace TAOM.Features.BoardIsSet.Autorun;

/// <summary>Builds the driver only in a process the launcher armed, so a player's session has none.</summary>
internal static class BoardAutorunStart
{
    internal static BoardAutorunDriver? Driver(BoardAutorunPlan plan, Func<BoardAutorunDriver> build, IModLogger logger)
    {
        if (plan.Problem != null)
            logger.LogWarning("[BoardIsSet][Autorun] not armed: " + plan.Problem);
        return plan.Armed ? build() : null;
    }
}
