using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.FactionMap.Widgets;
using static TAOM.Tests.Infrastructure.RepoPaths;

namespace TAOM.Tests.Features.FactionMap;

[TestClass]
public class RuntimeSpriteLeaseTests
{
    [TestMethod]
    public void Acquire_SamePathDifferentSpelling_LoadsOnceAndSharesEntry()
    {
        var loads = 0;
        var store = new TextureLeaseStore<string>();
        var dir = Path.Combine(Path.GetTempPath(), "taom-lease-test");
        var p1 = Path.Combine(dir, "banner_gondor.png");
        var p2 = p1.Replace('\\', '/').ToUpperInvariant();

        var a = store.Acquire(p1, _ => { loads++; return "tex-1"; });
        var b = store.Acquire(p2, _ => { loads++; return "tex-2"; });

        Assert.AreEqual("tex-1", a);
        Assert.AreEqual("tex-1", b);
        Assert.AreEqual(1, loads);
        Assert.AreEqual(1, store.Count);
    }

    [TestMethod]
    public void Release_WhileSecondWidgetStillHoldsLease_DoesNotReleaseUntilLastDrops()
    {
        var released = new List<string>();
        var store = new TextureLeaseStore<string>();
        var path = Path.Combine(Path.GetTempPath(), "banner_gondor.png");

        store.Acquire(path, _ => "tex-banner");
        store.Acquire(path, _ => "tex-banner");

        store.Release(path, t => released.Add(t));
        Assert.AreEqual(0, released.Count, "live sibling widget still draws the shared texture");
        Assert.AreEqual(1, store.Count);

        store.Release(path, t => released.Add(t));
        CollectionAssert.AreEqual(new[] { "tex-banner" }, released);
        Assert.AreEqual(0, store.Count);
    }

    [TestMethod]
    public void Acquire_AfterAllLeasesReleased_ReloadsFresh()
    {
        var loads = 0;
        var store = new TextureLeaseStore<string>();
        var path = Path.Combine(Path.GetTempPath(), "region_gondor.png");

        var first = store.Acquire(path, _ => "tex-" + (++loads));
        store.Release(path, _ => { });
        var second = store.Acquire(path, _ => "tex-" + (++loads));

        Assert.AreEqual("tex-1", first);
        Assert.AreEqual("tex-2", second);
        Assert.AreEqual(2, loads);
    }

    [TestMethod]
    public void Acquire_LoaderReturnsNull_DoesNotCacheOrBlockRetry()
    {
        var calls = 0;
        var store = new TextureLeaseStore<string>();
        var path = Path.Combine(Path.GetTempPath(), "missing.png");

        var first = store.Acquire(path, _ => { calls++; return null; });
        var second = store.Acquire(path, _ => { calls++; return "ok"; });

        Assert.IsNull(first);
        Assert.AreEqual("ok", second);
        Assert.AreEqual(2, calls);
    }

    [TestMethod]
    public void Release_UnknownOrAlreadyReleasedPath_IsNoOp()
    {
        var released = 0;
        var store = new TextureLeaseStore<string>();
        var path = Path.Combine(Path.GetTempPath(), "region_rohan.png");

        store.Release(path, _ => released++);
        store.Acquire(path, _ => "tex");
        store.Release(path, _ => released++);
        store.Release(path, _ => released++);

        Assert.AreEqual(1, released);
    }

    [TestMethod]
    [DataRow("BannerWidget", "ReleaseTexture();")]
    [DataRow("FactionImageWidget", "ReleaseTexture();")]
    [DataRow("PolygonWidget", "ReleaseAllTextures();")]
    public void EveryFactionMapWidget_GivesItsPicturesBack_WhenItLeavesTheScreen(string widget, string release)
    {
        var src = Source(widget + ".cs");

        StringAssert.Contains(Body(src, "protected override void OnDisconnectedFromRoot()"), release);
        StringAssert.Contains(Body(src, "private void " + release.TrimEnd(';')), "RuntimeSpriteFactory.Release(");
        Assert.AreEqual(Count(src, "= RuntimeSpriteFactory.Acquire(file);"), Count(src, "File = file;"), widget + " forgets a file that it holds");
        Assert.IsFalse(src.Contains("LoadTextureFromPath("), widget + " loads a picture that nobody counts");
    }

    [TestMethod]
    [DataRow("_loadedFile")]
    [DataRow("_bannerFile")]
    [DataRow("_emblemFile")]
    public void PolygonWidget_GivesEachOfItsThreePicturesBack(string field)
    {
        var body = Body(Source("PolygonWidget.cs"), "private void ReleaseAllTextures()");
        var local = field.TrimStart('_');

        var keep = body.IndexOf("var " + local + " = " + field + ";", System.StringComparison.Ordinal);
        var clear = body.IndexOf(field + " = null;", System.StringComparison.Ordinal);
        Assert.IsTrue(keep >= 0 && clear > keep, "the file is forgotten before it is given back");
        StringAssert.Contains(body, "RuntimeSpriteFactory.Release(" + local + ");");
    }

    [TestMethod]
    public void TheLastUser_FreesTheVideoMemory_Once()
    {
        var body = Body(Source("RuntimeSpriteFactory.cs"), "internal static void Release(string? filePath)");

        StringAssert.Contains(body, "if (!entry.Texture.IsReleased)");
        StringAssert.Contains(body, "entry.Texture.ReleaseImmediately();");
    }

    private static string Source(string file) => Code(Path.Combine(RepoPath("Client", "Features", "FactionMap", "Widgets"), file));

    /// <summary>The file without its comment lines, so that a call in a comment is no call.</summary>
    internal static string Code(string path) =>
        string.Join("\n", File.ReadAllLines(path).Where(line => !line.TrimStart().StartsWith("//", System.StringComparison.Ordinal)));

    private static int Count(string text, string part) => (text.Length - text.Replace(part, "").Length) / part.Length;

    /// <summary>A method's text from its signature to the closing brace at the same indent.</summary>
    internal static string Body(string src, string signature)
    {
        var at = src.IndexOf(signature, System.StringComparison.Ordinal);
        Assert.IsTrue(at >= 0, "not found: " + signature);
        var indent = at - (src.LastIndexOf('\n', at) + 1);
        var end = src.IndexOf("\n" + new string(' ', indent) + "}", at, System.StringComparison.Ordinal);
        Assert.IsTrue(end > at, "no end: " + signature);
        return src.Substring(at, end - at);
    }
}
