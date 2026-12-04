using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.CareerSystem.Abilities;
using TAOM.Features.CareerSystem.Domain;
using TAOM.Tests.Features.LoadTimeStamps;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.CareerSystem.Abilities;

// #1747: an ability template's self_heal restores that share of the caster's maximum health on each cast.
[TestClass]
public class AbilitySelfHealTests
{
    [TestMethod]
    public void HealedHealth_HurtCaster_AddsShareOfLimit()
    {
        Assert.AreEqual(65f, AbilitySelfHeal.HealedHealth(health: 50f, limit: 100f, fraction: 0.15f), 0.001f);
    }

    [TestMethod]
    public void HealedHealth_NearlyFull_CapsAtLimit()
    {
        Assert.AreEqual(100f, AbilitySelfHeal.HealedHealth(95f, 100f, 0.15f), 0.001f);
    }

    [TestMethod]
    public void HealedHealth_AboveLimit_NeverLowersHealth()
    {
        Assert.AreEqual(120f, AbilitySelfHeal.HealedHealth(120f, 100f, 0.15f), 0.001f);
    }

    [TestMethod]
    public void HealedHealth_FractionAboveOne_CapsAtLimit()
    {
        Assert.AreEqual(100f, AbilitySelfHeal.HealedHealth(10f, 100f, 3f), 0.001f);
    }

    [TestMethod]
    public void HealedHealth_ZeroFraction_Unchanged()
    {
        Assert.AreEqual(50f, AbilitySelfHeal.HealedHealth(50f, 100f, 0f), 0.001f);
    }

    [TestMethod]
    public void HealedHealth_NegativeFraction_Unchanged()
    {
        Assert.AreEqual(50f, AbilitySelfHeal.HealedHealth(50f, 100f, -0.5f), 0.001f);
    }

    [TestMethod]
    public void HealedHealth_NaNFraction_Unchanged()
    {
        Assert.AreEqual(50f, AbilitySelfHeal.HealedHealth(50f, 100f, float.NaN), 0.001f);
    }

    [TestMethod]
    public void HealedHealth_InfiniteFraction_Unchanged()
    {
        Assert.AreEqual(50f, AbilitySelfHeal.HealedHealth(50f, 100f, float.PositiveInfinity), 0.001f);
    }

    [TestMethod]
    public void HealedHealth_NaNLimit_Unchanged()
    {
        Assert.AreEqual(50f, AbilitySelfHeal.HealedHealth(50f, float.NaN, 0.15f), 0.001f);
    }

    [TestMethod]
    public void HealedHealth_ZeroLimit_Unchanged()
    {
        Assert.AreEqual(50f, AbilitySelfHeal.HealedHealth(50f, 0f, 0.15f), 0.001f);
    }

    [TestMethod]
    public void HealedHealth_NaNHealth_ReturnsNaNUnchanged()
    {
        Assert.IsTrue(float.IsNaN(AbilitySelfHeal.HealedHealth(float.NaN, 100f, 0.15f)));
    }

    [TestMethod]
    public void HealedHealth_DeadCaster_StaysDead()
    {
        Assert.AreEqual(0f, AbilitySelfHeal.HealedHealth(0f, 100f, 0.15f), 0.001f);
    }

    [TestMethod]
    public void Apply_PositiveSelfHeal_HealsCasterByThatShare()
    {
        var context = Substitute.For<IAbilityExecutionContext>();

        AbilitySelfHeal.Apply(new AbilityTemplateData { SelfHeal = 0.15f }, context);

        context.Received(1).HealCaster(0.15f);
    }

    [TestMethod]
    public void Apply_ZeroSelfHeal_DoesNotHeal()
    {
        var context = Substitute.For<IAbilityExecutionContext>();

        AbilitySelfHeal.Apply(new AbilityTemplateData(), context);

        context.DidNotReceiveWithAnyArgs().HealCaster(default);
    }

    [TestMethod]
    public void Apply_NegativeSelfHeal_DoesNotHeal()
    {
        var context = Substitute.For<IAbilityExecutionContext>();

        AbilitySelfHeal.Apply(new AbilityTemplateData { SelfHeal = -0.2f }, context);

        context.DidNotReceiveWithAnyArgs().HealCaster(default);
    }

