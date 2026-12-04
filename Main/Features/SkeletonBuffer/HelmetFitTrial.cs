namespace TAOM.Features.SkeletonBuffer;

/// <summary>
/// Process-wide switch for the <c>helmets_full_off</c> and <c>helmets_full</c> command trial steps (#1728):
/// null lets the launch Skeleton Buffer Guard setting decide, true forces the helmet fit budget on, and false
/// forces it off, so one launch can compare off against on whatever the saved setting is. Set by
/// <c>CommandTrialRun</c> before each battle opens and cleared to null when the run closes or resets.
/// </summary>
internal static class HelmetFitTrial
{
    internal static bool? Override { get; set; }
}
