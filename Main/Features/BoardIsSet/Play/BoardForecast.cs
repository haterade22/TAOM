using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Features.BoardIsSet.Play;

/// <summary>What a side loses on average in an attack: soldiers of a squad, or hit points of one that stands alone. One that runs from the field is lost whole.</summary>
internal readonly record struct BoardLoss(double Amount, int Full, bool InHitPoints)
{
    public static BoardLoss Of(Piece before, double amount) => new(amount, Count(before), before.Stats.Figures == 1);

    public static int Between(Piece before, Piece after) => Count(before) - (after.OnBoard ? Count(after) : 0);

    private static int Count(Piece piece) => piece.Stats.Figures == 1 ? piece.Hp : piece.LivingFigures;
}

/// <summary>
/// What a player reads before he attacks: what each side loses on average, the dice and the odds behind it, and what the enemy may answer. The losses come from the order itself, played many times on a copy with dice
/// of its own: the walk with its parting and watch strikes, the spears, the answers, and the men who fall between two strikes.
/// </summary>
internal sealed record BoardForecast(int AttackerId, int TargetId, Hex From, int Strikes, BlowTerms Terms, StrikeOdds Odds, StrikeOdds? Answer, bool AnswerComesFirst,
    BoardLoss TheirLoss, BoardLoss OwnLoss, double TheyAreGone, int OwnGround, int TheirGround, bool ChargeStopped, RoleCall Call)
{
    internal const int Rehearsals = 120;

    /// <summary>The forecast of an attack the rules allow from that hex.</summary>
    public static BoardForecast Of(BoardMatch match, Piece attacker, Piece target, Hex from, int actions, RoleCall call = RoleCall.None)
    {
        var terms = match.TermsOf(attacker, target, from, StrikeKind.Attack);
        var strikes = BlowReckoner.WeaponAt(attacker.Stats, from.DistanceTo(target.Hex))!.StrikesWith(actions);
        var answers = !terms.Missile && !terms.Flank && BoardMatch.WouldAnswer(target, from);
        var spears = answers && target.Stats.SetsSpear && (terms.Charged || attacker.Stats.Mounted || attacker.Stats.Beast);
        answers &= spears || !terms.Charged;
        var answer = answers
            ? StrikeOdds.Of(match.TermsOf(target, attacker.At(from), target.Hex, spears ? StrikeKind.SetSpear : StrikeKind.StrikeBack),
                target.AttackDice * Math.Min(strikes, target.StrikeBacks), attacker.Hp)
            : null;
        var footing = attacker.Stats.On(match.Grid.KindAt(from));
        var theirFooting = target.Stats.On(match.Grid.KindAt(target.Hex));
        var stopped = ChargeStops(match, attacker, from, terms);
        var (theirs, own, gone) = Rehearse(match, attacker, target, from, call != RoleCall.None);
        return new BoardForecast(attacker.Id, target.Id, from, strikes, terms, StrikeOdds.Of(terms, attacker.AttackDice * strikes, target.Hp), answer, spears,
            BoardLoss.Of(target, theirs), BoardLoss.Of(attacker, own), gone,
            terms.Missile ? footing.MissileAttack : footing.MeleeAttack, terms.Missile ? theirFooting.MissileDefence : theirFooting.MeleeDefence, stopped, call);
    }

    /// <summary>The attack of a squad that charges, from a hex its walk made a charge of, that is no charge: the ground of either hex stopped it.</summary>
    internal static bool ChargeStops(BoardMatch match, Piece attacker, Piece target, Hex from) =>
        ChargeStops(match, attacker, from, match.TermsOf(attacker, target, from, StrikeKind.Attack));

    private static bool ChargeStops(BoardMatch match, Piece attacker, Hex from, BlowTerms terms) =>
        !terms.Missile && !terms.Charged && attacker.Stats.ChargePercent > 0 && attacker.TurnStart.DistanceTo(from) >= match.Rules.ChargeHexes;

    private static (double Theirs, double Own, double Gone) Rehearse(BoardMatch match, Piece attacker, Piece target, Hex from, bool call)
    {
        var events = new List<BoardEvent>();
        BoardMatch Walked(uint seed)
        {
            var there = match.Rehearsal(seed);
            if (from != attacker.Hex)
                there.Apply(BoardCommand.Move(attacker.Side, attacker.Id, from), events);
            return there;
        }

        var first = Walked(1);
        var dangerous = events.Any(e => e is StrikeRolled);
        double theirs = 0, own = 0, gone = 0;
        for (var i = 1; i <= Rehearsals; i++)
        {
            var trial = dangerous ? Walked((uint)i * 7919u) : first.Rehearsal((uint)i * 7919u);
            if (trial.Find(attacker.Id)!.OnBoard)
                trial.Apply(BoardCommand.Attack(attacker.Side, attacker.Id, target.Id, call), events);
            events.Clear();
            var after = trial.Find(target.Id)!;
            theirs += BoardLoss.Between(target, after);
            own += BoardLoss.Between(attacker, trial.Find(attacker.Id)!);
            gone += after.OnBoard ? 0 : 1;
        }

        return (theirs / Rehearsals, own / Rehearsals, gone / Rehearsals);
    }
}
