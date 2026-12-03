using System;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TAOM.Features.ArmyTargeting;
using TAOM.Features.CulturalFeats.Models;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.ArmyTargeting;

/// <summary>The army size cap (#1688): the override calls the base first, then trims; the engine's one caller is the AI hourly think.</summary>
[TestClass]
public class ArmyCapWiringTests
{
    private const string ModelPath = "Main/Features/CulturalFeats/Models/TaomArmyManagementModel.cs";

    [TestMethod]
    public void TheOverride_CallsTheBaseFirst_ThenTrimsTheListItReturned()
    {
        var src = Regex.Replace(RepoPaths.ReadSource(ModelPath, stripComments: true), @"\s+", " ");

        StringAssert.Contains(src, "public override bool CanLordCreateArmy(MobileParty mobileParty, out MBList<MobileParty> possibleArmyMembers) => _cap.Trim(base.CanLordCreateArmy(mobileParty, out possibleArmyMembers), mobileParty, possibleArmyMembers);");
    }

    [TestMethod]
    public void TheOverride_IsTheOnlyPlaceTheTrimIsCalled()
    {
        var callers = RepoPaths.CSharpFiles("Main")
            .Where(f => RepoPaths.MentionsOutsideComments(f, "_cap.Trim("))
            .Select(f => System.IO.Path.GetFileName(f))
            .ToList();

        CollectionAssert.AreEqual(new[] { "TaomArmyManagementModel.cs" }, callers);
    }

    private static ArmyCapLine Line(float share = 0.4f)
    {
        var provider = Substitute.For<IArmyTargetingConfigProvider>();
        provider.GetConfig().Returns(new ArmyTargetingConfig { ArmyShareOfWarParties = share });
        return new ArmyCapLine(provider);
    }

    [DataTestMethod]
    [DataRow(0.4f, 500f, 3, "4 of 10 parties: the leader and the last three")]
    [DataRow(1f, 500f, 6, "a share of 1 is the engine's list")]
    [DataRow(0.4f, 210f, 4, "the floor of 1,000 siege strength keeps one more: 5 x 210")]
    [TestCategory("RequiresGame")]
    public void Trim_ALongList_LosesItsFront_DownToTheShareOfTheRealmsWarParties(float share, float strength, int kept, string note)
    {
        GameAssemblies.EnsureLoaded();
        using var map = new BareMap();
        var realm = BareMap.Realm();
        BareMap.Set(realm, "_warPartyComponentsCache", new MBList<WarPartyComponent>(Enumerable.Range(0, 10).Select(_ => (WarPartyComponent)BareMap.Bare<LordPartyComponent>())));
        var power = Substitute.For<MilitaryPowerModel>();
        power.GetPowerOfParty(Arg.Any<PartyBase>(), BattleSideEnum.Attacker, MapEvent.PowerCalculationContext.Siege).Returns(strength);
        var models = BareMap.Bare<GameModels>();
        BareMap.Set(models, "MilitaryPowerModel", power);
        BareMap.Set(Campaign.Current, "_gameModels", models);
        var clan = BareMap.ClanOf(realm);
        var all = Enumerable.Range(0, 6).Select(_ => BareMap.Lord(clan)).ToList();
        var members = new MBList<MobileParty>(all);

        Assert.IsTrue(Line(share).Trim(true, BareMap.Lord(clan), members));

        CollectionAssert.AreEqual(all.Skip(6 - kept).ToList(), members.ToList(), note);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Trim_NoArmyWanted_OrNothingToTrim_GivesTheEnginesAnswerBack()
    {
        GameAssemblies.EnsureLoaded();
        var leader = BareMap.Bare<MobileParty>();
        var members = new MBList<MobileParty> { leader, leader, leader };

        Assert.IsFalse(Line().Trim(false, leader, members), "the engine said no");
        Assert.AreEqual(3, members.Count);
        Assert.IsTrue(Line().Trim(true, null, members));
        Assert.IsTrue(Line().Trim(true, leader, null));
        Assert.AreEqual(3, members.Count);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void TheOverride_HasTheEnginesSignature_AndTheBaseIsVirtual()
    {
        GameAssemblies.EnsureLoaded();
        var model = typeof(TaomArmyManagementModel).GetMethod("CanLordCreateArmy", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        var baseMethod = typeof(DefaultArmyManagementCalculationModel).GetMethod("CanLordCreateArmy", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

        Assert.IsNotNull(model);
        Assert.IsNotNull(baseMethod);
        Assert.IsTrue(baseMethod!.IsVirtual);
        CollectionAssert.AreEqual(
            baseMethod.GetParameters().Select(p => p.ParameterType).ToArray(),
            model!.GetParameters().Select(p => p.ParameterType).ToArray());
        Assert.AreEqual(typeof(bool), model.ReturnType);
        Assert.AreEqual(typeof(MBList<MobileParty>), model.GetParameters()[1].ParameterType.GetElementType());
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void TheEngineMethod_HasOneCaller_TheAiHourlyThink()
    {
        GameAssemblies.EnsureLoaded();
        var target = typeof(DefaultArmyManagementCalculationModel).GetMethod("CanLordCreateArmy")!;
        var abstractTarget = target.GetBaseDefinition();

        var callers = IlCallScanner.FindCallers(typeof(MobileParty).Assembly, m => IlCallScanner.SameMethod(m, abstractTarget), out var unreadable, out var scanned);

        Assert.AreEqual(0, unreadable.Count, string.Join("; ", unreadable));
        Assert.IsTrue(scanned > 1000, "the scan walked the engine assembly");
        Assert.AreEqual(1, callers.Count, string.Join("; ", callers));
        StringAssert.Contains(callers[0], "AiMilitaryBehavior.AiHourlyTick");
    }

    [TestMethod]
    public void TheCapAndTheKingsMusterDiscount_AreIndependentOverrides_OfOneModel()
    {
        var src = RepoPaths.ReadSource(ModelPath, stripComments: true);

        Assert.AreEqual(1, Regex.Matches(src, @"public override bool CanLordCreateArmy\(").Count);
        Assert.AreEqual(1, Regex.Matches(src, @"public override int CalculatePartyInfluenceCost\(").Count);
        Assert.IsTrue(src.IndexOf("_muster.ApplyRulerDiscount(", StringComparison.Ordinal) >= 0, "the King's Muster discount stays in place");
    }
}
