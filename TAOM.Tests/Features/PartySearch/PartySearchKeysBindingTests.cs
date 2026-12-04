using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.PartySearch;

/// <summary>
/// Patch192 (#1731) turns the party screen layer's keys off for one frame while a search box has the focus, and
/// relies on the engine to turn them on again before the next frame. These tests pin that reset and the premise that
/// every key the screen reads goes through the layer's input context. If one fails after an engine update, the
/// screen's keys could stay off after the player types, or a key could still fire: re-read the four methods.
/// </summary>
[TestClass]
public class PartySearchKeysBindingTests
{
    private static bool _gameLoaded;

    [ClassInitialize]
    public static void Init(TestContext _) => _gameLoaded = GameAssemblies.EnsureLoaded();

    private static MethodInfo Method(string typeName, string methodName)
    {
        if (!_gameLoaded)
            Assert.Inconclusive("Game assemblies unavailable.");
        var type = AccessTools.TypeByName(typeName);
        Assert.IsNotNull(type, typeName + " did not resolve.");
        var method = AccessTools.Method(type, methodName);
        Assert.IsNotNull(method, typeName + "." + methodName + " did not resolve.");
        return method!;
    }

    private static List<MethodBase> Calls(MethodInfo method) =>
        PatchProcessor.GetOriginalInstructions(method)
            .Select(ci => ci.operand as MethodBase)
            .Where(m => m != null)
            .Select(m => m!)
            .ToList();

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void ScreenLayerProcessEvents_InstalledEngine_SetsIsKeysAllowed()
    {
        var calls = Calls(Method("TaleWorlds.ScreenSystem.ScreenLayer", "ProcessEvents"));
        Assert.IsTrue(calls.Any(m => m.Name == "set_IsKeysAllowed"),
            "ScreenLayer.ProcessEvents no longer resets Input.IsKeysAllowed each frame; Patch192 would leave the keys off.");
    }

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void GauntletLayerProcessEvents_InstalledEngine_CallsTheBaseReset()
    {
        var calls = Calls(Method("TaleWorlds.Engine.GauntletUI.GauntletLayer", "ProcessEvents"));
        Assert.IsTrue(calls.Any(m => m.Name == "ProcessEvents" && m.DeclaringType?.FullName == "TaleWorlds.ScreenSystem.ScreenLayer"),
            "GauntletLayer.ProcessEvents no longer calls ScreenLayer.ProcessEvents, which resets the keys.");
    }

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void ScreenManagerTick_InstalledEngine_ProcessesEventsBeforeTheScreenFrameTick()
    {
        var names = Calls(Method("TaleWorlds.ScreenSystem.ScreenManager", "Tick")).Select(m => m.Name).ToList();
        var update = names.IndexOf("Update");
        var frameTick = names.IndexOf("FrameTick");
        Assert.IsTrue(update >= 0 && frameTick > update,
            "ScreenManager.Tick no longer calls Update (each layer's ProcessEvents) before the top screen's FrameTick.");
    }

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void PartyScreenOnFrameTick_InstalledEngine_ReadsKeysOnlyThroughTheLayer()
    {
        var calls = Calls(Method("SandBox.GauntletUI.GauntletPartyScreen", "OnFrameTick"));
        var staticInput = calls
            .Where(m => m.DeclaringType?.FullName == "TaleWorlds.InputSystem.Input")
            .Select(m => m.Name)
            .Distinct()
            .ToList();
        CollectionAssert.AreEqual(new[] { "get_IsGamepadActive" }, staticInput.ToArray(),
            "OnFrameTick reads the static Input, which IsKeysAllowed does not mute; Patch192 no longer stops every key.");
        Assert.IsTrue(calls.Any(m => m.DeclaringType?.FullName == "TaleWorlds.InputSystem.InputContext"),
            "OnFrameTick no longer reads the layer's InputContext; re-read how it polls its keys.");
    }
}
