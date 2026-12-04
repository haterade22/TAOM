using System;
using TAOM.Core.Validation;

namespace TAOM.Features.LargeBattles;

public sealed class LargeBattlesSettingsProvider : ILargeBattlesSettingsProvider
{
    public const bool DefaultEnabled = false;
    public const int MinSlots = 1100;
    /// <summary>
    /// The top Host Size Limit (20,400) less <see cref="Domain.LargeBattleBudget.ReserveSlots"/>, rounded down to the step.
    /// The service still holds the battle under the engine's live capacity, so with the limit off anything above 2,000 does nothing.
    /// </summary>
    public const int MaxSlots = 20000;
    public const int DefaultSlots = 2000;
    public const int SlotStep = 100;

    private TaomSettings? _settings;

    public LargeBattlesSettingsProvider()
    {
    }

    internal LargeBattlesSettingsProvider(TaomSettings settings) => _settings = settings;

    private TaomSettings? Settings => _settings ??= TaomSettings.Instance;

    /// <summary>
    /// True for the length of a command trial run that names a thousand-soldier step (#1649): <see cref="Get"/> then gives the feature switched on at <see cref="DefaultSlots"/>,
    /// whatever is saved, so the whole field stands at the start. Set at <c>CommandTrialRun.Arm</c>, cleared at <c>Close</c>.
    /// </summary>
    internal static bool TrialOn { get; set; }

    /// <summary>
    /// Optional slot count used while <see cref="TrialOn"/> is true (for example 3,400 slots in <c>helmets_full</c>, #1728).
    /// Clamped and rounded to <see cref="SlotStep"/>; null keeps <see cref="DefaultSlots"/>. Set at <c>CommandTrialRun.Arm</c>, cleared at <c>Close</c>.
    /// </summary>
    internal static int? TrialSlots { get; set; }

    public LargeBattlesSettings Get() => TrialOn
        ? new LargeBattlesSettings(true, TrialSlots.HasValue
            ? RoundToStep(SettingClamp.Clamp(TrialSlots, DefaultSlots, MinSlots, MaxSlots))
            : DefaultSlots)
        : From(Settings);

    internal static LargeBattlesSettings From(TaomSettings? s) => new(
        s?.EnableLargeBattles ?? DefaultEnabled,
        RoundToStep(SettingClamp.Clamp(s?.LargeBattleSlots, DefaultSlots, MinSlots, MaxSlots)));

    private static int RoundToStep(int slots) =>
        Math.Min(MaxSlots, Math.Max(MinSlots, (int)Math.Round(slots / (double)SlotStep) * SlotStep));
}
