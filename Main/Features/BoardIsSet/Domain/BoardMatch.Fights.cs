using System;
using System.Collections.Generic;

namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>The fights of a match: the strikes of an attack and its answer, the dice, what a hit leaves, and the fall.</summary>
internal sealed partial class BoardMatch
{
    private void Fight(Piece attacker, Piece target, RoleCall call, ICollection<BoardEvent> events)
    {
        var strikes = BlowReckoner.WeaponAt(attacker.Stats, attacker.Hex.DistanceTo(target.Hex))!.StrikesWith(ActionsLeft(attacker));
        Face(attacker, target.Hex, events);
        var terms = TermsOf(attacker, target, attacker.Hex, StrikeKind.Attack);
        attacker.Done = true;
        var hits = 0;
        if (terms.Missile || !MeetsSpears(attacker, target, terms.Charged, events))
        {
            terms = TermsOf(attacker, target, attacker.Hex, StrikeKind.Attack);
            for (var strike = 0; strike < strikes && attacker.OnBoard && target.OnBoard && !IsOver; strike++)
            {
                hits += Strike(attacker, target, StrikeKind.Attack, events).Hits;
                if (terms.Missile || terms.Charged || terms.Flank || !target.OnBoard || IsOver || !WouldAnswer(target, attacker.Hex))
                    continue;

                target.StrikeBacks--;
                Face(target, attacker.Hex, events);
                Strike(target, attacker, StrikeKind.StrikeBack, events);
            }

            if (terms.Flank && attacker.OnBoard && target.OnBoard && target.StrikeBacks > 0 && !target.Staggered)
                Face(target, attacker.Hex, events);
        }

        ApplyAttackCall(attacker, target, call, hits, events);
    }

    private void ApplyAttackCall(Piece attacker, Piece target, RoleCall call, int hits, ICollection<BoardEvent> events)
    {
        if (IsOver)
            return;

        switch (call)
        {
            case RoleCall.Volley:
                if (hits >= Rules.VolleyHits && target.OnBoard)
                {
                    target.Guarding = false;
                    target.Watching = false;
                    target.StrikeBacks = Math.Max(0, target.StrikeBacks - 1);
                    events.Add(new SquadPinned(target.Id));
                    LoseNerve(target, Math.Min(Rules.VolleyNerve, target.Nerve - Rules.NerveFloorOfFear), attacker.Id, events);
                }
                break;
            case RoleCall.Shove:
                if (hits > 0 && attacker.OnBoard && target.OnBoard)
                    Shove(attacker, target, events);
                break;
            case RoleCall.Skirmish:
                if (attacker.OnBoard)
                    attacker.SkirmishSteps = Math.Min(Rules.SkirmishSteps, (attacker.Move + 1) / 2);
                break;
        }
    }

    private void Shove(Piece attacker, Piece target, ICollection<BoardEvent> events)
    {
        if (target.Stats.DicePerFigure > 1 && attacker.Stats.DicePerFigure <= 1)
            return;

        var destination = target.Hex.Neighbour(attacker.Hex.DirectionTo(target.Hex));
        if (Grid.IsBlocked(destination) || _pieces.Exists(p => p.OnBoard && p.Hex == destination))
        {
            Stagger(target, events);
            return;
        }

        var from = target.Hex;
        target.Hex = destination;
        events.Add(new SquadPushed(target.Id, from, destination, target.Facing));
    }

    /// <summary>Set spears strike before a charge or a mounted attack lands. True when that ended the attack.</summary>
    private bool MeetsSpears(Piece attacker, Piece target, bool charged, ICollection<BoardEvent> events)
    {
        if (!target.Stats.SetsSpear || !(charged || attacker.Stats.Mounted || attacker.Stats.Beast) || !WouldAnswer(target, attacker.Hex))
            return false;

        target.StrikeBacks--;
        Face(target, attacker.Hex, events);
        var answer = Strike(target, attacker, StrikeKind.SetSpear, events);
        attacker.TurnStart = attacker.Hex;
        if (!attacker.OnBoard || IsOver)
            return true;
        if (answer.Hits == 0 || !attacker.Stats.Mounted || !_dice.Chance(target.Stats.SetSpearRearPercent))
            return false;

        events.Add(new AttackReared(attacker.Id));
        return true;
    }

    /// <summary>Rolls one strike and carries out what follows. The order of the rolls is part of the rules: attack, ward and damage for each die, then the stagger.</summary>
    private StrikeRolled Strike(Piece attacker, Piece target, StrikeKind kind, ICollection<BoardEvent> events)
    {
        var terms = TermsOf(attacker, target, attacker.Hex, kind);
        var before = target.LivingFigures;
        var dice = new List<DieResult>();
        for (var die = 0; die < attacker.AttackDice && target.Hp > 0; die++)
            dice.Add(RollDie(terms, target, die / attacker.Stats.DicePerFigure));

        var strike = new StrikeRolled
        {
            AttackerId = attacker.Id,
            TargetId = target.Id,
            Kind = kind,
            Missile = terms.Missile,
            Charged = terms.Charged,
            Flank = terms.Flank,
            Bonus = terms.Bonus,
            Defence = terms.Defence,
            Dice = dice,
            HpAfter = target.Hp,
            FiguresBefore = before,
            FiguresAfter = target.LivingFigures,
        };
        events.Add(strike);

        if (target.Hp <= 0)
        {
            Fall(target, attacker.Id, events);
            return strike;
        }

        WearShields(attacker, target, strike, events);
        if (strike.Hits > 0)
            Mark(attacker, target, terms, strike.Hits, events);
        LoseNerve(target, (before - target.LivingFigures) * Rules.FigureNerveLoss, attacker.Id, events);
        return strike;
    }

