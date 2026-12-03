using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors.AiBehaviors;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TAOM.Core.Logging;
using TAOM.Features.ArmyTargeting;
using TAOM.Features.ArmyTargeting.Hooks;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Infrastructure.BareMap;

namespace TAOM.Tests.Features.ArmyTargeting;

/// <summary>The relief army postfix, with the engine's scoring and strength reads replaced by recorders.</summary>
[TestClass]
[TestCategory("RequiresGame")]
public class ReliefArmyPatchTests
{
    private static readonly List<(Army.ArmyTypes Mission, bool WillGather, float Strength)> Scored = new();
    private static readonly List<MapEvent.PowerCalculationContext> Contexts = new();
    private static bool _throw;

    private BareMap _map = null!;
    private Harmony _harmony = null!;
    private ISiegeSituation _sieges = null!;
    private Kingdom _realm = null!;
    private MobileParty _lord = null!;
    private PartyThinkParams _think = null!;

    private static bool Score(Army.ArmyTypes missionType, PartyThinkParams p, float ourStrength)
    {
        Scored.Add((missionType, p.WillGatherAnArmy, ourStrength));
        if (_throw) throw new InvalidOperationException("engine");
        return false;
    }

    private static bool OwnStrength(ref float __result)
    {
        __result = 100f;
        return false;
    }

    private static bool MemberStrength(MapEvent.PowerCalculationContext __1, ref float __result)
    {
        Contexts.Add(__1);
        __result = 40f;
        return false;
    }

    private static HarmonyMethod Own(string name) =>
        new(typeof(ReliefArmyPatchTests).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static));

    [TestInitialize]
    public void Setup()
    {
        _map = new BareMap();
        Scored.Clear();
        Contexts.Clear();
        _throw = false;
        _harmony = new Harmony("taom.tests.relief-army." + Guid.NewGuid());
        _harmony.Patch(AccessTools.Method(typeof(AiMilitaryBehavior), nameof(AiMilitaryBehavior.FindBestTargetAndItsValueForFaction)), prefix: Own(nameof(Score)));
        _harmony.Patch(AccessTools.Method(typeof(MobileParty), nameof(MobileParty.GetTotalLandStrengthWithFollowers)), prefix: Own(nameof(OwnStrength)));
        _harmony.Patch(AccessTools.Method(typeof(PartyBase), nameof(PartyBase.GetCustomStrength)), prefix: Own(nameof(MemberStrength)));

        _sieges = Substitute.For<ISiegeSituation>();
        _realm = Realm();
        _sieges.NeedsReliefArmy(_realm).Returns(true);
        Inject(_sieges);

        var clan = ClanOf(_realm);
        _lord = Lord(clan);
        _think = Bare<PartyThinkParams>();
        _think.MobilePartyOf = _lord;
        SetMembers(Lord(clan), Lord(clan));
    }

    [TestCleanup]
    public void Cleanup()
    {
        _harmony.UnpatchAll(_harmony.Id);
        Inject(null);
        _map.Dispose();
    }

    private static void Inject(ISiegeSituation? sieges) =>
        AccessTools.Field(typeof(AiMilitaryBehavior_AiHourlyTick_Patch), "_sieges").SetValue(null, sieges);

    private void SetMembers(params MobileParty[] members)
    {
        var list = new MBList<MobileParty>();
        foreach (var member in members) list.Add(member);
        Set(_think, "_possibleArmyMembersUponArmyCreation", list);
    }

    private void Think() => AiMilitaryBehavior_AiHourlyTick_Patch.Postfix(Bare<AiMilitaryBehavior>(), _lord, _think);

    [TestMethod]
    public void Postfix_AHomeFortNeedsRelief_ScoresOneGatheringDefenderPassWithTheWholeArmysStrength()
    {
        long counted = Outcomes.Counter(AiMilitaryBehavior_AiHourlyTick_Patch.ReliefPassId).Passes;

        Think();

        Assert.AreEqual(counted + 1, Outcomes.Counter(AiMilitaryBehavior_AiHourlyTick_Patch.ReliefPassId).Passes);
        Assert.AreEqual(1, Scored.Count);
        Assert.AreEqual(Army.ArmyTypes.Defender, Scored[0].Mission);
        Assert.IsTrue(Scored[0].WillGather);
        Assert.AreEqual(180f, Scored[0].Strength, 0.001f);
        Assert.IsFalse(_think.WillGatherAnArmy, "the flag goes back for the next pass");
        CollectionAssert.AreEqual(new[] { MapEvent.PowerCalculationContext.PlainBattle, MapEvent.PowerCalculationContext.PlainBattle }, Contexts,
            "a relief battle is fought in the field, not on the walls");
    }

    [TestMethod]
    public void Postfix_TheEngineThrows_PutsTheFlagBack()
    {
        _throw = true;

        Think();

        Assert.AreEqual(1, Scored.Count);
        Assert.IsFalse(_think.WillGatherAnArmy);
    }

    [TestMethod]
    public void Postfix_NoReliefNeeded_ScoresNothing()
    {
        _sieges.NeedsReliefArmy(_realm).Returns(false);

        Think();

        Assert.AreEqual(0, Scored.Count);
    }

    [TestMethod]
    public void Postfix_TheEngineGaveNoArmyMembers_ScoresNothing()
    {
        SetMembers();

        Think();

        Assert.AreEqual(0, Scored.Count);
        _sieges.DidNotReceiveWithAnyArgs().NeedsReliefArmy(default);
    }

    [TestMethod]
    public void Postfix_ALordWithNoKingdom_ScoresNothing()
    {
        Set(_lord, "_actualClan", ClanOf(null));

        Think();

        Assert.AreEqual(0, Scored.Count);
    }

    [TestMethod]
    public void Postfix_BindsToTheEnginesHourlyTick()
    {
        var target = AccessTools.Method(typeof(AiMilitaryBehavior), "AiHourlyTick");

        Assert.IsNotNull(target);
        CollectionAssert.AreEqual(new[] { typeof(MobileParty), typeof(PartyThinkParams) }, Array.ConvertAll(target.GetParameters(), p => p.ParameterType));
        CollectionAssert.AreEqual(new[] { "mobileParty", "p" }, Array.ConvertAll(target.GetParameters(), p => p.Name));
    }
}
