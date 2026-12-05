using System.Collections.Generic;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>
/// The roles_show step of the command trial: films and pictures the order panel, the player's effect bar while the AI fights as the hero, and the crosshair plate while the hero stands on player control.
/// <see cref="ShowTrialRules"/> holds every timing, border, target choice and pass rule. A step that ends early leaves the hero on the AI, and <see cref="OnMissionTick"/> gives him back in the next mission tick.
/// </summary>
internal sealed partial class CommandTrialScript
{
    private bool _showHeroFights;
    private bool _showEndOwed;

    private IEnumerable<Verdict> RolesShow()
    {
        var startedAt = _now;
        while (!_host.InBattle)
        {
            if (_now - startedAt > ShowTrialRules.BattleWaitSeconds)
                yield return Verdict.Failed("reason=no-battle");
            yield return Verdict.Waiting("battle");
        }

        var effectsBuffer = new HeldEffect[HeldEffect.Kinds];
        var summary = new ShowSummary();
        var phase = ShowPhase.Settle;
        var panelWasClosed = false;
        var panelSeen = false;
        var pictureTaken = false;
        var barHeld = false;
        var plateHeld = false;
        var targetLasting = false;
        var targetDrain = false;
        float? twoEffectsSince = null;
        float? fightPictureElapsed = null;
        var lookPicturesTaken = 0;

        yield return Verdict.InMissionTick;
        var phaseStart = _host.MissionTime;
        var lastTime = phaseStart;
        while (phase != ShowPhase.Done)
        {
            yield return Verdict.InMissionTick;
            var now = _host.MissionTime;
            var dt = ShowTrialRules.DeltaSeconds(lastTime, now);
            lastTime = now;
            if (!_host.HeroAlive)
                yield return Verdict.Failed(ShowTrialRules.Facts(WithSoldiersLeft(summary)));

            var (health, limit) = _host.ShowHeroHealth();
            if (ShowTrialRules.ShouldHeal(health, limit))
            {
                _host.ShowHealHero(ShowTrialRules.HealedHealth(limit));
                summary.Healed++;
            }

            var mask = ShowTrialRules.EffectMaskOf(effectsBuffer, _host.ReadPlayerEffects(effectsBuffer));
            var held = ShowTrialRules.CountKinds(mask);
            summary.SeenKindsMask |= mask;
            if (held > summary.EffectsMax)
                summary.EffectsMax = held;
            summary.BarSeconds += ShowTrialRules.HeldSeconds(barHeld, held > 0, dt);
            barHeld = held > 0;

            var phaseElapsed = now - phaseStart;
            switch (phase)
            {
                case ShowPhase.OrdersFirst:
                case ShowPhase.OrdersSecond:
                    if (!panelSeen && panelWasClosed && _host.PanelOpen)
                    {
                        panelSeen = true;
                        summary.Panel++;
                    }

                    if (panelSeen && ShowTrialRules.OrdersPictureDue(phaseElapsed, pictureTaken))
                    {
                        pictureTaken = true;
                        summary.Pictures++;
                        _host.Screenshot(ShowTrialRules.OrdersPicture(phase == ShowPhase.OrdersFirst ? 1 : 2));
                    }

                    break;
                case ShowPhase.FightFirst:
                    _host.ShowLook(now, dt, enemiesOnly: true);
                    twoEffectsSince = ShowTrialRules.UpdatedTwoEffectsSince(twoEffectsSince, held, now);
                    if (ShowTrialRules.FightPictureDue(fightPictureElapsed.HasValue, held, twoEffectsSince, now))
                    {
                        fightPictureElapsed = phaseElapsed;
                        summary.Pictures++;
                        _host.Screenshot(ShowTrialRules.FightPicture);
                    }

                    break;
                case ShowPhase.Look:
                    _host.ShowLook(now, dt, enemiesOnly: false);
                    var focused = ShowTrialRules.CountsForPlate(_host.ShowFocusedManDistance());
                    var plateStands = plateHeld && focused;
                    summary.PlateSeconds += ShowTrialRules.HeldSeconds(plateHeld, focused, dt);
                    plateHeld = focused;
                    var (lasting, drain) = focused ? _host.ShowFocusedManHolds() : (false, false);
                    summary.TargetEffectSeconds += ShowTrialRules.HeldSeconds(targetLasting, lasting, dt);
                    summary.TargetDrainSeconds += ShowTrialRules.HeldSeconds(targetDrain, drain, dt);
                    targetLasting = lasting;
                    targetDrain = drain;
                    if (ShowTrialRules.LookPictureDue(phaseElapsed, lookPicturesTaken, plateStands))
                    {
                        lookPicturesTaken++;
                        if (plateStands)
                            summary.PlatePictures++;
                        summary.Pictures++;
                        _host.Screenshot(ShowTrialRules.LookPicture(lookPicturesTaken));
                    }

                    break;
                case ShowPhase.FightSecond:
                    _host.ShowLook(now, dt, enemiesOnly: true);
                    break;
            }

            var next = ShowTrialRules.PhaseFor(phase, phaseElapsed, fightPictureElapsed);
            if (next != phase)
            {
                summary = WithSoldiersLeft(summary);
                if (phase == ShowPhase.Settle)
                {
                    summary.AlliesStart = summary.AlliesLeft;
                    summary.EnemiesStart = summary.EnemiesLeft;
                    if (!ShowTrialRules.ArmiesStand(summary.AlliesStart, summary.EnemiesStart))
                        yield return Verdict.Failed("reason=small-armies allies=" + Whole(summary.AlliesStart) + " enemies=" + Whole(summary.EnemiesStart));
                }

                if (next != ShowPhase.Done && ShowTrialRules.BattleOver(summary))
                    yield return Verdict.Failed(ShowTrialRules.Facts(summary));

                if (next == ShowPhase.OrdersFirst || next == ShowPhase.OrdersSecond)
                {
                    if (next == ShowPhase.OrdersSecond)
                        _host.ShowResetLookTarget();
                    panelWasClosed = !_host.PanelOpen;
                    panelSeen = false;
                    pictureTaken = false;
                    _host.OpenPanel();
                }
                else if (next == ShowPhase.FightFirst || next == ShowPhase.FightSecond)
                {
                    _host.ClosePanel(asPlayer: true);
                    if (next == ShowPhase.FightFirst)
                        _host.ChargeAll();
                    _host.ShowEnsureHeroFootFormation();
                    var refused = _host.ShowBeginHeroFight();
                    if (refused != null)
                        yield return Verdict.Failed("reason=hero-refused why=" + refused);
                    _showHeroFights = true;
                }
                else
                {
                    EndShowFight();
                    _host.ShowResetLookTarget();
                }

                phase = next;
                phaseStart = now;
            }

            if (phase != ShowPhase.Done)
                yield return Verdict.Waiting(ShowTrialRules.PhaseName(phase));
        }

        summary.PanelLeftOpen = _host.PanelOpen;
        var facts = ShowTrialRules.Facts(summary);
        yield return ShowTrialRules.Passes(summary) ? Verdict.Passed(facts) : Verdict.Failed(facts);
    }

    private ShowSummary WithSoldiersLeft(ShowSummary summary)
    {
        summary.HeroAlive = _host.HeroAlive;
        summary.AlliesLeft = _host.CountRoleSoldiers(false);
        summary.EnemiesLeft = _host.CountRoleSoldiers(true);
        return summary;
    }

    /// <summary>Gives the hero back. The debt ends only when he is back: a throw on the way leaves <see cref="_showHeroFights"/>, so <see cref="Abort"/> owes one more try to the next mission tick, and a throw there ends it.</summary>
    private void EndShowFight()
    {
        _showEndOwed = false;
        _host.ShowEndHeroFight();
        _showHeroFights = false;
    }
}
