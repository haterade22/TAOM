using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Tests.Features.SeatOfSeeing;

/// <summary>The rules of the Seat's company standards: whose sigil, which border colour, which glyph, where on the screen, and when vanilla's markers stay.</summary>
[TestClass]
public class SeatBannerRulesTests
{
    [TestMethod]
    public void Sigil_IsTheCaptainsBanner_WhenTheCompanyHasACaptainWithOne()
    {
        Assert.AreEqual("captain", SeatBannerRules.Sigil("captain", "company", "side", "culture"));
    }

    [TestMethod]
    public void Sigil_FallsToTheCompanysOwnParty_ThenTheSide_ThenTheCulture()
    {
        Assert.AreEqual("company", SeatBannerRules.Sigil(null, "company", "side", "culture"));
        Assert.AreEqual("side", SeatBannerRules.Sigil("", null, "side", "culture"));
        Assert.AreEqual("culture", SeatBannerRules.Sigil(null, "", null, "culture"));
    }

    [TestMethod]
    public void Sigil_IsNull_WhenNoSourceHasACode()
    {
        Assert.IsNull(SeatBannerRules.Sigil(null, "", null, ""));
    }

    [TestMethod]
    public void Side_IsOwnForThePlayersTeam_AllyForAnAlliedTeam_EnemyOtherwise()
    {
        Assert.AreEqual(SeatBannerSide.Own, SeatBannerRules.Side(playerTeam: true, playerAlly: false));
        Assert.AreEqual(SeatBannerSide.Ally, SeatBannerRules.Side(playerTeam: false, playerAlly: true));
        Assert.AreEqual(SeatBannerSide.Enemy, SeatBannerRules.Side(playerTeam: false, playerAlly: false));
    }

    [TestMethod]
    public void Band_IsIronForOwn_BronzeForAllies_BloodRedForEnemies()
    {
        Assert.AreEqual(SeatBannerRules.IronBand, SeatBannerRules.Band(SeatBannerSide.Own, selected: false));
        Assert.AreEqual(SeatBannerRules.BronzeBand, SeatBannerRules.Band(SeatBannerSide.Ally, selected: false));
        Assert.AreEqual(SeatBannerRules.BloodBand, SeatBannerRules.Band(SeatBannerSide.Enemy, selected: false));
        Assert.AreNotEqual(SeatBannerRules.IronBand, SeatBannerRules.BloodBand);
    }

    [TestMethod]
    public void Band_LightsGold_OnlyForASelectedCompanyOfThePlayers()
    {
        Assert.AreEqual(SeatBannerRules.GoldBand, SeatBannerRules.Band(SeatBannerSide.Own, selected: true));
        Assert.AreEqual(SeatBannerRules.BronzeBand, SeatBannerRules.Band(SeatBannerSide.Ally, selected: true));
        Assert.AreEqual(SeatBannerRules.BloodBand, SeatBannerRules.Band(SeatBannerSide.Enemy, selected: true));
    }

    [TestMethod]
    public void Band_ColoursAreOpaque()
    {
        foreach (var band in new[] { SeatBannerRules.IronBand, SeatBannerRules.BronzeBand, SeatBannerRules.BloodBand, SeatBannerRules.GoldBand })
            Assert.AreEqual(0xFFu, band >> 24, band.ToString("X8"));
    }

    [DataTestMethod]
    [DataRow(0, 0)] // Infantry
    [DataRow(1, 1)] // Ranged
    [DataRow(2, 2)] // Cavalry
    [DataRow(3, 3)] // HorseArcher
    [DataRow(4, 1)] // Skirmisher throws: the ranged glyph
    [DataRow(5, 0)] // HeavyInfantry
    [DataRow(6, 2)] // LightCavalry
    [DataRow(7, 2)] // HeavyCavalry
    [DataRow(8, 0)] // General
    [DataRow(9, 0)] // Bodyguard
    [DataRow(10, 0)] // Unset
    [DataRow(-1, 0)]
    public void Glyph_MapsEveryFormationClass_ToOneOfTheFourRoleGlyphs(int formationClass, int glyph)
    {
        Assert.AreEqual(glyph, SeatBannerRules.Glyph(formationClass));
    }

