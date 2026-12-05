using System;
using System.Globalization;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Localization;

namespace TAOM.Features.BattleHud.UI;

/// <summary>One row of the player's battle effect bar in fixed kind order.</summary>
public readonly struct EffectBarRow
{
    public EffectBarRow(HeldEffectKind kind, bool isVisible, int wholeSeconds, string strengthText, string secondsText, float barWidth, bool messageDue)
    {
        Kind = kind;
        IsVisible = isVisible;
        WholeSeconds = wholeSeconds;
        StrengthText = strengthText;
        SecondsText = secondsText;
        BarWidth = barWidth;
        MessageDue = messageDue;
    }

    public HeldEffectKind Kind { get; }

    public bool IsVisible { get; }

    public int WholeSeconds { get; }

    public string StrengthText { get; }

    public string SecondsText { get; }

    /// <summary>Pixels of the time fill, 0 to <see cref="EffectBarModel.TrackWidth"/>.</summary>
    public float BarWidth { get; }

    public bool MessageDue { get; }
}

/// <summary>
/// State of the five lasting effects on one man between per-frame HUD refreshes: the player's effect bar, and the
/// target's row on the crosshair plate (#1746), which reads only the visibility and the seconds. Outputs rows in the fixed
/// order Bleed, Poison, Sunder, Slow, Unsteady regardless of input order, rebuilds the strength and seconds strings
/// only when their number changes, tracks the longest time left since an effect started or grew longer for the
/// time line, and gates start messages to at most once every <see cref="MessageCooldownSeconds"/> seconds per kind.
/// Clears all state when the mission clock goes backward or <see cref="Reset"/> is called.
/// </summary>
public sealed class EffectBarModel
{
    /// <summary>The width of a row's words and of its time line, in GUI units.</summary>
    public const int TrackWidth = 190;

    public const float MessageCooldownSeconds = 10f;

    public const string BleedBarColor = "#B8402FFF";
    public const string PoisonBarColor = "#82A83CFF";
    public const string SunderBarColor = "#93A1B4FF";
    public const string SlowBarColor = "#48A38CFF";
    public const string UnsteadyBarColor = "#B59A62FF";

    private const float GrowEpsilon = 0.05f;
    private const float MaxShown = 100000f;

    private readonly bool[] _active = new bool[HeldEffect.Kinds];
    private readonly float[] _peakSeconds = new float[HeldEffect.Kinds];
    private readonly float[] _lastSeconds = new float[HeldEffect.Kinds];
    private readonly bool[] _hasMessaged = new bool[HeldEffect.Kinds];
    private readonly float[] _lastMessageTime = new float[HeldEffect.Kinds];
    private readonly int[] _shownStrengthKey = new int[HeldEffect.Kinds];
    private readonly int[] _shownSeconds = new int[HeldEffect.Kinds];
    private readonly string[] _strengthText = new string[HeldEffect.Kinds];
    private readonly string[] _secondsText = new string[HeldEffect.Kinds];
    private readonly string?[] _cachedMessages = new string?[HeldEffect.Kinds];
    private readonly float[] _barWidth = new float[HeldEffect.Kinds];
    private readonly bool[] _messageDue = new bool[HeldEffect.Kinds];
    private readonly bool[] _seen = new bool[HeldEffect.Kinds];
    private readonly float[] _inputStrength = new float[HeldEffect.Kinds];
    private readonly float[] _inputSeconds = new float[HeldEffect.Kinds];

    private bool _hasLastTime;
    private float _lastTime;

    public EffectBarModel()
    {
        Reset();
    }

    public bool AnyVisible { get; private set; }

    public bool AnyMessageDue { get; private set; }

    /// <summary>Total strength and seconds strings built via <see cref="TextObject"/> across refreshes.</summary>
    public int TextBuildCount { get; private set; }

    public static string ImageIdOf(HeldEffectKind kind) => TroopMarkLook.IconOf(MarkOf(kind));

    public static string NameColorOf(HeldEffectKind kind) => TroopMarkLook.ColorOf(MarkOf(kind));

    /// <summary>The mark that the troop pages draw for the same effect, so the player learns one picture.</summary>
    private static EffectMark MarkOf(HeldEffectKind kind) => kind switch
    {
        HeldEffectKind.Bleed => EffectMark.Bleed,
        HeldEffectKind.Poison => EffectMark.Poison,
        HeldEffectKind.Sunder => EffectMark.Sunder,
        HeldEffectKind.Slow => EffectMark.Slow,
        _ => EffectMark.Unsteady,
    };

