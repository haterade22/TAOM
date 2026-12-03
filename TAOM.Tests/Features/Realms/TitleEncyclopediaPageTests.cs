using System;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.Realms.Encyclopedia;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.Realms;

[TestClass]
public class TitleEncyclopediaPageTests
{
    private const BindingFlags DeclaredInstance =
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private const BindingFlags DeclaredStatic =
        BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    [TestMethod]
    public void RealmsTitle_CacheCampaignField_IsAWeakReference()
    {
        var field = typeof(RealmsTitle).GetField("_cacheCampaign", DeclaredStatic);

        Assert.IsNotNull(field, "RealmsTitle._cacheCampaign must exist");
        Assert.AreEqual(typeof(WeakReference), field!.FieldType,
            "a strong static reference keeps a closed Campaign alive until another campaign opens the encyclopedia");
    }

    [TestMethod]
    public void RealmsTitle_AndPage_HoldNoCampaignObjectFields()
    {
        var instanceFields = typeof(RealmsTitle).GetFields(DeclaredInstance);
        var pageStatics = typeof(TitleEncyclopediaPage).GetFields(DeclaredStatic);

        Assert.AreEqual(0, instanceFields.Length,
            "cached RealmsTitle entries must carry only MBObjectBase.StringId, never campaign objects");
        Assert.AreEqual(0, pageStatics.Length,
            "TitleEncyclopediaPage must hold no static campaign references");
    }

    [TestMethod]
    public void RealmsTitle_Of_ClearsCacheWhenWeakReferenceTargetChanges()
    {
        var src = RepoPaths.ReadSource("Client/Features/Realms/Encyclopedia/TitleEncyclopediaPage.cs", stripComments: true);

        StringAssert.Contains(src, "if (!ReferenceEquals(campaign, _cacheCampaign.Target))");
        var clear = src.IndexOf("Cache.Clear();", StringComparison.Ordinal);
        var assign = src.IndexOf("_cacheCampaign.Target = campaign;", StringComparison.Ordinal);
        Assert.IsTrue(clear > 0 && assign > clear,
            "Of must clear Cache before updating _cacheCampaign.Target");
    }
}
