using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features;
using TAOM.Features.MarshalsWord;
using TAOM.Features.MarshalsWord.Domain;

namespace TAOM.Tests.Features.MarshalsWord;

/// <summary>The six MCM values (build-spec section 4): their compiled defaults and that the provider reads through to the settings object.</summary>
[TestClass]
[TestCategory("RequiresGame")]
public class MarshalSettingsProviderTests
{
    [TestMethod]
    public void Defaults_AreAllOn()
    {
        Assert.IsTrue(MarshalSettingsProvider.DefaultEnabled);
        Assert.IsTrue(MarshalSettingsProvider.DefaultKeepArray);
        Assert.IsTrue(MarshalSettingsProvider.DefaultKeepShape);
        Assert.IsTrue(MarshalSettingsProvider.DefaultArriveTogether);
        Assert.IsFalse(MarshalSettingsProvider.DefaultOutlines);
        Assert.IsTrue(MarshalSettingsProvider.DefaultHollowSquare);
        Assert.IsTrue(MarshalSettingsProvider.DefaultSpacingRepair);
        Assert.IsTrue(MarshalSettingsProvider.DefaultThrowersFirst);
        Assert.IsTrue(MarshalSettingsProvider.DefaultOrderArrows);
        Assert.IsTrue(MarshalSettingsProvider.DefaultStances);
        Assert.IsTrue(MarshalSettingsProvider.DefaultRangeArcs);
    }

    [TestMethod]
    public void TheMcmProperties_StartAtTheCompiledDefaults()
    {
        var settings = new TaomSettings();

        Assert.AreEqual(MarshalSettingsProvider.DefaultEnabled, settings.MarshalEnabled);
        Assert.AreEqual(MarshalSettingsProvider.DefaultKeepArray, settings.MarshalKeepArray);
        Assert.AreEqual(MarshalSettingsProvider.DefaultKeepShape, settings.MarshalKeepShape);
        Assert.AreEqual(MarshalSettingsProvider.DefaultArriveTogether, settings.MarshalArriveTogether);
        Assert.AreEqual(MarshalSettingsProvider.DefaultOutlines, settings.MarshalShowOutlines);
        Assert.AreEqual(MarshalSettingsProvider.DefaultHollowSquare, settings.MarshalHollowSquare);
        Assert.AreEqual(MarshalSettingsProvider.DefaultSpacingRepair, settings.MarshalSpacingRepair);
        Assert.AreEqual(MarshalSettingsProvider.DefaultThrowersFirst, settings.MarshalThrowersFirst);
        Assert.AreEqual(MarshalSettingsProvider.DefaultOrderArrows, settings.MarshalOrderArrows);
        Assert.AreEqual(MarshalSettingsProvider.DefaultStances, settings.MarshalStances);
        Assert.AreEqual(MarshalTuning.GuardRadiusDefault, settings.MarshalGuardRadius);
        Assert.AreEqual(MarshalSettingsProvider.DefaultRangeArcs, settings.MarshalRangeArcs);
    }

    [TestMethod]
    public void HoverOutline_DefaultsOn_AndReadsThroughToItsOwnProperty()
    {
        Assert.IsTrue(MarshalSettingsProvider.DefaultHoverOutline);
        Assert.AreEqual(MarshalSettingsProvider.DefaultHoverOutline, new TaomSettings().MarshalHoverOutline);
        var settings = new TaomSettings { MarshalHoverOutline = false };
        var sut = new MarshalSettingsProvider(settings);

        Assert.IsFalse(sut.HoverOutline);
        settings.MarshalHoverOutline = true;
        Assert.IsTrue(sut.HoverOutline);
    }