    [TestMethod]
    public void Apply_NaNSelfHeal_DoesNotHeal()
    {
        var context = Substitute.For<IAbilityExecutionContext>();

        AbilitySelfHeal.Apply(new AbilityTemplateData { SelfHeal = float.NaN }, context);

        context.DidNotReceiveWithAnyArgs().HealCaster(default);
    }

    [TestMethod]
    public void Apply_NullTemplate_DoesNotHeal()
    {
        var context = Substitute.For<IAbilityExecutionContext>();

        AbilitySelfHeal.Apply(null, context);

        context.DidNotReceiveWithAnyArgs().HealCaster(default);
    }

    // Wiring only: the per-cast pipeline heals after the archetype effect, with the MUTATED template, so a
    // keystone that raises SelfHeal reaches the cast. The decision itself is pinned by the Apply tests above.
    [TestMethod]
    public void AbilityEffectExecutor_HealsAfterTheArchetypeEffect_WithTheMutatedTemplate()
    {
        var source = RepoPaths.ReadSource("Main/Features/CareerSystem/Abilities/AbilityEffectExecutor.cs", stripComments: true);

        var mutate = source.IndexOf("var template = MutateTemplate(rawTemplate, heroStringId);", System.StringComparison.Ordinal);
        var execute = source.IndexOf("executor.Execute(context);", System.StringComparison.Ordinal);
        var heal = source.IndexOf("AbilitySelfHeal.Apply(template, context);", System.StringComparison.Ordinal);

        Assert.IsTrue(mutate >= 0 && execute > mutate, "the mutated template and the executor call are where this pin expects them");
        Assert.IsTrue(heal > execute, "AbilitySelfHeal.Apply(template, context) runs after executor.Execute(context)");
    }

    [TestMethod]
    public void HealedHealth_InfiniteLimit_Unchanged()
    {
        Assert.AreEqual(50f, AbilitySelfHeal.HealedHealth(50f, float.PositiveInfinity, 0.15f), 0.001f);
    }

    [TestMethod]
    public void Apply_InfiniteSelfHeal_DoesNotHeal()
    {
        var context = Substitute.For<IAbilityExecutionContext>();

        AbilitySelfHeal.Apply(new AbilityTemplateData { SelfHeal = float.PositiveInfinity }, context);

        context.DidNotReceiveWithAnyArgs().HealCaster(default);
    }

    [TestMethod]
    public void SkipReason_HurtCaster_IsNull()
    {
        Assert.IsNull(AbilitySelfHeal.SkipReason(health: 50f, limit: 100f, fraction: 0.15f));
    }

    [TestMethod]
    public void SkipReason_AtOrAboveLimit_IsFullHealth()
    {
        Assert.AreEqual(AbilitySelfHeal.FullHealth, AbilitySelfHeal.SkipReason(100f, 100f, 0.15f));
        Assert.AreEqual(AbilitySelfHeal.FullHealth, AbilitySelfHeal.SkipReason(120f, 100f, 0.15f));
    }

    [TestMethod]
    public void SkipReason_DeadOrNaNHealth_IsBadInput()
    {
        Assert.AreEqual(AbilitySelfHeal.BadInput, AbilitySelfHeal.SkipReason(0f, 100f, 0.15f));
        Assert.AreEqual(AbilitySelfHeal.BadInput, AbilitySelfHeal.SkipReason(float.NaN, 100f, 0.15f));
    }

    [TestMethod]
    public void SkipReason_ZeroNaNOrInfiniteLimit_IsBadInput()
    {
        Assert.AreEqual(AbilitySelfHeal.BadInput, AbilitySelfHeal.SkipReason(50f, 0f, 0.15f));
        Assert.AreEqual(AbilitySelfHeal.BadInput, AbilitySelfHeal.SkipReason(50f, float.NaN, 0.15f));
        Assert.AreEqual(AbilitySelfHeal.BadInput, AbilitySelfHeal.SkipReason(50f, float.PositiveInfinity, 0.15f));
    }

    [TestMethod]
    public void SkipReason_ZeroNaNOrInfiniteFraction_IsBadInput()
    {
        Assert.AreEqual(AbilitySelfHeal.BadInput, AbilitySelfHeal.SkipReason(50f, 100f, 0f));
        Assert.AreEqual(AbilitySelfHeal.BadInput, AbilitySelfHeal.SkipReason(50f, 100f, float.NaN));
        Assert.AreEqual(AbilitySelfHeal.BadInput, AbilitySelfHeal.SkipReason(50f, 100f, float.PositiveInfinity));
    }

