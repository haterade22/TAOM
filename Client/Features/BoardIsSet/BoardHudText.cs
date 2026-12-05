using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Localization;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>
/// Every line of the board's panel. Each is a <c>{=TAOM_BIS_...}English</c> literal, registered in taom_module_strings.xml. A troop's name is singular, so no line puts a verb behind it.
/// </summary>
internal static class BoardHudText
{
    internal static string Round(int round, int of) => Text("{=TAOM_BIS_Hud_Round}Round {ROUND} of {LIMIT}", ("ROUND", round), ("LIMIT", of));

    internal static string ScoresFrom(int round) => Text("{=TAOM_BIS_Hud_ScoresFrom}Scores Rd {ROUND}", ("ROUND", round));

    internal static string FirstTo(int points) => Text("{=TAOM_BIS_Hud_FirstTo}First to {POINTS}", ("POINTS", points));

    internal static string FinalRound() => Text("{=TAOM_BIS_Hud_FinalRound}Final round");

    internal static string StonesWord() => Text("{=TAOM_BIS_Hud_Stones}Stones");

    internal static string RoundShort(int round) => Text("{=TAOM_BIS_Hud_RoundShort}(Rd {ROUND})", ("ROUND", round));

    internal static string ArmyWord() => Text("{=TAOM_BIS_Hud_Army}Army");

    internal static string Deploying() => Text("{=TAOM_BIS_Hud_Deploying}Place your squads");

    internal static string YourTurn() => Text("{=TAOM_BIS_Hud_YourTurn}Your turn");

    internal static string EnemyTurn() => Text("{=TAOM_BIS_Hud_EnemyTurn}The enemy's turn");

    internal static string Begin() => Text("{=TAOM_BIS_Hud_Begin}Begin the battle");

    internal static string Guard() => Text("{=TAOM_BIS_Hud_Guard}Guard");

    internal static string NextSquad() => Text("{=TAOM_BIS_Hud_Next}Next squad");

    internal static string EndTurn() => Text("{=TAOM_BIS_Hud_EndTurn}End turn");

    internal static string Speed(int times) => Text("{=TAOM_BIS_Hud_Speed}Speed {TIMES}x", ("TIMES", times));

    internal static string DetailsButton() => Text("{=TAOM_BIS_Hud_Details}Details");

    internal static string LogButton() => Text("{=TAOM_BIS_Hud_Log}Log");

    internal static string Again() => Text("{=TAOM_BIS_Hud_Again}Another battle");

    internal static string Faster() => Text("{=TAOM_BIS_Hud_Faster}Hold to go faster");

    internal static string Leave() => Text("{=TAOM_BIS_Hud_Leave}Leave the field");

    internal static string Hint(BoardSelection selection, bool deploying, HexKind under)
    {
        if (under != HexKind.Open)
            return BoardGroundText.Hint(under, selection.Squad?.Stats);
        if (deploying)
            return Text("{=TAOM_BIS_Hint_Deploy}Click a squad to exchange it or to move it. The green hexes are yours.");
        if (selection.Squad == null)
            return Text("{=TAOM_BIS_Hint_Choose}Click one of your squads.");
        if (selection.Squad.SkirmishSteps > 0)
            return Text("{=TAOM_BIS_Hint_RideOn}They may leave now: click a coloured hex, or choose another squad.");
        if (selection.CallArmed)
            return CallHint(selection.Squad.Stats.Call);
        return selection.Targets.Count > 0
            ? Text("{=TAOM_BIS_Hint_Attack}Click an enemy with a red rim to attack it, or a coloured hex to walk there. Blue hexes leave more time.")
            : Text("{=TAOM_BIS_Hint_Walk}Click a coloured hex to walk there. Blue hexes leave more time.");
    }

    internal static string CallsLabel() => Text("{=TAOM_BIS_Strip_CallsLabel}Calls");

    internal static string Armed() => Text("{=TAOM_BIS_Strip_Armed}Armed");

    internal static string ZeroCallsLeft() => Text("{=TAOM_BIS_Strip_ZeroLeft}0 left");

    internal static string CallSpentStatus(RoleCall call) => Text("{=TAOM_BIS_Strip_CallSpent}{CALL} · spent", ("CALL", CallName(call)));

    internal static string NoRoleCall() => Text("{=TAOM_BIS_Strip_NoRoleCall}No role call");

    internal static string OrderPlaying() => Text("{=TAOM_BIS_Strip_OrderPlaying}Order playing");

    internal static string OrderPlayingOut() => Text("{=TAOM_BIS_Strip_OrderPlayingOut}Order playing out...");

