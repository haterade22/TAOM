namespace TAOM.Features.BoardIsSet.Muster;

/// <summary>
/// A kind of squad that a kind of ground treats alike, for the guide to a hex. <see cref="All"/> stands for every group when the ground treats them all the same, <see cref="Others"/>
/// for every group that no row before it names.
/// </summary>
internal enum GroundGroup
{
    All,
    Others,
    Foot,
    BattleLine,
    Shooters,
    Chargers,
    Skirmishers,
    Riders,
    Beasts,
}
