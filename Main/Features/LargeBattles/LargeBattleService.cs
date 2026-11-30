using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.LargeBattles.Domain;

namespace TAOM.Features.LargeBattles;

/// <summary>
/// Large Battles (docs/features/large-battles.md): sizes a field battle or a Custom Battle by engine slots instead of
/// vanilla's two slots per troop. Off, or in any co-op session, on a dedicated server or in a subclassed spawn logic, every
/// method returns "no change" without reading engine state beyond what the gate needs.
/// </summary>
public sealed class LargeBattleService
{
    private readonly ILargeBattlesSettingsProvider _settings;
    private readonly ILargeBattleAdapter _adapter;
    private readonly ICoopSessionProvider _coop;
    private readonly IDedicatedServerProvider _dedicated;
    private readonly IModLogger _logger;

    public LargeBattleService(ILargeBattlesSettingsProvider settings, ILargeBattleAdapter adapter, ICoopSessionProvider coop,
        IDedicatedServerProvider dedicated, IModLogger logger)
    {
        _settings = settings;
        _adapter = adapter;
        _coop = coop;
        _dedicated = dedicated;
        _logger = logger;
    }

    public bool Applies() => _settings.Get().Enabled && CoopSessionPolicy.IsSinglePlayerAuthority(_coop, _dedicated);

    /// <summary>
    /// Raises the spawn logic's battle size to the largest that fits the slot budget, from the totals it is about to
    /// receive. Returns the new size, or null when the battle stays as vanilla sized it.
    /// </summary>
    public int? FitBattleSize(object spawnLogic, object spawnSettings, int defenderTotal, int attackerTotal,
        int defenderInitial, int attackerInitial)
    {
        if (!Applies() || !_adapter.TryRead(spawnLogic, spawnSettings, out var facts))
            return null;

        int cap = LargeBattleBudget.EffectiveSlotCap(_settings.Get().Slots, _adapter.EngineSlots, LargeBattleBudget.ReserveSlots);
        int budget = cap - facts.AgentsNow;
        var input = new SplitInput(
            Forces(defenderTotal, facts.DefenderMounted),
            Forces(attackerTotal, facts.AttackerMounted),
            defenderInitial, attackerInitial, facts.MaxSideRatio, facts.DefenderAdvantage);

        var largest = LargeBattleBudget.Largest(budget, facts.BattleSize, input);
        if (largest == null)
            return null;

        _adapter.SetBattleSize(spawnLogic, largest.Value.BattleSize);
        _logger.LogInfo($"[LargeBattles] battle size {facts.BattleSize} -> {largest.Value.BattleSize}: " +
            $"initial {largest.Value.DefenderInitial} + {largest.Value.AttackerInitial} troops, {largest.Value.SlotCost} of {budget} slots (cap {cap})");
        return largest.Value.BattleSize;
    }

    /// <summary>
    /// The largest army one side may have in the Custom Battle setup, or null to keep vanilla's limit: the whole slot cap
    /// for each side, on the setup screen and on the TAOM muster screen. Two full sides together pass the cap; the spawn logic puts the battle size on the field and keeps the
    /// rest as reinforcements (docs/features/large-battles.md).
    /// </summary>
    public int? CustomBattleMaxArmySize()
    {
        if (!Applies())
            return null;

        int cap = LargeBattleBudget.EffectiveSlotCap(_settings.Get().Slots, _adapter.EngineSlots, LargeBattleBudget.ReserveSlots);
        return cap;
    }

    /// <summary>The side's total from the spawn logic and the riders its supplier lists, never more riders than troops.</summary>
    private static SideForces Forces(int total, int listedMounted) => new(total, listedMounted);
}
