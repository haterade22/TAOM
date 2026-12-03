using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.LightenTheHost;

namespace TAOM.Tests.Features.LightenTheHost;

/// <summary>
/// The pure rules of Lighten the Host: when a battle counts as big, which options are lowered and to
/// what, what a restore writes back, and the crash file's text. A value is only ever lowered, and a
/// restore never overwrites a change the player made during the battle.
/// </summary>
[TestClass]
public class LightenTheHostRulesTests
{
    private static readonly Dictionary<HostGraphicsOption, int> AllHigh = new()
    {
        [HostGraphicsOption.AnimationSampling] = 1,
        [HostGraphicsOption.CharacterDetail] = 4,
        [HostGraphicsOption.ClothSimulation] = 1,
        [HostGraphicsOption.Ragdolls] = 5,
        [HostGraphicsOption.ParticleDetail] = 2,
        [HostGraphicsOption.ShadowType] = 2,
    };

    private static readonly Dictionary<HostGraphicsOption, int> DefaultTargets = new()
    {
        [HostGraphicsOption.AnimationSampling] = 0,
        [HostGraphicsOption.CharacterDetail] = 1,
        [HostGraphicsOption.ClothSimulation] = 0,
        [HostGraphicsOption.Ragdolls] = 2,
        [HostGraphicsOption.ParticleDetail] = 0,
        [HostGraphicsOption.ShadowType] = LightenTheHostRules.LeaveAsIs,
    };

    // -------- Threshold --------

    [DataTestMethod]
    [DataRow(1500, 1500)]
    [DataRow(500, 500)]
    [DataRow(20000, 20000)]
    [DataRow(499, LightenTheHostRules.DefaultAgentThreshold)]
    [DataRow(20001, LightenTheHostRules.DefaultAgentThreshold)]
    [DataRow(0, LightenTheHostRules.DefaultAgentThreshold)]
    [DataRow(-5, LightenTheHostRules.DefaultAgentThreshold)]
    public void ResolveThreshold_OutOfRange_FallsBackToTheDefault(int raw, int expected)
    {
        Assert.AreEqual(expected, LightenTheHostRules.ResolveThreshold(raw));
    }

    [DataTestMethod]
    [DataRow(1499, 1500, false)]
    [DataRow(1500, 1500, true)]
    [DataRow(4000, 3000, true)]
    [DataRow(0, 1500, false)]
    [DataRow(1600, 0, true)] // a bad slider value uses the default 1,500
    public void ReachesThreshold_CountsAtOrAbove(int agents, int threshold, bool expected)
    {
        Assert.AreEqual(expected, LightenTheHostRules.ReachesThreshold(agents, threshold));
    }

    // -------- Plan --------

    [TestMethod]
    public void Plan_FromAllHigh_LowersEveryOptionToItsTarget_InEnumOrder()
    {
        var plan = LightenTheHostRules.Plan(o => AllHigh[o], o => DefaultTargets[o]);

        CollectionAssert.AreEqual(new[]
        {
            new HostGraphicsChange(HostGraphicsOption.AnimationSampling, 1, 0),
            new HostGraphicsChange(HostGraphicsOption.CharacterDetail, 4, 1),
            new HostGraphicsChange(HostGraphicsOption.ClothSimulation, 1, 0),
            new HostGraphicsChange(HostGraphicsOption.Ragdolls, 5, 2),
            new HostGraphicsChange(HostGraphicsOption.ParticleDetail, 2, 0),
        }, plan.ToArray());
    }

    [DataTestMethod]
    [DataRow(2, 1)]
    [DataRow(2, 0)]
    [DataRow(1, 0)]
    public void Plan_ShadowType_LowersFromCurrentToTarget(int current, int target)
    {
        var currents = new Dictionary<HostGraphicsOption, int>(AllHigh) { [HostGraphicsOption.ShadowType] = current };
        var targets = new Dictionary<HostGraphicsOption, int>(DefaultTargets) { [HostGraphicsOption.ShadowType] = target };

        var plan = LightenTheHostRules.Plan(o => currents[o], o => targets[o]);

        Assert.AreEqual(new HostGraphicsChange(HostGraphicsOption.ShadowType, current, target), plan.Last());
    }