    [TestMethod]
    public void EachValue_ReadsThroughToItsOwnProperty()
    {
        var settings = new TaomSettings { MarshalEnabled = false, MarshalKeepArray = true, MarshalKeepShape = false, MarshalArriveTogether = false, MarshalShowOutlines = false, MarshalHollowSquare = false, MarshalSpacingRepair = false, MarshalThrowersFirst = false, MarshalOrderArrows = false, MarshalStances = false, MarshalGuardRadius = 60f, MarshalRangeArcs = false };
        var sut = new MarshalSettingsProvider(settings);

        Assert.IsFalse(sut.Enabled);
        Assert.IsTrue(sut.KeepArray);
        Assert.IsFalse(sut.KeepShape);
        Assert.IsFalse(sut.ArriveTogether);
        Assert.IsFalse(sut.Outlines);
        Assert.IsFalse(sut.HollowSquare);
        Assert.IsFalse(sut.SpacingRepair);
        Assert.IsFalse(sut.ThrowersFirst);
        Assert.IsFalse(sut.OrderArrows);
        Assert.IsFalse(sut.Stances);
        Assert.AreEqual(60f, sut.GuardRadius);
        Assert.IsFalse(sut.RangeArcs);

        settings.MarshalKeepArray = false;
        settings.MarshalThrowersFirst = true;
        Assert.IsTrue(sut.ThrowersFirst, "the provider keeps the settings object, not a copy of a value");
        Assert.IsFalse(sut.KeepArray, "the provider keeps the settings object, not a copy of a value");
    }

    [TestMethod]
    public void WithNoMcmInstance_EachValueFallsBackToItsDefault()
    {
        var sut = new MarshalSettingsProvider();

        // TaomSettings.Instance is null in a unit-test process (no MCM), so the accessor returns the compiled defaults.
        Assert.AreEqual(MarshalSettingsProvider.DefaultEnabled, sut.Enabled);
        Assert.AreEqual(MarshalSettingsProvider.DefaultKeepArray, sut.KeepArray);
        Assert.AreEqual(MarshalSettingsProvider.DefaultKeepShape, sut.KeepShape);
        Assert.AreEqual(MarshalSettingsProvider.DefaultArriveTogether, sut.ArriveTogether);
        Assert.AreEqual(MarshalSettingsProvider.DefaultOutlines, sut.Outlines);
        Assert.AreEqual(MarshalSettingsProvider.DefaultHollowSquare, sut.HollowSquare);
        Assert.AreEqual(MarshalSettingsProvider.DefaultSpacingRepair, sut.SpacingRepair);
        Assert.AreEqual(MarshalSettingsProvider.DefaultThrowersFirst, sut.ThrowersFirst);
        Assert.AreEqual(MarshalSettingsProvider.DefaultOrderArrows, sut.OrderArrows);
        Assert.AreEqual(MarshalSettingsProvider.DefaultStances, sut.Stances);
        Assert.AreEqual(MarshalTuning.GuardRadiusDefault, sut.GuardRadius);
        Assert.AreEqual(MarshalSettingsProvider.DefaultHoverOutline, sut.HoverOutline);
        Assert.AreEqual(MarshalSettingsProvider.DefaultRangeArcs, sut.RangeArcs);
    }

    [TestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(14.9f)]
    [DataRow(100.1f)]
    [DataRow(0f)]
    public void GuardRadius_ABadValue_ReadsTheDefault(float value)
    {
        var sut = new MarshalSettingsProvider(new TaomSettings { MarshalGuardRadius = value });

        Assert.AreEqual(MarshalTuning.GuardRadiusDefault, sut.GuardRadius);
    }

    [TestMethod]
    [DataRow(15f)]
    [DataRow(40f)]
    [DataRow(100f)]
    public void GuardRadius_AValueInRange_IsKept(float value)
    {
        var sut = new MarshalSettingsProvider(new TaomSettings { MarshalGuardRadius = value });

        Assert.AreEqual(value, sut.GuardRadius);
    }

    [TestMethod]
    public void TheMcmProperties_HaveUniqueSequentialOrders_InDeclarationOrder()
    {
        var src = TAOM.Tests.Infrastructure.RepoPaths.ReadSource("Main/Features/TaomSettings.cs", stripComments: true);
        var matches = System.Text.RegularExpressions.Regex.Matches(src,
            @"taom_mcm_group_marshal_s_word[^\]]*\]\s*\[SettingProperty(?:Bool|FloatingInteger|Integer)\([^]]*\bOrder\s*=\s*(\d+)");
        var orders = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(System.Linq.Enumerable.Cast<System.Text.RegularExpressions.Match>(matches), m => int.Parse(m.Groups[1].Value)));

        CollectionAssert.AreEqual(System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Range(0, 13)), orders);
    }
}
