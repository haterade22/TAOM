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
    /// Sets every value and applies them via <c>NativeOptions.Apply</c>, which always writes
    /// <c>engine_config.txt</c> with the live values. When <paramref name="persist"/> is true, also calls
    /// <c>NativeOptions.SaveConfig</c> and returns whether that save succeeded; when false, skips the
    /// extra <c>SaveConfig</c> call and returns true.
    /// </summary>
    bool Write(IReadOnlyList<HostGraphicsSetting> settings, bool persist);
}
