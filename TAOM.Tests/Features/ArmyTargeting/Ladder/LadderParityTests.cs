using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.ArmyTargeting;
using TAOM.Features.ArmyTargeting.Ladder;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Infrastructure.BareMap;

namespace TAOM.Tests.Features.ArmyTargeting.Ladder;

/// <summary>Scores the cases of <c>tools/sim/siege_ai/ladder_parity.py</c>: the weights were chosen in that simulator.</summary>
[TestClass]
[TestCategory("RequiresGame")]
public class LadderParityTests
{
    private const double RelativeTolerance = 1e-4;

    private sealed class Case
    {
        public string Move = "";
        public bool Castle;
        public bool Stronghold;
        public string Home = "";
        public string Holder = "";
        public string Tier = "";
        public float Production;
        public bool IsLastFort;
        public float Geography;
        public float? Exposure;
        public float Strength;
        public float Aggression;
        public float Besiegers;
        public float Friends;
        public float Camp;
        public float Inside;
        public int Walls;
        public bool IsRunningSiege;
        public bool IsMarching;
        public float[][] Engine = Array.Empty<float[]>();
        public float TravelDays;
        public float TravelTerm;
        public float Expected;
    }

    private static IEnumerable<object[]> Cases()
    {
        string json = File.ReadAllText(RepoPaths.RepoPath("TAOM.Tests", "Features", "ArmyTargeting", "Ladder", "ladder_parity.json"));
        return JArray.Parse(json).Select((row, i) => new object[] { i, row.ToString(Formatting.None) });
    }

    private static TargetLadderService ShippedLadder(Case c)
    {
        var paths = Substitute.For<IPathService>();
        paths.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        var values = Substitute.For<IFortValueProvider>();
        values.Get("target").Returns(new FortValue(c.Home, (FortTier)Enum.Parse(typeof(FortTier), c.Tier, ignoreCase: true), c.Production));
        return new TargetLadderService(new ArmyTargetingConfigProvider(paths, Substitute.For<IModLogger>()), values);
    }

    private static Kingdom RealmOf(string id)
    {
        var realm = Realm();
        realm.StringId = id;
        return realm;
    }

    private static float Answer(Case c, float strength)
    {
        foreach (float[] row in c.Engine)
        {
            if (Math.Abs(row[0] - strength) <= RelativeTolerance * row[0])
                return row[1];
        }

        throw new AssertFailedException(
            $"{c.Move}: the C# asked the engine with {strength}, the simulator with {string.Join(" and ", c.Engine.Select(r => r[0]))}");
    }

    [DataTestMethod]
    [DynamicData(nameof(Cases), DynamicDataSourceType.Method)]
    public void TheScorer_GivesTheSimulatorsScore(int index, string json)
    {
        var c = JsonConvert.DeserializeObject<Case>(json)!;
        using var map = new BareMap();
        var us = RealmOf("us");
        var holder = c.Holder == "us" ? us : RealmOf("them");
        var target = Fort(ClanOf(holder), c.Castle);
        target.StringId = "target";
        var lord = Lord(ClanOf(us));
        bool isDefence = c.Move.StartsWith("Defend", StringComparison.Ordinal);
        if (c.IsRunningSiege || c.IsMarching)
            Set(lord, "_targetSettlement", target);
        if (c.IsRunningSiege)
        {
            var siege = Besiege(target, us);
            Set(siege.BesiegerCamp, "SiegeEvent", siege);
            Set(lord, "_besiegerCamp", siege.BesiegerCamp);
        }
        else if (!isDefence && c.Camp > 0f)
        {
            Besiege(target, us);
        }

        bool isRetake = c.Move.StartsWith("Retake", StringComparison.Ordinal);
        var viewer = isDefence || isRetake ? us : holder;
        var service = Substitute.For<IArmyTargetingService>();
        service.GetStrengthMultiplier("us").Returns(c.Aggression);
        service.ApplyTargetScoreModifiers(Arg.Any<TargetScoreContext>()).Returns(x => x.Arg<TargetScoreContext>().BaseScore);
        var settings = Substitute.For<IArmyTargetingSettingsProvider>();
        settings.EnableArmyStrategicIntelligence.Returns(true);
        var contexts = Substitute.For<ITargetScoreContextFactory>();
        contexts.NearestHomeSiegeDays(Arg.Any<MobileParty>()).Returns(float.PositiveInfinity);
        contexts.Create(target, Arg.Any<Army.ArmyTypes>(), lord, Arg.Any<float>(), Arg.Any<float>())
            .Returns(x => new TargetScoreContext { BaseScore = x.ArgAt<float>(4) });
        var sieges = Substitute.For<ISiegeSituation>();
        sieges.IsUnderHostileSiege(target, us).Returns(isDefence);
        sieges.IsOwnAiSiegeOfOthers(target, lord).Returns(!isDefence && !c.IsRunningSiege && c.Camp > 0f);
        sieges.BesiegerStrength(target).Returns(isDefence ? c.Besiegers : c.Camp);
        sieges.GarrisonStrength(target).Returns(c.Inside);
        sieges.DefenceEstimate(target, Arg.Any<float>()).Returns(x => x.ArgAt<float>(1) * (1f + 0.33f * c.Walls));
        sieges.TravelDays(lord, target).Returns(c.TravelDays);
        sieges.ReliefOnTheWay(target, lord).Returns(c.Friends);
        var forts = Substitute.For<IFortStanding>();
        forts.Geography(target, us).Returns(c.Geography);
        forts.ExposureInTownGaps(target, viewer).Returns(c.Exposure ?? float.PositiveInfinity);
        forts.IsLastFort(target, viewer).Returns(c.IsLastFort);
        forts.IsStronghold(target).Returns(c.Stronghold);
        var sut = new TargetScorer(ShippedLadder(c), service, settings, contexts, sieges, forts);

        float score = sut.Score(
            (_, _, _, strength) => Answer(c, strength), target,
            isDefence ? Army.ArmyTypes.Defender : Army.ArmyTypes.Besieger, lord, c.Strength);

        Assert.AreEqual(c.Expected, score, RelativeTolerance * Math.Max(1.0, c.Expected), $"case {index}, {c.Move}");
        Assert.AreEqual(c.TravelTerm, sut.SiegeTravelTerm(target, lord), 1e-4f, $"travel of case {index}");
    }
}