    private DieResult RollDie(BlowTerms terms, Piece target, int figure)
    {
        var roll = _dice.Roll(BlowTerms.DiceFaces);
        var outcome = terms.Judge(roll);
        if (outcome == BlowOutcome.Hit && _dice.Chance(terms.WardPercent))
            outcome = BlowOutcome.Ward;
        if (outcome != BlowOutcome.Hit && outcome != BlowOutcome.Critical)
            return new DieResult(figure, roll, outcome, 0, false);

        var before = target.LivingFigures;
        var damage = Math.Min(target.Hp, terms.Wound(terms.Damage.Roll(_dice, outcome == BlowOutcome.Critical)));
        target.Hp -= damage;
        return new DieResult(figure, roll, outcome, damage, target.LivingFigures < before);
    }

    private void WearShields(Piece attacker, Piece target, StrikeRolled strike, ICollection<BoardEvent> events)
    {
        if (!attacker.Stats.BreaksShields || target.ShieldLost || target.Stats.ShieldDefence == 0)
            return;

        foreach (var die in strike.Dice)
            if (die.Outcome is BlowOutcome.ShieldBlock or BlowOutcome.Ward)
                target.ShieldWear++;
        if (target.ShieldWear < Rules.ShieldBreakWear)
            return;

        target.ShieldLost = true;
        events.Add(new ShieldsBroken(target.Id));
    }

    private void Mark(Piece attacker, Piece target, BlowTerms terms, int hits, ICollection<BoardEvent> events)
    {
        foreach (var rule in terms.Missile ? attacker.Stats.MissileEffects : attacker.Stats.MeleeEffects)
            if (rule.Effect != BoardEffect.Slow || target.CanBeSlowed)
                events.Add(new EffectGained(target.Id, rule.Effect, target.Effects.Add(rule), target.Effects.RoundsLeft(rule.Effect)));

        if (terms.Missile || target.Staggered)
            return;

        var firm = 100 - Math.Min(100, Math.Max(0, target.Stats.ResistStaggerPercent));
        var staggered = terms.Charged && _dice.Chance(Percent.Of(attacker.Stats.ChargeStaggerPercent, firm));
        for (var hit = 0; hit < hits && !staggered; hit++)
            staggered = _dice.Chance(Percent.Of(attacker.Stats.StunPercent, firm));
        if (staggered)
            Stagger(target, events);
    }

    private static void Stagger(Piece target, ICollection<BoardEvent> events)
    {
        if (target.Staggered)
            return;

        target.Staggered = true;
        target.Guarding = false;
        target.Watching = false;
        events.Add(new SquadStaggered(target.Id));
    }

    private void Fall(Piece piece, int killerId, ICollection<BoardEvent> events)
    {
        piece.OnBoard = false;
        events.Add(new SquadFell(piece.Id, killerId));
        AfterALoss(piece, killerId, events);
    }

    private void LoseNerve(Piece piece, int loss, int enemyId, ICollection<BoardEvent> events)
    {
        if (loss <= 0 || piece.Stats.HoldsNerve || !piece.OnBoard)
            return;

        var lost = Math.Min(loss, piece.Nerve);
        piece.Nerve -= lost;
        events.Add(new NerveChanged(piece.Id, -lost, piece.Nerve));
        if (piece.Nerve > 0)
            return;

        piece.OnBoard = false;
        events.Add(new SquadBroke(piece.Id));
        AfterALoss(piece, enemyId, events);
    }

    /// <summary>The friends near the lost squad waver, and the enemy that did it takes heart. One that is left with no nerve runs in its turn.</summary>
    private void AfterALoss(Piece lost, int enemyId, ICollection<BoardEvent> events)
    {
        if (Find(enemyId) is { OnBoard: true } victor && victor.Nerve < victor.Stats.MaxNerve)
        {
            var gain = Math.Min(Rules.VictoryNerve, victor.Stats.MaxNerve - victor.Nerve);
            victor.Nerve += gain;
            events.Add(new NerveChanged(victor.Id, gain, victor.Nerve));
        }

        foreach (var friend in _pieces)
            if (friend.OnBoard && friend.Side == lost.Side && friend.Hex.DistanceTo(lost.Hex) <= Rules.FallNerveRadius)
                LoseNerve(friend, Rules.FallNerveLoss, -1, events);
        EndIfNobodyIsLeft(events);
    }
}
