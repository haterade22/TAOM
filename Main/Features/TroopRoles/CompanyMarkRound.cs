using System;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// When the next company is counted (#1722): one after another, evenly over <see cref="Seconds"/>, so each is counted about once a second and two never fall in one frame. A
/// company that was never counted does not wait, so its marker is right soon after it appears.
/// </summary>
public sealed class CompanyMarkRound
{
    public const float Seconds = 1f;

    private int _companies;
    private float _since = Seconds;

    /// <summary>The place of the company that is next.</summary>
    public int Place { get; private set; }

    /// <summary>Every company of the round was taken: the caller gathers the companies again.</summary>
    public bool IsOver => Place >= _companies;

    /// <summary>The wait is over.</summary>
    public bool IsDue => _since >= Seconds / Math.Max(_companies, 1);

    /// <summary>A time that is not a number does not pass the comparison, so it never sticks in the clock.</summary>
    public void Pass(float seconds)
    {
        if (seconds > 0f)
            _since = Math.Min(_since + seconds, Seconds);
    }

    /// <summary>A new round. With no company the wait starts again, so an empty field is not searched each frame.</summary>
    public void Begin(int companies)
    {
        _companies = companies;
        Place = 0;
        if (companies == 0)
            _since = 0f;
    }

    /// <summary>The company at <see cref="Place"/> is being counted.</summary>
    public void Take()
    {
        Place++;
        _since = 0f;
    }
}
