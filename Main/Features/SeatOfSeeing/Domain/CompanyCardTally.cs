using System;

namespace TAOM.Features.SeatOfSeeing.Domain;

/// <summary>
/// The strength baseline of each company, and the "+" while reinforcements have just joined it. Plain state with no engine type: the session
/// feeds it the count alive, the soldiers new to the side and the soldiers moved between companies each time it reads the companies.
/// Time is mission seconds.
/// </summary>
internal sealed class CompanyCardTally
{
    /// <summary>The seconds after the first battle read in which the baseline still takes the largest count and joiners are ignored: the spawn finishes in the first moments. A transfer moves the baseline in this window too.</summary>
    internal const float SettleSeconds = 3f;

    /// <summary>The seconds a "+" shows after reinforcements joined.</summary>
    internal const float PlusSeconds = 10f;

    private readonly int[] _baseline = new int[CompanyCardRules.MaxCards];
    private readonly float[] _lastJoin = new float[CompanyCardRules.MaxCards];
    private readonly bool[] _joined = new bool[CompanyCardRules.MaxCards];
    private float _battleSince = float.NaN;

    /// <summary>The count the company's strength is measured against; 0 for a company never seen with soldiers.</summary>
    internal int Baseline(int index) => InRange(index) ? _baseline[index] : 0;

    /// <summary>The company had soldiers at some time in this battle, so an emptied one keeps a greyed card.</summary>
    internal bool HadSoldiers(int index) => Baseline(index) > 0;

    /// <summary>True for <see cref="PlusSeconds"/> after reinforcements joined the company.</summary>
    internal bool Reinforced(int index, float now) => InRange(index) && _joined[index] && now - _lastJoin[index] < PlusSeconds;

    /// <summary>
    /// One read of a company. <paramref name="joined"/> is the count of soldiers new to the side, <paramref name="moved"/> the net count moved
    /// in (positive) or out (negative) by a transfer order. Soldiers lost never lower the baseline; a transfer moves it with the soldiers. In deployment (<c>battle</c> false) no one can die, so the baseline is who is alive.
    /// </summary>
    internal void Observe(int index, int alive, int joined, int moved, bool battle, float now)
    {
        if (!InRange(index))
            return;

        if (battle && float.IsNaN(_battleSince))
            _battleSince = now;

        var alivePositive = Math.Max(0, alive);
        if (!battle)
        {
            _baseline[index] = alivePositive;
            return;
        }

        var baseline = _baseline[index] + moved;
        if (now - _battleSince >= SettleSeconds)
        {
            baseline += Math.Max(0, joined);
            if (joined > 0)
            {
                _joined[index] = true;
                _lastJoin[index] = now;
            }
        }

        _baseline[index] = Math.Max(baseline, alivePositive);
    }

    private static bool InRange(int index) => index >= 0 && index < CompanyCardRules.MaxCards;
}
