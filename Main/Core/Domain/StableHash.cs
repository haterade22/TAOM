namespace TAOM.Core.Domain;

/// <summary>
/// Shared string hash for choices that must come out the same in every process and every session (used by Encounter
/// Lines, Garrison Swap and Realms' claim schedule). <see cref="string.GetHashCode()"/> promises none of that.
/// </summary>
internal static class StableHash
{
    /// <summary>FNV-1a over the UTF-16 code units; null reads as the empty string.</summary>
    internal static uint Of(string? value)
    {
        unchecked
        {
            var hash = 2166136261u;
            foreach (var c in value ?? string.Empty)
            {
                hash ^= c;
                hash *= 16777619u;
            }
            return hash;
        }
    }
}
