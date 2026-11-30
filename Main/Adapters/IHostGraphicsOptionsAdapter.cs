using System.Collections.Generic;
using TAOM.Features.LightenTheHost;

namespace TAOM.Adapters;

/// <summary>
/// The player's native graphics options that Lighten the Host lowers for a big battle (ADR-007). Each
/// value is the option index the options screen shows; -1 when the engine hands back something that
/// is not one.
/// </summary>
public interface IHostGraphicsOptionsAdapter
{
    int Read(HostGraphicsOption option);

    /// <summary>
    /// Sets every value, then applies them as the options screen does. <paramref name="persist"/> also
    /// saves the engine's config file. False when that save failed.
    /// </summary>
    bool Write(IReadOnlyList<HostGraphicsSetting> settings, bool persist);
}