    [TestMethod]
    public void CheckId_IsValid()
    {
        Assert.IsTrue(OutcomeLog.IsValidId(AbilitySelfHeal.CheckId), AbilitySelfHeal.CheckId);
    }

    [TestMethod]
    public void PassDetail_SwedishCulture_WritesInvariantNumbersWithOneDecimal()
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("sv-SE");
            Assert.AreEqual("before=99.6 after=100 limit=-1.5", AbilitySelfHeal.PassDetail(99.6f, 100f, -1.5f));
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }

    // The calls exactly as MissionAbilityExecutionContext.HealCaster makes them, rendered through a real OutcomeLog:
    // each skip reason has its own key, so a full-health skip does not hide a later co-op or dead-caster skip.
    [TestMethod]
    public void RenderedLines_EachSkipReasonWritesOnce_AndPassAndFailWrite()
    {
        var logger = Substitute.For<IModLogger>();
        var log = new OutcomeLog(logger, new FakeStampClock(), () => 0);

        foreach (var reason in new[] { AbilitySelfHeal.FullHealth, AbilitySelfHeal.NoLiveCaster, AbilitySelfHeal.NotOwnedHere, AbilitySelfHeal.BadInput, AbilitySelfHeal.FullHealth })
            log.Skip(AbilitySelfHeal.CheckId, reason, AbilitySelfHeal.SkipDetail(reason));
        log.Pass(AbilitySelfHeal.CheckId, "", AbilitySelfHeal.PassDetail(60f, 75f, 100f));
        log.Fail(AbilitySelfHeal.CheckId, "", AbilitySelfHeal.PassDetail(60f, 60f, 100f));

        var lines = logger.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(IModLogger.LogInfo))
            .Select(c => (string)c.GetArguments()[0])
            .Where(l => l.StartsWith("[Check]", System.StringComparison.Ordinal))
            .ToArray();
        CollectionAssert.AreEqual(new[]
        {
            "[Check] id=taom.career.self-heal result=skip reason=full-health",
            "[Check] id=taom.career.self-heal result=skip reason=no-live-caster",
            "[Check] id=taom.career.self-heal result=skip reason=not-owned-here",
            "[Check] id=taom.career.self-heal result=skip reason=bad-input",
            "[Check] id=taom.career.self-heal result=pass before=60 after=75 limit=100",
            "[Check] id=taom.career.self-heal result=fail before=60 after=60 limit=100",
        }, lines);
    }

    // HealCaster uses the reason as the Outcomes key, and checks the thread before the native health write.
    [TestMethod]
    public void HealCaster_KeysEachSkipByItsReason_AndNotesTheThreadBeforeTheWrite()
    {
        var source = RepoPaths.ReadSource("Main/Features/CareerSystem/Abilities/MissionAbilityExecutionContext.cs", stripComments: true);
        var start = source.IndexOf("public void HealCaster(", System.StringComparison.Ordinal);
        Assert.IsTrue(start >= 0, "HealCaster is gone; update this pin.");
        var body = source.Substring(start, source.IndexOf("public void PlaySound(", start, System.StringComparison.Ordinal) - start);

        Assert.IsFalse(body.Contains("Outcomes.Skip(AbilitySelfHeal.CheckId, \"\""), "a skip shares the empty key");
        Assert.IsTrue(body.Contains("Outcomes.Skip(AbilitySelfHeal.CheckId, reason, AbilitySelfHeal.SkipDetail(reason))"), "each skip is keyed by its reason");
        var note = body.IndexOf("MissionThreadGuard.NoteCall(", System.StringComparison.Ordinal);
        var write = body.IndexOf("_agent.Health = ", System.StringComparison.Ordinal);
        Assert.IsTrue(note >= 0 && write > note, "MissionThreadGuard.NoteCall runs before the health write");
    }

    [TestMethod]
    public void AbilityTemplateData_SelfHeal_DefaultsToZero()
    {
        Assert.AreEqual(0f, new AbilityTemplateData().SelfHeal, 0.001f);
    }

    [TestMethod]
    public void AbilityTemplateData_CopyCtor_PreservesSelfHeal()
    {
        var copy = new AbilityTemplateData(new AbilityTemplateData { Id = "x", SelfHeal = 0.15f });

        Assert.AreEqual(0.15f, copy.SelfHeal, 0.001f);
    }
}
