using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TaleWorlds.MountAndBlade;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The boost table lives on the mission-time runtime (#1652 slice 7) and goes with the mission: Clear forgets every armed kind and every boost, so no agent
// is held after a battle and no boost of one battle reaches the next. The table names the engine's Agent only as a type argument, so it is built here empty.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class TroopRoleRuntimeBoostTests
{
    private static TroopRoleRuntime NewRuntime() =>
        new TroopRoleRuntime(Resolver(new TroopRolesConfig()), new TroopRoleService(), new TroopRoleSettingsProvider(), Substitute.For<IModLogger>(), new TroopRoleTelemetry());

    [TestMethod]
    public void Boosts_AreEmptyAndUnarmedOnANewRuntime()
    {
        var runtime = NewRuntime();

        Assert.IsFalse(runtime.Boosts.IsArmed(AuraKind.Melee));
        Assert.IsFalse(runtime.Boosts.IsArmed(AuraKind.Charge));
        Assert.IsFalse(runtime.Boosts.IsArmed(AuraKind.StaminaRegen));
    }

    [TestMethod]
    public void Clear_DisarmsTheTable()
    {
        var runtime = NewRuntime();
        runtime.Boosts.Arm(AuraKind.Melee);
        runtime.Boosts.Arm(AuraKind.StaminaRegen);

        runtime.Clear();

        Assert.IsFalse(runtime.Boosts.IsArmed(AuraKind.Melee));
        Assert.IsFalse(runtime.Boosts.IsArmed(AuraKind.StaminaRegen));
    }

    [TestMethod]
    public void TheTable_IsTheEnginesAgentKeyedOne()
    {
        Assert.IsInstanceOfType(NewRuntime().Boosts, typeof(AuraBoostTable<Agent>));
    }
}
