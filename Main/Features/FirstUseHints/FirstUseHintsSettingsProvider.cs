namespace TAOM.Features.FirstUseHints;

public sealed class FirstUseHintsSettingsProvider : IFirstUseHintsSettings
{
    private TaomSettings? _settings;
    private TaomSettings? Settings => _settings ??= TaomSettings.Instance;

    public FirstUseHintsSettingsProvider() { }

    internal FirstUseHintsSettingsProvider(TaomSettings settings) => _settings = settings;

    public bool OfferTour => Settings?.InterfaceTourOffer ?? true;
}
