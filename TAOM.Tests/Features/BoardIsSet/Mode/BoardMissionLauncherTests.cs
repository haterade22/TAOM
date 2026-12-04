using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.BoardIsSet.Mode;

/// <summary>The board's mission is not a friendly one: the engine ends a friendly mission on its Leave key, Tab, and Tab is the board's next-squad key.</summary>
[TestClass]
public class BoardMissionLauncherTests
{
    [TestMethod]
    public void Launch_TheMissionItOpens_IsNotFriendly()
    {
        var source = RepoPaths.StripComments(RepoPaths.Text(RepoPaths.RepoPath("Main", "Features", "BoardIsSet", "Hooks", "BoardMissionLauncher.cs")));
        var open = source.IndexOf("var mission = MissionState.OpenNew(BoardIsSetMission.MissionName", StringComparison.Ordinal);
        var friendly = source.IndexOf("mission.IsFriendlyMission = false;", StringComparison.Ordinal);

        Assert.IsTrue(open >= 0 && friendly > open, "the launcher keeps the mission OpenNew returns and makes it not friendly");
    }
}
