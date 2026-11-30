namespace TAOM.Features.LargeBattles;

public readonly struct LargeBattlesSettings
{
    public LargeBattlesSettings(bool enabled, int slots)
    {
        Enabled = enabled;
        Slots = slots;
    }

    public bool Enabled { get; }

    /// <summary>The slot budget the player asked for, a multiple of 100 inside the MCM range.</summary>
    public int Slots { get; }
}

public interface ILargeBattlesSettingsProvider
{
    LargeBattlesSettings Get();
}