    public static string BarColorOf(HeldEffectKind kind) => kind switch
    {
        HeldEffectKind.Bleed => BleedBarColor,
        HeldEffectKind.Poison => PoisonBarColor,
        HeldEffectKind.Sunder => SunderBarColor,
        HeldEffectKind.Slow => SlowBarColor,
        _ => UnsteadyBarColor,
    };

    public static TextObject NameTextObject(HeldEffectKind kind) => kind switch
    {
        HeldEffectKind.Bleed => new TextObject("{=taom_effect_bar_name_bleed}Bleeding"),
        HeldEffectKind.Poison => new TextObject("{=taom_effect_bar_name_poison}Poisoned"),
        HeldEffectKind.Sunder => new TextObject("{=taom_effect_bar_name_sunder}Armour dented"),
        HeldEffectKind.Slow => new TextObject("{=taom_effect_bar_name_slow}Mount slowed"),
        _ => new TextObject("{=taom_effect_bar_name_unsteady}Unsteadied"),
    };

    public static TextObject MessageTextObject(HeldEffectKind kind) => kind switch
    {
        HeldEffectKind.Bleed => new TextObject("{=taom_effect_bar_msg_bleed}You are bleeding"),
        HeldEffectKind.Poison => new TextObject("{=taom_effect_bar_msg_poison}You are poisoned"),
        HeldEffectKind.Sunder => new TextObject("{=taom_effect_bar_msg_sunder}Your armour is dented"),
        HeldEffectKind.Slow => new TextObject("{=taom_effect_bar_msg_slow}Your mount is slowed"),
        _ => new TextObject("{=taom_effect_bar_msg_unsteady}You are unsteadied"),
    };

    public static string NameText(HeldEffectKind kind) => NameTextObject(kind).ToString();

    public static string MessageText(HeldEffectKind kind) => MessageTextObject(kind).ToString();

    /// <summary>The localised start message for slot <paramref name="index"/>, built once per mission per kind.</summary>
    public string CachedMessageText(int index) =>
        _cachedMessages[index] ??= MessageText((HeldEffectKind)index);

    public EffectBarRow Row(HeldEffectKind kind) => Row((int)kind);

    public EffectBarRow Row(int index)
    {
        var kind = (HeldEffectKind)index;
        if (!_active[index])
            return new EffectBarRow(kind, false, 0, "", "", 0f, false);
        return new EffectBarRow(kind, true, _shownSeconds[index], _strengthText[index], _secondsText[index], _barWidth[index], _messageDue[index]);
    }

    public void Reset()
    {
        for (var i = 0; i < HeldEffect.Kinds; i++)
        {
            _active[i] = false;
            _peakSeconds[i] = 0f;
            _lastSeconds[i] = 0f;
            _hasMessaged[i] = false;
            _lastMessageTime[i] = 0f;
            _shownStrengthKey[i] = -1;
            _shownSeconds[i] = -1;
            _strengthText[i] = "";
            _secondsText[i] = "";
            _barWidth[i] = 0f;
            _messageDue[i] = false;
        }
        _hasLastTime = false;
        _lastTime = 0f;
        AnyVisible = false;
        AnyMessageDue = false;
    }

