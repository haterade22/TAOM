using TaleWorlds.CampaignSystem;
using TaleWorlds.ObjectSystem;

namespace TAOM.Adapters;

/// <summary><see cref="ITroopNameAdapter"/> over <see cref="MBObjectManager"/>: the name is read at each call, so a language change shows at the next page.</summary>
public sealed class TroopNameAdapter : ITroopNameAdapter
{
    public string? NameOf(string troopId) =>
        string.IsNullOrEmpty(troopId) ? null : MBObjectManager.Instance?.GetObject<CharacterObject>(troopId)?.Name?.ToString();
}
