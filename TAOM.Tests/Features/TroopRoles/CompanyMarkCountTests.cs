using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// What a company shows of its men (#1722), and when it is counted.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class CompanyMarkCountTests
{
    private static readonly CompanyMarkCount Shared = new CompanyMarkCount();

    private static TroopMarkCard Card(TroopRoleFunction role, params EffectMark[] marks) => new TroopMarkCard(role, role.ToString(), marks);

    private static CompanyMarkCount Count(params (int Men, TroopMarkCard? Card)[] troops)
    {
        Shared.Begin();
        foreach (var (men, card) in troops)
            for (var i = 0; i < men; i++)
                Shared.Add(card);
        Shared.End();
        return Shared;
    }

    private static EffectMark[] Marks(CompanyMarkCount count) => Enumerable.Range(0, count.Marks).Select(count.MarkAt).ToArray();

    [TestMethod]
    public void ARole_IsShownFromHalfOfTheMen()
    {
        Assert.AreEqual("role_pike", Count((5, Card(TroopRoleFunction.Pike)), (3, Card(TroopRoleFunction.Line)), (2, Card(TroopRoleFunction.Shock))).RoleIcon);
        Assert.IsNull(Count((49, Card(TroopRoleFunction.Pike)), (48, Card(TroopRoleFunction.Line)), (3, Card(TroopRoleFunction.Shock))).RoleIcon);
    }

    [TestMethod]
    public void MenWithoutARole_CountAsMen()
    {
        Assert.AreEqual("role_pike", Count((5, Card(TroopRoleFunction.Pike, EffectMark.Slow)), (5, null)).RoleIcon);
        var mixed = Count((2, Card(TroopRoleFunction.Pike, EffectMark.Slow)), (5, null));
        Assert.IsNull(mixed.RoleIcon);
        Assert.AreEqual(0, mixed.Marks, "two of seven men are less than three in ten");
    }

    [TestMethod]
    public void AMark_IsShownFromThreeInTen()
    {
        CollectionAssert.AreEqual(new[] { EffectMark.Slow }, Marks(Count((3, Card(TroopRoleFunction.Pike, EffectMark.Slow)), (7, Card(TroopRoleFunction.Line)))));
        Assert.AreEqual(0, Count((29, Card(TroopRoleFunction.Pike, EffectMark.Slow)), (71, Card(TroopRoleFunction.Line))).Marks);
    }

    [TestMethod]
    public void TheGreatestShareIsFirst_ThenTheOrderOfTheMarks_AndThreeAtMost()
    {
        var count = Count(
            (4, Card(TroopRoleFunction.Pike, EffectMark.Bleed, EffectMark.Stun, EffectMark.Slow)),
            (3, Card(TroopRoleFunction.Line, EffectMark.Sunder, EffectMark.Slow)),
            (3, Card(TroopRoleFunction.Line, EffectMark.Sunder, EffectMark.Demoralize)));

        CollectionAssert.AreEqual(new[] { EffectMark.Slow, EffectMark.Sunder, EffectMark.Bleed }, Marks(count), "7, 6, then 4 for both the bleeding and the stun");
    }

    [TestMethod]
    public void TheLastCompany_LeavesNothingInTheNext()
    {
        Count((10, Card(TroopRoleFunction.Pike, EffectMark.Slow, EffectMark.Bleed)));

        var next = Count((1, Card(TroopRoleFunction.Line, EffectMark.Stun)));

        Assert.AreEqual("role_line", next.RoleIcon);
        CollectionAssert.AreEqual(new[] { EffectMark.Stun }, Marks(next));
    }

    [TestMethod]
    public void NoMen_ShowNothing()
    {
        var empty = Count();

        Assert.IsNull(empty.RoleIcon);
        Assert.AreEqual(0, empty.Marks);
    }

    [TestMethod]
    public void ACount_AllocatesNothing()
    {
        var card = Card(TroopRoleFunction.Pike, EffectMark.Slow, EffectMark.Bleed);
        Count((1, card));
        var allocatedBytes = (Func<long>)Delegate.CreateDelegate(typeof(Func<long>), typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread", Type.EmptyTypes)!);
        allocatedBytes();
        var before = allocatedBytes();
        for (var round = 0; round < 1000; round++)
        {
            Shared.Begin();
            for (var i = 0; i < 50; i++)
                Shared.Add(card);
            Shared.End();
        }

        Assert.AreEqual(0L, allocatedBytes() - before);
    }
}

[TestClass]
public class CompanyMarkRoundTests
{
    private const float Frame = 1f / 64f;

    [TestMethod]
    public void EachCompany_IsTakenAboutOnceASecond_OneAfterAnother()
    {
        var round = new CompanyMarkRound();
        var taken = new int[4];
        for (var frame = 0; frame < 640; frame++)
        {
            round.Pass(Frame);
            if (!round.IsDue)
                continue;
            if (round.IsOver)
                round.Begin(taken.Length);
            taken[round.Place]++;
            round.Take();
        }

        foreach (var times in taken)
            Assert.AreEqual(10, times, "ten seconds, each company once a second");
    }

    [TestMethod]
    public void TheFirstLook_DoesNotWait() => Assert.IsTrue(new CompanyMarkRound().IsDue);

    [TestMethod]
    public void AnEmptyField_IsSearchedOnceASecond()
    {
        var round = new CompanyMarkRound();
        var searches = 0;
        for (var frame = 0; frame < 640; frame++)
        {
            round.Pass(Frame);
            if (!round.IsDue)
                continue;
            searches++;
            round.Begin(0);
            Assert.IsTrue(round.IsOver);
        }

        Assert.AreEqual(10, searches);
    }

    [TestMethod]
    public void ATimeThatIsNotANumber_DoesNotStopTheRound()
    {
        var round = new CompanyMarkRound();
        round.Begin(1);
        round.Take();
        round.Pass(float.NaN);
        Assert.IsFalse(round.IsDue);

        round.Pass(1f);

        Assert.IsTrue(round.IsDue);
    }
}
