using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.CultureDoctrine.Doctrines;
using TAOM.Tests.Infrastructure;

// InfantryMass with a foot vanguard (#1649): when the team has a routed HeavyInfantry block (a doctrine's roleFormations),
// the mass sends it ahead and the rest of the infantry advances behind it. With no routed block the plan is today's, row for
// row. The engine half (the split itself, the plan swap at each recount) is wiring, pinned at the end.

namespace TAOM.Tests.Features.CultureDoctrine;

[TestClass]
public class FootVanguardPlanTests
{
    private static float WeightOf(PhasePlan phase, FormationRole role, BehaviorKind kind) =>
        phase.Formations.Single(f => f.Role == role).Weights.Single(w => w.Kind == kind).Weight;

    private static string Rows(DoctrinePlan plan) =>
        string.Join("|", new[] { plan.Defend, plan.Engage }.Select(phase => string.Join(";", phase.Formations.Select(f =>
            f.Role + "=" + string.Join(",", f.Weights.Select(w => w.Kind + ":" + w.Weight.ToString(System.Globalization.CultureInfo.InvariantCulture)))))));

    [TestMethod]
    public void FootVanguard_NoRoutedBlock_EqualsToday()
    {
        var plan = DoctrinePlans.InfantryMass.PlanFor(hasFootVanguard: false);

        Assert.AreSame(DoctrinePlans.InfantryMass, plan, "no routed block: the very plan the tactic always had");
        Assert.AreEqual(FormationSplit.OneOneTwoOne, plan.Split);
        Assert.IsTrue(plan.AlwaysEngaged);
        Assert.AreEqual(5f, plan.BattleJoinedSeconds);
        const string Engaged =
            "MainInfantry=FootCharge:1.5;Archers=Skirmish:1,Charge:0.3;LeftCavalry=TacticalCharge:1,Flank:1;RightCavalry=TacticalCharge:1,Flank:1;RangedCavalry=MountedSkirmish:1,HorseArcherSkirmish:1";
        Assert.AreEqual(Engaged + "|" + Engaged, Rows(plan), "today's rows, pinned as they were written before the foot vanguard");
        Assert.IsFalse(plan.Defend.Formations.Concat(plan.Engage.Formations).Any(f => f.Role == FormationRole.Vanguard));
    }

    [TestMethod]
    public void InfantryMass_WithVanguard_VanguardChargesFirst()
    {
        var plan = DoctrinePlans.InfantryMass.PlanFor(hasFootVanguard: true);

        Assert.AreEqual(FormationSplit.OneOneTwoOneFootVanguard, plan.Split);
        Assert.IsTrue(plan.AlwaysEngaged, "the mass has no cautious phase, with or without the vanguard");
        foreach (var phase in new[] { plan.Defend, plan.Engage })
        {
            var vanguard = WeightOf(phase, FormationRole.Vanguard, BehaviorKind.FootCharge);
            Assert.AreEqual(1, phase.Formations.Single(f => f.Role == FormationRole.Vanguard).Weights.Count, "the vanguard only charges");
            Assert.IsTrue(vanguard > WeightOf(phase, FormationRole.MainInfantry, BehaviorKind.FootCharge), "the vanguard's foot charge outweighs the main infantry's");
            Assert.IsTrue(vanguard > 1.5f, "and today's own main-infantry charge");
        }
    }

    [TestMethod]
    public void InfantryMass_WithVanguard_MainInfantryAdvancesThenCharges()
    {
        var plan = DoctrinePlans.InfantryMass.PlanFor(hasFootVanguard: true);

        foreach (var phase in new[] { plan.Defend, plan.Engage })
        {
            var main = phase.Formations.Single(f => f.Role == FormationRole.MainInfantry);
            Assert.AreEqual(1f, main.Weights.Single(w => w.Kind == BehaviorKind.Advance).Weight);
            Assert.AreEqual(1f, main.Weights.Single(w => w.Kind == BehaviorKind.FootCharge).Weight, "the centre of the envelopment reads the same two rows");
        }
    }