    [TestMethod]
    public void Plan_NeverRaises_AndSkipsAnOptionAlreadyAtOrBelowItsTarget()
    {
        var current = new Dictionary<HostGraphicsOption, int>(AllHigh)
        {
            [HostGraphicsOption.CharacterDetail] = 0, // below the target 1: never raised
            [HostGraphicsOption.Ragdolls] = 2,        // at the target
        };

        var plan = LightenTheHostRules.Plan(o => current[o], o => DefaultTargets[o]);

        Assert.IsFalse(plan.Any(c => c.Option == HostGraphicsOption.CharacterDetail));
        Assert.IsFalse(plan.Any(c => c.Option == HostGraphicsOption.Ragdolls));
        Assert.AreEqual(3, plan.Count);
    }

    [TestMethod]
    public void Plan_LeaveAsIs_SkipsTheOption()
    {
        var targets = new Dictionary<HostGraphicsOption, int>(DefaultTargets)
        {
            [HostGraphicsOption.ClothSimulation] = LightenTheHostRules.LeaveAsIs,
        };

        var plan = LightenTheHostRules.Plan(o => AllHigh[o], o => targets[o]);

        Assert.IsFalse(plan.Any(c => c.Option == HostGraphicsOption.ClothSimulation));
    }

    [DataTestMethod]
    [DataRow(-1)]
    [DataRow(5)]  // above Character Detail's top index 4
    [DataRow(99)]
    public void Plan_AnUnreadableCurrentValue_IsNeverTouched(int raw)
    {
        var current = new Dictionary<HostGraphicsOption, int>(AllHigh) { [HostGraphicsOption.CharacterDetail] = raw };

        var plan = LightenTheHostRules.Plan(o => current[o], o => DefaultTargets[o]);

        Assert.IsFalse(plan.Any(c => c.Option == HostGraphicsOption.CharacterDetail));
    }

    [TestMethod]
    public void Plan_ATargetOutsideTheOptionsRange_IsIgnored()
    {
        var targets = new Dictionary<HostGraphicsOption, int>(DefaultTargets) { [HostGraphicsOption.ParticleDetail] = 7 };

        var plan = LightenTheHostRules.Plan(o => AllHigh[o], o => targets[o]);

        Assert.IsFalse(plan.Any(c => c.Option == HostGraphicsOption.ParticleDetail));
    }

    [DataTestMethod]
    [DataRow(HostGraphicsOption.AnimationSampling, 1)]
    [DataRow(HostGraphicsOption.CharacterDetail, 4)]
    [DataRow(HostGraphicsOption.ClothSimulation, 1)]
    [DataRow(HostGraphicsOption.Ragdolls, 5)]
    [DataRow(HostGraphicsOption.ParticleDetail, 2)]
    [DataRow(HostGraphicsOption.ShadowType, 2)]
    public void MaxLevel_IsTheTopIndexOfEachOption(HostGraphicsOption option, int expected)
    {
        Assert.AreEqual(expected, LightenTheHostRules.MaxLevel(option));
    }

    // -------- Restore --------

    [TestMethod]
    public void RestoreValue_UnchangedSinceTheBattleLowered_GivesBackTheOldValue()
    {
        var change = new HostGraphicsChange(HostGraphicsOption.CharacterDetail, 4, 1);

        Assert.AreEqual(4, LightenTheHostRules.RestoreValue(change, 1));
    }

    [DataTestMethod]
    [DataRow(2)]
    [DataRow(0)]
    [DataRow(4)]
    public void RestoreValue_ThePlayerChangedItDuringTheBattle_KeepsTheirChoice(int now)
    {
        var change = new HostGraphicsChange(HostGraphicsOption.CharacterDetail, 4, 1);

        Assert.AreEqual(LightenTheHostRules.LeaveAsIs, LightenTheHostRules.RestoreValue(change, now));
    }

    // -------- Choices --------

