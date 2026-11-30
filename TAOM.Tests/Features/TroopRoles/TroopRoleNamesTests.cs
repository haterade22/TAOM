using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;

// The snake_case names the data files use, in both directions: the doctrine file hands a function over by name.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class TroopRoleNamesTests
{
    [TestMethod]
    public void NameOf_EveryFunction_RoundTripsThroughTryFunction()
    {
        foreach (var function in Enum.GetValues(typeof(TroopRoleFunction)).Cast<TroopRoleFunction>())
        {
            var name = TroopRoleNames.NameOf(function);

            Assert.IsNotNull(name, function.ToString());
            Assert.IsTrue(TroopRoleNames.TryFunction(name, out var back), name);
            Assert.AreEqual(function, back);
        }
    }

    [TestMethod]
    public void NameOf_AValueOutsideTheEnum_IsNull()
    {
        Assert.IsNull(TroopRoleNames.NameOf((TroopRoleFunction)999));
    }
}
