using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>
/// The colours and the marks of the board's panel, in the engine's <c>#RRGGBBAA</c>. Cream, gold and stone are the battle HUD's (docs/features/battle-hud-look.md); the tint of each effect is the one the role
/// and effect marks were drawn for.
/// </summary>
internal static class BoardPalette
{
    internal const string Own = "#78BDF5FF";
    internal const string Enemy = "#F68564FF";
    internal const string OwnDone = "#78BDF585";
    internal const string EnemyDone = "#F6856485";
    internal const string OwnTopDone = "#78BDF573";
    internal const string EnemyTopDone = "#F6856473";
    internal const string OwnSteadyUnder = "#4E7594FF";
    internal const string EnemySteadyUnder = "#975440FF";
    internal const string OwnPlate = "#172E44F2";
    internal const string EnemyPlate = "#4B1E18F2";
    internal const string PlateDone = "#262422EC";
    internal const string Gold = "#D6B266FF";
    internal const string PaleGold = "#F0CE80FF";
    internal const string Cream = "#EFE7D2FF";
    internal const string Role = "#E6CC8CFF";
    internal const string Faint = "#FFFFFF3C";
    internal const string Warning = "#F0907CFF";
    internal const string CoveredDie = "#2A2520FF";
    internal const string None = "#00000000";
    internal const string Panel = "#14110EEB";
    internal const string Well = "#1D1915FF";
    internal const string Track = "#0A0806D8";
    internal const string Muted = "#C4B9A0FF";
    internal const string MutedDone = "#C4B9A08C";
    internal const string Text = "#F2EAD6FF";
    internal const string TextDone = "#F2EAD680";
    internal const string Ink = "#14110EFF";
    internal const string Nerve = "#BCA6E8FF";
    internal const string Bad = "#E89AB8FF";
    internal const string ChipBorder = "#C4B9A080";
    internal const string EndTurn = "#A3221BFF";
    internal const string EndTurnDue = "#B8291FFF";
    internal const string EndTurnDueRim = "#F2EAD6CC";
    internal const string BandOwnPlate = "#101E2EF5";
    internal const string BandEnemyPlate = "#33130FF5";

    internal static string Side(BoardSide side) => side == BoardSide.West ? Own : Enemy;

    internal static string SideDone(BoardSide side) => side == BoardSide.West ? OwnDone : EnemyDone;

    internal static string SideTopDone(BoardSide side) => side == BoardSide.West ? OwnTopDone : EnemyTopDone;

    internal static string SteadyUnder(BoardSide side) => side == BoardSide.West ? OwnSteadyUnder : EnemySteadyUnder;

    /// <summary>The colour under a squad's mark. A squad that is done for this turn is flat grey for both sides.</summary>
    internal static string Plate(BoardSide side, bool done = false) => done ? PlateDone : side == BoardSide.West ? OwnPlate : EnemyPlate;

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

    internal const string GuardSprite = "bd_plate_guard";
    internal const string WatchSprite = "bd_plate_watch";
    internal const string ShieldLostSprite = "bd_plate_shield_lost";
    internal const string CallSpentSprite = "bd_plate_call_spent";
    internal const string ShakenSprite = "bd_plate_shaken";

    internal static readonly string[] PlateStateSprites =
    {
        GuardSprite, WatchSprite, ShieldLostSprite, CallSpentSprite, ShakenSprite,
    };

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
