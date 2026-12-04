using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.PartySearch;

namespace TAOM.Tests.Features.PartySearch;

[TestClass]
public class PartyTroopSearchTests
{
    private const string SampleName = "[Anduin Vale] Beorning Axeman";

    [TestMethod]
    public void Matches_EmptyOrNullQuery_MatchesAnyName()
    {
        Assert.IsTrue(PartyTroopSearch.Matches(SampleName, ""));
        Assert.IsTrue(PartyTroopSearch.Matches(SampleName, null));
        Assert.IsTrue(PartyTroopSearch.Matches(null, ""));
        Assert.IsTrue(PartyTroopSearch.Matches(null, null));
    }

    [TestMethod]
    public void Matches_WhitespaceQuery_MatchesAnyName()
    {
        Assert.IsTrue(PartyTroopSearch.Matches(SampleName, "   "));
        Assert.IsTrue(PartyTroopSearch.Matches(SampleName, "\t \r\n"));
        Assert.IsTrue(PartyTroopSearch.Matches(null, "   \t"));
    }

    [TestMethod]
    public void Matches_SingleToken_MatchesSubstring()
    {
        Assert.IsTrue(PartyTroopSearch.Matches(SampleName, "Beorning"));
        Assert.IsTrue(PartyTroopSearch.Matches(SampleName, "axe"));
        Assert.IsTrue(PartyTroopSearch.Matches(SampleName, "Anduin"));
    }

    [TestMethod]
    public void Matches_TwoTokensInAnyOrder_Matches()
    {
        Assert.IsTrue(PartyTroopSearch.Matches(SampleName, "anduin axe"));
        Assert.IsTrue(PartyTroopSearch.Matches(SampleName, "axe anduin"));
        Assert.IsTrue(PartyTroopSearch.Matches(SampleName, "  beorning   vale  "));
    }

    [TestMethod]
    public void Matches_IsCaseInsensitive()
    {
        Assert.IsTrue(PartyTroopSearch.Matches(SampleName, "ANDUIN AXE"));
        Assert.IsTrue(PartyTroopSearch.Matches(SampleName, "bEoRnInG"));
    }

    [TestMethod]
    public void Matches_AbsentToken_ReturnsFalse()
    {
        Assert.IsFalse(PartyTroopSearch.Matches(SampleName, "anduin bow"));
        Assert.IsFalse(PartyTroopSearch.Matches(SampleName, "archer"));
    }

    [TestMethod]
    public void Matches_NullOrEmptyNameWithQuery_ReturnsFalse()
    {
        Assert.IsFalse(PartyTroopSearch.Matches(null, "axe"));
        Assert.IsFalse(PartyTroopSearch.Matches("", "axe"));
    }

    [TestMethod]
    public void Matches_AccentedNamePlainQuery_Matches()
    {
        // Shipped English names carry accents (the names below are from troops_rhun_new.xml, troops_lothlorien.xml and
        // troops_gondor.xml); a keyboard without them must still find the troop.
        Assert.IsTrue(PartyTroopSearch.Matches("[Rh\u00fbn] Balcoth Volunteer", "rhun"));
        Assert.IsTrue(PartyTroopSearch.Matches("[Lothl\u00f3rien] Militia Spearman", "lothlorien militia"));
        Assert.IsTrue(PartyTroopSearch.Matches("[Gondor] An\u00f3rien Peasant", "ANORIEN"));
        Assert.IsTrue(PartyTroopSearch.Matches("[Rh\u00fbn] Balcoth Volunteer", "rh\u00fbn"));
        Assert.IsFalse(PartyTroopSearch.Matches("[Rh\u00fbn] Balcoth Volunteer", "rohan"));
    }

    [TestMethod]
    public void SearchedName_HeroWithRoleCode_DropsTheCode()
    {
        // RoleTooltipDecorator.DecoratePartyCharacter puts a role code before a player-clan hero's name ("[BOW] ");
        // the search reads the name without it (Mike, 2026-12-04).
        var searched = PartyTroopSearch.SearchedName("[BOW] Legolas", isHero: true);
        Assert.AreEqual("Legolas", searched);
        Assert.IsFalse(PartyTroopSearch.Matches(searched, "bow"));
        Assert.IsTrue(PartyTroopSearch.Matches(searched, "legolas"));
    }

    [TestMethod]
    public void SearchedName_TroopRowWithCultureTag_KeepsTheTag()
    {
        // "[Dale] " and "[Rh\u00fbn] " have the role code's shape ("] " at index 5), so only a hero row loses its prefix.
        Assert.AreEqual("[Dale] Bowman", PartyTroopSearch.SearchedName("[Dale] Bowman", isHero: false));
        Assert.AreEqual("[Rh\u00fbn] Balcoth Volunteer", PartyTroopSearch.SearchedName("[Rh\u00fbn] Balcoth Volunteer", isHero: false));
        Assert.IsTrue(PartyTroopSearch.Matches(PartyTroopSearch.SearchedName("[Dale] Bowman", isHero: false), "dale"));
    }

    [TestMethod]
    public void SearchedName_HeroWithoutRoleCode_Unchanged()
    {
        Assert.AreEqual("Legolas", PartyTroopSearch.SearchedName("Legolas", isHero: true));
        Assert.AreEqual("[Anduin Vale] Grimbeorn", PartyTroopSearch.SearchedName("[Anduin Vale] Grimbeorn", isHero: true));
        Assert.IsNull(PartyTroopSearch.SearchedName(null, isHero: true));
    }
}