    [TestMethod]
    public void Place_HangsTheStandardsLowerTipOnTheProjectedPoint()
    {
        Assert.IsTrue(SeatBannerRules.Place(1300f, 400f, 1f, 1920f, 1080f, out var offsetX, out var offsetY));
        Assert.AreEqual(1300f - 960f, offsetX, 0.001f, "centred on the point across");
        Assert.AreEqual(400f - 1080f, offsetY, 0.001f, "a bottom-aligned standard ends on the point");
    }

    [TestMethod]
    public void Place_HidesAPointBehindTheCamera_OrFarOffTheScreen_OrNotANumber()
    {
        Assert.IsFalse(SeatBannerRules.Place(500f, 500f, -1f, 1920f, 1080f, out _, out _), "behind the camera");
        Assert.IsFalse(SeatBannerRules.Place(-1000f, 500f, 1f, 1920f, 1080f, out _, out _), "far left");
        Assert.IsFalse(SeatBannerRules.Place(500f, 1500f, 1f, 1920f, 1080f, out _, out _), "far below");
        Assert.IsFalse(SeatBannerRules.Place(float.NaN, 500f, 1f, 1920f, 1080f, out _, out _), "not a number");
        Assert.IsTrue(SeatBannerRules.Place(-100f, 1150f, 1f, 1920f, 1080f, out _, out _), "just off the edge still shows its top");
    }

    [TestMethod]
    public void VanillaMarkers_AreOff_WhileTheSeatsStandardsStand()
    {
        Assert.IsFalse(SeatBannerRules.VanillaMarkersOn(written: true, seated: true, standardsStand: true));
        Assert.IsFalse(SeatBannerRules.VanillaMarkersOn(written: false, seated: true, standardsStand: true));
    }

    [TestMethod]
    public void VanillaMarkers_StayOn_InTheSeat_WhenTheStandardsCouldNotLoad()
    {
        Assert.IsTrue(SeatBannerRules.VanillaMarkersOn(written: false, seated: true, standardsStand: false));
    }

    [TestMethod]
    public void VanillaMarkers_FollowTheWrittenValue_OffTheSeat()
    {
        Assert.IsFalse(SeatBannerRules.VanillaMarkersOn(written: false, seated: false, standardsStand: false));
        Assert.IsTrue(SeatBannerRules.VanillaMarkersOn(written: true, seated: false, standardsStand: false));
        Assert.IsTrue(SeatBannerRules.VanillaMarkersOn(written: true, seated: false, standardsStand: true));
    }

    [TestMethod]
    public void AdvanceSigilClock_IgnoresNonFiniteAndNegativeDt_SoRereadsNeverStop()
    {
        var elapsed = SeatBannerRules.AdvanceSigilClock(0.5f, float.NaN, 1f, out var reread);
        Assert.IsFalse(reread);
        Assert.AreEqual(0.5f, elapsed, 0.0001f);

        elapsed = SeatBannerRules.AdvanceSigilClock(elapsed, float.NegativeInfinity, 1f, out reread);
        Assert.IsFalse(reread);
        Assert.AreEqual(0.5f, elapsed, 0.0001f);

        elapsed = SeatBannerRules.AdvanceSigilClock(elapsed, -0.4f, 1f, out reread);
        Assert.IsFalse(reread);
        Assert.AreEqual(0.5f, elapsed, 0.0001f);

        elapsed = SeatBannerRules.AdvanceSigilClock(elapsed, 0.5f, 1f, out reread);
        Assert.IsTrue(reread);
        Assert.AreEqual(0f, elapsed, 0.0001f);
    }
}