    public void Refresh(HeldEffect[]? effects, int count, float nowSeconds)
    {
        var validTime = !float.IsNaN(nowSeconds) && !float.IsInfinity(nowSeconds);
        if (validTime)
        {
            if (_hasLastTime && nowSeconds < _lastTime)
                Reset();
            _lastTime = nowSeconds;
            _hasLastTime = true;
        }

        var n = effects == null || count <= 0 ? 0 : count > effects.Length ? effects.Length : count;
        if (n == 0 && !AnyVisible)
        {
            if (AnyMessageDue)
            {
                Array.Clear(_messageDue, 0, HeldEffect.Kinds);
                AnyMessageDue = false;
            }
            return;
        }

        Array.Clear(_seen, 0, HeldEffect.Kinds);
        for (var i = 0; i < n; i++)
        {
            var entry = effects![i];
            var k = (int)entry.Kind;
            if ((uint)k >= HeldEffect.Kinds)
                continue;
            if (!(entry.SecondsLeft > 0f) || float.IsInfinity(entry.SecondsLeft))
                continue;
            var strength = entry.Strength > 0f && !float.IsInfinity(entry.Strength) ? Math.Min(MaxShown, entry.Strength) : 0f;
            var secondsLeft = Math.Min(MaxShown, entry.SecondsLeft);
            if (!_seen[k])
            {
                _seen[k] = true;
                _inputStrength[k] = strength;
                _inputSeconds[k] = secondsLeft;
            }
            else
            {
                if (strength > _inputStrength[k])
                    _inputStrength[k] = strength;
                if (secondsLeft > _inputSeconds[k])
                    _inputSeconds[k] = secondsLeft;
            }
        }

        var anyVisible = false;
        var anyMessage = false;
        for (var k = 0; k < HeldEffect.Kinds; k++)
        {
            if (!_seen[k])
            {
                _active[k] = false;
                _peakSeconds[k] = 0f;
                _lastSeconds[k] = 0f;
                _barWidth[k] = 0f;
                _messageDue[k] = false;
                continue;
            }

            anyVisible = true;
            var wasActive = _active[k];
            var secondsLeft = _inputSeconds[k];
            if (!wasActive)
            {
                _active[k] = true;
                _peakSeconds[k] = secondsLeft;
                var due = validTime && (!_hasMessaged[k] || nowSeconds - _lastMessageTime[k] >= MessageCooldownSeconds);
                _messageDue[k] = due;
                if (due)
                {
                    _hasMessaged[k] = true;
                    _lastMessageTime[k] = nowSeconds;
                    anyMessage = true;
                }
            }
            else
            {
                _messageDue[k] = false;
                if (secondsLeft > _lastSeconds[k] + GrowEpsilon)
                    _peakSeconds[k] = secondsLeft;
                else if (secondsLeft > _peakSeconds[k])
                    _peakSeconds[k] = secondsLeft;
            }

            _lastSeconds[k] = secondsLeft;
            var ratio = _peakSeconds[k] > 0f ? secondsLeft / _peakSeconds[k] : 0f;
            if (!(ratio > 0f))
                ratio = 0f;
            else if (ratio > 1f)
                ratio = 1f;
            _barWidth[k] = ratio * TrackWidth;

            var wholeSeconds = (int)Math.Ceiling(secondsLeft);
            if (wholeSeconds < 1)
                wholeSeconds = 1;
            if (wholeSeconds != _shownSeconds[k])
            {
                _shownSeconds[k] = wholeSeconds;
                _secondsText[k] = BuildSecondsText(wholeSeconds);
                TextBuildCount++;
            }

            var kind = (HeldEffectKind)k;
            var strengthKey = StrengthKeyOf(kind, _inputStrength[k]);
            if (strengthKey != _shownStrengthKey[k])
            {
                _shownStrengthKey[k] = strengthKey;
                _strengthText[k] = BuildStrengthText(kind, strengthKey);
                TextBuildCount++;
            }
        }

        AnyVisible = anyVisible;
        AnyMessageDue = anyMessage;
    }

    private static int StrengthKeyOf(HeldEffectKind kind, float strength)
    {
        if (!(strength > 0f))
            return 0;
        if (kind == HeldEffectKind.Bleed || kind == HeldEffectKind.Poison)
        {
            var hundredths = (int)Math.Round(strength * 100.0, MidpointRounding.AwayFromZero);
            return hundredths < 1 ? 1 : hundredths;
        }
        return (int)Math.Round(strength, MidpointRounding.AwayFromZero);
    }

    private static string BuildStrengthText(HeldEffectKind kind, int key)
    {
        switch (kind)
        {
            case HeldEffectKind.Bleed:
            case HeldEffectKind.Poison:
                return new TextObject("{=taom_effect_bar_strength_dps}{VALUE} health a second")
                    .SetTextVariable("VALUE", (key / 100.0).ToString("0.##", CultureInfo.InvariantCulture))
                    .ToString();
            case HeldEffectKind.Sunder:
                return new TextObject("{=taom_effect_bar_strength_sunder}{VALUE}% less armour")
                    .SetTextVariable("VALUE", key)
                    .ToString();
            case HeldEffectKind.Slow:
                return new TextObject("{=taom_effect_bar_strength_slow}{VALUE}% slower")
                    .SetTextVariable("VALUE", key)
                    .ToString();
            default:
                return new TextObject("{=taom_effect_bar_strength_unsteady}{VALUE}% weaker blows")
                    .SetTextVariable("VALUE", key)
                    .ToString();
        }
    }

    internal static string BuildSecondsText(int wholeSeconds) =>
        new TextObject("{=taom_effect_bar_seconds}{SECONDS} s")
            .SetTextVariable("SECONDS", wholeSeconds)
            .ToString();
}
