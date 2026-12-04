using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class RoleUseTableTests
{
    [TestMethod]
    public void Dimensions_PinTheEnumSizes()
    {
        Assert.AreEqual(24, RoleUseTable.Roles, "TroopRoleFunction values");
        Assert.AreEqual(10, RoleUseTable.Marks, "EffectMark values");
        Assert.AreEqual(Enum.GetValues(typeof(TroopRoleFunction)).Length, RoleUseTable.Roles);
        Assert.AreEqual(Enum.GetValues(typeof(EffectMark)).Length, RoleUseTable.Marks);
    }

    [TestMethod]
    public void AddReadAndTotals_CountPerSideRoleAndMark_AndIgnoreOutOfRange()
    {
        var table = new RoleUseTable();

        table.Add(1, TroopRoleFunction.Berserker, EffectMark.Bleed);
        table.Add(1, TroopRoleFunction.Berserker, EffectMark.Bleed);
        table.Add(1, TroopRoleFunction.Berserker, EffectMark.Sunder);
        table.Add(1, TroopRoleFunction.Shock, EffectMark.Sunder);
        table.Add(0, TroopRoleFunction.Bowman, EffectMark.Suppress);

        table.Add(-1, TroopRoleFunction.Line, EffectMark.Bleed);
        table.Add(2, TroopRoleFunction.Line, EffectMark.Bleed);
        table.Add(0, (TroopRoleFunction)(-1), EffectMark.Bleed);
        table.Add(0, (TroopRoleFunction)RoleUseTable.Roles, EffectMark.Bleed);
        table.Add(0, TroopRoleFunction.Line, (EffectMark)(-1));
        table.Add(0, TroopRoleFunction.Line, (EffectMark)RoleUseTable.Marks);

        Assert.AreEqual(2L, table.Read(1, TroopRoleFunction.Berserker, EffectMark.Bleed));
        Assert.AreEqual(1L, table.Read(1, TroopRoleFunction.Berserker, EffectMark.Sunder));
        Assert.AreEqual(3L, table.Total(1, TroopRoleFunction.Berserker));
        Assert.AreEqual(2L, table.Total(1, EffectMark.Sunder));
        Assert.AreEqual(2L, table.Total(1, EffectMark.Bleed));
        Assert.AreEqual(0L, table.Total(1, EffectMark.Poison));
        Assert.AreEqual(1L, table.Total(0, EffectMark.Suppress));
        Assert.AreEqual(1L, table.Total(0, TroopRoleFunction.Bowman));

        Assert.AreEqual(0L, table.Read(-1, TroopRoleFunction.Line, EffectMark.Bleed));
        Assert.AreEqual(0L, table.Read(2, TroopRoleFunction.Line, EffectMark.Bleed));
        Assert.AreEqual(0L, table.Read(0, (TroopRoleFunction)99, EffectMark.Bleed));
        Assert.AreEqual(0L, table.Read(0, TroopRoleFunction.Line, (EffectMark)99));
        Assert.AreEqual(0L, table.Total(-1, EffectMark.Bleed));
        Assert.AreEqual(0L, table.Total(2, TroopRoleFunction.Line));
    }

    [TestMethod]
    public void Clear_ZeroesEverySlot()
    {
        var table = new RoleUseTable();
        table.Add(1, TroopRoleFunction.Pike, EffectMark.Slow);
        table.Add(0, TroopRoleFunction.Charioteer, EffectMark.Knockdown);

        table.Clear();

        Assert.AreEqual(0L, table.Total(1, EffectMark.Slow));
        Assert.AreEqual(0L, table.Total(0, EffectMark.Knockdown));
    }

    [TestMethod]
    public void Add_FromTwoThreads_LosesNoIncrement()
    {
        const int perThread = 50_000;
        var table = new RoleUseTable();

        var first = Task.Run(() =>
        {
            for (var i = 0; i < perThread; i++)
                table.Add(1, TroopRoleFunction.Shock, EffectMark.Stun);
        });
        var second = Task.Run(() =>
        {
            for (var i = 0; i < perThread; i++)
                table.Add(1, TroopRoleFunction.Shock, EffectMark.Stun);
        });
        Task.WaitAll(first, second);

        Assert.AreEqual(perThread * 2L, table.Read(1, TroopRoleFunction.Shock, EffectMark.Stun));
        Assert.AreEqual(perThread * 2L, table.Total(1, EffectMark.Stun));
        Assert.AreEqual(perThread * 2L, table.Total(1, TroopRoleFunction.Shock));
    }

    [TestMethod]
    public void Runtime_AllocatesUsesOnce_AndABattleThatGoesLiveStartsAtZero()
    {
        var runtime = new TroopRoleRuntime(
            Resolver(new TroopRolesConfig()),
            new TroopRoleService(),
            new TroopRoleSettingsProvider(),
            Substitute.For<IModLogger>(),
            new TroopRoleTelemetry());
        var uses = runtime.Uses;

        uses.Add(1, TroopRoleFunction.Berserker, EffectMark.Bleed);
        Assert.AreEqual(1L, runtime.Uses.Read(1, TroopRoleFunction.Berserker, EffectMark.Bleed));

        runtime.Clear();
        uses.Add(0, TroopRoleFunction.Shock, EffectMark.Stun);
        runtime.GoLive();

        Assert.AreSame(uses, runtime.Uses);
        Assert.AreEqual(0L, runtime.Uses.Read(1, TroopRoleFunction.Berserker, EffectMark.Bleed));
        Assert.AreEqual(0L, runtime.Uses.Read(0, TroopRoleFunction.Shock, EffectMark.Stun), "a stun that was on its way when the last battle ended is not this battle's");
    }
}
