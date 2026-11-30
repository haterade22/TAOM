using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.CulturalFeats;

namespace TAOM.Features.HordePlunder.Hooks;

/// <summary>
/// Horde Plunder's food grant (#1645): when a raid loots a village, the raiding leader party gets the grain its culture's
/// row in horde_plunder.json names. The decision is <see cref="HordePlunderService.RaidFoodGrant"/>; this class only reads
/// the event and writes the roster. The roster is saved engine state, so only the authority writes it in co-op. Nothing
/// of its own is saved.
/// </summary>
public sealed class HordePlunderBehavior : CampaignBehaviorBase
{
    internal const string FoodGrantCheckId = "taom.horde-plunder.food-grant";

    private readonly HordePlunderService _service;
    private readonly ICoopSessionProvider _coop;
    private readonly IOutcomeLog _outcomes;
    private readonly IPlayerControlQuery _players;

    public HordePlunderBehavior(HordePlunderService service, ICoopSessionProvider coop, IOutcomeLog outcomes,
        IPlayerControlQuery players)
    {
        _service = service;
        _coop = coop;
        _outcomes = outcomes;
        _players = players;
    }

    public override void RegisterEvents()
        => CampaignEvents.RaidCompletedEvent.AddNonSerializedListener(this, OnRaidCompleted);

    public override void SyncData(IDataStore dataStore) { }

    private void OnRaidCompleted(BattleSideEnum winnerSide, RaidEventComponent raid)
    {
        try
        {
            if (!_coop.IsAuthority) return;

            var party = raid?.AttackerSide?.LeaderParty;
            var cultureId = CultureFeatAdapter.ResolvePartyCulture(party)?.StringId;
            var isPlayer = _players.OfParty(party?.MobileParty) == PlayerControl.Player;
            var grain = _service.RaidFoodGrant(
                winnerSide == BattleSideEnum.Attacker,
                raid?.MapEventSettlement?.Village?.VillageState == Village.VillageStates.Looted,
                cultureId,
                isPlayer);
            if (grain <= 0 || party?.ItemRoster == null) return;

            party.ItemRoster.AddToCounts(DefaultItems.Grain, grain);
            _outcomes.Pass(FoodGrantCheckId, isPlayer ? "player" : "ai", $"culture={cultureId} grain={grain} player={isPlayer}");

            if (party.MobileParty?.IsMainParty == true)
                InformationManager.DisplayMessage(new InformationMessage(
                    new TextObject("{=taom_horde_plunder_food}Your horde carries off {GRAIN} grain from the burning village.")
                        .SetTextVariable("GRAIN", grain).ToString()));
        }
        catch (Exception ex)
        {
            _outcomes.Swallowed("HordePlunder", "OnRaidCompleted", ex);
        }
    }
}
