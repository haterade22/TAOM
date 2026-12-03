using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;
using TAOM.Features.CoopInterop;
using TAOM.Features.SiegeClock;

namespace TAOM.Features.Siege.Models;

public class TaomSiegeEventModel : DefaultSiegeEventModel
{
    private readonly ISiegeEngineAvailabilityService _availability;
    private readonly SiegeClockService _siegeClock;
    private readonly IPlayerControlQuery _players;

    public TaomSiegeEventModel(ISiegeEngineAvailabilityService availability, SiegeClockService siegeClock, IPlayerControlQuery players)
    {
        _availability = availability;
        _siegeClock = siegeClock;
        _players = players;
    }

    public override float GetSiegeEngineHitChance(SiegeEngineType siegeEngineType, BattleSideEnum battleSide, SiegeBombardTargets target, Town town)
        => _siegeClock.WallHitChance(base.GetSiegeEngineHitChance(siegeEngineType, battleSide, target, town),
            target == SiegeBombardTargets.Wall && battleSide == BattleSideEnum.Attacker
            && AiBesieger.Is(town.Settlement.SiegeEvent?.BesiegerCamp?.LeaderParty, _players));

    public override IEnumerable<SiegeEngineType> GetAvailableDefenderSiegeEngines(PartyBase party)
    {
        // Phase 9b #134 P1 — `party.MobileParty` is null for garrison defenders (PartyBase.IsMobile=false).
        // Pre-fix the unguarded `party.MobileParty.HasPerk(...)` chain threw NRE on every garrison
        // siege-defense calculation. Use `?.` short-circuit; vanilla returns false for null perk
        // checks so the fall-through is "no fire-perk engines" which is the safe default.
        bool hasFirePerks =
            party.MobileParty?.HasPerk(DefaultPerks.Engineering.Stonecutters, checkSecondaryRole: true) == true
         || party.MobileParty?.HasPerk(DefaultPerks.Engineering.SiegeEngineer, checkSecondaryRole: true) == true;

        foreach (var kind in _availability.GetDefenderEngines(hasFirePerks))
            yield return Resolve(kind);
    }

    private static SiegeEngineType Resolve(DefenderSiegeEngineKind kind) => kind switch
    {
        DefenderSiegeEngineKind.Ballista     => DefaultSiegeEngineTypes.Ballista,
        DefenderSiegeEngineKind.FireBallista => DefaultSiegeEngineTypes.FireBallista,
        DefenderSiegeEngineKind.Catapult     => DefaultSiegeEngineTypes.Catapult,
        DefenderSiegeEngineKind.FireCatapult => DefaultSiegeEngineTypes.FireCatapult,
        DefenderSiegeEngineKind.Trebuchet    => DefaultSiegeEngineTypes.Trebuchet,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };
}
