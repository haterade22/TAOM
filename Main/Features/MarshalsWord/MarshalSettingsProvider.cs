using TAOM.Core.Validation;
using TAOM.Features.MarshalsWord.Domain;

namespace TAOM.Features.MarshalsWord;

/// <summary>
/// <see cref="IMarshalSettingsProvider"/> over the MCM <c>TaomSettings</c> singleton, read through one lazy accessor, with the defaults
/// here so the fallback and the MCM property cannot drift.
/// </summary>
internal sealed class MarshalSettingsProvider : IMarshalSettingsProvider
{
    internal const bool DefaultEnabled = true;
    internal const bool DefaultKeepArray = true;
    internal const bool DefaultKeepShape = true;
    internal const bool DefaultArriveTogether = true;
    internal const bool DefaultOutlines = false;
    internal const bool DefaultHoverOutline = true;
    internal const bool DefaultHollowSquare = true;
    internal const bool DefaultSpacingRepair = true;
    internal const bool DefaultThrowersFirst = true;
    internal const bool DefaultOrderArrows = true;
    internal const bool DefaultStances = true;
    internal const bool DefaultRangeArcs = true;

    private TaomSettings? _settings;

    private TaomSettings? Settings => _settings ??= TaomSettings.Instance;

    public MarshalSettingsProvider() { }

    internal MarshalSettingsProvider(TaomSettings settings) => _settings = settings;

    public bool Enabled => Settings?.MarshalEnabled ?? DefaultEnabled;

    public bool KeepArray => Settings?.MarshalKeepArray ?? DefaultKeepArray;

    public bool KeepShape => Settings?.MarshalKeepShape ?? DefaultKeepShape;

    public bool ArriveTogether => Settings?.MarshalArriveTogether ?? DefaultArriveTogether;

    public bool Outlines => Settings?.MarshalShowOutlines ?? DefaultOutlines;

    public bool HoverOutline => Settings?.MarshalHoverOutline ?? DefaultHoverOutline;

    public bool HollowSquare => Settings?.MarshalHollowSquare ?? DefaultHollowSquare;

    public bool SpacingRepair => Settings?.MarshalSpacingRepair ?? DefaultSpacingRepair;

    public bool ThrowersFirst => Settings?.MarshalThrowersFirst ?? DefaultThrowersFirst;

    public bool OrderArrows => Settings?.MarshalOrderArrows ?? DefaultOrderArrows;

    public bool Stances => Settings?.MarshalStances ?? DefaultStances;

    public float GuardRadius => Settings is { } settings && FiniteFloatValidator.IsFiniteInRange(settings.MarshalGuardRadius, MarshalTuning.GuardRadiusMin, MarshalTuning.GuardRadiusMax)
        ? settings.MarshalGuardRadius
        : MarshalTuning.GuardRadiusDefault;

    public bool RangeArcs => Settings?.MarshalRangeArcs ?? DefaultRangeArcs;
}
