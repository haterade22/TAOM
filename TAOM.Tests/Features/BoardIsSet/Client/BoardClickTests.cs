using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Client.Features.BoardIsSet;
using TAOM.Core.Logging;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.BoardIsSet.Client;

/// <summary>A click on the panel that faults costs only that click: nothing reaches Gauntlet's dispatch, and the log has the fault.</summary>
[TestClass]
public class BoardClickTests
{
    /// <summary>
    /// The commands that only flip a setting of the view: a panel shown or hidden, or the next pace from a fixed list. Every other command does work and goes
    /// through <see cref="BoardClick"/>.
    /// </summary>
    private static readonly string[] OnlyShows = { "ExecuteSpeed", "ExecuteLog", "ExecuteDetails", "ExecuteFoot", "ExecuteShooters", "ExecuteRiders" };

    [TestMethod]
    public void Safely_AClickThatThrows_IsLoggedAndGoesNoFurther()
    {
        var logger = Substitute.For<IModLogger>();

        BoardClick.Safely(logger, "the end-turn button", () => throw new InvalidOperationException("no match"));

        logger.Received(1).LogError(Arg.Is<string>(line => line.StartsWith("[BoardIsSet] the end-turn button failed: ") && line.Contains("no match")));
    }

    [TestMethod]
    public void Safely_AClickThatWorks_RunsOnceAndLogsNothing()
    {
        var logger = Substitute.For<IModLogger>();
        var runs = 0;

        BoardClick.Safely(logger, "the next button", () => runs++);

        Assert.AreEqual(1, runs);
        logger.DidNotReceiveWithAnyArgs().LogError(default!);
    }

    /// <summary>
    /// The wiring: each command of a view model of the folder that does work runs inside the guard, and each command the panel's prefab binds is one of them, so a
    /// new command, view model or binding is judged here.
    /// </summary>
    [TestMethod]
    public void EveryCommandThatDoesWork_RunsInsideTheGuard()
    {
        var commands = Directory.GetFiles(RepoPaths.RepoPath("Client", "Features", "BoardIsSet"), "*VM.cs")
            .SelectMany(path => Regex.Matches(RepoPaths.StripComments(RepoPaths.Text(path)), @"public void (\w+)\([^)]*\)\s*(=>\s*[^;]*;|\{)").Cast<Match>()
                .Select(m => (File: Path.GetFileName(path), Name: m.Groups[1].Value, Body: m.Groups[2].Value)))
            .ToList();
        var bound = Directory.GetFiles(RepoPaths.RepoPath("Main", "_Module", "GUI", "PreFabs", "BoardIsSet"), "*.xml")
            .SelectMany(path => Regex.Matches(RepoPaths.Text(path), "Command\\.\\w+=\"(\\w+)\"").Cast<Match>().Select(m => m.Groups[1].Value))
            .Distinct()
            .ToList();
        Assert.IsTrue(bound.Count > 0, "the prefab binds no command, so the scan reads the wrong folder");

        foreach (var name in bound)
            Assert.IsTrue(commands.Any(c => c.Name == name), $"the prefab binds {name}, which no view model of the folder declares as a public void method");

        foreach (var (file, name, body) in commands.Where(c => c.Name.StartsWith("Execute", StringComparison.Ordinal) && !OnlyShows.Contains(c.Name)))
        {
            var guarded = body.Contains("BoardClick.Safely(") || (file == "BoardOfferVM.cs" && body.Contains("_take(") && TakeIsGuarded());
            Assert.IsTrue(guarded, $"{file}: {name} does work outside BoardClick.Safely");
        }
    }

    /// <summary>An offer's click hands its troop to the muster, whose exchange runs inside the guard.</summary>
    private static bool TakeIsGuarded() =>
        RepoPaths.StripComments(RepoPaths.Text(RepoPaths.RepoPath("Client", "Features", "BoardIsSet", "BoardMusterVM.cs")))
            .Contains("private void Take(int pieceId, PieceStats next) => BoardClick.Safely(");
}
