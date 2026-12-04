using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;
using TAOM.Tests.Features.BoardIsSet;
using TAOM.Tests.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Muster;

/// <summary>Army drafting: budget, squad count, per-troop limits across every shipped culture, and deterministic dice.</summary>
[TestClass]
public class ArmyDraftTests
{
    [TestMethod]
    public void Draw_EveryShippedCulture_HoldsBudgetSquadCountAndPerTroopLimit()
    {
        var rules = MusterRules.Default;
        var squads = BoardRules.Default.SquadsPerSide;
        var draft = new ArmyDraft(rules, squads);

        Assert.IsTrue(ShippedRoster.ByCulture.Count > 0, "Expected at least one shipped culture.");

        foreach (var pair in ShippedRoster.ByCulture)
        {
            var culture = pair.Key;
            var roster = pair.Value;
            var rosterIds = new HashSet<string>(roster.Select(s => s.TroopId));

            foreach (var seed in new[] { 1u, 42u, 999u })
            {
                var army = draft.Draw(roster, new BoardDice(seed));

                Assert.AreEqual(squads, army.Count, $"Culture '{culture}' seed={seed} did not fill {squads} squads.");
                Assert.IsTrue(draft.CostOf(army) <= rules.Budget, $"Culture '{culture}' seed={seed} exceeded budget {rules.Budget} with {draft.CostOf(army)}.");
                foreach (var group in army.GroupBy(s => s.TroopId))
                {
                    Assert.IsTrue(rosterIds.Contains(group.Key), $"Culture '{culture}' drafted unknown troop '{group.Key}'.");
                    Assert.IsTrue(group.Count() <= rules.MaxOfOneTroop, $"Culture '{culture}' seed={seed} took {group.Count()} of '{group.Key}'.");
                }
            }
        }
    }

    [TestMethod]
    public void Draw_SameDiceSeed_ReturnsSameArmy()
    {
        var draft = new ArmyDraft(MusterRules.Default, BoardRules.Default.SquadsPerSide);

        foreach (var pair in ShippedRoster.ByCulture)
            foreach (var seed in new[] { 7u, 12345u })
            {
                var first = draft.Draw(pair.Value, new BoardDice(seed)).Select(s => s.TroopId).ToList();
                var second = draft.Draw(pair.Value, new BoardDice(seed)).Select(s => s.TroopId).ToList();

                CollectionAssert.AreEqual(first, second, $"Culture '{pair.Key}' seed={seed} was not deterministic.");
            }
    }

    [TestMethod]
    public void CanAdd_LimitsOnSquadsBudgetAndDuplicates_EnforcesEachRule()
    {
        var rules = new MusterRules { Budget = 250, MaxOfOneTroop = 2 };
        var draft = new ArmyDraft(rules, squads: 3);
        var cheap = BoardTestData.Stats() with { TroopId = "cheap", Cost = 80 };
        var pricey = BoardTestData.Stats() with { TroopId = "pricey", Cost = 120 };
        var other = BoardTestData.Stats() with { TroopId = "other", Cost = 80 };

        var twoCheap = new[] { cheap, cheap };
        Assert.IsFalse(draft.CanAdd(twoCheap, cheap));
        Assert.IsFalse(draft.CanAdd(twoCheap, pricey));
        Assert.IsTrue(draft.CanAdd(twoCheap, other));

        var full = new[] { cheap, cheap, other };
        Assert.IsFalse(draft.CanAdd(full, other));
    }

    [TestMethod]
    public void Draw_TightBudget_StopsWithoutExceedingBudget()
    {
        var rules = new MusterRules { Budget = 250, MaxOfOneTroop = 2 };
        var draft = new ArmyDraft(rules, squads: 6);
        var roster = new[]
        {
            BoardTestData.Stats() with { TroopId = "foot_a", Cost = 100 },
            BoardTestData.Stats() with { TroopId = "foot_b", Cost = 100 },
        };

        var army = draft.Draw(roster, new BoardDice(1u));

        Assert.AreEqual(2, army.Count);
        Assert.IsTrue(draft.CostOf(army) <= rules.Budget);
    }
}
