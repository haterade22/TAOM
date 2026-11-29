using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client;
using TAOM.Client.Features.SeatOfSeeing;
using TAOM.Features.SeatOfSeeing;
using TAOM.Features.SeatOfSeeing.Hooks;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.SeatOfSeeing;

/// <summary>
/// In the Seat, vanilla's round formation markers give way to the Seat's company standards: the setter prefix forces false while the standards
/// stand, and true while seated without them.
/// </summary>
[TestClass]
public class SeatFormationMarkersTests
{
    [TestCleanup]
    public void Cleanup()
    {
        SeatPresence.Set(false);
        SeatBannerPresence.Set(false);
    }

    [TestMethod]
    public void WhileSeated_WithTheStandardsUp_ATrueWriteBecomesFalse()
    {
        SeatPresence.Set(true);
        SeatBannerPresence.Set(true);
        var value = true;
        Patch140_FormationMarkersOn.Prefix(ref value);
        Assert.IsFalse(value);
    }

    [TestMethod]
    public void OffTheSeat_WithTheStandardsFlagLeftUp_TheWrittenValueStands()
    {
        SeatBannerPresence.Set(true);
        var value = true;
        Patch140_FormationMarkersOn.Prefix(ref value);
        Assert.IsTrue(value);
    }

    [TestMethod]
    public void OffTheSeat_TheWrittenValueIsLeftAlone()
    {
        var value = false;
        Patch140_FormationMarkersOn.Prefix(ref value);
        Assert.IsFalse(value);

        value = true;
        Patch140_FormationMarkersOn.Prefix(ref value);
        Assert.IsTrue(value);
    }

    [TestMethod]
    public void WhileSeated_WithNoStandards_AFalseWriteBecomesTrue()
    {
        SeatPresence.Set(true);
        var value = false;
        Patch140_FormationMarkersOn.Prefix(ref value);
        Assert.IsTrue(value);
    }

    [TestMethod]
    public void AfterTheSeatCloses_TheNextFalseWriteStands()
    {
        SeatPresence.Set(true);
        SeatPresence.Set(false);
        var value = false;
        Patch140_FormationMarkersOn.Prefix(ref value);
        Assert.IsFalse(value);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void ThePatch_TargetsTheIsEnabledSetter_InTheClient_WithTheSeatCategory()
    {
        if (!GameAssemblies.EnsureLoaded())
            Assert.Inconclusive("Game assemblies not loaded: " + string.Join("; ", GameAssemblies.Diagnostics));
        var patch = typeof(Patch140_FormationMarkersOn);
        var info = patch.GetCustomAttributes<HarmonyPatch>(inherit: false).Single().info;
        Assert.AreEqual("MissionFormationMarkerVM", info.declaringType.Name);
        Assert.AreEqual(MethodType.Setter, info.methodType);
        Assert.AreEqual("IsEnabled", info.methodName);
        var setter = AccessTools.PropertySetter(info.declaringType, "IsEnabled");
        Assert.IsNotNull(setter);
        Assert.AreEqual("value", setter!.GetParameters().Single().Name, "Harmony injects ref value by name");
        CollectionAssert.Contains(patch.GetCustomAttributes(typeof(HarmonyPatchCategory), false).Cast<HarmonyPatchCategory>().Select(c => c.info.category).ToList(),
            SeatOfSeeingModule.PatchCategory);
        Assert.AreEqual(typeof(TaomClientComposition).Assembly, patch.Assembly);
    }
}
