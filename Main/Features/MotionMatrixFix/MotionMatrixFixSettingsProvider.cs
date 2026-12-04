using TAOM.Features.CrashReport;

namespace TAOM.Features.MotionMatrixFix;

/// <summary>Reads the CrashReport MCM page. Off when MCM has no instance yet: the fix writes engine code, so it is opt-in.</summary>
public sealed class MotionMatrixFixSettingsProvider : IMotionMatrixFixSettingsProvider
{
    public bool Enabled => CrashReportSettings.Instance?.MotionMatrixFix ?? false;
}
