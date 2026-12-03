using System;

namespace TAOM.Client.Features.MapTour;

/// <summary>Where the map camera is, how far it stands from its target and how steep it looks down, in degrees.</summary>
internal readonly struct MapTourCameraPose
{
    private const float Tolerance = 0.25f, DistanceTolerance = 0.01f;

    /// <summary>The engine puts the camera at its distance plus this behind the target (<c>MapCameraView.ComputeMapCamera</c>).</summary>
    private const float BehindTarget = 2f;

    private const double SteepestTilt = Math.PI * 99.0 / 200.0, DegreesPerRadian = 180.0 / Math.PI;

    public MapTourCameraPose(float x, float y, float z, float distance, float tilt) => (X, Y, Z, Distance, Tilt) = (x, y, z, distance, tilt);

    public float X { get; }

    public float Y { get; }

    public float Z { get; }

    public float Distance { get; }

    public float Tilt { get; }

    /// <summary>The tilt the engine gives a camera at this distance over free ground (<c>MapCameraView.CalculateCameraElevation</c> and its cap).</summary>
    internal static float TiltAt(float distance) => (float)(Math.Min(distance * 0.0075 + 0.35, SteepestTilt) * DegreesPerRadian);

    internal bool Within(MapTourCameraPose other, float range) =>
        Math.Abs(X - other.X) <= range && Math.Abs(Y - other.Y) <= range && Math.Abs(Z - other.Z) <= range;

    /// <summary>The camera looks north (<see cref="IMapTourHost.JumpCamera"/>), so it shares the target's x and stands south of it, at most its distance away.</summary>
    internal bool IsOver(float x, float y) => Math.Abs(X - x) <= Tolerance && y - Y >= -Tolerance && y - Y <= Distance + BehindTarget + Tolerance;

    internal bool LooksAt(float x, float y, float height) => Math.Abs(Distance - height) <= DistanceTolerance && IsOver(x, y);
}

/// <summary>
/// What the map tour needs from the game (#1709), narrow enough that a test fakes it. Every call comes from the map screen's frame on the
/// main thread. The engine facts behind each call are in docs/features/map-tour.md.
/// </summary>
internal interface IMapTourHost
{
    /// <summary>Why the map is not free for a tour now (a menu, a window that pauses the game), or null.</summary>
    string? Interruption { get; }

    /// <summary>Where the camera is now.</summary>
    MapTourCameraPose Camera { get; }

    /// <summary>Stops the campaign's time and locks it.</summary>
    void HoldTime();

    /// <summary>Takes the lock away; the time stays stopped. Does nothing when <see cref="HoldTime"/> did not run.</summary>
    void ReleaseTime();

    /// <summary>
    /// Puts the camera over this place in the next frame, facing north, with no flight. A flight goes through the hills, and the engine then
    /// raises the tilt and never lowers it. The zoom comes with <see cref="ZoomCamera"/>, one frame later.
    /// </summary>
    void JumpCamera(float x, float y);

    /// <summary>Sends the camera to this distance on the spot, with the tilt that belongs to it. It arrives some frames later.</summary>
    void ZoomCamera(float height);

    /// <summary>The camera takes no more input and stays where it is.</summary>
    void HoldCamera();

    /// <summary>The camera takes input again and goes back to the main party at the distance it had.</summary>
    void ReleaseCamera();

    /// <summary>Hides the model of every settlement that shows now. The nameplates stay.</summary>
    void HideModels();

    /// <summary>Shows the models <see cref="HideModels"/> hid. Does nothing when none is hidden.</summary>
    void ShowModels();

    /// <summary>How many models are hidden by the tour now.</summary>
    int HiddenModels { get; }

    /// <summary>How many of the hidden models the game has shown again by itself.</summary>
    int HiddenModelsShownAgain();

    /// <summary>The settlements whose centre is on the screen.</summary>
    int SettlementsInView();

    MapTourThreadTimes ReadThreadTimes();

    void Log(string line);
}
