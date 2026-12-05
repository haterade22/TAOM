using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>
/// The colours and the marks of the board's panel, in the engine's <c>#RRGGBBAA</c>. Cream, gold and stone are the battle HUD's (docs/features/battle-hud-look.md); the tint of each effect is the one the role
/// and effect marks were drawn for.
/// </summary>
internal static class BoardPalette
{
    internal const string Own = "#7FB4E8FF";
    internal const string Enemy = "#E0705CFF";
    internal const string OwnPlate = "#27486BF0";
    internal const string EnemyPlate = "#7A2A22F0";
    internal const string Gold = "#D6B266FF";
    internal const string PaleGold = "#F0CE80FF";
    internal const string Cream = "#EFE7D2FF";
    internal const string Role = "#E6CC8CFF";
    internal const string RoleDone = "#E6CC8C70";
    internal const string Frame = "#15110DE6";
    internal const string Faint = "#FFFFFF3C";
    internal const string Warning = "#F0907CFF";
    internal const string CoveredDie = "#2A2520FF";
    internal const string None = "#00000000";
    internal const string Well = "#1D1915FF";
    internal const string Track = "#0A0806D8";
    internal const string Muted = "#C4B9A0FF";
    internal const string MutedDone = "#C4B9A08C";
    internal const string Text = "#F2EAD6FF";
    internal const string Ink = "#14110EFF";
    internal const string BandOwnPlate = "#101E2EF5";
    internal const string BandEnemyPlate = "#33130FF5";

    internal static string Side(BoardSide side) => side == BoardSide.West ? Own : Enemy;

    /// <summary>The colour under a squad's mark. A squad that is done for this turn is darker.</summary>
    internal static string Plate(BoardSide side, bool done = false) => done ? "#1B2733F0" : side == BoardSide.West ? OwnPlate : EnemyPlate;

    /// <summary>The near-break plate behind a side's worth readout in the top band.</summary>
    internal static string BandPlate(BoardSide side) => side == BoardSide.West ? BandOwnPlate : BandEnemyPlate;

    internal static string RoleSprite(PieceStats stats) => "bd_role_" + stats.RoleId;

    internal static string EffectSprite(BoardEffect effect) => "bd_effect_" + effect.ToString().ToLowerInvariant();

    internal static string EffectColor(BoardEffect effect) => effect switch
    {
        BoardEffect.Bleed => "#FF8068FF",
        BoardEffect.Poison => "#BEE278FF",
        BoardEffect.Sunder => "#E2E8F0FF",
        BoardEffect.Suppress => "#A8D0FAFF",
        BoardEffect.Demoralize => "#D6B0FFFF",
        _ => "#96E2CCFF",
    };

    internal const string StunSprite = "bd_effect_stun";
    internal const string StunColor = "#FFD678FF";

    /// <summary>The stone of a die and the number on it.</summary>
    internal static (string Plate, string Text) Die(BlowOutcome outcome) => outcome switch
    {
        BlowOutcome.Critical => ("#B4501AFF", "#FFF0C8FF"),
        BlowOutcome.Hit => ("#8A6A28FF", "#FFF2D0FF"),
        BlowOutcome.ShieldBlock or BlowOutcome.Ward => ("#33506EFF", "#C8DCF0FF"),
        BlowOutcome.Parry => ("#4A4A4AFF", "#D8D4CAFF"),
        _ => ("#1C1916FF", "#8C857AFF"),
    };
}
