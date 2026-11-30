using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// The two traits of #1652 slice 1 in the layers that handle a trait row: the validator (these two may be negative, every
// other trait may not), the loader, the merge and the builder. TraitSetCompletenessTests checks that no layer forgets a
// trait; these check what each layer does with these two.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class MightResistTraitTests
{
    private const float Delta = 0.0001f;
    private static readonly IReadOnlyDictionary<string, int> NoRaces = new Dictionary<string, int>();

    private string _tempDir = null!;
    private string _configDir = null!;
    private IModLogger _logger = null!;
    private TroopRolesConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_TroopRolesMight_" + Path.GetRandomFileName());
        _configDir = Path.Combine(_tempDir, "troop_roles");
        Directory.CreateDirectory(_configDir);
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(_tempDir);
        _logger = Substitute.For<IModLogger>();
        _sut = new TroopRolesConfigProvider(pathService, _logger);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    private TroopRolesConfig Load(string functionTraits)
    {
        File.WriteAllText(Path.Combine(_configDir, "troop_roles.json"), "{ \"functions\": { \"line\": { " + functionTraits + " } } }");
        return _sut.GetConfig();
    }

    private static TraitSet MightSet(float melee, float missile = 0f) => new TraitSet { Might = new MightRow { MeleePercent = melee, MissilePercent = missile } };

    private static TraitSet ResistSet(float cut = 0f, float pierce = 0f, float blunt = 0f, float missile = 0f) =>
        new TraitSet { Resist = new ResistRow { CutPercent = cut, PiercePercent = pierce, BluntPercent = blunt, MissilePercent = missile } };

    [TestMethod]
    public void Might_NegativeAllowed_OtherTraitsStillRejectNegative()
    {
        var withMight = Load("\"might\": { \"meleePercent\": -50, \"missilePercent\": -20 }");
        Assert.AreEqual(0, withMight.SkippedRows);
        Assert.AreEqual(-50f, withMight.Functions[TroopRoleFunction.Line].Might!.MeleePercent);
        Assert.AreEqual(-20f, withMight.Functions[TroopRoleFunction.Line].Might!.MissilePercent);

        Assert.IsNotNull(TraitValidator.Problem(new TraitSet { MissileWard = new ChanceRow { Chance = -0.1f } }));
        Assert.IsNotNull(TraitValidator.Problem(new TraitSet { ArmorPiercing = new ShareRow { Share = -0.1f } }));
        Assert.IsNotNull(TraitValidator.Problem(new TraitSet { BonusVs = new BonusVsRow { MountedPercent = -5f } }));
        Assert.IsNotNull(TraitValidator.Problem(new TraitSet { Stamina = new StaminaRow { Pool = -1f } }));
        Assert.IsNull(TraitValidator.Problem(MightSet(-50f, -20f)));
    }

    [TestMethod]
    public void Resist_NegativeAllowed()
    {
        var config = Load("\"resist\": { \"cutPercent\": -50, \"piercePercent\": -10, \"bluntPercent\": -1, \"missilePercent\": -200 }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(-200f, config.Functions[TroopRoleFunction.Line].Resist!.MissilePercent);
    }

    [DataTestMethod]
    [DataRow(300f)]
    [DataRow(-90f)]
    [DataRow(0f)]
    public void Might_TheBoundsAndZero_Load(float percent)
    {
        var config = Load("\"might\": { \"meleePercent\": " + percent + ", \"missilePercent\": " + percent + " }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(percent, config.Functions[TroopRoleFunction.Line].Might!.MeleePercent);
    }

    [DataTestMethod]
    [DataRow(90f)]
    [DataRow(-300f)]
    [DataRow(0f)]
    public void Resist_TheBoundsAndZero_Load(float percent)
    {
        var config = Load("\"resist\": { \"cutPercent\": " + percent + ", \"piercePercent\": " + percent + ", \"bluntPercent\": " + percent
            + ", \"missilePercent\": " + percent + " }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(percent, config.Functions[TroopRoleFunction.Line].Resist!.BluntPercent);
    }

    [DataTestMethod]
    [DataRow("meleePercent", "300.5")]
    [DataRow("meleePercent", "-90.5")]
    [DataRow("meleePercent", "-100")]
    [DataRow("missilePercent", "301")]
    [DataRow("missilePercent", "-91")]
    public void Might_OutOfRange_Rejected(string field, string value)
    {
        var config = Load("\"might\": { \"" + field + "\": " + value + " }");

        Assert.IsFalse(config.Functions.ContainsKey(TroopRoleFunction.Line));
        Assert.AreEqual(1, config.SkippedRows);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("might." + field)));
    }

    [DataTestMethod]
    [DataRow("cutPercent", "90.5")]
    [DataRow("cutPercent", "-300.5")]
    [DataRow("piercePercent", "100")]
    [DataRow("bluntPercent", "91")]
    [DataRow("bluntPercent", "-301")]
    [DataRow("missilePercent", "100")]
    [DataRow("missilePercent", "-400")]
    public void Resist_OutOfRange_Rejected(string field, string value)
    {
        var config = Load("\"resist\": { \"" + field + "\": " + value + " }");

        Assert.IsFalse(config.Functions.ContainsKey(TroopRoleFunction.Line));
        Assert.AreEqual(1, config.SkippedRows);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("resist." + field)));
    }

    [DataTestMethod]
    [DataRow("\"might\": { \"meleePercent\": NaN }")]
    [DataRow("\"might\": { \"missilePercent\": NaN }")]
    [DataRow("\"might\": { \"meleePercent\": Infinity }")]
    [DataRow("\"might\": { \"missilePercent\": -Infinity }")]
    [DataRow("\"resist\": { \"cutPercent\": NaN }")]
    [DataRow("\"resist\": { \"piercePercent\": NaN }")]
    [DataRow("\"resist\": { \"bluntPercent\": NaN }")]
    [DataRow("\"resist\": { \"missilePercent\": NaN }")]
    [DataRow("\"resist\": { \"missilePercent\": -Infinity }")]
    public void MightAndResist_NotANumber_Rejected(string trait)
    {
        var config = Load(trait);

        Assert.IsFalse(config.Functions.ContainsKey(TroopRoleFunction.Line));
        Assert.AreEqual(1, config.SkippedRows);
    }

    [TestMethod]
    public void MightAndResist_AFieldNoSliceHasBuilt_IsNotKnown()
    {
        var config = Load("\"resist\": { \"slowPercent\": 10 }");

        Assert.IsFalse(config.Functions.ContainsKey(TroopRoleFunction.Line), "a slow is not built (slice 9 gave poison no slow): the strict reader refuses the name");
        Assert.AreEqual(1, config.SkippedRows);
    }

    [TestMethod]
    public void TraitValidator_TheFullRangeOfEachField()
    {
        Assert.IsNull(TraitValidator.Problem(MightSet(300f, -90f)));
        Assert.IsNull(TraitValidator.Problem(ResistSet(90f, -300f, 90f, -300f)));
        Assert.IsNotNull(TraitValidator.Problem(MightSet(float.NaN)));
        Assert.IsNotNull(TraitValidator.Problem(MightSet(0f, float.PositiveInfinity)));
        Assert.IsNotNull(TraitValidator.Problem(ResistSet(float.NaN)));
        Assert.IsNotNull(TraitValidator.Problem(ResistSet(blunt: float.NegativeInfinity)));
    }

    [TestMethod]
    public void Merge_PercentsAdd_AcrossRows()
    {
        var merged = TraitMerge.Combine(MightSet(30f, 5f), 1f, MightSet(-10f, 5f), 1f);

        Assert.AreEqual(20f, merged.Might!.MeleePercent, Delta);
        Assert.AreEqual(10f, merged.Might.MissilePercent, Delta);

        var resist = TraitMerge.Combine(ResistSet(10f, 20f, 30f, 40f), 1f, ResistSet(5f, -5f, 0f, 10f), 1f);

        Assert.AreEqual(15f, resist.Resist!.CutPercent, Delta);
        Assert.AreEqual(15f, resist.Resist.PiercePercent, Delta);
        Assert.AreEqual(30f, resist.Resist.BluntPercent, Delta);
        Assert.AreEqual(50f, resist.Resist.MissilePercent, Delta);
    }

    [TestMethod]
    public void Merge_OneSideOnly_KeepsItsValues_AndTheFactorScalesThem()
    {
        var merged = TraitMerge.Combine(null, 1f, MightSet(-20f), 2f);

        Assert.AreEqual(-40f, merged.Might!.MeleePercent, Delta, "a culture's scale multiplies a strength value, a negative one too");
        Assert.IsNull(TraitMerge.Combine(null, 1f, null, 1f).Might);
        Assert.IsNull(TraitMerge.Combine(null, 1f, null, 1f).Resist);
    }

    [TestMethod]
    public void Replace_AnOverrideNamingMight_ReplacesTheBasesMight()
    {
        var replaced = TraitMerge.Replace(MightSet(30f), MightSet(-5f));

        Assert.AreEqual(-5f, replaced.Might!.MeleePercent);
        Assert.AreEqual(30f, TraitMerge.Replace(MightSet(30f), ResistSet(10f)).Might!.MeleePercent, "an override that names only resist leaves might");
    }

    [TestMethod]
    public void Builder_MightAlone_IsAnAttackerTrait_AndResistAloneAVictimTrait()
    {
        var might = TroopTraitsBuilder.Build(MightSet(25f, -10f), NoRaces);
        var resist = TroopTraitsBuilder.Build(ResistSet(cut: 25f), NoRaces);

        Assert.AreEqual(25f, might.Might!.MeleePercent);
        Assert.AreEqual(-10f, might.Might.MissilePercent);
        Assert.IsTrue(might.HasAttackerTraits);
        Assert.IsFalse(might.HasVictimTraits);
        Assert.IsFalse(might.IsEmpty);
        Assert.AreEqual(25f, resist.Resist!.CutPercent);
        Assert.IsTrue(resist.HasVictimTraits);
        Assert.IsFalse(resist.HasAttackerTraits);
        Assert.IsFalse(resist.IsEmpty);
    }

    [TestMethod]
    public void Builder_AllZero_IsNoTrait()
    {
        Assert.AreSame(TroopTraits.None, TroopTraitsBuilder.Build(MightSet(0f, 0f), NoRaces));
        Assert.AreSame(TroopTraits.None, TroopTraitsBuilder.Build(ResistSet(), NoRaces));
        Assert.AreSame(TroopTraits.None, TroopTraitsBuilder.Build(MightSet(float.NaN), NoRaces), "a value that is no number builds nothing");
    }

    [TestMethod]
    public void Builder_SumsThatRowsMadeTooLarge_AreClampedToTheRange()
    {
        var might = TroopTraitsBuilder.Build(TraitMerge.Combine(MightSet(200f, -80f), 1f, MightSet(200f, -80f), 1f), NoRaces).Might!;
        var resist = TroopTraitsBuilder.Build(TraitMerge.Combine(ResistSet(80f, -200f, 0f, 80f), 1f, ResistSet(80f, -200f, 0f, 80f), 1f), NoRaces).Resist!;

        Assert.AreEqual(300f, might.MeleePercent, "the sum of two rows stays inside what one row may name");
        Assert.AreEqual(-90f, might.MissilePercent);
        Assert.AreEqual(90f, resist.CutPercent);
        Assert.AreEqual(-300f, resist.PiercePercent);
        Assert.AreEqual(90f, resist.MissilePercent);
    }
}
