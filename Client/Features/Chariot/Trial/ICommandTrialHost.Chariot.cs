using TAOM.Features.Chariot;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

internal partial interface ICommandTrialHost
{
    /// <summary>
    /// The player's riders of the chariot troop: the living ones among those seen so far, how many of them still sit on a living chariot mount (a mount whose
    /// action set's skeleton name starts with the chariot rig's), the highest planar speed in metres per second of a living chariot mount, and the identity of
    /// one living mount (the kept rider's, else the first rider's). It reads agents: call it after the in-mission-tick marker.
    /// </summary>
    ChariotReading ReadChariots();

    /// <summary>Chooses a living rider of the chariot troop who sits on a living chariot mount as the target of the next keep; false when there is none. It reads agents: call it after the in-mission-tick marker.</summary>
    bool ChooseChariotRider();

    /// <summary>The pitch in radians of the combat camera, positive looking down, or NaN when it cannot be read. A read: the step takes it at its last picture.</summary>
    float ViewPitch();
}
