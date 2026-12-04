using TaleWorlds.CampaignSystem.GameComponents;

namespace TAOM.Features.MinorClanMigration.Models;

/// <summary>
/// Slows the minor-clan refill (docs/features/minor-factions.md, "Lord refill"). Vanilla
/// <c>HeroSpawnCampaignBehavior.SpawnMinorFactionHeroes</c> runs each day for every minor clan and gives each slot below
/// <see cref="DefaultMinorFactionsModel.MinorFactionHeroLimit"/> (4) a new lord from the clan's templates with this chance.
/// At vanilla's 0.1 an executed lord had a look-alike successor in about 10 days, which players read as the lord coming back.
/// At 0.02 a slot waits about 50 days, so executions thin a clan out. When the leader dies with no other adult lord left,
/// vanilla destroys the clan and it never refills. The hero limit stays vanilla's. The only reader of the chance is that
/// behavior (full ilspycmd decompile of TaleWorlds.CampaignSystem.dll v1.5.7). In co-op only the server runs it.
/// </summary>
public sealed class TaomMinorFactionsModel : DefaultMinorFactionsModel
{
    public override float DailyMinorFactionHeroSpawnChance => 0.02f;
}
