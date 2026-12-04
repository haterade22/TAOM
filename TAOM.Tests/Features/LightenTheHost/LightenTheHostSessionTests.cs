using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.LightenTheHost;

namespace TAOM.Tests.Features.LightenTheHost;

/// <summary>
/// The per-battle state machine (waiting, lightened, finished) and the start-up recovery. The options
/// are lowered once per battle, the crash file is written before the first write, and every way a
/// battle can end restores them exactly once.
/// </summary>
[TestClass]
public class LightenTheHostSessionTests
{
    private FakeOptions _options = null!;
    private ILightenTheHostStore _store = null!;
    private IModLogger _logger = null!;
    private ILightenTheHostSettingsProvider _settings = null!;
    private LightenTheHostRestorer _restorer = null!;
    private LightenTheHostSession _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _options = new FakeOptions();
        _store = Substitute.For<ILightenTheHostStore>();
        _store.Save(Arg.Any<string>()).Returns(true);
        _logger = Substitute.For<IModLogger>();
        _settings = Substitute.For<ILightenTheHostSettingsProvider>();
        _settings.IsEnabled.Returns(true);
        _settings.AgentThreshold.Returns(1500);
        _settings.TargetLevel(HostGraphicsOption.AnimationSampling).Returns(0);
        _settings.TargetLevel(HostGraphicsOption.CharacterDetail).Returns(1);
        _settings.TargetLevel(HostGraphicsOption.ClothSimulation).Returns(0);
        _settings.TargetLevel(HostGraphicsOption.Ragdolls).Returns(2);
        _settings.TargetLevel(HostGraphicsOption.ParticleDetail).Returns(0);
        _settings.TargetLevel(HostGraphicsOption.ShadowType).Returns(LightenTheHostRules.LeaveAsIs);
        _restorer = new LightenTheHostRestorer(_options, _store, _logger);
        _sut = new LightenTheHostSession(_options, _store, _restorer, _settings, _logger);
    }

    [TestMethod]
    public void SwitchOff_NeverReadsOrWritesAnOption()
    {
        _settings.IsEnabled.Returns(false);

        _sut.Evaluate(5000);
        _sut.Restore("mission end");

        Assert.AreEqual(0, _options.Reads);
        Assert.AreEqual(0, _options.Writes.Count);
        _store.DidNotReceiveWithAnyArgs().Save(default!);
        _store.DidNotReceiveWithAnyArgs().Clear();
    }

    [TestMethod]
    public void Restore_TheConfigSaveFails_KeepsTheCrashFile()
    {
        _sut.Evaluate(5000);
        _options.SaveSucceeds = false;

        _sut.Restore("mission end");

        _store.DidNotReceive().Clear();
    }

    [TestMethod]
    public void Restore_TheConfigSaveSucceeds_ClearsTheCrashFile()
    {
        _sut.Evaluate(5000);

        _sut.Restore("mission end");

        _store.Received(1).Clear();
    }

    [TestMethod]
    public void BelowTheThreshold_TouchesNothing()
    {
        _sut.Evaluate(1499);

        Assert.AreEqual(0, _options.Writes.Count);
        Assert.IsFalse(_sut.IsLightened);
    }

    [TestMethod]
    public void ABadThreshold_WarnsOnce_AndUsesTheDefault()
    {
        _settings.AgentThreshold.Returns(0);

        _sut.Evaluate(LightenTheHostRules.DefaultAgentThreshold - 1);
        _sut.Evaluate(LightenTheHostRules.DefaultAgentThreshold - 1);

        Assert.IsFalse(_sut.IsLightened);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.StartsWith("[BigBattleGraphics]") && s.Contains("1500")));

        _sut.Evaluate(LightenTheHostRules.DefaultAgentThreshold);

        Assert.IsTrue(_sut.IsLightened);
    }

    [TestMethod]
    public void AtTheThreshold_LowersEveryOptionOnce_WithoutSavingTheConfig()
    {
        _sut.Evaluate(1500);
        _sut.Evaluate(4000);

        Assert.IsTrue(_sut.IsLightened);
        Assert.AreEqual(1, _options.Writes.Count);
        Assert.IsFalse(_options.Writes[0].Persist, "lowering skips the extra SaveConfig check; the crash file protects against a crash");
        Assert.AreEqual(1, _options.Values[HostGraphicsOption.CharacterDetail]);
        Assert.AreEqual(2, _options.Values[HostGraphicsOption.Ragdolls]);
        Assert.AreEqual(0, _options.Values[HostGraphicsOption.ClothSimulation]);
    }

    [TestMethod]
    public void Lowering_WritesTheCrashFileBeforeTheFirstOptionWrite()
    {
        var writesAtSave = -1;
        _store.Save(Arg.Any<string>()).Returns(_ => { writesAtSave = _options.Writes.Count; return true; });

        _sut.Evaluate(2000);

        Assert.AreEqual(0, writesAtSave);
        _store.Received(1).Save(Arg.Is<string>(s => s.Contains("CharacterDetail 4 1")));
    }

    [TestMethod]
    public void Lowering_LogsOneLineWithOldAndNewValues()
    {
        _sut.Evaluate(2000);

        _logger.Received(1).LogInfo(Arg.Is<string>(s => s.StartsWith("[BigBattleGraphics]") && s.Contains("CharacterDetail 4 -> 1")));
    }

    [TestMethod]
    public void Restore_GivesBackTheExactOldValues_SavesTheConfig_AndClearsTheFile()
    {
        _sut.Evaluate(2000);

        _sut.Restore("mission end");

        CollectionAssert.AreEquivalent(FakeOptions.AllHigh.ToList(), _options.Values.ToList());
        Assert.IsTrue(_options.Writes.Last().Persist);
        _store.Received(1).Clear();
        Assert.IsFalse(_sut.IsLightened);
    }

    [TestMethod]
    public void EndThenRemove_RestoresOnlyOnce()
    {
        _sut.Evaluate(2000);

        _sut.Restore("mission end");
        _sut.Restore("mission removed");

        Assert.AreEqual(2, _options.Writes.Count); // one lower, one restore
        _store.Received(1).Clear();
    }

    [TestMethod]
    public void AfterTheRestore_TheSameBattleIsNeverLightenedAgain()
    {
        _sut.Evaluate(2000);
        _sut.Restore("switched off");

        _sut.Evaluate(9000);

        Assert.AreEqual(2, _options.Writes.Count);
    }

    [TestMethod]
    public void ThePlayersOwnChangeDuringTheBattle_IsKept()
    {
        _sut.Evaluate(2000);
        _options.Values[HostGraphicsOption.CharacterDetail] = 2; // the player picked Medium in Options mid-battle

        _sut.Restore("mission end");

        Assert.AreEqual(2, _options.Values[HostGraphicsOption.CharacterDetail]);
        Assert.AreEqual(5, _options.Values[HostGraphicsOption.Ragdolls]);
    }

    [TestMethod]
    public void SwitchTurnedOffDuringTheBattle_RestoresAtOnce()
    {
        _sut.Evaluate(2000);
        _settings.IsEnabled.Returns(false);

        _sut.Evaluate(2000);

        CollectionAssert.AreEquivalent(FakeOptions.AllHigh.ToList(), _options.Values.ToList());
        Assert.IsFalse(_sut.IsLightened);
    }

    [TestMethod]
    public void NothingAboveTheTargets_WritesNoFileAndNoOption()
    {
        foreach (var option in LightenTheHostRules.Options) _options.Values[option] = 0;

        _sut.Evaluate(2000);
        _sut.Restore("mission end");

        Assert.AreEqual(0, _options.Writes.Count);
        _store.DidNotReceiveWithAnyArgs().Save(default!);
    }

    [TestMethod]
    public void RestoreWithoutABigBattle_TouchesNothing()
    {
        _sut.Restore("mission end");

        Assert.AreEqual(0, _options.Writes.Count);
        _store.DidNotReceiveWithAnyArgs().Clear();
    }

    // -------- Start-up recovery --------

    [TestMethod]
    public void Recover_AFileFromACrashedBattle_RestoresTheOldValuesAndClearsIt()
    {
        _options.Values[HostGraphicsOption.CharacterDetail] = 1;
        _options.Values[HostGraphicsOption.Ragdolls] = 2;
        _store.Load().Returns("CharacterDetail 4 1\nRagdolls 5 2");

        _restorer.RecoverPrevious();

        Assert.AreEqual(4, _options.Values[HostGraphicsOption.CharacterDetail]);
        Assert.AreEqual(5, _options.Values[HostGraphicsOption.Ragdolls]);
        Assert.IsTrue(_options.Writes.Single().Persist);
        _store.Received(1).Clear();
        _logger.Received().LogWarning(Arg.Is<string>(s => s.StartsWith("[BigBattleGraphics]")));
    }

    [TestMethod]
    public void Recover_ASixOptionCrashFile_RestoresAllSixIncludingShadowType()
    {
        _options.Values[HostGraphicsOption.AnimationSampling] = 0;
        _options.Values[HostGraphicsOption.CharacterDetail] = 1;
        _options.Values[HostGraphicsOption.ClothSimulation] = 0;
        _options.Values[HostGraphicsOption.Ragdolls] = 2;
        _options.Values[HostGraphicsOption.ParticleDetail] = 0;
        _options.Values[HostGraphicsOption.ShadowType] = 1;
        _store.Load().Returns("AnimationSampling 1 0\nCharacterDetail 4 1\nClothSimulation 1 0\nRagdolls 5 2\nParticleDetail 2 0\nShadowType 2 1\n");

        _restorer.RecoverPrevious();

        CollectionAssert.AreEquivalent(FakeOptions.AllHigh.ToList(), _options.Values.ToList());
        Assert.AreEqual(6, _options.Writes.Single().Settings.Count);
        _store.Received(1).Clear();
    }

    [TestMethod]
    public void Recover_AnOldFiveOptionCrashFile_RestoresThoseFiveAndLeavesShadowTypeAlone()
    {
        _options.Values[HostGraphicsOption.AnimationSampling] = 0;
        _options.Values[HostGraphicsOption.CharacterDetail] = 1;
        _options.Values[HostGraphicsOption.ClothSimulation] = 0;
        _options.Values[HostGraphicsOption.Ragdolls] = 2;
        _options.Values[HostGraphicsOption.ParticleDetail] = 0;
        _store.Load().Returns("AnimationSampling 1 0\nCharacterDetail 4 1\nClothSimulation 1 0\nRagdolls 5 2\nParticleDetail 2 0\n");

        _restorer.RecoverPrevious();

        CollectionAssert.AreEquivalent(FakeOptions.AllHigh.ToList(), _options.Values.ToList());
        Assert.AreEqual(5, _options.Writes.Single().Settings.Count);
        _store.Received(1).Clear();
    }

    [TestMethod]
    public void Recover_ValuesTheEngineFileNeverKept_StayAsTheyAre()
    {
        // When an option already holds its old value at recovery, nothing needs to be written.
        _store.Load().Returns("CharacterDetail 4 1");

        _restorer.RecoverPrevious();

        Assert.AreEqual(0, _options.Writes.Count);
        _store.Received(1).Clear();
    }

    [TestMethod]
    public void Recover_NoFile_DoesNothing()
    {
        _store.Load().Returns((string?)null);

        _restorer.RecoverPrevious();

        Assert.AreEqual(0, _options.Reads);
        _store.DidNotReceiveWithAnyArgs().Clear();
    }

    /// <summary>The player's options as the engine holds them, with every write recorded.</summary>
    private sealed class FakeOptions : IHostGraphicsOptionsAdapter
    {
        internal static readonly Dictionary<HostGraphicsOption, int> AllHigh = new()
        {
            [HostGraphicsOption.AnimationSampling] = 1,
            [HostGraphicsOption.CharacterDetail] = 4,
            [HostGraphicsOption.ClothSimulation] = 1,
            [HostGraphicsOption.Ragdolls] = 5,
            [HostGraphicsOption.ParticleDetail] = 2,
            [HostGraphicsOption.ShadowType] = 2,
        };

        internal readonly Dictionary<HostGraphicsOption, int> Values = new(AllHigh);
        internal readonly List<(IReadOnlyList<HostGraphicsSetting> Settings, bool Persist)> Writes = new();
        internal int Reads;
        internal bool SaveSucceeds = true;

        public int Read(HostGraphicsOption option)
        {
            Reads++;
            return Values[option];
        }

        public bool Write(IReadOnlyList<HostGraphicsSetting> settings, bool persist)
        {
            Writes.Add((settings.ToList(), persist));
            foreach (var s in settings) Values[s.Option] = s.Level;
            return !persist || SaveSucceeds;
        }
    }
}
