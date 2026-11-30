using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Tests.Features.SeatOfSeeing;

/// <summary>The card size from the page width and the interface scale, and the room the strip takes at the bottom.</summary>
[TestClass]
public class CompanyCardLayoutTests
{
    [DataTestMethod]
    [DataRow(1920f, 1f, 8, 110f)]
    [DataRow(1280f, 0.667f, 8, 110f)]
    [DataRow(800f, 1f, 8, 90.5f)]
    [DataRow(400f, 1f, 8, 64f)]
    [DataRow(1920f, 1f, 0, 110f)]
    [DataRow(1920f, 0f, 8, 110f)]
    [DataRow(1920f, float.NaN, 8, 110f)]
    [DataRow(float.NaN, 1f, 8, 110f)]
    public void Size_PageWidthScaleAndCount_GivesTheCardWidth(float page, float scale, int count, float expectedWidth) =>
        Assert.AreEqual(expectedWidth, CompanyCardLayout.Size(page, scale, count).Width, 0.01f);

    [TestMethod]
    public void Size_KeepsTheNominalAspect()
    {
        var (width, height) = CompanyCardLayout.Size(800f, 1f, 8);

        Assert.AreEqual(width * 150f / 110f, height, 0.01f);
    }

    [TestMethod]
    public void Size_NominalHeightIs150() => Assert.AreEqual(150f, CompanyCardLayout.Size(1920f, 1f, 8).Height, 0.01f);

    [TestMethod]
    public void PortraitHeight_IsWhatTheFrameTheBarAndTheRowLeave()
    {
        Assert.AreEqual(90f, CompanyCardLayout.PortraitHeight(150f), 0.01f);
        Assert.AreEqual(0f, CompanyCardLayout.PortraitHeight(50f), 0.01f);
    }

    [TestMethod]
    public void InnerWidth_IsTheCardLessTheFrameOnBothSides()
    {
        Assert.AreEqual(96f, CompanyCardLayout.InnerWidth(110f), 0.01f);
        Assert.AreEqual(0f, CompanyCardLayout.InnerWidth(10f), 0.01f);
    }

    [TestMethod]
    public void PortraitWidth_FillsTheCardAndIsCroppedAtTheSides()
    {
        Assert.AreEqual(159f, CompanyCardLayout.PortraitWidth(110f, 106f), 0.01f);
        Assert.AreEqual(200f, CompanyCardLayout.PortraitWidth(200f, 106f), 0.01f);
    }

    [TestMethod]
    public void BottomReserve_ShownAtNominalSize_Is170()
    {
        Assert.AreEqual(170f, CompanyCardLayout.BottomReserve(150f, shown: true), 0.01f);
        Assert.AreEqual(0f, CompanyCardLayout.BottomReserve(150f, shown: false), 0.01f);
    }
}