    internal static string AllActed() => Text("{=TAOM_BIS_Strip_AllActed}All squads acted");

    internal static string EnemyTurnShort() => Text("{=TAOM_BIS_Strip_EnemyTurn}Enemy's turn");

    internal static string FolioMeta(string role, int tier, int count, int full) =>
        Text("{=TAOM_BIS_Folio_Meta}{ROLE} · T{TIER} · {COUNT}/{FULL}", ("ROLE", role), ("TIER", tier), ("COUNT", count), ("FULL", full));

    internal static string StepsLeft(int left, int max) => Text("{=TAOM_BIS_Folio_Steps}{LEFT}/{MAX} st", ("LEFT", left), ("MAX", max));

    internal static string Done() => Text("{=TAOM_BIS_Folio_Done}Done");

    internal static string HpLabel() => Text("{=TAOM_BIS_Folio_Hp}HP");

    internal static string NerveLabel() => Text("{=TAOM_BIS_Folio_Nerve}Nerve");

    internal static string ShakenLabel() => Text("{=TAOM_BIS_Folio_Shaken}Shaken");

    internal static string HoldsNerve() => Text("{=TAOM_BIS_Folio_Holds}Holds");

    internal static string WatchGuard(int bonus) => Text("{=TAOM_BIS_Folio_WatchGuard}Watch +{BONUS}", ("BONUS", bonus));

    internal static string Watch() => Text("{=TAOM_BIS_Folio_Watch}Watch");

    internal static string GuardBonus(int bonus) => Text("{=TAOM_BIS_Folio_GuardBonus}Guard +{BONUS}", ("BONUS", bonus));

    internal static string StrikeBacks(int count) => Text("{=TAOM_BIS_Folio_StrikeBacks}×{COUNT}", ("COUNT", count));

    internal static string NoShield() => Text("{=TAOM_BIS_Folio_NoShield}No shield");

    internal static string Stun() => Text("{=TAOM_BIS_Folio_Stun}Stun");

    internal static string EffectChip(int stacks, int rounds) => Text("{=TAOM_BIS_Folio_EffectRounds}{STACKS}·{ROUNDS}r", ("STACKS", stacks), ("ROUNDS", rounds));

    internal static string CallSpentQuiet(RoleCall call) => Text("{=TAOM_BIS_Folio_CallSpent}{CALL} spent", ("CALL", CallName(call)));

    internal static string Steady() => Text("{=TAOM_BIS_Folio_Steady}Steady");

    internal static string WeaponLine(PieceStats stats)
    {
        if (stats.Missile is { } missile)
        {
            return missile.Family switch
            {
                WeaponFamily.Bow => Text("{=TAOM_BIS_Folio_Bow}Bow, {RANGE} hexes", ("RANGE", missile.Range)),
                WeaponFamily.Crossbow => Text("{=TAOM_BIS_Folio_Crossbow}Crossbow, {RANGE} hexes", ("RANGE", missile.Range)),
                WeaponFamily.Thrown => Text("{=TAOM_BIS_Folio_Thrown}Thrown, {RANGE} hexes", ("RANGE", missile.Range)),
                _ => Text("{=TAOM_BIS_Folio_Missile}Missiles, {RANGE} hexes", ("RANGE", missile.Range)),
            };
        }

        var shield = stats.ShieldDefence > 0;
        return stats.Melee.Family switch
        {
            WeaponFamily.Polearm => shield
                ? Text("{=TAOM_BIS_Folio_PolearmShield}Spear and shield")
                : Text("{=TAOM_BIS_Folio_Polearm}Polearm"),
            WeaponFamily.TwoHanded => Text("{=TAOM_BIS_Folio_TwoHanded}Two-handed"),
            WeaponFamily.OneHanded => shield
                ? Text("{=TAOM_BIS_Folio_HandShield}Blade and shield")
                : Text("{=TAOM_BIS_Folio_OneHanded}One-handed"),
            _ => Text("{=TAOM_BIS_Folio_Unarmed}Unarmed"),
        };
    }

    /// <summary>The order of a role, as the button names it.</summary>
    internal static string CallName(RoleCall call) => call switch
    {
        RoleCall.Watch => Text("{=TAOM_BIS_Call_Watch}Stand and Watch"),
        RoleCall.Volley => Text("{=TAOM_BIS_Call_Volley}Pinning Volley"),
        RoleCall.Shove => Text("{=TAOM_BIS_Call_Shove}Drive Back"),
        RoleCall.Skirmish => Text("{=TAOM_BIS_Call_Skirmish}Ride On"),
        _ => "",
    };

