using TAOM.Core.Logging;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.WeaponChoice.Hooks;

/// <summary>
/// What the two agent-stat models ask of Weapon Choice (#1666, docs/features/weapon-choice.md),
/// one call per seam so each caller stays a one-line delegate (gamemodels.md rule 4): the campaign
/// <c>TaomAgentStatCalculateModel</c> and the Custom Battle
/// <c>TaomCustomBattleAgentStatCalculateModel</c>, after <c>StandWeaponFavor</c>, so the standing
/// wall's favour is already written and is never lowered. Until WeaponChoiceModule sets
/// <see cref="Settings"/> the call does nothing.
///
/// Any thread, wherever <c>Agent.UpdateAgentProperties</c> runs (whether the native dismount
/// callback runs it off the main thread is UNVERIFIED): managed field reads, one immutable board snapshot and one counter increment. The
/// mission kind is read from the agent's own mission, a managed enum compare the team AI set before
/// the first spawn, so a soldier gets his favour at his first stat update and nothing is carried
/// from one mission to the next.
/// </summary>
public static class WeaponChoiceHooks
{
    public const string FavorCheckId = "taom.weaponchoice.favor";

    internal static WeaponChoiceSettingsProvider? Settings { get; set; }
    internal static ChargeBoard? Board { get; set; }

    /// <summary>Stat updates that wrote a favour other than the one they found. Only the pass count is used.</summary>
    internal static readonly OutcomeCounter FavorWrites = Outcomes.Counter(FavorCheckId);

    public static void ApplyStats(Agent agent, AgentDrivenProperties properties)
    {
        var settings = Settings;
        if (settings == null || agent == null || properties == null || !agent.IsHuman || !agent.IsAIControlled || agent.HasMount)
            return;
        var situation = settings.IsSituationEnabled;
        var charge = settings.IsChargeEnabled;
        if (!situation && !charge)
            return;
        var mission = agent.Mission;
        var kind = KindOf(mission);
        if (kind == BattleKind.None)
            return;
        if (WeaponSlots.CarriesBanner(agent))
            return;
        if (!WeaponSlots.TryReadDualCarrier(agent, out var polearmSkill, out var meleeSkill))
            return;
        var formation = agent.Formation;
        var team = formation?.Team;
        var charged = charge && formation != null && team != null
                      && (Board?.IsCharged(mission, team.TeamIndex, formation.Index) ?? false);
        var current = properties.AiWeaponFavorMultiplierPolearm;
        var favor = WeaponFavorRules.PolearmFavor(current, kind, dualCarrier: true, charged, polearmSkill, meleeSkill,
            settings.Tuning, situation, charge);
        if (favor == current || float.IsNaN(favor))
            return;
        properties.AiWeaponFavorMultiplierPolearm = favor;
        FavorWrites.Pass();
    }

    internal static BattleKind KindOf(Mission? mission)
    {
        if (mission == null)
            return BattleKind.None;
        if (mission.IsFieldBattle)
            return BattleKind.Field;
        return mission.IsSiegeBattle || mission.IsSallyOutBattle ? BattleKind.Siege : BattleKind.None;
    }
}
