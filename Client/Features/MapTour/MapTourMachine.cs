using System;
using System.Collections.Generic;

namespace TAOM.Client.Features.MapTour;

/// <summary>
/// The steps of one tour (#1709). For each stop and height: jump, zoom, wait, measure one half, change the models, wait, measure the
/// other half. The half that comes first alternates, so a slow drift does not always fall on the same one. <see cref="End"/> gives
/// everything back, whoever calls it.
/// </summary>
internal sealed class MapTourMachine
{
    internal const string Done = "done", Cancelled = "cancelled", MapLeft = "map_left";
    internal const double CameraWaitSeconds = 120.0;
    private const float StillRange = 0.01f, HeldRange = 0.05f, TiltRange = 0.5f;

    private enum Step { Start, Jump, Zoom, Settle, Measure }

    private readonly MapTourPlan _plan;
    private readonly IMapTourHost _host;
    private readonly List<double> _frames = new();
    private readonly List<string> _costs = new();

    private Step _step;
    private int _stop, _height, _ticks, _settlements;
    private double _elapsed;
    private bool _hidden, _secondHalf;
    private MapTourCameraPose? _lastPose, _heldPose;
    private MapTourThreadTimes? _windowStart;
    private MapTourHalf? _firstHalf;

    public MapTourMachine(MapTourPlan plan, IMapTourHost host) => (_plan, _host) = (plan, host);

    /// <summary>Why the tour ended, or null while it runs.</summary>
    internal string? EndReason { get; private set; }

    internal bool Measuring => _step == Step.Measure;

    private MapTourStop Stop => _plan.Stops[_stop];

    private float Height => _plan.Heights[_height];

    private bool HidesNow => _secondHalf != ((_stop + _height) % 2 == 1);

    /// <summary>One frame of the map screen. <paramref name="seconds"/> is the wall time since the last one.</summary>
    internal void Tick(double seconds)
    {
        if (EndReason != null)
            return;

        try
        {
            if (_host.Interruption is { } why)
            {
                End(why);
                return;
            }

            _elapsed += seconds;
            Run(seconds);
        }
        catch (Exception ex)
        {
            _host.Log(MapTourLines.Failure("the tour", ex));
            End("error");
        }
    }

    internal void End(string reason)
    {
        if (EndReason != null)
            return;

        EndReason = reason;
        Guarded("showing the models", _host.ShowModels);
        Guarded("giving the camera back", _host.ReleaseCamera);
        Guarded("giving the time back", _host.ReleaseTime);
        foreach (var cost in _costs)
            _host.Log(cost);
        _host.Log(MapTourLines.End(reason));
    }

    private void Run(double seconds)
    {
        switch (_step)
        {
            case Step.Start: Start(); break;
            case Step.Jump: Jump(); break;
            case Step.Zoom: Zoom(); break;
            case Step.Settle: Settle(); break;
            case Step.Measure: Measure(seconds); break;
        }
    }

    private void Start()
    {
        _host.Log(MapTourLines.Start(_plan));
        _host.HoldTime();
        GoToPlace();
    }

    private void GoToPlace()
    {
        _host.JumpCamera(Stop.X, Stop.Y);
        _lastPose = _heldPose = null;
        _secondHalf = false;
        Enter(Step.Jump);
    }

    private void Jump()
    {
        if (!_host.Camera.IsOver(Stop.X, Stop.Y))
        {
            GiveUpWhenLate();
            return;
        }

        _host.ZoomCamera(Height);
        Enter(Step.Zoom);
    }

    private void Zoom()
    {
        var pose = _host.Camera;
        var still = _lastPose is { } last && pose.Within(last, StillRange);
        _lastPose = pose;
        if (still && pose.LooksAt(Stop.X, Stop.Y, Height))
        {
            _host.HoldCamera();
            Enter(Step.Settle);
        }
        else
            GiveUpWhenLate();
    }

    private void GiveUpWhenLate()
    {
        if (!(_elapsed < CameraWaitSeconds))
            End("camera_not_still");
    }

    private void Settle()
    {
        if (_elapsed < _plan.SettleSeconds)
            return;

        if (_hidden != HidesNow)
        {
            ChangeModels();
            return;
        }

        if (_heldPose == null)
            ReadPlace();

        _frames.Clear();
        _ticks = 0;
        _windowStart = _host.ReadThreadTimes();
        Enter(Step.Measure);
    }

    private void ReadPlace()
    {
        var pose = _host.Camera;
        _heldPose = pose;
        _settlements = _host.SettlementsInView();
        if (!(Math.Abs(pose.Tilt - MapTourCameraPose.TiltAt(Height)) <= TiltRange))
            _host.Log(MapTourLines.Raised(Stop, Height, pose.Tilt));
    }

    private void ChangeModels()
    {
        if (_hidden)
            _host.ShowModels();
        else
            _host.HideModels();
        _hidden = !_hidden;
        Enter(Step.Settle);
    }

    /// <summary>The frame that began with the reading of the clocks is too long, so it counts for the processor time only.</summary>
    private void Measure(double seconds)
    {
        _ticks++;
        if (_ticks > 1)
            _frames.Add(seconds * 1000.0);
        if (_elapsed < _plan.MeasureSeconds || _frames.Count == 0)
            return;

        var cpu = MapTourCpu.Between(_windowStart!, _host.ReadThreadTimes(), _ticks);
        if (!_host.Camera.Within(_heldPose!.Value, HeldRange))
        {
            End("camera_moved");
            return;
        }

        HalfMeasured(new MapTourHalf(_hidden, MapTourFrames.Of(_frames), cpu, _host.HiddenModels, _hidden ? _host.HiddenModelsShownAgain() : 0));
    }

    private void HalfMeasured(MapTourHalf half)
    {
        _host.Log(MapTourLines.Half(Stop, Height, _heldPose!.Value.Tilt, _settlements, half));
        if (!_secondHalf)
        {
            _firstHalf = half;
            _secondHalf = true;
            ChangeModels();
            return;
        }

        _costs.Add(_hidden ? MapTourLines.Cost(Stop, Height, _firstHalf!, half) : MapTourLines.Cost(Stop, Height, half, _firstHalf!));
        if (_hidden)
            ChangeModels();
        NextPlace();
    }

    private void NextPlace()
    {
        if (++_height == _plan.Heights.Count)
        {
            _height = 0;
            _stop++;
        }

        if (_stop == _plan.Stops.Count)
            End(Done);
        else
            GoToPlace();
    }

    private void Enter(Step step)
    {
        _step = step;
        _elapsed = 0.0;
    }

    private void Guarded(string what, Action step)
    {
        try
        {
            step();
        }
        catch (Exception ex)
        {
            _host.Log(MapTourLines.Failure(what, ex));
        }
    }
}
