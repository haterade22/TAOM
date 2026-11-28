using System;
using TAOM.Core.Validation;

namespace TAOM.Features.LargeBattles;

public sealed class LargeBattlesSettingsProvider : ILargeBattlesSettingsProvider
{
    public const bool DefaultEnabled = false;
    public const int MinSlots = 1100;
    public const int MaxSlots = 2000;
    public const int DefaultSlots = 2000;
    public const int SlotStep = 100;

    private TaomSettings? _settings;

    public LargeBattlesSettingsProvider()
    {
    }

    internal LargeBattlesSettingsProvider(TaomSettings settings) => _settings = settings;

    private TaomSettings? Settings => _settings ??= TaomSettings.Instance;

    public LargeBattlesSettings Get() => From(Settings);

    internal static LargeBattlesSettings From(TaomSettings? s) => new(
        s?.EnableLargeBattles ?? DefaultEnabled,
        RoundToStep(SettingClamp.Clamp(s?.LargeBattleSlots, DefaultSlots, MinSlots, MaxSlots)));

    private static int RoundToStep(int slots) =>
        Math.Min(MaxSlots, Math.Max(MinSlots, (int)Math.Round(slots / (double)SlotStep) * SlotStep));
}
