using System.Collections.Generic;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Library;
using TAOM.Features.DevConsole;

namespace TAOM.Features.SiegeClock.Cheats;

public static class SiegeClockCheats
{
    private const string Usage =
        "Format is \"taom.print_siege_clock\".\n"
        + "Prints one line for each besieged fort: owner, siege days, food store and limit, daily food change,\n"
        + "food on the town market, days starving, the clock hours the siege clock gives, the besieger to defender\n"
        + "strength ratio, the besieger leader's days of food and the army cohesion. It changes nothing.";

    [CommandLineFunctionality.CommandLineArgumentFunction("print_siege_clock", "taom")]
    public static string PrintSiegeClock(List<string> strings) =>
        TaomConsole.RunInCampaign(strings, Usage, _ => SiegeClockReport.Report(Collect(IoC.Resolve<SiegeClockService>())));

    private static List<SiegeClockRow> Collect(SiegeClockService service)
    {
        var rows = new List<SiegeClockRow>();
        foreach (var settlement in Settlement.All)
        {
            var siege = settlement?.SiegeEvent;
            var town = settlement?.Town;
            if (siege == null || town == null || !settlement!.IsFortification)
                continue;

            var camp = siege.BesiegerCamp;
            var leader = camp?.LeaderParty;
            float siegeHours = siege.SiegeStartTime.ElapsedHoursUntilNow;
            float daysStarving = settlement.Party.DaysStarving;
            var (store, market) = TownHelpers.GetTownFoodAndMarketStocks(town);
            rows.Add(new SiegeClockRow
            {
                Name = settlement.Name?.ToString() ?? settlement.StringId,
                Owner = settlement.OwnerClan?.Name?.ToString() ?? "(no owner)",
                IsTown = settlement.IsTown,
                SiegeDays = siegeHours / CampaignTime.HoursInDay,
                FoodStore = store,
                FoodLimit = town.FoodStocksUpperLimit(),
                FoodChange = town.FoodChange,
                MarketFood = market,
                DaysStarving = daysStarving,
                ClockHours = service.ClockHours(siegeHours, settlement.Party.IsStarving, daysStarving * CampaignTime.HoursInDay),
                StrengthRatio = SiegeClockReport.Ratio(BesiegerStrength(camp), DefenderStrength(settlement)),
                BesiegerFoodDays = leader?.GetNumDaysForFoodToLast() ?? -1,
                Cohesion = leader?.Army?.Cohesion ?? float.NaN,
            });
        }

        return rows;
    }

    private static float BesiegerStrength(BesiegerCamp? camp)
    {
        float total = 0f;
        if (camp == null)
            return total;
        foreach (var party in camp.GetInvolvedPartiesForEventType())
            total += party.CalculateCurrentStrength();
        return total;
    }

    private static float DefenderStrength(Settlement settlement)
    {
        float scale = MobileParty.MainParty?.CurrentSettlement == settlement ? 0.5f : 1f;
        float total = 0f;
        foreach (var party in settlement.GetInvolvedPartiesForEventType())
        {
            var mobile = party.MobileParty;
            if (party.IsMobile && mobile.CurrentSettlement == settlement
                && (mobile.Aggressiveness > 0.01f || mobile.IsMilitia || mobile.IsGarrison))
                total += scale * party.CalculateCurrentStrength();
        }

        return total;
    }
}
