namespace TAOM.Features.LightenTheHost;

/// <summary>
/// The small file that holds a lightened battle's old values until they are restored, so a launch
/// after a crash mid-battle can restore them. Every call is best effort and never throws.
/// </summary>
public interface ILightenTheHostStore
{
    /// <summary>False when the file could not be written.</summary>
    bool Save(string text);

    /// <summary>The file's text, or null when there is none or it cannot be read.</summary>
    string? Load();

    void Clear();
}
