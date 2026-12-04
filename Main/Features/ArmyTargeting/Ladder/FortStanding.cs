using System;
using HarmonyLib;
using TAOM.Adapters;
using TAOM.Features.CulturalFeats;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Settlements;

namespace TAOM.Features.ArmyTargeting.Ladder;

public interface IFortStanding
{
    float Geography(Settlement fort, IFaction faction);

    float ExposureInTownGaps(Settlement fort, IFaction? viewer);

    bool IsLastFort(Settlement fort, IFaction? viewer);

    bool IsStronghold(Settlement fort);
}

public sealed class FortStanding : IFortStanding
{
    internal static readonly Func<Settlement, IFaction, float>? EngineGeography = BindGeography();

    private readonly IMapReachAdapter _reach;
    private readonly HomelandStronghold _stronghold;

    public FortStanding(IMapReachAdapter reach, HomelandStronghold stronghold)
    {
        _reach = reach;
        _stronghold = stronghold;
    }

    public float Geography(Settlement fort, IFaction faction) => EngineGeography?.Invoke(fort, faction) ?? 1f;

    public float ExposureInTownGaps(Settlement fort, IFaction? viewer)
    {
        float nearest = float.PositiveInfinity;
        var enemies = viewer?.FactionsAtWarWith;
        for (int i = 0; i < (enemies?.Count ?? 0); i++)
        {
            var enemy = enemies![i];
            if (enemy.MapFaction != enemy || enemy.Fiefs.Count == 0)
                continue;

            float gaps = _reach.GetNormalizedDistanceToNearestFortification(fort, enemy);
            if (gaps < nearest)
                nearest = gaps;
        }

        return nearest;
    }

    public bool IsLastFort(Settlement fort, IFaction? viewer) =>
        viewer != null && viewer.Fiefs.Count == (fort.MapFaction == viewer ? 1 : 0);

    public bool IsStronghold(Settlement fort) => _stronghold.BonusOf(fort) > 0f;

    private static Func<Settlement, IFaction, float>? BindGeography()
    {
        var method = AccessTools.Method(
            typeof(DefaultSettlementValueModel), "GeographicalAdvantageForFaction", new[] { typeof(Settlement), typeof(IFaction) });
        return method == null ? null : AccessTools.MethodDelegate<Func<Settlement, IFaction, float>>(method);
    }
}
