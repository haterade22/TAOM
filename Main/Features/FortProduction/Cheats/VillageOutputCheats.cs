using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TAOM.Adapters;
using TAOM.Features.DevConsole;

namespace TAOM.Features.FortProduction.Cheats;

public static class VillageOutputCheats
{
    private const string Usage =
        "Format is \"taom.print_village_output [village, fort or trade town id]\".\n"
        + "With no argument, prints every village's daily output at base item value: town against castle villages, what the castle\n"
        + "village bonus adds and where it goes (the top 10 trade towns), and the totals by owner culture. With an id, prints the matching\n"
        + "villages. The values are the production model's, before the warehouse limit, and leave out the village food that hearths make.\n"
        + "It writes nothing; the model may draw one random number for some mounts.";

    [CommandLineFunctionality.CommandLineArgumentFunction("print_village_output", "taom")]
    public static string PrintVillageOutput(List<string> strings) =>
        TaomConsole.RunInCampaign(strings, Usage, args => VillageOutputReport.Report(Collect(args.Count > 0 ? string.Join(" ", args) : null)));

    private static VillageOutputSnapshot Collect(string? filter)
    {
        KingdomWarSnapshotAdapter.TryFloorElapsedDays(
            Campaign.Current?.Models?.CampaignTimeModel?.CampaignStartTime.ElapsedDaysUntilNow, out var day);

        var model = Campaign.Current.Models.VillageProductionCalculatorModel;
        var fortProduction = IoC.Resolve<FortProductionService>();
        var config = IoC.Resolve<IFortProductionConfigProvider>().GetConfig();
        var rows = new List<VillageOutputRow>();
        foreach (var village in Village.All)
        {
            var productions = village?.VillageType?.Productions;
            if (village == null || productions == null)
                continue;

            var fort = BoundFortFacts.From(village);
            float baseValue = 0f, totalValue = 0f;
            foreach (var (item, _) in productions)
            {
                if (item == null)
                    continue;
                var amount = model.CalculateDailyProductionAmount(village, item);
                baseValue += amount.BaseNumber * item.Value;
                totalValue += amount.ResultNumber * item.Value;
            }

            rows.Add(new VillageOutputRow
            {
                VillageId = village.Settlement?.StringId ?? "-",
                VillageType = village.VillageType.StringId ?? "-",
                BoundId = village.Bound?.StringId ?? "-",
                BoundIsCastle = fort.IsCastle,
                Garrison = fort.GarrisonMen,
                BoundUnderSiege = fort.UnderSiege,
                TradeTownId = village.TradeBound?.StringId ?? "-",
                OwnerCulture = village.Settlement?.OwnerClan?.Culture?.StringId ?? "-",
                CastleFactor = fortProduction.CastleBonusFactor(fort),
                BaseValue = baseValue,
                TotalValue = totalValue,
            });
        }

        return new VillageOutputSnapshot
        {
            Day = day, Rows = rows, Enabled = config.Enabled && config.CastleVillageBonus > 0f, MinGarrison = config.CastleMinGarrisonMen, Filter = filter,
        };
    }
}
