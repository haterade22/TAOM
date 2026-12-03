using BehaviorTreeWrapper.AbstractDecoratorsListeners;

namespace BehaviorTreeWrapper.Decorators;

public class WaitNSecondsTickDecorator : BannerlordTickTimedDecorator
{
    private readonly float _waitSeconds;
    private float? _lastTime;

    public WaitNSecondsTickDecorator(double timeToWait)
        : base(timeToWait)
    {
        _waitSeconds = (float)timeToWait;
    }

    public override bool Evaluate()
    {
        if (!_lastTime.HasValue)
        {
            _lastTime = TreeClock.Now;
            return false;
        }
        if (TreeClock.Now - _lastTime > _waitSeconds)
        {
            _lastTime = null;
            return true;
        }
        return false;
    }

    public override void Notify(object[] data) { }
}
