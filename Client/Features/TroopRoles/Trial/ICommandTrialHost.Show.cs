using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

internal partial interface ICommandTrialHost
{
    /// <summary>The lasting effects held by the player now, through the same call the effect bar uses (<c>TroopRoleHooks.EffectsOnPlayer</c>). Main thread, no allocation.</summary>
    int ReadPlayerEffects(HeldEffect[] into);

    /// <summary>The main agent's health and health limit, or NaN when there is no active main agent. Call after the in-mission-tick marker.</summary>
    (float Health, float Limit) ShowHeroHealth();

    /// <summary>Writes the main agent's health. An agent write: call right after the in-mission-tick marker.</summary>
    void ShowHealHero(float health);

    /// <summary>Puts a main agent who stands in no formation, or in the general's own one as after the deployment, into an empty regular formation of his team, off AI control and charging, so he meets the enemy himself; into the largest formation of foot soldiers when none is empty. An agent write: call right after the in-mission-tick marker.</summary>
    void ShowEnsureHeroFootFormation();

    /// <summary>Hands the main agent to the AI through <c>ISeatHeroAdapter.BeginFighting</c>, which also wakes him from the pause of the deployment, and raises the Seat's own flag, so he does not panic. Null, or why it was refused. An agent write: call right after the in-mission-tick marker.</summary>
    string? ShowBeginHeroFight();

    /// <summary>Gives the main agent back to the player and lowers the flag. An agent write: call right after the in-mission-tick marker.</summary>
    void ShowEndHeroFight();

    /// <summary>Turns the engine's third-person camera one step toward the soldier that <c>ShowTrialRules.ChooseLookTarget</c> picks (the enemies alone, or the men of both sides), no faster than <c>ShowTrialRules.TurnToward</c> allows. The player's agent looks where the camera looks.</summary>
    void ShowLook(float now, float dt, bool enemiesOnly);

    /// <summary>Forgets the soldier the camera follows, so the next look picks anew.</summary>
    void ShowResetLookTarget();

    /// <summary>The distance in metres from the main agent to the living human agent currently focused by <c>MissionMainAgentInteractionComponent.CurrentFocusedObject</c>, or NaN when none.</summary>
    float ShowFocusedManDistance();

    /// <summary>What the crosshair plate reads for the man in focus (#1746, #1748): any lasting effect (<c>TroopRoleHooks.EffectsOn</c>) and a morale drain (<c>TroopRoleHooks.FearOn</c>); both false when none is in focus.</summary>
    (bool Lasting, bool Drain) ShowFocusedManHolds();
}
