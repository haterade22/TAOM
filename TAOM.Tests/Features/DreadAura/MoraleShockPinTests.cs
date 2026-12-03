using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.DreadAura;

/// <summary>
/// Source pin for the shared one-shot morale drain (#1359). The engine types it touches cannot run in a
/// unit test, so the order of its gates is pinned as text: the fear value, the model and the agent gate
/// come before any engine call, and the write is the last step.
/// </summary>
[TestClass]
public class MoraleShockPinTests
{
    private static void AssertInOrder(string text, params string[] parts)
    {
        var last = -1;
        foreach (var part in parts)
        {
            var at = At(text, part);
            Assert.IsTrue(at > last, part + " is out of order");
            last = at;
        }
    }

    private static int At(string text, string part)
    {
        var at = text.IndexOf(part, StringComparison.Ordinal);
        Assert.IsTrue(at >= 0, part + " not found");
        return at;
    }

    [TestMethod]
    public void Apply_KeepsItsGatesInOrder_AndWritesLast()
    {
        var source = RepoPaths.ReadSource("Main/Features/DreadAura/Hooks/MoraleShock.cs", stripComments: true);

        var apply = source.Substring(At(source, "public static float Apply("), At(source, "public static float LossOf(") - At(source, "public static float Apply("));

        AssertInOrder(apply,
            "!(fearMorale > 0f)",
            "moraleModel == null",
            "DreadAgentGate.CanAffect(victim)",
            "LossOf(victim, fearMorale, moraleModel, careerStats, dreadRegistry, falloff)",
            "victim.ChangeMorale(-drain)");
    }

    [TestMethod]
    public void LossOf_ScalesTheFearByEachStep_AndWritesNothing()
    {
        var source = RepoPaths.ReadSource("Main/Features/DreadAura/Hooks/MoraleShock.cs", stripComments: true);
        var loss = source.Substring(At(source, "public static float LossOf("));

        AssertInOrder(loss,
            "moraleModel == null",
            "CareerTroopHooks.ScaleFearDrain(careerStats, victim, moraleModel.CalculateMoraleChangeToCharacter(victim, fearMorale))",
            "FearDrainMath.Compute(scaled, falloff, ",
            "dreadRegistry.ResolveResist(victim.Character?.Race)",
            "victim.GetMorale()");
        Assert.IsFalse(loss.Contains("ChangeMorale(") || loss.Contains("SetMorale("));
    }
}
