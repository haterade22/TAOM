using System;
using BehaviorTrees;
using BehaviorTrees.Nodes;

namespace BehaviorTreeWrapper.Tasks;

public class SleepTask : BTTask
{
    private readonly float _sleepSeconds;
    private float _lastTime;
    private bool _isExecuting;

    public SleepTask(TimeSpan timeSpan)
    {
        _sleepSeconds = (float)timeSpan.TotalSeconds;
    }

    public override BTTaskStatus Execute()
    {
        if (_isExecuting)
        {
            if (TreeClock.Now - _lastTime > _sleepSeconds)
            {
                _isExecuting = false;
                return BTTaskStatus.FinishedWithTrue;
            }
            return BTTaskStatus.Running;
        }
        _isExecuting = true;
        _lastTime = TreeClock.Now;
        return BTTaskStatus.Running;
    }
}
