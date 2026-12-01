namespace TAOM.Features.SeatOfSeeing.Domain;

/// <summary>Whose company a standard marks, as the player sees it.</summary>
internal enum SeatBannerSide
{
    Own,
    Ally,
    Enemy,
}

/// <summary>
/// The rules of the Seat's company standards (docs/features/seat-of-seeing.md, "Company standards"): the hanging standard over each company in
/// place of vanilla's round formation marker. The engine side is <c>SeatBannerMarkers</c> in TAOM.Client.
/// </summary>
internal static class SeatBannerRules
{
    /// <summary>The border band of the player's own companies: dark iron.</summary>
    internal const uint IronBand = 0xFF8C8478;

    /// <summary>The border band of an allied team's companies: bronze.</summary>
    internal const uint BronzeBand = 0xFF9A7440;

    /// <summary>The border band of an enemy company: dark blood red.</summary>
    internal const uint BloodBand = 0xFF7A2A22;

    /// <summary>The border band of a selected company of the player's: TAOM gold.</summary>
    internal const uint GoldBand = 0xFFF0CE80;

    /// <summary>
    /// The banner code the standard shows: the captain's banner, else the banner of the company's own soldiers (their party's clan banner in the
    /// campaign, the side's banner in a custom battle), else the team's banner, else the soldiers' culture banner. Null when none has a code.
    /// </summary>
    internal static string? Sigil(string? captain, string? company, string? team, string? culture)
    {
        if (!string.IsNullOrEmpty(captain))
            return captain;
        if (!string.IsNullOrEmpty(company))
            return company;
        if (!string.IsNullOrEmpty(team))
            return team;
        return string.IsNullOrEmpty(culture) ? null : culture;
    }

    internal static SeatBannerSide Side(bool playerTeam, bool playerAlly) =>
        playerTeam ? SeatBannerSide.Own : playerAlly ? SeatBannerSide.Ally : SeatBannerSide.Enemy;

    /// <summary>The border band's colour (ARGB). Only the player's own companies can be selected, so only they light gold.</summary>
    internal static uint Band(SeatBannerSide side, bool selected) => side switch
    {
        SeatBannerSide.Own => selected ? GoldBand : IronBand,
        SeatBannerSide.Ally => BronzeBand,
        _ => BloodBand,
    };

    /// <summary>
    /// The role glyph for a <c>FormationClass</c> value, as <c>OrderFormationClassVisualBrushWidget</c> reads it: 0 infantry, 1 ranged, 2 cavalry,
    /// 3 horse archers. Skirmishers throw, so they take the ranged glyph; the heavy and light classes take their base role.
    /// </summary>
    internal static int Glyph(int formationClass) => formationClass switch
    {
        1 or 4 => 1,
        2 or 6 or 7 => 2,
        3 => 3,
        _ => 0,
    };

    /// <summary>
    /// Where a standard hangs: the item spans the usable area with the standard bottom-aligned and centred across, so the offset moves its lower
    /// tip onto the projected point, in real pixels. False when the point is behind the camera (<paramref name="w"/> not above 0), not a number,
    /// or more than a fifth of the screen off its edge.
    /// </summary>
    internal static bool Place(float x, float y, float w, float width, float height, out float offsetX, out float offsetY)
    {
        offsetX = 0f;
        offsetY = 0f;
        if (!(w > 0f) || !(x > -0.2f * width && x < 1.2f * width) || !(y > -0.2f * height && y < 1.2f * height))
            return false;
        offsetX = x - width * 0.5f;
        offsetY = y - height;
        return true;
    }

    /// <summary>
    /// The value the vanilla marker view's <c>IsEnabled</c> takes. While the standards stand in the Seat, vanilla's round markers are off; in the
    /// Seat with no standards (their prefab failed to load) vanilla's stay on as before; off the Seat the written value stands.
    /// </summary>
    internal static bool VanillaMarkersOn(bool written, bool seated, bool standardsStand) =>
        seated ? !standardsStand : written;

    internal static float AdvanceSigilClock(float elapsed, float dt, float period, out bool reread)
    {
        if (!float.IsNaN(dt) && !float.IsInfinity(dt) && dt > 0f)
            elapsed += dt;
        reread = elapsed >= period;
        return reread ? 0f : elapsed;
    }
}
