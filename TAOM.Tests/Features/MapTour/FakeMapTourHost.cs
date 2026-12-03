using System;
using System.Collections.Generic;
using TAOM.Client.Features.MapTour;

namespace TAOM.Tests.Features.MapTour;

/// <summary>A hand-written host: the camera stands still after <see cref="CameraTicks"/> reads, and every thread works a fixed time for each frame.</summary>
internal sealed class FakeMapTourHost : IMapTourHost
{
    public readonly List<string> Calls = new();
    public readonly List<string> Lines = new();
    public int CameraTicks = 3;
    public bool CameraNeverStill;
    public float CameraDrift;
    /// <summary>So many reads after a jump the camera is still at the old place, as when the map does not tick.</summary>
    public int JumpReads;
    /// <summary>Degrees the ground adds to the camera's tilt.</summary>
    public float TiltRaise;
    public int ModelsOnTheMap = 40;
    public string? InterruptionValue;
    public bool HideThrows, ShowThrows, ReleaseCameraThrows;
    public int ShownAgain;
    public bool Hidden;
    public double ShownMainMs = 4.0, HiddenMainMs = 3.0, ShownRenderMs = 6.0, HiddenRenderMs = 4.5;

    private readonly Dictionary<int, double> _threads = new() { [1] = 0.0, [2] = 0.0, [3] = 0.0 };
    private float _x, _y, _height = 15f, _wobble;
    private int _reads, _jumpReadsLeft;

    /// <summary>The threads' work for one frame.</summary>
    public void Frame()
    {
        _threads[1] += Hidden ? HiddenMainMs : ShownMainMs;
        _threads[2] += Hidden ? HiddenRenderMs : ShownRenderMs;
        _threads[3] += 1.0;
    }

    public string? Interruption => InterruptionValue;

    public MapTourCameraPose Camera
    {
        get
        {
            if (_jumpReadsLeft-- > 0)
                return new MapTourCameraPose(_x + 500f, _y, 60f, 15f, 26.5f);

            _reads++;
            if (CameraNeverStill || _reads <= CameraTicks)
                _wobble = _reads % 2 + 1f;
            return new MapTourCameraPose(_x + CameraDrift, _y - 5f - _wobble, 60f, _height, MapTourCameraPose.TiltAt(_height) + TiltRaise);
        }
    }

    public void HoldTime() => Calls.Add("hold time");

    public void ReleaseTime() => Calls.Add("release time");

    public void JumpCamera(float x, float y)
    {
        Calls.Add(FormattableString.Invariant($"jump {x} {y}"));
        (_x, _y, _wobble, _reads, _jumpReadsLeft) = (x, y, 0f, 0, JumpReads);
    }

    public void ZoomCamera(float height)
    {
        Calls.Add(FormattableString.Invariant($"zoom {height}"));
        _height = height;
    }

    public void HoldCamera() => Calls.Add("hold camera");

    public void ReleaseCamera()
    {
        Calls.Add("release camera");
        if (ReleaseCameraThrows)
            throw new InvalidOperationException("camera");
    }

    public void HideModels()
    {
        Calls.Add("hide");
        if (HideThrows)
            throw new InvalidOperationException("hide");

        Hidden = true;
    }

    public void ShowModels()
    {
        Calls.Add("show");
        if (ShowThrows)
            throw new InvalidOperationException("show");

        Hidden = false;
    }

    public int HiddenModels => Hidden ? ModelsOnTheMap : 0;

    public int HiddenModelsShownAgain() => ShownAgain;

    public int SettlementsInView() => 12;

    public MapTourThreadTimes ReadThreadTimes() => new(1, new Dictionary<int, double>(_threads), _threads[1] + _threads[2] + _threads[3]);

    public void Log(string line) => Lines.Add(line);
}
