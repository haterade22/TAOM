using System;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.BattleHud.UI;

/// <summary>
/// Display state of the active morale drain on the crosshair target (#1748). Shows at most one of
/// Suppress or Demoralize when held with finite positive seconds left, and caches the formatted whole-seconds text.
/// </summary>
internal sealed class TargetFearState
{
    private const float MaxShown = 100000f;

    private int _shownSeconds = -1;
    private string _cachedSecondsText = "";

    public bool IsSuppress { get; private set; }

    public bool IsDemoralize { get; private set; }

    public bool IsVisible => IsSuppress || IsDemoralize;

    public string SecondsText { get; private set; } = "";

    /// <summary>Hides the fear state. The cached text stays: it belongs to its whole second, not to a target.</summary>
    public void Reset()
    {
        IsSuppress = false;
        IsDemoralize = false;
        SecondsText = "";
    }

    /// <summary>Updates the visible fear slot and whole-seconds text from the target's active morale drain.</summary>
    public void Refresh(bool held, EffectMark mark, float secondsLeft)
    {
        var suppress = mark == EffectMark.Suppress;
        var demoralize = mark == EffectMark.Demoralize;
        if (!held || (!suppress && !demoralize) || !(secondsLeft > 0f) || float.IsInfinity(secondsLeft))
        {
            IsSuppress = false;
            IsDemoralize = false;
            SecondsText = "";
            return;
        }

        var clamped = Math.Min(MaxShown, secondsLeft);
        var wholeSeconds = (int)Math.Ceiling(clamped);
        if (wholeSeconds != _shownSeconds)
        {
            _shownSeconds = wholeSeconds;
            _cachedSecondsText = EffectBarModel.BuildSecondsText(wholeSeconds);
        }

        IsSuppress = suppress;
        IsDemoralize = demoralize;
        SecondsText = _cachedSecondsText;
    }
}
