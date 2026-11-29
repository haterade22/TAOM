using System.Collections.Generic;
using TAOM.Features.MarshalsWord.Domain;

namespace TAOM.Adapters;

/// <summary>
/// What the two stances read and write on the field (docs/features/marshal-stances.md): one player company's centre and reach, every enemy
/// company with units left, and the two orders a stance gives. A company is <c>Formation.Index</c> of the player's team and an enemy key is
/// <c>TeamIndex * 16 + Formation.Index</c>, re-resolved on each call, so no formation is held between frames. Main thread only, from the mission tick.
/// </summary>
internal interface IMarshalStanceAdapter
{
    /// <summary>The company's centre and class, or null when it cannot be found or has no units. <c>Arrived</c> is false here: the driver reads it from the order adapter.</summary>
    StanceCompanyRead? ReadCompany(int company);

    /// <summary>Every company with units of a team the player's team is at war with.</summary>
    IReadOnlyList<EnemyRead> ReadEnemies();

    /// <summary>Charges the enemy company on the master controller. False when the company or the enemy cannot be found.</summary>
    bool Charge(int company, int enemyKey);

    /// <summary>Sends the company to a point on the master controller, at the given height when it is a number. False when the company cannot be found or the position is not valid (a number pair and a scene).</summary>
    bool MoveTo(int company, float x, float y, float z);
}
