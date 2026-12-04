using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Report;

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class BattleRoleReportTests
{
    private static ReportTroop Soldier(int side, string name, TroopRoleFunction function, TroopRoleWeight weight,
        int standing, int kills, int dead = 0, int wounded = 0, int routed = 0) =>
        new ReportTroop(side, name, hasRole: true, function, weight, isHero: false, standing, kills, dead, wounded, routed);

    private static ReportTroop Hero(int side, string name, TroopRoleFunction function, int standing, int kills, int wounded = 0) =>
        new ReportTroop(side, name, hasRole: true, function, TroopRoleWeight.Medium, isHero: true, standing, kills, 0, wounded, 0);

    private static ReportTroop Unassigned(int side, string name, int standing, int kills, int dead = 0, int wounded = 0, int routed = 0) =>
        new ReportTroop(side, name, hasRole: false, TroopRoleFunction.Line, TroopRoleWeight.Medium, isHero: false, standing, kills, dead, wounded, routed);

    [TestMethod]
    public void Score_ExactFormula_AndAwayFromZeroRoundingAtHalf()
    {
        // Side: 20 men total (10 standing, 10 dead), 5 kills -> a = (5 + 2.5) / 20 = 0.375.
        // Group A (10 men): 5 standing, 5 dead, 5 kills -> (5 + 1.25 + 25 * 0.375) / 35 = 15.625 / 35 = 44.6428... -> 45.
        // Group B (10 men): 5 standing, 5 dead, 0 kills -> (0 + 1.25 + 9.375) / 35 = 10.625 / 35 = 30.3571... -> 30.
        var report = BattleRoleReportBuilder.Build(new[]
        {
            Soldier(1, "Guard", TroopRoleFunction.Line, TroopRoleWeight.Heavy, standing: 5, kills: 5, dead: 5),
            Soldier(1, "Levy", TroopRoleFunction.Spear, TroopRoleWeight.Light, standing: 5, kills: 0, dead: 5),
        }, uses: null);

        var attacker = report.Attackers;
        Assert.AreEqual(45, attacker.Roles.Single(r => r.Function == TroopRoleFunction.Line).Score);
        Assert.AreEqual(30, attacker.Roles.Single(r => r.Function == TroopRoleFunction.Spear).Score);

        // Halfway test: single-troop side of 2 men, 1 standing, 1 dead, 0 kills -> a = 0.25 / 2 = 0.125 -> 100 * a = 12.5 -> 13 (away from zero).
        var half = BattleRoleReportBuilder.Build(new[]
        {
            Soldier(1, "Pair", TroopRoleFunction.Line, TroopRoleWeight.Medium, standing: 1, kills: 0, dead: 1),
        }, uses: null);
        Assert.AreEqual(13, half.Attackers.Roles.Single().Score, "12.5 rounds away from zero to 13");
    }

    [TestMethod]
    public void SingleTroopSide_HasOneScoreEqualToSideAverage()
    {
        var report = BattleRoleReportBuilder.Build(new[]
        {
            Soldier(1, "Ranger", TroopRoleFunction.Bowman, TroopRoleWeight.Light, standing: 8, kills: 12, dead: 2),
        }, uses: null);

        // a = (12 + 0.25 * 8) / 10 = 1.4 -> 140.
        var side = report.Attackers;
        Assert.AreEqual(140, side.Roles.Single().Score);
        Assert.AreEqual(140, side.Weights.Single().Score);
        Assert.AreEqual(140, side.BestRole!.Score);
        Assert.AreEqual(140, side.BestWeight!.Score);
        Assert.AreEqual(140, side.BestTroop!.Score);
    }

    [TestMethod]
    public void EmptySide_AndZeroMenGroups_ProduceNoRowsAndNoScore()
    {
        var report = BattleRoleReportBuilder.Build(new[]
        {
            Soldier(1, "Zero", TroopRoleFunction.Line, TroopRoleWeight.Medium, standing: 0, kills: 0),
        }, uses: null);

        foreach (var side in report.Sides)
        {
            Assert.IsFalse(side.HasScore);
            Assert.AreEqual(0, side.TotalMen);
            Assert.AreEqual(0, side.Roles.Count);
            Assert.AreEqual(0, side.Weights.Count);
            Assert.IsNull(side.BestRole);
            Assert.IsNull(side.BestWeight);
            Assert.IsNull(side.BestTroop);
            Assert.IsNull(side.MostUsed);
        }
    }

    [TestMethod]
    public void BestEligibility_ThreeArchersWithFifteenKillsNeverWin_AndUnderFiveOrUntouchedNeverWin()
    {
        var report = BattleRoleReportBuilder.Build(new[]
        {
            Soldier(1, "Ace Archer", TroopRoleFunction.Bowman, TroopRoleWeight.Light, standing: 3, kills: 15),
            Soldier(1, "Idle Guard", TroopRoleFunction.Spear, TroopRoleWeight.Heavy, standing: 20, kills: 0),
            Soldier(1, "Footman", TroopRoleFunction.Line, TroopRoleWeight.Medium, standing: 4, kills: 1, dead: 1),
        }, uses: null);

        var side = report.Attackers;
        Assert.AreEqual(TroopRoleFunction.Line, side.BestRole!.Function, "3 archers have N < 5, 20 idle spears are untouched");
        Assert.AreEqual(TroopRoleWeight.Medium, side.BestWeight!.Weight);
        Assert.AreEqual("Footman", side.BestTroop!.Name);
        Assert.AreEqual(TroopRoleFunction.Bowman, side.Roles[0].Function, "archers still appear in role rows sorted by score");
    }

    [TestMethod]
    public void HeroesAndNoRole_AreShown_HaveNoWeightRow_AndAreNeverBest()
    {
        var report = BattleRoleReportBuilder.Build(new[]
        {
            Hero(1, "Theoden", TroopRoleFunction.Commander, standing: 1, kills: 30),
            Hero(1, "Eomer", TroopRoleFunction.Captain, standing: 1, kills: 25),
            Hero(1, "Gamling", TroopRoleFunction.Captain, standing: 1, kills: 20),
            Hero(1, "Hama", TroopRoleFunction.Captain, standing: 1, kills: 20),
            Hero(1, "Erkenbrand", TroopRoleFunction.Captain, standing: 1, kills: 20),
            Hero(1, "Elfhelm", TroopRoleFunction.Captain, standing: 1, kills: 20),
            Unassigned(1, "Peasant", standing: 10, kills: 50),
            Soldier(1, "Rider", TroopRoleFunction.MeleeCavalry, TroopRoleWeight.Medium, standing: 5, kills: 1),
        }, uses: null);

        var side = report.Attackers;
        Assert.IsTrue(side.Roles.Any(r => r.HasRole && r.Function == TroopRoleFunction.Commander));
        Assert.IsTrue(side.Roles.Any(r => r.HasRole && r.Function == TroopRoleFunction.Captain));
        Assert.IsFalse(side.Roles[side.Roles.Count - 1].HasRole, "No role row is always shown last of the roles");
        Assert.AreEqual(10, side.Roles[side.Roles.Count - 1].Men);

        Assert.AreEqual(1, side.Weights.Count, "heroes and no-role soldiers do not add to weight rows");
        Assert.AreEqual(TroopRoleWeight.Medium, side.Weights[0].Weight);
        Assert.AreEqual(5, side.Weights[0].Men);

        Assert.AreEqual(TroopRoleFunction.MeleeCavalry, side.BestRole!.Function);
        Assert.AreEqual(TroopRoleWeight.Medium, side.BestWeight!.Weight);
        Assert.AreEqual("Rider", side.BestTroop!.Name);
    }

    [TestMethod]
    public void TieOrder_BreaksByKillsThenMenThenEnumOrOrdinalName()
    {
        // Same exact score on a uniform-average side: a = 0.25 (all standing, or chosen so K + 0.25 S = a * N).
        // Side: all groups have K = N (so K + 0.25 * 0 = 1 * N, a = 1.0, every group has exact score 100 regardless of N).
        var byKillsAndMen = BattleRoleReportBuilder.Build(new[]
        {
            Soldier(1, "Alpha", TroopRoleFunction.Shock, TroopRoleWeight.Heavy, standing: 0, kills: 6, dead: 6),
            Soldier(1, "Beta", TroopRoleFunction.Line, TroopRoleWeight.Light, standing: 0, kills: 10, dead: 10),
            Soldier(1, "Gamma", TroopRoleFunction.Spear, TroopRoleWeight.Medium, standing: 0, kills: 10, dead: 10),
        }, uses: null);

        // Beta (Line, Light) and Gamma (Spear, Medium) both have score 100, 10 kills, 10 men -> Line < Spear, Light < Medium, "Beta" < "Gamma".
        var side = byKillsAndMen.Attackers;
        Assert.AreEqual(TroopRoleFunction.Line, side.BestRole!.Function);
        Assert.AreEqual(TroopRoleWeight.Light, side.BestWeight!.Weight);
        Assert.AreEqual("Beta", side.BestTroop!.Name);
        CollectionAssert.AreEqual(
            new[] { TroopRoleFunction.Line, TroopRoleFunction.Spear, TroopRoleFunction.Shock },
            side.Roles.Select(r => r.Function).ToArray());

        // Equal score and equal kills, more men wins:
        // Group A: N=8, S=8, K=0 (K+0.25S = 2, rate 0.25). Group B: N=10, S=10, K=0 (rate 0.25) -> untouched, so give dead men too:
        // Make a = 0.25: Group A: N=8 (S=4, D=4, K=1 -> 1+1=2, rate 0.25). Group B: N=12 (S=8, D=4, K=1 -> 1+2=3, rate 0.25).
        // Both have exact score 25 and 1 kill; Group B has 12 men > 8 men!
        var byMen = BattleRoleReportBuilder.Build(new[]
        {
            Soldier(1, "Small", TroopRoleFunction.Line, TroopRoleWeight.Light, standing: 4, kills: 1, dead: 4),
            Soldier(1, "Large", TroopRoleFunction.Shock, TroopRoleWeight.Heavy, standing: 8, kills: 1, dead: 4),
        }, uses: null);

        Assert.AreEqual(TroopRoleFunction.Shock, byMen.Attackers.BestRole!.Function, "more men breaks a tie on score and kills");
        Assert.AreEqual(TroopRoleWeight.Heavy, byMen.Attackers.BestWeight!.Weight);
        Assert.AreEqual("Large", byMen.Attackers.BestTroop!.Name);
    }

    [TestMethod]
    public void SameTroopInTwoParties_MergesByNameAndFunction_BeforeEligibilityAndScoring()
    {
        var report = BattleRoleReportBuilder.Build(new[]
        {
            Soldier(1, "Gondor Guard", TroopRoleFunction.Line, TroopRoleWeight.Heavy, standing: 3, kills: 4),
            Soldier(1, "Gondor Guard", TroopRoleFunction.Line, TroopRoleWeight.Heavy, standing: 3, kills: 6),
            Soldier(1, "Militia", TroopRoleFunction.Spear, TroopRoleWeight.Light, standing: 10, kills: 1),
        }, uses: null);

        var side = report.Attackers;
        Assert.AreEqual("Gondor Guard", side.BestTroop!.Name, "3 + 3 = 6 men reaches the 5-man minimum");
        Assert.AreEqual(6, side.BestTroop.Men);
        Assert.AreEqual(10, side.BestTroop.Kills);
    }

    [TestMethod]
    public void WeightRows_FollowEnumOrder_NotScoreOrder()
    {
        var report = BattleRoleReportBuilder.Build(new[]
        {
            Soldier(1, "Troll", TroopRoleFunction.Beast, TroopRoleWeight.Colossal, standing: 5, kills: 30),
            Soldier(1, "Heavy", TroopRoleFunction.Line, TroopRoleWeight.Heavy, standing: 5, kills: 10),
            Soldier(1, "Light", TroopRoleFunction.Skirmisher, TroopRoleWeight.Light, standing: 5, kills: 1),
        }, uses: null);

        CollectionAssert.AreEqual(
            new[] { TroopRoleWeight.Light, TroopRoleWeight.Heavy, TroopRoleWeight.Colossal },
            report.Attackers.Weights.Select(w => w.Weight).ToArray());
        Assert.AreEqual(TroopRoleWeight.Colossal, report.Attackers.BestWeight!.Weight);
    }

    [TestMethod]
    public void UsesMarksTopFiveAndMostUsed_AreAggregatedPerSide()
    {
        var uses = new RoleUseTable();
        var roles = new[]
        {
            (TroopRoleFunction.Line, 2),
            (TroopRoleFunction.Shock, 9),
            (TroopRoleFunction.Spear, 4),
            (TroopRoleFunction.Berserker, 12),
            (TroopRoleFunction.Pike, 7),
            (TroopRoleFunction.DualWielder, 7),
            (TroopRoleFunction.Outrider, 1),
        };
        foreach (var (role, count) in roles)
            for (var i = 0; i < count; i++)
                uses.Add(1, role, EffectMark.Bleed);
        for (var i = 0; i < 5; i++)
            uses.Add(1, TroopRoleFunction.Shock, EffectMark.Sunder);

        var report = BattleRoleReportBuilder.Build(new[]
        {
            Soldier(1, "Berserker", TroopRoleFunction.Berserker, TroopRoleWeight.Medium, standing: 5, kills: 5),
            Soldier(1, "Shock", TroopRoleFunction.Shock, TroopRoleWeight.Heavy, standing: 5, kills: 5),
            Soldier(0, "Defender", TroopRoleFunction.Line, TroopRoleWeight.Medium, standing: 5, kills: 2),
        }, uses);

        var attacker = report.Attackers;
        Assert.IsTrue(attacker.HasAnyUse);
        Assert.AreEqual(EffectMark.Bleed, attacker.MostUsed!.Mark);
        Assert.AreEqual(42L, attacker.MostUsed.Total);

        var bleed = attacker.Marks.Single(m => m.Mark == EffectMark.Bleed);
        Assert.AreEqual(5, bleed.TopRoles.Count, "at most five roles");
        CollectionAssert.AreEqual(
            new[]
            {
                (TroopRoleFunction.Berserker, 12L),
                (TroopRoleFunction.Shock, 9L),
                (TroopRoleFunction.Pike, 7L),
                (TroopRoleFunction.DualWielder, 7L),
                (TroopRoleFunction.Spear, 4L),
            },
            bleed.TopRoles.Select(r => (r.Function, r.Count)).ToArray(),
            "highest first, ties by TroopRoleFunction enum order");

        Assert.AreEqual(12L, attacker.Roles.Single(r => r.Function == TroopRoleFunction.Berserker).Uses);
        Assert.AreEqual(14L, attacker.Roles.Single(r => r.Function == TroopRoleFunction.Shock).Uses, "9 bleed + 5 sunder");

        var defender = report.Defenders;
        Assert.IsFalse(defender.HasAnyUse);
        Assert.IsNull(defender.MostUsed, "MostUsed is null when no effect was used on this side");
    }

    [TestMethod]
    public void MostUsed_TieBreaksByEffectMarkOrder_AndIsNullWhenZero()
    {
        var uses = new RoleUseTable();
        uses.Add(1, TroopRoleFunction.Shock, EffectMark.Sunder);
        uses.Add(1, TroopRoleFunction.Shock, EffectMark.Puncture);

        var report = BattleRoleReportBuilder.Build(new[]
        {
            Soldier(1, "Shock", TroopRoleFunction.Shock, TroopRoleWeight.Heavy, standing: 5, kills: 1),
        }, uses);

        Assert.AreEqual(EffectMark.Puncture, report.Attackers.MostUsed!.Mark);

        var empty = BattleRoleReportBuilder.Build(new[]
        {
            Soldier(1, "Shock", TroopRoleFunction.Shock, TroopRoleWeight.Heavy, standing: 5, kills: 1),
        }, new RoleUseTable());

        Assert.IsNull(empty.Attackers.MostUsed);
        Assert.IsFalse(empty.Attackers.HasAnyUse);
    }
}
