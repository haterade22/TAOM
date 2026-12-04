using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TAOM.Adapters;
using TAOM.Features.CoopInterop;
using TAOM.Features.DevConsole;
using TAOM.Features.Realms;

namespace TAOM.Features.FortProduction.Cheats;

public static class ClanIncomeCheats
{
    private const string Usage =
        "Format is \"taom.print_clan_income\".\n"
        + "Prints the median daily income and fief income of AI kingdom clans grouped by fief type (town, castle-only, no-fief),\n"
        + "the castle-to-town median ratios, towns at zero gold, and castle villages with no trade bound. It changes nothing.";

    [CommandLineFunctionality.CommandLineArgumentFunction("print_clan_income", "taom")]
    public static string PrintClanIncome(List<string> strings) =>
        TaomConsole.RunInCampaign(strings, Usage, _ => ClanIncomeReport.Report(Collect()));

    private static ClanIncomeSnapshot Collect()
    {
        KingdomWarSnapshotAdapter.TryFloorElapsedDays(
            Campaign.Current?.Models?.CampaignTimeModel?.CampaignStartTime.ElapsedDaysUntilNow, out var day);

        var financeModel = Campaign.Current.Models.ClanFinanceModel;
        var players = IoC.Resolve<IPlayerControlQuery>();
        var rows = new List<ClanIncomeRow>();
        int unreadable = 0;
        foreach (var clan in Clan.All)
        {
            if (clan == null
                || clan.IsEliminated
                || clan.IsBanditFaction
                || clan.IsUnderMercenaryService
                || clan.Leader == null
                || clan.Kingdom == null
                || PlayerClanCheck.IsAPlayersClan(clan, players))
                continue;

            bool ownsTown = false;
            int fiefCount = 0;
            var fiefs = clan.Fiefs;
            if (fiefs != null)
            {
                for (int i = 0; i < fiefs.Count; i++)
                {
                    var fief = fiefs[i];
                    if (fief == null)
                        continue;
                    fiefCount++;
                    if (fief.IsTown)
                        ownsTown = true;
                }
            }

            float income = financeModel.CalculateClanIncome(
                clan,
                includeDescriptions: false,
                applyWithdrawals: false,
                includeDetails: false).ResultNumber;
            if (!ClanIncomeReport.FitsInt(income))
            {
                unreadable++;
                continue;
            }

            rows.Add(new ClanIncomeRow
            {
                Kind = ClanIncomeReport.Kind(ownsTown, fiefCount),
                Income = (int)income,
                FiefIncome = RealmsCampaign.FiefIncome(clan),
            });
        }

        int townsAtZeroGold = 0;
        int totalTowns = 0;
        foreach (var town in Town.AllTowns)
        {
            if (town == null)
                continue;
            totalTowns++;
            if (town.Gold <= 0)
                townsAtZeroGold++;
        }

        int castleVillagesNoTrade = 0;
        int totalCastleVillages = 0;
        foreach (var village in Village.All)
        {
            if (village == null)
                continue;
            var bound = village.Bound;
            if (bound == null || !bound.IsCastle)
                continue;
            totalCastleVillages++;
            if (village.TradeBound == null)
                castleVillagesNoTrade++;
        }

        return new ClanIncomeSnapshot
        {
            Day = day,
            Rows = rows,
            UnreadableClans = unreadable,
            TownsAtZeroGold = townsAtZeroGold,
            TotalTowns = totalTowns,
            CastleVillagesNoTrade = castleVillagesNoTrade,
            TotalCastleVillages = totalCastleVillages,
        };
    }
}
