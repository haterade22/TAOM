using System;
using System.Collections.Generic;

namespace TAOM.Features.Diplomacy.WarVotes;

/// <summary>
/// The call-to-war votes that wait for their turn (#1697): the campaign tick runs one, so a war between two large blocs
/// does not hold all of them in one frame. A vote that starts others sends them to the end. No engine type, main thread only.
/// </summary>
public sealed class WarVoteQueue
{
    private readonly Queue<(Func<object?> Turn, Action<object> Run)> _waiting = new();
    private bool _open;
    private object? _running;

    public int Count => _waiting.Count;

    /// <summary>A campaign starts that runs the queue. Until then every vote stays with the engine.</summary>
    public void BeginCampaign()
    {
        _waiting.Clear();
        _open = true;
    }

    /// <summary>
    /// True: the vote waits, and the engine must not run it now. False: the engine runs it. <paramref name="turn"/> gives the vote
    /// as it is when its turn comes, or null when it has no reason any more; <paramref name="run"/> hands that one to the engine.
    /// </summary>
    public bool Defer(object vote, Func<object?> turn, Action<object> run)
    {
        if (!_open || ReferenceEquals(vote, _running))
            return false;
        _waiting.Enqueue((turn, run));
        return true;
    }

    /// <summary>Runs the oldest vote that is still allowed and drops the ones before it that are not. False when none is left.</summary>
    public bool RunNext()
    {
        while (_waiting.Count > 0)
        {
            var next = _waiting.Dequeue();
            var vote = next.Turn();
            if (vote == null)
                continue;
            _running = vote;
            try
            {
                next.Run(vote);
            }
            finally
            {
                _running = null;
            }
            return true;
        }
        return false;
    }
}
