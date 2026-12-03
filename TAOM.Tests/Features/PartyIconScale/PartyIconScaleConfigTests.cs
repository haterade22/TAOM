using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.PartyIconScale;

namespace TAOM.Tests.Features.PartyIconScale;

[TestClass]
public class PartyIconScaleConfigTests
{
    private const float Delta = 1e-6f;

    [TestMethod]
    public void Resolve_ValidMidRange_ReturnsValue()
    {
        Assert.AreEqual(0.2f, PartyIconScaleConfig.Resolve(0.2f), Delta);
    }

    [TestMethod]
    public void Resolve_DefaultSliderValue_ReturnsItself()
    {
        Assert.AreEqual(PartyIconScaleConfig.Default,
            PartyIconScaleConfig.Resolve(PartyIconScaleConfig.Default), Delta);
    }

    [TestMethod]
    public void Resolve_AtMinBoundary_ReturnsValue()
    {
        Assert.AreEqual(PartyIconScaleConfig.Min,
            PartyIconScaleConfig.Resolve(PartyIconScaleConfig.Min), Delta);
    }

    [TestMethod]
    public void Resolve_AtMaxBoundary_ReturnsValue()
    {
        Assert.AreEqual(PartyIconScaleConfig.Max,
            PartyIconScaleConfig.Resolve(PartyIconScaleConfig.Max), Delta);
    }

    [TestMethod]
    public void Resolve_Null_ReturnsDefault()
    {
        Assert.AreEqual(PartyIconScaleConfig.Default, PartyIconScaleConfig.Resolve(null), Delta);
    }

    [TestMethod]
    public void Resolve_NaN_ReturnsDefault()
    {
        Assert.AreEqual(PartyIconScaleConfig.Default, PartyIconScaleConfig.Resolve(float.NaN), Delta);
    }

    [TestMethod]
    public void Resolve_PositiveInfinity_ReturnsDefault()
    {
        Assert.AreEqual(PartyIconScaleConfig.Default,
            PartyIconScaleConfig.Resolve(float.PositiveInfinity), Delta);
    }

    [TestMethod]
    public void Resolve_NegativeInfinity_ReturnsDefault()
    {
        Assert.AreEqual(PartyIconScaleConfig.Default,
            PartyIconScaleConfig.Resolve(float.NegativeInfinity), Delta);
    }

    [TestMethod]
    public void Resolve_BelowMin_ReturnsDefault()
    {
        Assert.AreEqual(PartyIconScaleConfig.Default, PartyIconScaleConfig.Resolve(0.01f), Delta);
    }

    [TestMethod]
    public void Resolve_AboveMax_ReturnsDefault()
    {
        Assert.AreEqual(PartyIconScaleConfig.Default, PartyIconScaleConfig.Resolve(2.0f), Delta);
    }

    [DataTestMethod]
    [TestCategory("RequiresGame")]
    [DataRow(0.15f, 0.15f, -0.125f, 0.05f)]
    [DataRow(0.3f, 0.3f, -0.25f, 0.1f)]
    [DataRow(0.6f, 0.6f, -0.5f, 0.2f)]
    public void BesideLeader_KeepsTheVanillaDistanceInProportionToTheFigure(float scale, float x, float y, float z)
    {
        var scaled = PartyIconScaleConfig.BesideLeader(new TaleWorlds.Library.Vec3(0.3f, -0.25f, 0.1f), scale);

        Assert.AreEqual(x, scaled.x, Delta);
        Assert.AreEqual(y, scaled.y, Delta);
        Assert.AreEqual(z, scaled.z, Delta);
    }
}
