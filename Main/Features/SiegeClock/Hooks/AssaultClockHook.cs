using System;
using System.Runtime.CompilerServices;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TAOM.Core.Logging;

namespace TAOM.Features.SiegeClock.Hooks;

public static class AssaultClockHook
{
    internal const string HeldId = "taom.siege-clock.held";
    internal const string RunningId = "taom.siege-clock.running";
    private static readonly OutcomeCounter Held = Outcomes.Counter(HeldId);
    private static readonly OutcomeCounter Running = Outcomes.Counter(RunningId);
    private static SiegeClockService? _service;

    internal static void Initialize(SiegeClockService service) => _service = service;

    public static CampaignTime ClockStart(SiegeEvent siege)
    {
        var start = siege.SiegeStartTime;
        try
        {
            return _service == null ? start : Adjust(siege, start, _service);
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("SiegeClock", "AssaultClockHook.ClockStart", ex);
            return start;
        }
    }

    public static float StormAdvantage(CombatSimulationModel model, Settlement fort)
    {
        float advantage = model.GetSettlementAdvantage(fort);
        return _service?.StormAdvantage(advantage, fort.SiegeEvent?.SiegeStartTime.ElapsedDaysUntilNow ?? 0f, fort.IsCastle, fort.Party?.IsStarving ?? true) ?? advantage;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static CampaignTime Adjust(SiegeEvent siege, CampaignTime start, SiegeClockService service)
    {
        var fort = siege.BesiegedSettlement.Party;
        float siegeHours = start.ElapsedHoursUntilNow;
        float hours = service.ClockHours(siegeHours, fort.IsStarving, fort.DaysStarving * CampaignTime.HoursInDay);
        if (hours == siegeHours)
            return start;
        (hours > 0f ? Running : Held).Pass();
        return CampaignTime.HoursFromNow(-hours);
    }
}
