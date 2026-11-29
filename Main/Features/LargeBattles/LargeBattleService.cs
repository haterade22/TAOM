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
    /// <summary>The share of a Custom Battle's slot cap one side may take: the spawn logic's default largest-side ratio.</summary>
    internal const int MaxSideShareNumerator = 3;

    internal const int MaxSideShareDenominator = 4;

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

    /// <summary>The largest army one side may have in the Custom Battle setup, or null to keep vanilla's limit.</summary>
    public int? CustomBattleMaxArmySize()
    {
        if (!Applies())
            return null;

        int cap = LargeBattleBudget.EffectiveSlotCap(_settings.Get().Slots, _adapter.EngineSlots, LargeBattleBudget.ReserveSlots);
        return cap * MaxSideShareNumerator / MaxSideShareDenominator;
    }

    /// <summary>
    /// The most men both Custom Battle sides may muster together, or null to keep the muster's own limit. One engine
    /// slot per man, so it is the whole slot cap; <see cref="CustomBattleMaxArmySize"/> is one side's share of it.
    /// </summary>
    public int? CustomBattleMaxTotalTroops() =>
        Applies() ? LargeBattleBudget.EffectiveSlotCap(_settings.Get().Slots, _adapter.EngineSlots, LargeBattleBudget.ReserveSlots) : null;

    /// <summary>The side's total from the spawn logic and the riders its supplier lists, never more riders than troops.</summary>
    private static SideForces Forces(int total, int listedMounted) => new(total, listedMounted);
}
