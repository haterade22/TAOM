namespace TAOM.Features.MotionMatrixFix;

/// <summary>Installs the dynamic shadow motion fix once (docs/features/motion-matrix-fix.md).</summary>
public interface IMotionMatrixFixService
{
    /// <summary>
    /// Finds the 139-byte site in the loaded <c>TaleWorlds.Native.dll</c> and, when every check passes, rewrites its two
    /// changed blocks (39 bytes) so that only views that also store the matrix (scene views and reflections, flag 0x20)
    /// stamp a mesh with the frame number, and every other view treats it as not new. Runs once; later calls do nothing.
    /// Never throws. Ends in one <c>[MotionMatrix]</c> line and one outcome line. Main thread, at the first main menu.
    /// </summary>
    void Install();
}
