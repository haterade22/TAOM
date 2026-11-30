using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.LightenTheHost;

namespace TAOM.Tests.Features.LightenTheHost;

/// <summary>The crash file's lifecycle: written, read back, cleared, and silent when there is none.</summary>
[TestClass]
public class LightenTheHostFileStoreTests
{
    private string _dir = null!;

    [TestInitialize]
    public void Setup() => _dir = Path.Combine(Path.GetTempPath(), "taom-lighten-" + Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [TestMethod]
    public void SaveThenLoad_ReturnsTheText_CreatingTheFolder()
    {
        var store = new LightenTheHostFileStore(Substitute.For<IModLogger>(), Path.Combine(_dir, "Logs", "f.txt"));

        Assert.IsTrue(store.Save("CharacterDetail 4 1\n"));

        Assert.AreEqual("CharacterDetail 4 1\n", store.Load());
    }

    [TestMethod]
    public void Clear_RemovesTheFile_SoLoadGivesNull()
    {
        var path = Path.Combine(_dir, "f.txt");
        var store = new LightenTheHostFileStore(Substitute.For<IModLogger>(), path);
        store.Save("x");

        store.Clear();

        Assert.IsFalse(File.Exists(path));
        Assert.IsNull(store.Load());
    }

    [TestMethod]
    public void LoadAndClear_NoFile_DoNotThrow()
    {
        var store = new LightenTheHostFileStore(Substitute.For<IModLogger>(), Path.Combine(_dir, "none.txt"));

        Assert.IsNull(store.Load());
        store.Clear();
    }

    [TestMethod]
    public void Save_AnUnwritablePath_ReturnsFalseAndWarns()
    {
        // A file standing where the folder should be makes the folder creation fail.
        Directory.CreateDirectory(_dir);
        var blocker = Path.Combine(_dir, "blocker");
        File.WriteAllText(blocker, "");
        var logger = Substitute.For<IModLogger>();
        var store = new LightenTheHostFileStore(logger, Path.Combine(blocker, "f.txt"));

        Assert.IsFalse(store.Save("x"));
        logger.Received(1).LogWarning(Arg.Is<string>(s => s.StartsWith("[BigBattleGraphics]")));
    }
}