    internal static string MusterTitle(string squad) => Text("{=TAOM_BIS_Muster_Title}In place of {NAME}", ("NAME", squad));

    internal static string MusterPoints(int spent, int budget) => Text("{=TAOM_BIS_Muster_Points}Army points {SPENT} of {BUDGET}", ("SPENT", spent), ("BUDGET", budget));

    internal static string OfferRole(PieceStats stats) => Text("{=TAOM_BIS_Muster_Role}{ROLE}, tier {TIER}, soldiers: {COUNT}", ("ROLE", stats.RoleName), ("TIER", stats.Tier), ("COUNT", stats.Figures));

    internal static string Foot() => Text("{=TAOM_BIS_Muster_Foot}Foot");

    internal static string Shooters() => Text("{=TAOM_BIS_Muster_Shooters}Shooters");

    internal static string Riders() => Text("{=TAOM_BIS_Muster_Riders}Riders and beasts");

    internal static string CardRole(Piece piece, int figures) =>
        Text("{=TAOM_BIS_Card_Role}{ROLE}, tier {TIER}, soldiers: {COUNT} of {FULL}", ("ROLE", piece.Stats.RoleName), ("TIER", piece.Stats.Tier), ("COUNT", figures), ("FULL", piece.Stats.Figures));

    internal static string Health(int hp, int max) => Text("{=TAOM_BIS_Card_Health}Hit points {HP} of {MAX}", ("HP", hp), ("MAX", max));

    internal static string Nerve(int nerve, int max) => Text("{=TAOM_BIS_Card_Nerve}Nerve {NERVE} of {MAX}", ("NERVE", nerve), ("MAX", max));

    internal static string Weapons(PieceStats stats) => stats.Missile is { } missile
        ? Text("{=TAOM_BIS_Card_Both}Hand to hand {HAND}. Missiles {SHOT}, range {RANGE}.", ("HAND", stats.Melee.Damage.ToString()), ("SHOT", missile.Damage.ToString()), ("RANGE", missile.Range))
        : Text("{=TAOM_BIS_Card_Hand}Hand to hand {HAND}.", ("HAND", stats.Melee.Damage.ToString()));

    internal static string AttackWord() => Text("{=TAOM_BIS_Stat_Attack}Attack");

    internal static string DefenceWord() => Text("{=TAOM_BIS_Stat_Defence}Defence");

    internal static string ArmourWord() => Text("{=TAOM_BIS_Stat_Armour}Armour");

    internal static string MoveWord() => Text("{=TAOM_BIS_Stat_Move}Move");

    internal static string ActionsWord() => Text("{=TAOM_BIS_Stat_Actions}Actions");

    internal static string AnswersWord() => Text("{=TAOM_BIS_Stat_Answers}Answers");

    internal static string EffectLine(BoardEffect effect, int value, int rounds) => Text("{=TAOM_BIS_Card_Effect}{EFFECT} {VALUE}, rounds left: {ROUNDS}", ("EFFECT", Effect(effect)), ("VALUE", value), ("ROUNDS", rounds));

    internal static string Staggered() => Text("{=TAOM_BIS_Card_Staggered}Thrown to the ground: no answers, one action less");

    /// <summary>The soldiers or the hit points a side loses: one number, or two when the average lies between them.</summary>
    internal static string Loss(BoardLoss loss)
    {
        var low = (int)Math.Floor(loss.Amount);
        var part = loss.Amount - low;
        return loss.InHitPoints || part < 0.25 ? ((int)Math.Round(loss.Amount)).ToString() : part > 0.75 ? (low + 1).ToString() : $"{low}-{low + 1}";
    }

    internal static string LossWord(BoardLoss loss, bool own) => loss.InHitPoints
        ? Text(own ? "{=TAOM_BIS_Odds_OwnHp}of your {HP} hit points" : "{=TAOM_BIS_Odds_TheirHp}of their {HP} hit points", ("HP", loss.Full))
        : Text(own ? "{=TAOM_BIS_Odds_OwnMen}of your {COUNT} fall" : "{=TAOM_BIS_Odds_TheirMen}of their {COUNT} fall", ("COUNT", loss.Full));

    internal static string OddsDice(BoardForecast forecast) => Text("{=TAOM_BIS_Odds_Dice}{DICE} dice, {PERCENT}% each", ("DICE", forecast.Odds.Dice), ("PERCENT", Percent(forecast.Odds.HitChance)));

