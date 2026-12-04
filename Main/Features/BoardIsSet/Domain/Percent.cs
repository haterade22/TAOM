namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>Percent arithmetic on whole numbers, rounded to the nearest with a half up, the same on every machine.</summary>
internal static class Percent
{
    /// <summary><paramref name="value"/> with <paramref name="percent"/> more (or less, below zero); never under zero for a value that is not.</summary>
    public static int Add(int value, int percent) => Of(value, percent <= -100 ? 0 : 100 + percent);

    /// <summary><paramref name="percent"/> percent of a <paramref name="value"/> of zero or more.</summary>
    public static int Of(int value, int percent) => (value * percent + 50) / 100;
}
