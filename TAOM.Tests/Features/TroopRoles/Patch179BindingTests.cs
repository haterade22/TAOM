using System.Linq;
using System.Reflection;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// Patch179 (#1649): the three Order of Battle targets resolve to one declared method each with the shape the prefixes bind, and no target is small enough for the CLR to
/// inline into its caller, where a patch would never run (#1189). <c>HarmonyPatchBindingTests</c> already proves each name
/// resolves; these pin what it does not.
/// </summary>
[TestClass]
public class Patch179BindingTests
{
    private const string Base = "TaleWorlds.MountAndBlade.ViewModelCollection.OrderOfBattle.OrderOfBattleVM";
    private const string Single = "SandBox.ViewModelCollection.SPOrderOfBattleVM";
    private const BindingFlags Declared = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly;

    private static bool _gameLoaded;

    [ClassInitialize]
    public static void Init(TestContext _) => _gameLoaded = GameAssemblies.EnsureLoaded();

    private static MethodInfo Method(string typeName, string name)
    {
        if (!_gameLoaded)
            Assert.Inconclusive("Game assemblies not loaded: " + string.Join("; ", GameAssemblies.Diagnostics));
        var type = AccessTools.TypeByName(typeName);
        Assert.IsNotNull(type, typeName);
        var matches = type.GetMethods(Declared).Where(m => m.Name == name).ToArray();
        Assert.AreEqual(1, matches.Length, $"{typeName}.{name} must resolve to exactly one method declared on the type (Patch179).");
        return matches[0];
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void DistributeAllTroops_IsPrivateInstanceVoidWithNoArguments()
    {
        var method = Method(Base, "DistributeAllTroops");

        Assert.IsTrue(method.IsPrivate && !method.IsStatic);
        Assert.AreEqual(typeof(void), method.ReturnType);
        Assert.AreEqual(0, method.GetParameters().Length);
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    [TestCategory("RequiresGameIL")]
    public void DistributeAllTroops_CannotBeInlined()
    {
        var body = Method(Base, "DistributeAllTroops").GetMethodBody()!;

        Assert.IsTrue(body.GetILAsByteArray()!.Length > 100, "a body this size is not an inlining candidate; a smaller one would need another target (lessons/harmony-il.md, #1189)");
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void LoadConfiguration_IsAProtectedOverrideDeclaredOnTheCampaignVm()
    {
        var method = Method(Single, "LoadConfiguration");

        Assert.IsTrue(method.IsFamily && method.IsVirtual && !method.IsStatic);
        Assert.AreEqual(typeof(void), method.ReturnType);
        Assert.AreEqual(0, method.GetParameters().Length);
        Assert.AreNotEqual(method, method.GetBaseDefinition(), "it overrides the empty base method");
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    [TestCategory("RequiresGameIL")]
    public void LoadConfiguration_CannotBeInlined()
    {
        var body = Method(Single, "LoadConfiguration").GetMethodBody()!;

        Assert.IsTrue(body.GetILAsByteArray()!.Length > 100);
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void SaveConfiguration_IsAProtectedOverrideDeclaredOnTheCampaignVm()
    {
        var method = Method(Single, "SaveConfiguration");

        Assert.IsTrue(method.IsFamily && method.IsVirtual && !method.IsStatic);
        Assert.AreEqual(typeof(void), method.ReturnType);
        Assert.AreEqual(0, method.GetParameters().Length);
        Assert.AreNotEqual(method, method.GetBaseDefinition(), "it overrides the empty base method");
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    [TestCategory("RequiresGameIL")]
    public void SaveConfiguration_CannotBeInlined()
    {
        var body = Method(Single, "SaveConfiguration").GetMethodBody()!;

        Assert.IsTrue(body.GetILAsByteArray()!.Length > 100);
    }
}