    [DataTestMethod]
    [DataRow(HostGraphicsOption.CharacterDetail, 0, -1)]
    [DataRow(HostGraphicsOption.CharacterDetail, 1, 0)]
    [DataRow(HostGraphicsOption.CharacterDetail, 4, 3)]
    [DataRow(HostGraphicsOption.CharacterDetail, 5, -1)] // past the list
    [DataRow(HostGraphicsOption.Ragdolls, 3, 2)]
    [DataRow(HostGraphicsOption.AnimationSampling, 1, 0)]
    [DataRow(HostGraphicsOption.AnimationSampling, 2, -1)]
    [DataRow(HostGraphicsOption.ClothSimulation, 1, 0)]
    [DataRow(HostGraphicsOption.ParticleDetail, 2, 1)]
    [DataRow(HostGraphicsOption.ParticleDetail, -1, -1)]
    [DataRow(HostGraphicsOption.ShadowType, 0, -1)]
    [DataRow(HostGraphicsOption.ShadowType, 1, 0)]
    [DataRow(HostGraphicsOption.ShadowType, 2, 1)]
    [DataRow(HostGraphicsOption.ShadowType, 3, -1)]
    public void TargetFromChoice_MapsADropdownIndexToAnOptionLevel(HostGraphicsOption option, int choice, int expected)
    {
        Assert.AreEqual(expected, LightenTheHostRules.TargetFromChoice(option, choice));
    }

    [TestMethod]
    public void Choices_StartWithLeaveAsIs_AndNeverOfferTheTopLevel()
    {
        foreach (var option in LightenTheHostRules.Options)
        {
            var choices = LightenTheHostChoices.For(option);

            Assert.AreEqual("Leave as is", choices[0], option.ToString());
            // Index 0 is "Leave as is", so the last choice is level Count - 2; the top level would never lower anything.
            Assert.AreEqual(LightenTheHostRules.MaxLevel(option) - 1, choices.Count - 2, option.ToString());
        }
    }

    [TestMethod]
    public void DefaultChoices_AreTheIssuedLevels()
    {
        Assert.AreEqual(0, LightenTheHostRules.TargetFromChoice(HostGraphicsOption.AnimationSampling, LightenTheHostChoices.DefaultChoice(HostGraphicsOption.AnimationSampling)));
        Assert.AreEqual(1, LightenTheHostRules.TargetFromChoice(HostGraphicsOption.CharacterDetail, LightenTheHostChoices.DefaultChoice(HostGraphicsOption.CharacterDetail)));
        Assert.AreEqual(0, LightenTheHostRules.TargetFromChoice(HostGraphicsOption.ClothSimulation, LightenTheHostChoices.DefaultChoice(HostGraphicsOption.ClothSimulation)));
        Assert.AreEqual(2, LightenTheHostRules.TargetFromChoice(HostGraphicsOption.Ragdolls, LightenTheHostChoices.DefaultChoice(HostGraphicsOption.Ragdolls)));
        Assert.AreEqual(0, LightenTheHostRules.TargetFromChoice(HostGraphicsOption.ParticleDetail, LightenTheHostChoices.DefaultChoice(HostGraphicsOption.ParticleDetail)));
        Assert.AreEqual(LightenTheHostRules.LeaveAsIs, LightenTheHostRules.TargetFromChoice(HostGraphicsOption.ShadowType, LightenTheHostChoices.DefaultChoice(HostGraphicsOption.ShadowType)));
    }

    // -------- Crash file --------

    [TestMethod]
    public void Serialize_ThenParse_RoundTrips()
    {
        var targets = new Dictionary<HostGraphicsOption, int>(DefaultTargets) { [HostGraphicsOption.ShadowType] = 1 };
        var plan = LightenTheHostRules.Plan(o => AllHigh[o], o => targets[o]);

        var parsed = LightenTheHostRules.Parse(LightenTheHostRules.Serialize(plan));

        Assert.AreEqual(6, plan.Count);
        CollectionAssert.AreEqual(plan.ToArray(), parsed.ToArray());
    }

