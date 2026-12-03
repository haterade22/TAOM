using System;
using System.Collections.Generic;
using System.Globalization;
using TAOM.Core.Validation;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Features.Chariot;

/// <summary>
/// What the engine says about one chariot mount: the skeleton name of its action set, its Monster id, the name and the bone count of the
/// skeleton the visuals really hold, and its agent scale. A run reads these so a person sees which rig the game used, whatever the data
/// asked for. <see cref="None"/> is a mount nobody read.
/// </summary>
internal readonly record struct ChariotMountIdentity(string Skeleton, string Monster, string Visual, int Bones, float Scale)
{
    internal static readonly ChariotMountIdentity None = new("", "", "", -1, float.NaN);

    /// <summary>True for a mount that was read (every unread field of <see cref="None"/> is empty, -1 or no number; a skeleton has at least one bone).</summary>
    internal bool IsKnown => !string.IsNullOrEmpty(Skeleton) || !string.IsNullOrEmpty(Monster) || !string.IsNullOrEmpty(Visual) || Bones > 0;
}

/// <summary>
/// One read of the player's chariot riders: the riders of the chariot troop seen so far that still live, how many of those still sit on a living
/// chariot mount (<see cref="ChariotTrialRules.IsChariotSkeleton"/>), the highest speed in metres per second of a living chariot mount this tick (0 when
/// none lives), and the identity of one living mount: the kept rider's, else the first rider's (the mount of a rider on any skeleton, so a
/// run with no chariot mount still shows what it rode).
/// </summary>
internal readonly record struct ChariotReading(int Alive, int Mounted, float TopSpeed, ChariotMountIdentity Mount);

/// <summary>
/// The times and the pass rule of the chariot gait step of the command trial: the chariot rig and its animation clips are data, and a new
/// team on a twin skeleton is tested by swapping the horse and the harness of the trial's chariot troop. The step checks what a number
/// can: the team stands while held, runs when charged, and its riders sit on a chariot rig. It reports which rig the game used. A person
/// reads the pictures.
/// </summary>
internal static class ChariotTrialRules
{
    /// <summary>
    /// The chariot rig's skeleton name and the start of every twin's: the Wainrider chariot and the ram chariot use <c>horse_skeleton_chariot</c> and a
    /// twin skeleton is named <c>horse_skeleton_chariot_</c> and a suffix. The prefix also holds <c>horse_skeleton_chariot_unused</c>, a skeleton no action set uses.
    /// </summary>
    internal const string SkeletonPrefix = "horse_skeleton_chariot";

    /// <summary>Real seconds the step waits for a living chariot rider: the riders are built from the mission tick after deployment.</summary>
    internal const float ChariotWaitSeconds = 20f;

    /// <summary>
    /// The orbit's own distance from the kept rider that the step asks for, which with <see cref="LowViewLookUnits"/> should show the team's feet. The keep starts
    /// at 16 m (<c>SeatOrbit.StartDistance</c>) and the orbit stops at 4 m (<c>SeatOrbit.MinDistance</c>). Four runs showed that stills from 9 m and from above cannot show
    /// a paw or a wheel on the ground in grass (<c>CLIP_TEST_PLAN_2026-11-29.md</c>, section 5); 6 m should keep the whole team in the picture at the low pitch, which no run has shown yet.
    /// The camera never goes below <c>SeatCameraMath.MinHeight</c> (1.5 m) above the ground (<c>SeatSession.OrbitFrame</c>), the orbit aims at the rider's chest, and nothing keeps the
    /// camera out of agents, mounts or carts: at 6 m and a level pitch it can sit among other riders.
    /// </summary>
    internal const float CloseMetres = 6f;

    /// <summary>
    /// The notches that take the orbit from its start distance to <see cref="CloseMetres"/>. <c>SeatSession.KeepPress</c> begins every orbit at <c>SeatOrbit.StartDistance</c>
    /// (<c>SeatOrbit.Begin</c>), and <c>SeatOrbit.Step</c> multiplies the distance by <c>ZoomPerNotch</c> to the power of the notches, a fraction included, so one input gives
    /// the distance exactly (7.67 notches for 6 m), whatever the frame rate and whatever the easing of the orbit's point does. A measured distance from the camera to the rider
    /// cannot steer a wheel: it includes the lag of that point, which starts 16 m out on the look line, not at the rider.
    /// </summary>
    internal static readonly float CloseNotches = (float)(Math.Log(CloseMetres / SeatOrbit.StartDistance) / Math.Log(SeatOrbit.ZoomPerNotch));

    /// <summary>
    /// The look pitch of the view input. <c>SeatOrbit.Step</c> adds <c>LookPitch * SeatOrbit.LookPerUnit</c> (0.0035) to the pitch
    /// and clamps the sum to <c>MinPitch</c> (0.05 rad) and <c>MaxPitch</c> (1.45 rad), and a positive pitch looks down (<c>SeatOrbit.Look</c> gives a
    /// look height of minus the sine), so a negative input levels the view. -1000 is -3.5 rad, more than the 1.4 rad between the two limits: the view
    /// ends at <c>MinPitch</c> from any start pitch.
    /// </summary>
    internal const float LowViewLookUnits = -1000f;

    /// <summary>
    /// The one input of the step's close view: the notches of <see cref="CloseNotches"/> and the pitch of <see cref="LowViewLookUnits"/>, and no movement key.
    /// <c>SeatKeepRule.LetsGo</c> reads only Right, Forward and Lift, so this input keeps the keep; a test holds that.
    /// </summary>
    internal static readonly SeatInput LowView = new(Right: 0f, Forward: 0f, Lift: 0f, ZoomNotches: CloseNotches, LookYaw: 0f, LookPitch: LowViewLookUnits, Fast: false);

