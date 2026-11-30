using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.CombatMechanics;

/// <summary>
/// Troll Strikes wiring pins (2026-11-23). A live Agent cannot be built outside the game, so the order the two damage models
/// ask the rule in, and the shape the service must keep to stay safe on the per-hit path, are pinned on the source. The IL
/// call order of both models is pinned by CustomBattleDamageModelTests.
/// </summary>
[TestClass]
public class TrollStrikeWiringTests
{
    private const string ServiceSource = "Main/Features/CombatMechanics/TrollStrikeService.cs";
    private const string CrushSource = "Main/Features/CombatMechanics/CrushThroughService.cs";

    [DataTestMethod]
    [DataRow("Main/Features/CombatMechanics/Models/TaomCombatMechanicsModel.cs")]
    [DataRow("Main/Features/CombatMechanics/Models/TaomCustomBattleDamageModel.cs")]
    public void Model_AsksTrollStrikesBeforeTheCreatureCleave_SoTheThirtyPercentCarryNeverAnswersForATroll(string modelSource)
    {
        var momentum = OverrideText(modelSource, "CalculateRemainingMomentum");
        int troll = momentum.IndexOf("TrollStrikeMomentum(", StringComparison.Ordinal);
        int creature = momentum.IndexOf("_combat.CleaveMomentum(", StringComparison.Ordinal);

        Assert.IsTrue(troll >= 0 && troll < creature, "the creature cleave answers 0.3 for every listed creature, the trolls included");
    }

    [DataTestMethod]
    [DataRow("Main/Features/CombatMechanics/Models/TaomCombatMechanicsModel.cs")]
    [DataRow("Main/Features/CombatMechanics/Models/TaomCustomBattleDamageModel.cs")]
    public void Model_AsksTheSignatureStrikeFirst_AndTheEngineLast_OnEveryThrowSeam(string modelSource)
    {
        foreach (var (seam, call) in new[]
                 {
                     ("DecideAgentKnockedDownByBlow", "TrollStrikeKnockDown("),
                     ("DecideAgentKnockedBackByBlow", "TrollStrikeKnockBack("),
                 })
        {
            var text = OverrideText(modelSource, seam);
            int signature = text.IndexOf("SignatureStrikeVerdicts.Decide(", StringComparison.Ordinal);
            int troll = text.IndexOf(call, StringComparison.Ordinal);
            int engine = text.IndexOf("base." + seam + "(", StringComparison.Ordinal);

            Assert.IsTrue(signature >= 0 && signature < troll, $"{seam}: Sauron's and the Nine's strikes keep the first word");
            Assert.IsTrue(troll < engine, $"{seam}: the troll rule only adds, so the engine answers when it has no opinion");
        }

        var dismount = OverrideText(modelSource, "DecideAgentDismountedByBlow");
        Assert.IsTrue(dismount.IndexOf("TrollStrikeDismount(", StringComparison.Ordinal)
                      < dismount.IndexOf("base.DecideAgentDismountedByBlow(", StringComparison.Ordinal));
    }

    [TestMethod]
    public void CrushThroughService_AsksTheTrollRuleBeforeTheShieldException()
    {
        var source = RepoPaths.ReadSource(CrushSource, stripComments: true);
        int troll = source.IndexOf("_trollStrikes.CrushesEveryBlock(context.AttackerMonsterId)", StringComparison.Ordinal);
        int shieldException = source.IndexOf("!context.DefendItemIsShield", StringComparison.Ordinal);

        Assert.IsTrue(troll >= 0 && troll < shieldException, "a listed troll must answer before monster auto-CTB declines a shield block");
    }

    [TestMethod]
    public void Service_KeysTheChainOnTheAgentObject_UnderALock_WithoutIndexRandomOrEngineTypes()
    {
        var source = RepoPaths.ReadSource(ServiceSource, stripComments: true);

        StringAssert.Contains(source, "ConditionalWeakTable<object");
        StringAssert.Contains(source, "lock (");
        Assert.IsFalse(source.Contains(".Index"), "never key mission state on Agent.Index: a deleted agent's slot goes to the next spawn");
        Assert.IsFalse(source.Contains("MBRandom"), "the rule is deterministic, so two co-op peers given the same blow decide alike");
        Assert.IsFalse(source.Contains("TaleWorlds"), "the service must stay free of TaleWorlds types (ADR-007)");
    }

    [DataTestMethod]
    [DataRow("Main/Features/CombatMechanics/Domain/TrollStrikeMomentumContext.cs")]
    [DataRow("Main/Features/CombatMechanics/Domain/TrollStrikeBlowContext.cs")]
    public void Contexts_NameNoTaleWorldsType(string path)
    {
        Assert.IsFalse(RepoPaths.ReadSource(path, stripComments: true).Contains("TaleWorlds"), $"{path} must stay free of TaleWorlds types (ADR-007)");
    }

    private static string OverrideText(string path, string name)
    {
        var source = RepoPaths.ReadSource(path, stripComments: true);
        var start = source.IndexOf($" {name}(", StringComparison.Ordinal);
        Assert.IsTrue(start >= 0, $"{path} no longer declares {name}");
        var end = source.IndexOf("public override", start, StringComparison.Ordinal);
        return end < 0 ? source.Substring(start) : source.Substring(start, end - start);
    }
}
