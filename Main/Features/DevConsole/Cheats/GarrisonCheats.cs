using System;
using System.Collections.Generic;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TAOM.Features.GarrisonStrength;

namespace TAOM.Features.DevConsole.Cheats;

public static class GarrisonCheats
{
    private const string Usage =
        "Format is \"taom.print_garrison [settlementId ...]\".\n"
        + "Prints each fort's rank, cultures, garrison count, and the lines of its size limit, wage, daily garrison change\n"
        + "and food tooltips, plus one [Garrison] summary line per fort. With no id, prints a ten-fort sample. It changes nothing.";

    [CommandLineFunctionality.CommandLineArgumentFunction("print_garrison", "taom")]
    public static string PrintGarrison(List<string> strings) =>
        TaomConsole.RunInCampaign(strings, Usage, args => GarrisonReport.Report(Collect(GarrisonReport.TargetIds(args))));

    private static List<GarrisonFortRow> Collect(IReadOnlyList<string> ids)
    {
        var forts = new Dictionary<string, Settlement>(StringComparer.OrdinalIgnoreCase);
        if (Settlement.All != null)
        {
            foreach (var settlement in Settlement.All)
            {
                if (settlement == null || !settlement.IsFortification || settlement.Town == null || string.IsNullOrEmpty(settlement.StringId))
                    continue;
                if (!forts.ContainsKey(settlement.StringId))
                    forts.Add(settlement.StringId, settlement);
            }
        }

        var models = Campaign.Current.Models;
        var ranks = IoC.Resolve<GarrisonRankReader>();
        var rows = new List<GarrisonFortRow>(ids.Count);
        for (int i = 0; i < ids.Count; i++)
        {
            var id = ids[i];
            if (!forts.TryGetValue(id, out var settlement))
            {
                rows.Add(GarrisonReport.Unknown(id));
                continue;
            }

            var town = settlement.Town;
            var garrison = town.GarrisonParty;
            GarrisonSection? wage = garrison != null && garrison.IsActive && garrison.MemberRoster != null
                ? Section(models.PartyWageModel.GetTotalWage(garrison, garrison.MemberRoster, includeDescriptions: true))
                : null;
            rows.Add(new GarrisonFortRow
            {
                Id = settlement.StringId,
                Name = settlement.Name?.ToString() ?? settlement.StringId,
                IsTown = settlement.IsTown,
                Realm = settlement.MapFaction?.StringId,
                Owner = settlement.OwnerClan?.StringId,
                Culture = settlement.OwnerClan?.Culture?.StringId,
                RealmCulture = settlement.MapFaction?.Culture?.StringId,
                FortCulture = settlement.Culture?.StringId,
                Rank = ranks.Of(settlement).ToString(),
                Men = garrison?.MemberRoster?.TotalManCount ?? 0,
                SizeLimit = garrison != null
                    ? Section(garrison.Party.PartySizeLimitExplainer)
                    : Section(models.PartySizeLimitModel.CalculateGarrisonPartySizeLimit(settlement, includeDescriptions: true)),
                EnforcedLimit = garrison?.Party.PartySizeLimit,
                Wage = wage,
                DailyChange = Section(SettlementHelper.GetGarrisonChangeExplainedNumber(town)),
                Food = Section(models.SettlementFoodModel.CalculateTownFoodStocksChange(town, includeMarketStocks: true, includeDescriptions: true)),
            });
        }

        return rows;
    }

    private static GarrisonSection Section(ExplainedNumber explained)
    {
        var raw = explained.GetLines();
        var lines = new List<GarrisonLine>(raw?.Count ?? 0);
        if (raw != null)
        {
            for (int i = 0; i < raw.Count; i++)
                lines.Add(new GarrisonLine { Name = raw[i].name, Value = raw[i].number });
        }

        return new GarrisonSection { Result = explained.ResultNumber, Lines = lines };
    }
}
