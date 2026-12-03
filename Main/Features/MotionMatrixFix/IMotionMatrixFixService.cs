namespace TAOM.Features.MotionMatrixFix;

/// <summary>Installs the dynamic shadow motion fix once (docs/features/motion-matrix-fix.md).</summary>
public interface IMotionMatrixFixService
{
    /// <summary>
    /// Finds the 11 bytes in the loaded <c>TaleWorlds.Native.dll</c> and, when every check passes, swaps them so that only the
    /// main view stamps a mesh with the frame number. Runs once; later calls do nothing. Never throws. Ends in one
    /// <c>[MotionMatrix] ON</c> or <c>[MotionMatrix] OFF: &lt;reason&gt;</c> line. Main thread, at the first main menu.
    /// </summary>
    void Install();
}