    [TestMethod]
    public void Parse_AnOldFiveOptionCrashFile_StillParsesEveryLine()
    {
        var text = "AnimationSampling 1 0\nCharacterDetail 4 1\nClothSimulation 1 0\nRagdolls 5 2\nParticleDetail 2 0\n";

        var parsed = LightenTheHostRules.Parse(text);

        CollectionAssert.AreEqual(new[]
        {
            new HostGraphicsChange(HostGraphicsOption.AnimationSampling, 1, 0),
            new HostGraphicsChange(HostGraphicsOption.CharacterDetail, 4, 1),
            new HostGraphicsChange(HostGraphicsOption.ClothSimulation, 1, 0),
            new HostGraphicsChange(HostGraphicsOption.Ragdolls, 5, 2),
            new HostGraphicsChange(HostGraphicsOption.ParticleDetail, 2, 0),
        }, parsed.ToArray());
    }

    [TestMethod]
    public void Parse_SkipsMalformedAndOutOfRangeLines()
    {
        var text = "CharacterDetail 4 1\nNotAnOption 1 0\nRagdolls x 2\nParticleDetail 9 0\nClothSimulation 1 0 extra\n\n# comment\nAnimationSampling 1 0";

        var parsed = LightenTheHostRules.Parse(text);

        CollectionAssert.AreEqual(new[]
        {
            new HostGraphicsChange(HostGraphicsOption.CharacterDetail, 4, 1),
            new HostGraphicsChange(HostGraphicsOption.AnimationSampling, 1, 0),
        }, parsed.ToArray());
    }

    [DataTestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("garbage")]
    public void Parse_EmptyOrGarbage_GivesNoChanges(string? text)
    {
        Assert.AreEqual(0, LightenTheHostRules.Parse(text).Count);
    }

    // -------- Log lines --------

    [TestMethod]
    public void DescribeLowered_NamesTheCountAndEveryOldAndNewValue()
    {
        var line = LightenTheHostRules.DescribeLowered(3200, 1500, new[]
        {
            new HostGraphicsChange(HostGraphicsOption.CharacterDetail, 4, 1),
            new HostGraphicsChange(HostGraphicsOption.Ragdolls, 5, 2),
        });

        StringAssert.StartsWith(line, "[BigBattleGraphics] ");
        StringAssert.Contains(line, "3200 agents");
        StringAssert.Contains(line, "1500");
        StringAssert.Contains(line, "CharacterDetail 4 -> 1");
        StringAssert.Contains(line, "Ragdolls 5 -> 2");
    }

    [TestMethod]
    public void DescribeRestored_NamesTheReasonAndWhatWasKept()
    {
        var line = LightenTheHostRules.DescribeRestored("mission end",
            restored: new[] { new HostGraphicsChange(HostGraphicsOption.CharacterDetail, 1, 4) },
            kept: new[] { HostGraphicsOption.Ragdolls },
            saved: true);

        StringAssert.StartsWith(line, "[BigBattleGraphics] ");
        StringAssert.Contains(line, "mission end");
        StringAssert.Contains(line, "CharacterDetail 1 -> 4");
        StringAssert.Contains(line, "Ragdolls");
    }

    [TestMethod]
    public void AdvanceCheckClock_NaNAndInfinity_DoNotFireOrPoisonTheClock()
    {
        float acc = 0f;
        Assert.IsFalse(LightenTheHostRules.AdvanceCheckClock(ref acc, float.NaN, 1f));
        Assert.AreEqual(0f, acc);
        Assert.IsFalse(LightenTheHostRules.AdvanceCheckClock(ref acc, float.PositiveInfinity, 1f));
        Assert.AreEqual(0f, acc);
        Assert.IsFalse(LightenTheHostRules.AdvanceCheckClock(ref acc, float.NegativeInfinity, 1f));
        Assert.AreEqual(0f, acc);

        float poisoned = float.NaN;
        Assert.IsFalse(LightenTheHostRules.AdvanceCheckClock(ref poisoned, 0.5f, 1f));

        Assert.IsFalse(LightenTheHostRules.AdvanceCheckClock(ref acc, 0.6f, 1f));
        Assert.IsTrue(LightenTheHostRules.AdvanceCheckClock(ref acc, 0.5f, 1f));
        Assert.AreEqual(0f, acc);
    }
}
