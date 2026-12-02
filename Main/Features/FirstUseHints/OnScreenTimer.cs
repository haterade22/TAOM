namespace TAOM.Features.FirstUseHints;

/// <summary>
/// The seconds a hint has been on screen within one scope, such as one battle (#882). A new scope, or a reset, starts the
/// count again at the next mark.
/// </summary>
public sealed class OnScreenTimer
{
    private object? _scope;
    private float _since;

    public float Seconds { get; private set; }

    public void Mark(object scope, float now)
    {
        if (!ReferenceEquals(scope, _scope))
        {
            _scope = scope;
            _since = now;
        }

        Seconds = now - _since;
    }

    public void Reset()
    {
        _scope = null;
        Seconds = 0f;
    }
}