    /// <summary>Why the odds are what they are, the most telling first; true for what helps the player.</summary>
    internal static IEnumerable<(string Text, bool Good)> Reasons(BoardForecast forecast)
    {
        var terms = forecast.Terms;
        if (forecast.Call != RoleCall.None)
            yield return (CallEffect(forecast.Call), true);
        if (forecast.AnswerComesFirst)
            yield return (Text("{=TAOM_BIS_Why_Spears}Their spears strike first"), false);
        else if (terms.Charged)
            yield return (Text("{=TAOM_BIS_Why_Charge}A charge: no answer"), true);
        else if (terms.Flank)
            yield return (Text("{=TAOM_BIS_Why_Flank}From behind: no answer"), true);
        else if (forecast.Answer != null)
            yield return (Text("{=TAOM_BIS_Why_Answer}They strike back"), false);
        if (forecast.ChargeStopped)
            yield return (Text("{=TAOM_BIS_Why_NoCharge}The ground stops the charge"), false);
        if (forecast.OwnGround != 0)
            yield return (BoardGroundText.Own(forecast.OwnGround), forecast.OwnGround > 0);
        if (forecast.TheirGround != 0)
            yield return (BoardGroundText.Theirs(forecast.TheirGround), forecast.TheirGround < 0);
        if (Percent(forecast.TheyAreGone * 0.2) * 5 is var all and > 0)
            yield return (Text("{=TAOM_BIS_Why_Kill}The whole squad falls: {PERCENT}%", ("PERCENT", all)), true);
    }

    internal static string StrikeTitle(BoardMatch match, StrikeRolled strike) => Text(StrikeLine(strike), ("NAME", Name(match, strike.AttackerId)), ("OTHER", Name(match, strike.TargetId)));

    internal static string StrikeNeeds(StrikeRolled strike) => Text("{=TAOM_BIS_Strike_Needs}A die needs {ROLL} or more", ("ROLL", Math.Max(2, Math.Min(20, strike.Defence - strike.Bonus))));

    internal static string StrikeResult(StrikeRolled strike) =>
        Text("{=TAOM_BIS_Strike_Result}Hits {HITS}, damage {DAMAGE}, fallen {FALL}", ("HITS", strike.Hits), ("DAMAGE", strike.Damage), ("FALL", strike.FiguresBefore - strike.FiguresAfter));

    /// <summary>The line of the log for something the field showed; null for what needs none.</summary>
    internal static string? Log(BoardMatch match, BoardEvent e) => e switch
    {
        StrikeRolled s => Text("{=TAOM_BIS_Log_Strike}{TITLE} [{ROLLS}]. {RESULT}", ("TITLE", StrikeTitle(match, s)), ("ROLLS", string.Join(" ", s.Dice.Select(d => d.Roll))), ("RESULT", StrikeResult(s))),
        EffectGained g => Text("{=TAOM_BIS_Log_Effect}{NAME}: {EFFECT} {VALUE}", ("NAME", Name(match, g.PieceId)), ("EFFECT", Effect(g.Effect)), ("VALUE", g.Value)),
        EffectHurt h => Text("{=TAOM_BIS_Log_Hurt}{NAME}: {EFFECT} takes {DAMAGE}", ("NAME", Name(match, h.PieceId)), ("EFFECT", Effect(h.Effect)), ("DAMAGE", h.Damage)),
        SquadStaggered s => Named("{=TAOM_BIS_Log_Staggered}{NAME}: thrown to the ground", match, s.PieceId),
        AttackReared r => Named("{=TAOM_BIS_Log_Reared}{NAME}: stopped by the spears", match, r.PieceId),
        ShieldsBroken b => Named("{=TAOM_BIS_Log_Shields}{NAME}: shields broken", match, b.PieceId),
        CallSpent c => Text("{=TAOM_BIS_Log_Call}{NAME}: {CALL}", ("NAME", Name(match, c.PieceId)), ("CALL", CallName(c.Call))),
        SquadPinned p => Named("{=TAOM_BIS_Log_Pinned}{NAME}: guard broken by the volley", match, p.PieceId),
        SquadPushed p => Named("{=TAOM_BIS_Log_Pushed}{NAME}: driven back", match, p.PieceId),
        SquadGuarded g => Named("{=TAOM_BIS_Log_Guard}{NAME}: on guard", match, g.PieceId),
        SquadFell f => Named("{=TAOM_BIS_Log_Fell}{NAME}: the last one has fallen", match, f.PieceId),
        SquadBroke b => Named("{=TAOM_BIS_Log_Broke}{NAME}: in flight, lost to the battle", match, b.PieceId),
        StonesScored s => Text("{=TAOM_BIS_Log_Stones}Stones held: {OWN} by you, {ENEMY} by the enemy", ("OWN", s.WestHeld), ("ENEMY", s.EastHeld)),
        _ => null,
    };

