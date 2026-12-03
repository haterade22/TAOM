namespace TAOM.Features.MotionMatrixFix;

/// <summary>The MCM toggle of the dynamic shadow motion fix (CrashReport page, Master group).</summary>
public interface IMotionMatrixFixSettingsProvider
{
    /// <summary>"Dynamic Shadow Motion Fix". Read once, at the first main menu.</summary>
    bool Enabled { get; }
}
