using TAOM.Core.Logging;

namespace TAOM.Features.SkeletonBuffer;

/// <summary>
/// Static bridge from <c>TAOM.Client</c>'s Patch191 transpiler and helmet-fit gate to core's logger and
/// <see cref="HelmetFitBudget"/>, populated once in <see cref="SkeletonBufferModule.InitializeStatics"/>.
/// </summary>
internal static class SkeletonBufferPatchContext
{
    internal static IModLogger? Logger { get; set; }

    internal static HelmetFitBudget? Budget { get; set; }
}