    internal static string ResultTitle(BoardResult result) => Text(result.Winner switch
    {
        BoardSide.West => "{=TAOM_BIS_Result_Won}Victory",
        BoardSide.East => "{=TAOM_BIS_Result_Lost}Defeat",
        _ => "{=TAOM_BIS_Result_Drawn}Nobody holds the field",
    });

    internal static string ResultReason(BoardResult result) => Text(result.Reason switch
    {
        BoardEndReason.NoSquadsLeft => "{=TAOM_BIS_Result_Field}One army has left the field.",
        BoardEndReason.ArmyBroken => "{=TAOM_BIS_Result_Broken}One army had too little left and gave up the field.",
        BoardEndReason.PointsReached => "{=TAOM_BIS_Result_Stones}The standing stones decided the day.",
        _ => "{=TAOM_BIS_Result_Dusk}Dusk fell, and the side that held more had the day.",
    });

    internal static string Losses(int own, int enemy) => Text("{=TAOM_BIS_Result_Losses}Fallen: {OWN} of yours, {ENEMY} of theirs", ("OWN", own), ("ENEMY", enemy));

    private static string CallHint(RoleCall call) => call switch
    {
        RoleCall.Watch => Text("{=TAOM_BIS_Hint_Watch}Click the side they shall watch. The first enemy that comes there is struck."),
        RoleCall.Volley => Text("{=TAOM_BIS_Hint_Volley}Click an enemy: two wounds break his guard."),
        RoleCall.Shove => Text("{=TAOM_BIS_Hint_Shove}Click an enemy: a wound drives him back a hex."),
        _ => Text("{=TAOM_BIS_Hint_Skirmish}Click an enemy: they strike, and then they may leave."),
    };

    private static string CallEffect(RoleCall call) => call switch
    {
        RoleCall.Volley => Text("{=TAOM_BIS_Why_Volley}Two wounds break their guard"),
        RoleCall.Shove => Text("{=TAOM_BIS_Why_Shove}A wound drives them back"),
        _ => Text("{=TAOM_BIS_Why_Skirmish}Then they may leave"),
    };

    private static string StrikeLine(StrikeRolled strike) => strike.Kind switch
    {
        StrikeKind.StrikeBack => "{=TAOM_BIS_Strike_Back}{NAME}: strike-back at {OTHER}",
        StrikeKind.SetSpear => "{=TAOM_BIS_Strike_Spear}{NAME}: spears set against {OTHER}",
        StrikeKind.Watch => "{=TAOM_BIS_Strike_Watch}{NAME}: on watch, strike at {OTHER}",
        StrikeKind.Parting => "{=TAOM_BIS_Strike_Parting}{NAME}: parting strike at {OTHER}",
        _ when strike.Missile => "{=TAOM_BIS_Strike_Shoot}{NAME}: volley at {OTHER}",
        _ when strike.Charged => "{=TAOM_BIS_Strike_Charge}{NAME}: charge at {OTHER}",
        _ when strike.Flank => "{=TAOM_BIS_Strike_Flank}{NAME}: attack from behind at {OTHER}",
        _ => "{=TAOM_BIS_Strike_Attack}{NAME}: attack at {OTHER}",
    };

    private static string Effect(BoardEffect effect) => Text(effect switch
    {
        BoardEffect.Bleed => "{=TAOM_BIS_Effect_Bleed}Bleeding",
        BoardEffect.Poison => "{=TAOM_BIS_Effect_Poison}Poison",
        BoardEffect.Sunder => "{=TAOM_BIS_Effect_Sunder}Dented armour",
        BoardEffect.Suppress => "{=TAOM_BIS_Effect_Suppress}Under fire",
        BoardEffect.Demoralize => "{=TAOM_BIS_Effect_Demoralize}Dread",
        _ => "{=TAOM_BIS_Effect_Slow}Slowed",
    });

    private static int Percent(double chance) => (int)Math.Round(chance * 100);

    private static string Name(BoardMatch match, int id) => match.Find(id)?.Stats.Name ?? "";

    private static string Named(string text, BoardMatch match, int id) => Text(text, ("NAME", Name(match, id)));

    private static string Text(string text, params (string Key, object Value)[] values)
    {
        var line = new TextObject(text);
        foreach (var (key, value) in values)
            if (value is int number)
                line.SetTextVariable(key, number);
            else
                line.SetTextVariable(key, value.ToString());
        return line.ToString();
    }
}
