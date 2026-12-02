using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Dependencies.Foundation;

namespace TAOM.Tests.Infrastructure.Dependencies;

/// <summary>
/// ButterLib (in TAOM.Dependencies) reads Documents/Mount and Blade II Bannerlord/Configs/ModSettings/ButterLib/Options.json
/// in OnSubModuleLoad as <c>new StringReader(FileHelper.GetFileContentString(path))</c> after a FileExists check.
/// The engine's GetFileContentString catches a failed read and returns null (PlatformFileHelperPC.cs:140-159),
/// so a file that exists but cannot be read (an OneDrive online-only file while OneDrive is not running) throws
/// ArgumentNullException "s"; Module.InitializeSubModuleBases logs it and throws a new, empty Exception
/// (Module.cs:235-245): the game closes.
/// TAOM.Dependencies' constructor runs before every OnSubModuleLoad and warns the player first.
/// </summary>
[TestClass]
public class SettingsFileCheckTests
{
    [TestMethod]
    public void CannotRead_FileExistsButReadGivesNull_IsTrue()
    {
        Assert.IsTrue(SettingsFileCheck.CannotRead(exists: true, content: null));
    }

    [TestMethod]
    public void CannotRead_FileMissing_IsFalse()
    {
        // ButterLib writes a new file when none exists and never reads it in that case.
        Assert.IsFalse(SettingsFileCheck.CannotRead(exists: false, content: null));
    }

    [TestMethod]
    public void CannotRead_FileReadsText_IsFalse()
    {
        Assert.IsFalse(SettingsFileCheck.CannotRead(exists: true, content: "{}"));
        Assert.IsFalse(SettingsFileCheck.CannotRead(exists: true, content: ""), "an empty file is a read that worked");
    }

    [TestMethod]
    public void Text_GivesStepsAToC_InOrder()
    {
        var text = SettingsFileCheck.Text;
        int a = text.IndexOf("\nA. ", StringComparison.Ordinal);
        int b = text.IndexOf("\nB. ", StringComparison.Ordinal);
        int c = text.IndexOf("\nC. ", StringComparison.Ordinal);
        Assert.IsTrue(a >= 0 && b > a && c > b, "steps A, B and C, in that order");
        StringAssert.Contains(text, "OneDrive");
        StringAssert.Contains(text, "Always keep on this device");
        StringAssert.Contains(text, "Mount and Blade II Bannerlord");
        Assert.AreEqual("TAOM: the game cannot open your settings", SettingsFileCheck.Caption);
    }

    [TestMethod]
    public void Text_HasNoTechnicalWords_AndNoDashes()
    {
        // The box is for players who do not read logs: no mod, file, code or error names.
        var text = SettingsFileCheck.Text + " " + SettingsFileCheck.Caption;
        foreach (var word in new[] { "ButterLib", "Options.json", "json", "Exception", "null", "provider", "submodule", "Configs" })
            Assert.IsFalse(text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0, $"technical word in the box: {word}");
        Assert.IsFalse(text.Contains("\u2014") || text.Contains("\u2013"), "no em or en dash");
    }

    [TestMethod]
    public void SubModuleConstructor_RunsTheSettingsNotice()
    {
        // The engine constructs every submodule before any OnSubModuleLoad (Module.LoadSubModules, then
        // InitializeSubModuleBases), so the constructor is the last place that runs before ButterLib fails.
        var body = Body(RepoPaths.ReadSource("Dependencies/SubModule.cs", stripComments: true), "public SubModule()");
        StringAssert.Contains(body, "SettingsFileNotice.ShowOnceIfUnreadable()");
    }

    [TestMethod]
    public void Notice_SkipsServer_ReadsButterLibsFile_AndCatchesEverything()
    {
        var source = RepoPaths.ReadSource("Dependencies/SettingsFileNotice.cs", stripComments: true);
        var run = Body(source, "private static void Run()");
        // Full statements, so an inverted check, a dropped return or swapped box arguments fail the pin.
        int guard = run.IndexOf("if (GameNetwork.IsDedicatedServer) return;", StringComparison.Ordinal);
        // The same path and the same engine reads that ButterLib's SettingsProvider uses.
        int path = run.IndexOf("var path = new PlatformFilePath(EngineFilePaths.ConfigsPath + \"/ModSettings/ButterLib\", \"Options.json\");", StringComparison.Ordinal);
        int exists = run.IndexOf("bool exists = FileHelper.FileExists(path);", StringComparison.Ordinal);
        int decide = run.IndexOf("if (!SettingsFileCheck.CannotRead(exists, exists ? FileHelper.GetFileContentString(path) : null)) return;", StringComparison.Ordinal);
        int log = run.IndexOf("DiagLog.Log(Tag, $\"Cannot read {path.FileFullPath}: {FileHelper.GetError()}.", StringComparison.Ordinal);
        int box = run.IndexOf("TaleWorlds.Library.Debug.ShowMessageBox(SettingsFileCheck.Text, SettingsFileCheck.Caption, EngineErrorBoxFlags);", StringComparison.Ordinal);
        Assert.IsTrue(guard >= 0, "server guard returns");
        Assert.IsTrue(path > guard && exists > path && decide > exists, "path, exists, then the check that returns when the file reads");
        Assert.IsTrue(log > decide && box > log, "diag.log line (EarlyLog is never flushed here: Main does not load), then the box");

        var entry = Body(source, "internal static void ShowOnceIfUnreadable()");
        int latch = entry.IndexOf("if (System.Threading.Interlocked.Exchange(ref _done, 1) != 0) return;", StringComparison.Ordinal);
        int call = entry.IndexOf("try { Run(); }", StringComparison.Ordinal);
        int caught = entry.IndexOf("catch (Exception ex) { DiagLog.LogCaught(Tag, \"ShowOnceIfUnreadable\", ex); }", StringComparison.Ordinal);
        Assert.IsTrue(latch >= 0 && call > latch && caught > call, "once-per-process latch, then Run, then a catch that logs");
        Assert.IsFalse(entry.Contains("throw"), "a throw here would make the engine fail TAOM.Dependencies itself");
        StringAssert.Contains(source, "[MethodImpl(MethodImplOptions.NoInlining)]\n    private static void Run()");
    }

    private static string Body(string source, string signature)
    {
        int start = source.IndexOf(signature, StringComparison.Ordinal);
        Assert.IsTrue(start >= 0, $"not found: {signature}");
        int open = source.IndexOf('{', start);
        int depth = 0;
        for (int i = open; i < source.Length; i++)
        {
            if (source[i] == '{') depth++;
            else if (source[i] == '}' && --depth == 0) return source.Substring(open, i - open + 1);
        }
        Assert.Fail($"unbalanced braces after {signature}");
        return "";
    }
}
