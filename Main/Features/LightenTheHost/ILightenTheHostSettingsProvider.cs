namespace TAOM.Features.LightenTheHost;

/// <summary>The MCM values behind Lighten the Host, read fresh on every call.</summary>
public interface ILightenTheHostSettingsProvider
{
    bool IsEnabled { get; }

    /// <summary>Raw slider value; <see cref="LightenTheHostRules.ResolveThreshold"/> catches a bad one.</summary>
    int AgentThreshold { get; }

    /// <summary>The level an option is lowered to, or <see cref="LightenTheHostRules.LeaveAsIs"/>.</summary>
    int TargetLevel(HostGraphicsOption option);
}
