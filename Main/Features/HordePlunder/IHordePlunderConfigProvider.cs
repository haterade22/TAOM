namespace TAOM.Features.HordePlunder;

public interface IHordePlunderConfigProvider
{
    /// <summary>The validated config, loaded once per process.</summary>
    HordePlunderConfig GetConfig();
}
