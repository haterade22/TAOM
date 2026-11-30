using System;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using DryIoc;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.LargeBattles;
using TAOM.Features.LargeBattles.Hooks;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.LargeBattles;

/// <summary>
/// Pins what Patch180 and the adapter bind to by name: the private battle size field, the parameters of
/// <c>InitWithSinglePhase</c>, the members the adapter reads and the Custom Battle army size setter. A rename in an engine
/// bump fails here instead of leaving the setting silently dead.
/// </summary>
[TestClass]
public class Patch180LargeBattlesBindingTests
{
    private static bool _gameLoaded;

    [ClassInitialize]
    public static void Init(TestContext _) => _gameLoaded = GameAssemblies.EnsureLoaded();

    private static Type Engine(string fullName)
    {
        if (!_gameLoaded)
            Assert.Inconclusive("Game assemblies not loaded: " + string.Join("; ", GameAssemblies.Diagnostics));
        var type = AccessTools.TypeByName(fullName);
        Assert.IsNotNull(type, fullName);
        return type;
    }

    private const string SpawnLogic = "TaleWorlds.MountAndBlade.DefaultBattleMissionAgentSpawnLogic";

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void TheBattleSizeField_IsAPrivateInstanceInt()
    {
        var field = AccessTools.Field(Engine(SpawnLogic), LargeBattleAdapter.BattleSizeField);

        Assert.IsNotNull(field, "DefaultBattleMissionAgentSpawnLogic._battleSize");
        Assert.AreEqual(typeof(int), field.FieldType);
        Assert.IsFalse(field.IsStatic);
    }

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void SetBattleSize_WritesTheReadonlyField_AndTheEngineReadsItBack()
    {
        Engine(SpawnLogic);
        var logic = FormatterServices.GetUninitializedObject(typeof(TaleWorlds.MountAndBlade.DefaultBattleMissionAgentSpawnLogic));

        new LargeBattleAdapter().SetBattleSize(logic, 1234);

        Assert.AreEqual(1234, ((TaleWorlds.MountAndBlade.DefaultBattleMissionAgentSpawnLogic)logic).BattleSize);
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void InitWithSinglePhase_HasTheParametersThePrefixBindsByName()
    {
        var target = AccessTools.Method(Engine(SpawnLogic), "InitWithSinglePhase");
        var prefix = typeof(Patch180_LargeBattles).GetMethod("Prefix")!;

        Assert.IsNotNull(target);
        var engine = target.GetParameters().ToDictionary(p => p.Name!, p => p.ParameterType.FullName);
        foreach (var parameter in prefix.GetParameters().Where(p => p.Name != "__instance"))
        {
            Assert.IsTrue(engine.ContainsKey(parameter.Name!), $"InitWithSinglePhase has no parameter {parameter.Name}");
            Assert.AreEqual(engine[parameter.Name!].TrimEnd('&'), parameter.ParameterType.FullName!.TrimEnd('&'), parameter.Name);
        }

        CollectionAssert.IsSubsetOf(
            new[] { "defenderTotalSpawn", "attackerTotalSpawn", "defenderInitialSpawn", "attackerInitialSpawn", "spawnSettings" },
            prefix.GetParameters().Select(p => p.Name!).ToArray());
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void ThePrefix_RunsLast_SoItReadsTheIntsAfterPatch102AndPatch126()
    {
        var prefix = typeof(Patch180_LargeBattles).GetMethod("Prefix")!;
        var priority = prefix.GetCustomAttribute<HarmonyPriority>();

        Assert.IsNotNull(priority);
        Assert.AreEqual(Priority.Last, priority!.info.priority);
        Assert.AreEqual(typeof(void), prefix.ReturnType);
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void TheAdapter_ReadsOnlyMembersThatExist()
    {
        var logic = Engine(SpawnLogic);
        var mission = Engine("TaleWorlds.MountAndBlade.Mission");
        var settings = Engine("TaleWorlds.MountAndBlade.MissionSpawnSettings");

        Assert.IsNotNull(AccessTools.Property(logic, "MaxNumberOfAgentsForMission")?.GetMethod, "MaxNumberOfAgentsForMission");
        Assert.IsTrue(AccessTools.Property(logic, "MaxNumberOfAgentsForMission")!.GetMethod!.IsStatic);
        Assert.IsNotNull(AccessTools.Property(logic, "NumberOfAgents"), "NumberOfAgents");
        Assert.IsNotNull(AccessTools.Property(logic, "BattleSize"), "BattleSize");
        Assert.IsNotNull(AccessTools.Method(logic, "GetSpawnHorses"), "GetSpawnHorses");
        Assert.IsNotNull(AccessTools.Method(logic, "GetAllTroopsForSide"), "GetAllTroopsForSide");
        Assert.IsNotNull(AccessTools.Property(mission, "IsFieldBattle"), "Mission.IsFieldBattle");
        Assert.IsNotNull(AccessTools.Property(settings, "MaximumBattleSideRatio"), "MaximumBattleSideRatio");
        Assert.IsNotNull(AccessTools.Property(settings, "DefenderAdvantageFactor"), "DefenderAdvantageFactor");
        Assert.IsNotNull(AccessTools.Property(settings, "InitialTroopsSpawnMethod"), "InitialTroopsSpawnMethod");
        Assert.IsNotNull(AccessTools.Property(Engine("TaleWorlds.Core.BasicCharacterObject"), "IsMounted"), "IsMounted");
        Assert.IsNotNull(AccessTools.Method(Engine("TaleWorlds.Core.BasicCharacterObject"), "HasMount"), "HasMount");
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void TheCustomBattleSetup_HasTheConstructorAndTheSetterThePostfixUses()
    {
        var vm = Engine("TaleWorlds.MountAndBlade.CustomBattle.ArmyCompositionGroupVM");
        var popUp = Engine("TaleWorlds.MountAndBlade.CustomBattle.CustomBattle.TroopTypeSelectionPopUpVM");

        Assert.IsNotNull(AccessTools.Constructor(vm, new[] { popUp }), "ArmyCompositionGroupVM(TroopTypeSelectionPopUpVM)");
        var maxArmySize = AccessTools.Property(vm, "MaxArmySize");
        Assert.IsNotNull(maxArmySize?.SetMethod, "ArmyCompositionGroupVM.MaxArmySize setter");
        Assert.AreEqual(typeof(int), maxArmySize!.PropertyType);
    }

    [TestMethod]
    public void ThePatchClasses_ShareTheCategory_AndTheSetupPatchIsClientOnly()
    {
        Assert.AreEqual("Patch180_LargeBattles", Patch180_LargeBattles.Category);
        var setup = typeof(Patch180_LargeBattlesCustomSetup);

        Assert.AreEqual(Patch180_LargeBattles.Category, setup.GetCustomAttribute<HarmonyPatchCategory>()!.info.category);
        Assert.IsNotNull(setup.GetCustomAttribute<ClientOnlyAttribute>());
    }

    [TestMethod]
    public void TheEngineWorkOfThePrefix_SitsInANoInliningHelper()
    {
        Assert.IsTrue(typeof(Patch180_LargeBattles).GetMethod("Fit", BindingFlags.NonPublic | BindingFlags.Static)!
            .MethodImplementationFlags.HasFlag(MethodImplAttributes.NoInlining));
    }

    // --- the module -----------------------------------------------------------------------------------------

    [TestMethod]
    public void FeatureModules_ListTheModuleOnce_AtTheMainMenu()
    {
        Assert.AreEqual(1, FeatureModules.All.OfType<LargeBattlesModule>().Count());
        Assert.IsTrue(RepoPaths.ReadSource("Main/Composition/FeatureModules.cs", stripComments: true)
            .Contains("new Features.LargeBattles.LargeBattlesModule()"));

        var module = new LargeBattlesModule();
        Assert.IsNull(module.ParkedReason);
        Assert.IsFalse(module.OwnsSaveData);
        Assert.AreEqual(1, module.PatchCategories.Count);
        Assert.AreEqual("Patch180_LargeBattles", module.PatchCategories[0].Category);
        Assert.AreEqual(ApplyPhase.MainMenu, module.PatchCategories[0].Phase);
    }

    [TestMethod]
    public void TheModule_RegistersTheServiceItsAdapterAndItsSettings()
    {
        var container = new Container();
        new LargeBattlesModule().RegisterServices(container);
        container.RegisterInstance(Substitute.For<IModLogger>());
        container.RegisterInstance(Substitute.For<ICoopSessionProvider>());
        container.RegisterInstance(Substitute.For<IDedicatedServerProvider>());

        Assert.IsNotNull(container.Resolve<LargeBattleService>());
        Assert.IsInstanceOfType(container.Resolve<ILargeBattleAdapter>(), typeof(LargeBattleAdapter));
        Assert.IsInstanceOfType(container.Resolve<ILargeBattlesSettingsProvider>(), typeof(LargeBattlesSettingsProvider));
    }

    [TestMethod]
    public void WithNoService_TheCustomSetupLimitIsNull()
    {
        Patch180_LargeBattles.Initialize(null, null);

        Assert.IsNull(Patch180_LargeBattles.CustomBattleMaxArmySize());
    }
}
