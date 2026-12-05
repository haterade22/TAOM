using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.BoardIsSet.Client;

/// <summary>
/// A panel shown during playback reads what <c>BoardShown</c> keeps, never the rules' live value: the rules hold the end of an order before the field plays it
/// (docs/reviews/rca-board-plates-2026-12-05.md). The band's middle plate and its reading join this list when #1758 moves their side and end to the shown state.
/// </summary>
[TestClass]
public class BoardShownReadGateTests
{
    private static readonly string[] Panels =
    {
        "Client/Features/BoardIsSet/BoardPlateVM.cs",
        "Client/Features/BoardIsSet/BoardBandSideVM.cs",
        "Client/Features/BoardIsSet/BoardFolioVM.cs",
        "Client/Features/BoardIsSet/BoardHudVM.cs",
    };

    private static readonly Regex LiveRead = new(
        @"\bpiece\.(Hp|Nerve|OnBoard|Hex|ShieldLost|Staggered|Guarding|Watching|Effects|LivingFigures|Done|MoveSpent|StrikeBacks|CallSpent|SkirmishSteps)\b|\bmatch\.(ActiveSide|IsOver|CanAct|ActionsLeft|HasActionsLeft|StepsLeft|StepsOf|CallsOf)\b");

    [TestMethod]
    public void PlaybackPanels_ReadNoLiveValueThatBoardShownKeeps()
    {
        var hits = Panels
            .SelectMany(path => File.ReadAllLines(RepoPaths.RepoPath(path.Split('/')))
                .Select((line, i) => (path, line, i))
                .Where(x => LiveRead.IsMatch(x.line))
                .Select(x => $"{x.path}:{x.i + 1}: {x.line.Trim()}"))
            .ToList();

        Assert.AreEqual("", string.Join("\n", hits), "read the value from BoardShown, which changes when the field shows its event");
    }

    [TestMethod]
    public void LiveRead_ALivePieceRead_IsCaught()
    {
        Assert.IsTrue(LiveRead.IsMatch("IsStaggered = piece.Staggered;"));
        Assert.IsTrue(LiveRead.IsMatch("var isTurn = !match.IsOver;"));
        Assert.IsTrue(LiveRead.IsMatch("var answers = piece.StrikeBacks;"));
        Assert.IsTrue(LiveRead.IsMatch("var left = match.ActionsLeft(piece);"));
        Assert.IsTrue(LiveRead.IsMatch("var left = match.CallsOf(BoardSide.West);"));
        Assert.IsFalse(LiveRead.IsMatch("IsStaggered = shown.StaggeredOf(piece);"));
    }
}
