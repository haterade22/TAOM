namespace TAOM.Adapters;

/// <summary>
/// The write side of the native agent capacity patch (ADR-007): hold every other thread, check that none is in or
/// returning into the code being changed, write, verify, and roll back or forward when a write fails. Main thread only.
/// The call order is <c>Prepare</c>, <c>MakeWritable</c>, then <c>TryOnce</c> per attempt; <c>RestoreProtection</c> and
/// <c>Release</c> always follow, in that order, in the caller's <c>finally</c>. Nothing here throws.
/// </summary>
public interface INativeCodeWriterAdapter
{
    /// <summary>Copies the batch, validates every index, reads the engine code the call test needs, binds and compiles the window's methods, and starts a no-garbage-collection region (last). False with a reason when any step fails; the buffers are then already freed.</summary>
    bool Prepare(NativeWriteBatch batch, out string? reason);

    /// <summary>Gives every page of the batch its new protection. -1 when every page changed; otherwise the index of the page that failed, with the earlier pages already restored.</summary>
    int MakeWritable();

    /// <summary>One window: hold the other threads, check them, preflight again, write, verify, recover. The threads run again before it returns.</summary>
    NativeBarrierOutcome TryOnce();

    /// <summary>Sleeps between attempts, outside any window.</summary>
    void Pause(int milliseconds);

    /// <summary>Puts every changed page back to its old protection. Returns the number of pages that could not be restored (they stay writable, which changes nothing the engine does).</summary>
    int RestoreProtection();

    /// <summary>Ends the no-garbage-collection region and frees the buffers. A warning text when a collection ran during the change, otherwise null. Safe to call twice.</summary>
    string? Release();
}