    /// <summary>Real seconds the held army stands before the charge: a chariot is heavy and walks into its rank after the deployment.</summary>
    internal const float StandSeconds = 8f;

    /// <summary>The last seconds of the stand: <c>stand</c> is the highest mount speed in them, because the riders still walk into their ranks when the Stop order comes.</summary>
    internal const float StandWindowSeconds = 2f;

    /// <summary>Real seconds the army charges. The highest mount speed over them is <c>top</c>.</summary>
    internal const float ChargeSeconds = 14f;

    /// <summary>Real seconds the army is held again after the charge.</summary>
    internal const float StopSeconds = 8f;

    /// <summary>The last seconds of the stop wait: <c>stop</c> is the highest mount speed in them, after the team had time to slow down.</summary>
    internal const float StopWindowSeconds = 2f;

    /// <summary>
    /// Real seconds after the charge order at which the charge pictures are taken: the team starting, the middle of the run and the end of it.
    /// The stand picture is at the end of the stand, the stop picture at the end of the stop.
    /// </summary>
    internal static readonly IReadOnlyList<float> ChargePictureSeconds = new[] { 1.5f, 4f, 7f, 10.5f, 13f };

    /// <summary>The pictures the step takes: stand, the charge pictures, stop.</summary>
    internal static readonly int PictureCount = 2 + ChargePictureSeconds.Count;

    /// <summary>The pictures a run needs: one in the stand, four in the charge, one in the stop.</summary>
    internal const int PicturesAtLeast = 6;

    /// <summary>
    /// The speed the charged team must reach: the warg step's floor (<c>WargTrialRules</c>), twice the spider step's 3 m/s, so a team that walks on after the
    /// Charge order fails. The number is borrowed from those rules, not measured on a chariot: the first runs show what a chariot reaches.
    /// </summary>
    internal const float TopAtLeastMetresPerSecond = 6f;

    /// <summary>The speed the held team may show (the spider step's number). A stand clip that slides the mount along would show here.</summary>
    internal const float StandAtMostMetresPerSecond = 1.5f;

    /// <summary>True when a skeleton name is the chariot rig or a twin of it. A name that is null or empty is not.</summary>
    internal static bool IsChariotSkeleton(string? name) =>
        name != null && name.StartsWith(SkeletonPrefix, StringComparison.Ordinal);

    /// <summary>
    /// <paramref name="riders"/> are the chariot troop's riders at the first reading and <paramref name="mounted"/> those of them on a chariot mount then.
    /// The stop speed and the mounted count at the end are not in the rule: the riders may be in a fight by the end, and the facts show them to a person.
    /// A speed that is no number fails.
    /// </summary>
    internal static bool Passes(int riders, int mounted, float stand, float top, int pictures) =>
        riders >= 1
        && mounted >= riders
        && FiniteFloatValidator.IsFiniteAtLeast(top, TopAtLeastMetresPerSecond)
        && FiniteFloatValidator.IsFiniteAtMost(stand, StandAtMostMetresPerSecond)
        && pictures >= PicturesAtLeast;

    /// <summary>
    /// <paramref name="viewPitch"/> (radians) and <paramref name="viewDistance"/> (metres, camera to the kept rider's chest) are read at the last picture. They are in no rule:
    /// they show a person whether the close view took, since a once-input the Seat drops leaves no other trace. A value that is no number reads as <c>none</c>.
    /// </summary>
    internal static string Facts(int riders, int mounted, int mountedEnd, float stand, float top, float stop, int pictures, ChariotMountIdentity mount, float viewPitch, float viewDistance) =>
        "riders=" + Whole(riders) + " mounted=" + Whole(mounted) + " mounted_end=" + Whole(mountedEnd) + " stand=" + Tenth(stand) + " top=" + Tenth(top)
        + " stop=" + Tenth(stop) + " pictures=" + Whole(pictures) + Identity(mount)
        + " view_pitch=" + OrNone(viewPitch, "F2") + " view_distance=" + OrNone(viewDistance, "F1");

    /// <summary>The facts of a run that found no rider on a chariot mount in time: the riders, and the mount they rode, if any was read.</summary>
    internal static string NoChariotFacts(int riders, int mounted, ChariotMountIdentity mount) =>
        "reason=no-chariots riders=" + Whole(riders) + " mounted=" + Whole(mounted) + Identity(mount);

    /// <summary>A name as one word: no whitespace, so it stays one <c>key=value</c> word of the line; "none" for no name.</summary>
    internal static string Word(string? raw)
    {
        if (raw == null || raw.Trim().Length == 0)
            return "none";
        return string.Join("_", raw.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    private static string Identity(ChariotMountIdentity mount) =>
        " skeleton=" + Word(mount.Skeleton) + " monster=" + Word(mount.Monster) + " visual=" + Word(mount.Visual)
        + " bones=" + Whole(mount.Bones) + " scale=" + mount.Scale.ToString("F2", CultureInfo.InvariantCulture);

    private static string OrNone(float value, string format) =>
        FiniteFloatValidator.IsFinite(value) ? value.ToString(format, CultureInfo.InvariantCulture) : "none";

    private static string Whole(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Tenth(float value) => value.ToString("F1", CultureInfo.InvariantCulture);
}
