using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.SiegeClock;

/// <summary>
/// The lines that hand engine state to the siege clock run only in a campaign (CampaignTime, Town and
/// MobileParty need one), so each is held here as a whole statement: a dropped "!", a swapped argument
/// or a lost factor turns a lever off or the wrong way round and changes no other test (#1688).
/// </summary>
[TestClass]
public class SiegeClockBoundaryStatementTests
{
    private const string Feature = "Main/Features/SiegeClock/";

    [DataTestMethod]
    [DataRow("Hooks/AssaultClockHook.cs", "float siegeHours = start.ElapsedHoursUntilNow;")]
    [DataRow("Hooks/AssaultClockHook.cs", "float hours = service.ClockHours(siegeHours, fort.IsStarving, fort.DaysStarving * CampaignTime.HoursInDay);")]
    [DataRow("Hooks/AssaultClockHook.cs", "if (hours == siegeHours) return start;")]
    [DataRow("Hooks/AssaultClockHook.cs", "return CampaignTime.HoursFromNow(-hours);")]
    [DataRow("../Siege/Models/TaomSiegeEventModel.cs", "=> _siegeClock.WallHitChance(base.GetSiegeEngineHitChance(siegeEngineType, battleSide, target, town), target == SiegeBombardTargets.Wall && battleSide == BattleSideEnum.Attacker && AiBesieger.Is(town.Settlement.SiegeEvent?.BesiegerCamp?.LeaderParty, _players));")]
    [DataRow("SiegeClockModule.cs", "SettlementHelper_IsGarrisonStarving_Patch.Initialize(service, resolver.Resolve<HomelandStronghold>());")]
    [DataRow("../CulturalFeats/CulturalFeatsIoC.cs", "container.Register<HomelandStronghold>(Reuse.Singleton);")]
    [DataRow("Hooks/SettlementHelper_IsGarrisonStarving_Patch.cs", "if (__result || _service == null || _stronghold == null) return;")]
    [DataRow("Hooks/SettlementHelper_IsGarrisonStarving_Patch.cs", "if (town == null || !town.IsUnderSiege || !settlement!.IsStarving) return;")]
    [DataRow("Hooks/SettlementHelper_IsGarrisonStarving_Patch.cs", "__result = _service.IsStarvingOnRation(town.FoodChange, TownRationFacts.From(town, Campaign.Current.Models.SettlementFoodModel.NumberOfProsperityToEatOneFood, _stronghold));")]
    [DataRow("Hooks/AssaultClockTranspiler.cs", "Outcomes.Pass(shape.CheckId, \"\", $\"sites={sites.Count} advantage={advantages.Count}\");")]
    [DataRow("TownRationFacts.cs", "if (town == null || !town.IsUnderSiege) return default; float cut = stronghold.BonusOf(town.Settlement); if (town.IsCastle && !(cut > 0f)) return default;")]
    [DataRow("TownRationFacts.cs", "PerkHelper.AddPerkBonusForTown(DefaultPerks.Steward.MasterOfWarcraft, town, false, ref population);")]
    [DataRow("TownRationFacts.cs", "PerkHelper.AddPerkBonusForTown(DefaultPerks.Medicine.TriageTent, town, false, ref consumption);")]
    [DataRow("TownRationFacts.cs", "town.AddEffectOfBuildings(BuildingEffectEnum.FoodConsumption, ref consumption);")]
    [DataRow("TownRationFacts.cs", "return new TownRationFacts(true, town.Prosperity, prosperityDivisor, 1f + population.SumOfFactors, 1f + consumption.SumOfFactors, town.IsCastle, cut);")]
    [DataRow("../AiPartySize/Cheats/AiPartySizeCheats.cs", "if (party == null || party.BesiegerCamp != null || !foodModel.DoesPartyConsumeFood(party)) continue;")]
    [DataRow("Cheats/SiegeClockCheats.cs", "if (siege == null || town == null || !settlement!.IsFortification) continue;")]
    [DataRow("Cheats/SiegeClockCheats.cs", "ClockHours = service.ClockHours(siegeHours, settlement.Party.IsStarving, daysStarving * CampaignTime.HoursInDay),")]
    public void EngineBoundary_HoldsTheWholeStatement(string file, string statement)
    {
        var source = Regex.Replace(RepoPaths.ReadSource(Feature + file, stripComments: true), @"\s+", " ");

        StringAssert.Contains(source, statement);
    }
}