    [TestMethod]
    public void InfantryMass_WithVanguard_EveryOtherRowIsToday()
    {
        var today = DoctrinePlans.InfantryMass;
        var plan = today.PlanFor(hasFootVanguard: true);

        foreach (var role in new[] { FormationRole.Archers, FormationRole.LeftCavalry, FormationRole.RightCavalry, FormationRole.RangedCavalry })
            foreach (var kind in today.Engage.Formations.Single(f => f.Role == role).Weights.Select(w => w.Kind))
                Assert.AreEqual(WeightOf(today.Engage, role, kind), WeightOf(plan.Engage, role, kind), role + " " + kind);
    }

    [TestMethod]
    public void PlanFor_NoVariant_ReturnsTheSamePlan_WhateverTheTeamHolds()
    {
        Assert.AreSame(DoctrinePlans.Envelop, DoctrinePlans.Envelop.PlanFor(hasFootVanguard: true));
        Assert.AreSame(DoctrinePlans.MumakVanguard, DoctrinePlans.MumakVanguard.PlanFor(hasFootVanguard: true));
        Assert.AreSame(DoctrinePlans.InfantryMassVanguard, DoctrinePlans.InfantryMassVanguard.PlanFor(hasFootVanguard: false), "the variant itself has no variant to fall back to");
    }

    [TestMethod]
    public void OnlyInfantryMass_CarriesAFootVanguardVariant()
    {
        Assert.AreSame(DoctrinePlans.InfantryMassVanguard, DoctrinePlans.InfantryMass.Vanguarded);
        var others = new[]
        {
            DoctrinePlans.ShieldWallDefender, DoctrinePlans.ShieldWallAttacker, DoctrinePlans.CavalryDominance, DoctrinePlans.ArcherRing,
            DoctrinePlans.TwoLineWall, DoctrinePlans.Envelop, DoctrinePlans.EoredScreen, DoctrinePlans.ArcherAdvance,
            DoctrinePlans.DisciplinedLineDefender, DoctrinePlans.DisciplinedLineAttacker, DoctrinePlans.HitAndRun, DoctrinePlans.MumakVanguard,
        };
        Assert.IsTrue(others.All(p => p.Vanguarded == null), "no other doctrine changes");
    }

    // ---- wiring: the tactic base owns the split and swaps the plan at every recount ----

    private static string Base() => RepoPaths.ReadSource("Main/Features/CultureDoctrine/Hooks/Tactics/TaomTacticBase.cs", stripComments: true);

    [TestMethod]
    public void TacticBase_ChoosesThePlanAtEveryRecount_FromTheTeamsFootVanguard()
    {
        var source = Base();

        StringAssert.Contains(source, "FormationSlots.VanguardOf(formations, FormationSlots.FootVanguardClass)");
        StringAssert.Contains(source, "_plan = _basePlan.PlanFor(");
    }

    [TestMethod]
    public void TacticBase_FootVanguardSplit_LeavesTheVanguardOutOfTheInfantrySplit()
    {
        var source = Base();

        StringAssert.Contains(source, "case FormationSplit.OneOneTwoOneFootVanguard:");
        StringAssert.Contains(source, "SplitFormationClassIntoGivenNumber(f => f.QuerySystem.IsInfantryFormation && f != vanguard, 1);");
    }

    [TestMethod]
    public void TacticBase_MumakSplit_StillKeepsTheHeavyCavalryApart()
    {
        var source = Base();

        StringAssert.Contains(source, "FormationSlots.VanguardOf(formations, FormationSlots.MumakVanguardClass)");
        StringAssert.Contains(source, "SplitFormationClassIntoGivenNumber(f => f.QuerySystem.IsCavalryFormation && f != vanguard, 2);");
    }

    [TestMethod]
    public void TacticBase_EveryPlanReadAfterTheSwap_IsTheActiveOne()
    {
        var source = Base();

        Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(source, @"_basePlan\.(Defend|Engage|Split|AlwaysEngaged|BattleJoinedSeconds|Volley|HasVolleyControl)"),
            "only the plan the recount chose may drive the tick, the apply and the status line");
    }
}
