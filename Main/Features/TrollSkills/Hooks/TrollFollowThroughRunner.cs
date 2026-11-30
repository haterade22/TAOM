using System.Collections.Generic;
using TAOM.Core.Logging;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.CombatMechanics;
using TAOM.Features.CombatMechanics.Domain;
using TAOM.Features.CoopInterop.Missions;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TrollSkills.Hooks;

/// <summary>
/// The mission side of Troll Strikes' block follow-through (docs/features/combat-mechanics.md, "Troll Strikes"): once a tick it
/// takes the crushed blocks the engine's own blow never followed and registers the blow itself, thrown away from the troll. A
/// weapon blocker takes the rolled damage and is floored; a shield bearer takes half of it and is only thrown back. The
/// damage model is not asked again (the blow is written directly), so the victim race's damage-taken row and the engine's
/// difficulty factor are applied here. Both handles were kept across ticks, and a recycled slot answers for its new tenant
/// (#592), so each is checked for slot identity first; the blow itself checks both again. Main thread only.
/// </summary>
internal sealed class TrollFollowThroughRunner
{
    /// <summary>A battle of many trolls would fill the log; the first lines of a mission are what a check needs.</summary>
    private const int LogBudgetPerMission = 300;

    private readonly ITrollStrikeService _strikes;
    private readonly IModLogger _logger;
    private readonly List<TrollFollowThrough> _due = new List<TrollFollowThrough>();
    private readonly List<TrollThrowRequest> _throws = new List<TrollThrowRequest>();
    private int _logged;
    private int _thrown;
    private int _floored;

    public TrollFollowThroughRunner(ITrollStrikeService strikes, IModLogger logger)
    {
        _strikes = strikes;
        _logger = logger;
    }

    public void Reset()
    {
        if (_thrown > 0)
            _logger.LogInfo($"[TrollStrikes] mission end: the throw was played on {_thrown} struck men, {_floored} of them floored.");
        _strikes.Reset();
        _due.Clear();
        _throws.Clear();
        _logged = 0;
        _thrown = 0;
        _floored = 0;
    }

    public void Tick(Mission mission, float now)
    {
        _due.Clear();
        _strikes.TakeDueFollowThroughs(now, _due);
        foreach (var block in _due)
            Deliver(mission, block);

        _throws.Clear();
        _strikes.TakeThrows(_throws);
        foreach (var request in _throws)
            PlayThrow(request);
    }

    /// <summary>
    /// The engine built and registered this blow a tick ago with the troll's knock verdicts; the reaction is played here on the
    /// man if he still stands, from where the weapon came (against its travel across the ground), else from the troll.
    /// </summary>
    private void PlayThrow(TrollThrowRequest request)
    {
        if (request.Attacker is not Agent troll || request.Victim is not Agent victim)
            return;
        if (!troll.IsActive() || !AgentSlotIdentity.IsCurrentOccupant(troll) || !CoopMissionOwnership.IsOwnedHere(troll))
            return;

        Vec3 position = victim.Position;
        Vec3 origin = TrollThrowClips.TrySwingOrigin(position.x, position.y, request.SwingX, request.SwingY, out float ox, out float oy)
            ? new Vec3(ox, oy, position.z)
            : troll.Position;
        CountThrow(TrollThrow.Play(victim, origin, request.Floored), request.Floored);
    }

    private void CountThrow(bool played, bool floored)
    {
        if (!played)
            return;
        _thrown++;
        if (floored) _floored++;
    }

    private void Deliver(Mission mission, TrollFollowThrough block)
    {
        if (block.Attacker is not Agent troll || block.Victim is not Agent victim)
            return;
        bool alive = troll.IsActive() && victim.IsActive() && AgentSlotIdentity.IsCurrentOccupant(troll) && AgentSlotIdentity.IsCurrentOccupant(victim);
        if (!alive || !CoopMissionOwnership.IsOwnedHere(troll) || !victim.IsEnemyOf(troll)
            || victim.CurrentMortalityState == Agent.MortalityState.Invulnerable)
            return;

        int? race = victim.Character?.Race;
        string? monsterId = victim.Monster?.StringId;
        float difficulty = mission.GetDamageMultiplierOfCombatDifficulty(victim, troll);
        int rolled = _strikes.FollowThroughDamage(block.Shield, MBRandom.RandomFloat, race);
        int damage = difficulty > 0f ? MathF.Max(MathF.Round(rolled * difficulty), 1) : rolled;
        if (rolled <= 0)
            return;

        bool floors = _strikes.FollowThroughFloors(block.Shield, monsterId, damage, race);
        bool thrown = !_strikes.IsThrowImmune(monsterId);
        Vec3 away = victim.Position - troll.Position;
        away.z = 0f;
        CustomAttacksUtils.TakeDirectedDamage(victim, troll, damage, away, knockDown: floors,
            extraFlags: thrown ? BlowFlags.KnockBack : BlowFlags.None, damageType: DamageTypes.Blunt);
        if (thrown && _strikes.PlaysThrowAnimation)
            CountThrow(TrollThrow.Play(victim, troll.Position, floors), floors);

        if (_logged++ < LogBudgetPerMission)
            _logger.LogInfo($"[TrollStrikes] follow-through by {troll.Name} on {victim.Name}: the engine's blow never followed the crushed " +
                $"{(block.Shield ? "shield" : "weapon")} block, {damage} damage, {(floors ? "floored" : thrown ? "thrown back" : "not thrown")}.");
    }
}
