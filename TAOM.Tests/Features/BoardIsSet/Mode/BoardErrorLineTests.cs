using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static TAOM.Tests.Infrastructure.RepoPaths;

namespace TAOM.Tests.Features.BoardIsSet.Mode;

/// <summary>
/// tools/ingame_checks/1721.toml fails a session on an <c>[ERROR] [BoardIsSet]</c> line, so each error the mode logs carries that tag; an error without it
/// would leave a faulted match to read as a clean one.
/// </summary>
[TestClass]
public class BoardErrorLineTests
{
    [TestMethod]
    public void EveryErrorTheModeLogs_CarriesTheTagTheManifestFails()
    {
        StringAssert.Contains(Text(RepoPath("tools", "ingame_checks", "1721.toml")), @"'\[ERROR\] \[BoardIsSet\]'");

        var files = Directory.GetFiles(RepoPath("Main", "Features", "BoardIsSet"), "*.cs", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(RepoPath("Client", "Features", "BoardIsSet"), "*.cs", SearchOption.AllDirectories))
            .Concat(Directory.GetFiles(RepoPath("Main", "Adapters"), "Board*.cs"));
        var calls = files
            .SelectMany(file => Regex.Matches(StripComments(Text(file)), @"LogError\((?<text>[^\r\n]*)").Cast<Match>()
                .Select(call => (File: Path.GetFileName(file), Text: call.Groups["text"].Value)))
            .ToList();

        Assert.IsTrue(calls.Count > 0, "the scan found no error line, so it read the wrong folders");
        foreach (var (file, text) in calls)
            Assert.IsTrue(Regex.IsMatch(text, @"^\$?""\[BoardIsSet\] "), $"{file}: LogError({text}");
    }
}
