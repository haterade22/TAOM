using System;

namespace TAOM.Core.Logging;

/// <summary>
/// Runs the body of an <c>OnAgentRemoved</c> override. <c>Mission.OnAgentRemoved</c> has no catch around its behavior
/// loop, so a throw skips every later behavior and the engine's own removal bookkeeping; here it is counted as a
/// swallowed outcome instead. Any thread.
/// </summary>
public static class GuardedRemoval
{
    public static void Run(string feature, string site, Action body)
    {
        try { body(); }
        catch (Exception ex) { Outcomes.Swallowed(feature, site, ex); }
    }

    public static Action Wrap(string feature, string site, Action body) =>
        () => Run(feature, site, body);
}
