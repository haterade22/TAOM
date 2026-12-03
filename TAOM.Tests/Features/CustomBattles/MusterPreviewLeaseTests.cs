using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.CustomBattles.Muster;
using TAOM.Tests.Features.FactionMap;
using static TAOM.Tests.Infrastructure.RepoPaths;

namespace TAOM.Tests.Features.CustomBattles;

/// <summary>The map previews of the Custom Battle screen stay in video memory only while the screen names them (#1696).</summary>
[TestClass]
public class MusterPreviewLeaseTests
{
    [TestMethod]
    public void AStepAlongTheStrip_LoadsTheNewMap_AndGivesTheOldOneBack()
    {
        var tracker = new TcbVisibleMapTracker<string>();
        var loaded = new List<string>();
        var released = new List<string>();
        string? Load(string id) { loaded.Add(id); return "pic-" + id; }

        tracker.AcquireVisible(new[] { "a", "b", "c", "b" }, Load);
        tracker.AcquireVisible(new[] { "b", "c", "d" }, Load);
        Assert.AreEqual(4, tracker.Count, "the old picture stays until the new strip is shown");
        tracker.ReleaseHidden(new[] { "b", "c", "d" }, released.Add);

        CollectionAssert.AreEqual(new[] { "a", "b", "c", "d" }, loaded);
        CollectionAssert.AreEqual(new[] { "a" }, released);
        Assert.IsTrue(tracker.TryGet("d", out var sprite));
        Assert.AreEqual("pic-d", sprite);
        Assert.IsFalse(tracker.TryGet("D", out _), "the sprite table knows the name in one spelling only");
    }

    [TestMethod]
    public void AMapWithNoPicture_IsNotHeld_AndIsAskedAgainLater()
    {
        var tracker = new TcbVisibleMapTracker<string>();
        var asked = 0;

        tracker.AcquireVisible(new[] { "a", "" }, _ => { asked++; return null; });
        tracker.AcquireVisible(new[] { "a" }, _ => { asked++; return "pic"; });

        Assert.AreEqual(2, asked);
        Assert.AreEqual(1, tracker.Count);
    }

    [TestMethod]
    public void TheClosedScreen_GivesEveryPreviewBackOnce()
    {
        var tracker = new TcbVisibleMapTracker<string>();
        var released = new List<string>();
        tracker.AcquireVisible(new[] { "a", "b" }, id => id);

        tracker.ReleaseAll(released.Add);
        tracker.ReleaseAll(released.Add);

        CollectionAssert.AreEquivalent(new[] { "a", "b" }, released);
        Assert.AreEqual(0, tracker.Count);
    }

    [TestMethod]
    public void TheStrip_HoldsTheNewPicturesFirst_AndReleasesLast()
    {
        var body = RuntimeSpriteLeaseTests.Body(Muster("TcbFieldVM.cs"), "private void FillThumbs()");
        var order = new[]
        {
            "TcbSprites.AcquireVisible(visible);", "Thumbs.Clear();", "OnPropertyChanged(nameof(PreviewSprite));", "TcbSprites.ReleaseHidden(visible);"
        }.Select(x => body.IndexOf(x, System.StringComparison.Ordinal)).ToList();

        Assert.IsFalse(order.Contains(-1), string.Join(", ", order));
        CollectionAssert.AreEqual(order.OrderBy(x => x).ToList(), order);
    }

    [TestMethod]
    public void TheScreen_OpensTheLayerThatReleases() =>
        StringAssert.Contains(Muster("Hooks/CustomBattleScreen_OnInitialize_Patch.cs"), "var layer = new TcbLayer(MovieName, LayerOrder, vm);");

    [TestMethod]
    [DataRow("TcbFieldVM.cs", "public override void OnFinalize()", "TcbSprites.ReleaseAllVisible();")]
    [DataRow("TcbVM.cs", "public override void OnFinalize()", "Field.OnFinalize();")]
    [DataRow("Hooks/CustomBattleScreen_OnInitialize_Patch.cs", "protected override void OnFinalize()", "_vm.OnFinalize();")]
    [DataRow("Hooks/CustomBattleScreen_OnInitialize_Patch.cs", "private static void Postfix(ScreenBase __instance)", "TcbSprites.ReleaseAllVisible();")]
    public void TheClosedOrFailedScreen_ReachesTheRelease(string file, string method, string call) =>
        StringAssert.Contains(RuntimeSpriteLeaseTests.Body(Muster(file), method), call);

    private static string Muster(string file) =>
        RuntimeSpriteLeaseTests.Code(Path.Combine(RepoPath("Client", "Features", "CustomBattles", "Muster"), file));
}
