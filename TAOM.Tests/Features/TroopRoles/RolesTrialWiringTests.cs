using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Infrastructure;

// The roles step of the command trial (#1649) reads the live counts through the mission logic, the same gathering the mission end uses.
// The gathering needs an engine mission, so these pin the wiring in source text: the decision (the pass rule) is RolesTrialRulesTests'.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class RolesTrialWiringTests
{
    private const string LogicPath = "Main/Features/TroopRoles/Hooks/TroopRolesMissionLogic.cs";
    private const string EndPath = "Main/Features/TroopRoles/Hooks/TroopRoleMissionEnd.cs";
    private const string HostPath = "Client/Features/TroopRoles/Trial/CommandTrialHost.Roles.cs";
    private const string RunPath = "Client/Features/SeatOfSeeing/Trial/CommandTrialRun.cs";

    [TestMethod]
    public void MissionLogic_GivesTheTrialTheCountsSoFar_TheWayTheMissionEndGathersThem()
    {
        var logic = RepoPaths.ReadSource(LogicPath, stripComments: true);

        StringAssert.Contains(logic, "internal bool IsLive => _runtime.Live;");
        StringAssert.Contains(logic, "internal TroopRoleSnapshot ReadSnapshot() => TroopRoleMissionEnd.Read(_runtime, _pulse, _lastLiveTick - _liveFrom);");
    }

    [TestMethod]
    public void MissionEnd_WritesTheLinesFromTheSameGathering_TheTrialReads()
    {
        var end = RepoPaths.ReadSource(EndPath, stripComments: true);

        StringAssert.Contains(end, "internal static TroopRoleSnapshot Read(TroopRoleRuntime runtime, AuraPulse pulse, double liveSeconds)");
        StringAssert.Contains(end, "var snapshot = Read(runtime, pulse, liveSeconds);");
        StringAssert.Contains(end, "TroopRoleChecks.AtMissionEnd(log, runtime.Telemetry.MissionKey, runtime.Live, snapshot, SlotName);");
    }

    [TestMethod]
    public void TheHost_ReadsTheLogicOfTheMission_AndAnAbsentLogicIsNotLive()
    {
        var host = RepoPaths.ReadSource(HostPath, stripComments: true);

        StringAssert.Contains(host, "_mission.GetMissionBehavior<TroopRolesMissionLogic>()");
        StringAssert.Contains(host, "logic.ReadSnapshot()");
        StringAssert.Contains(host, "new RolesReading(false, new TroopRoleSnapshot())");
    }

    [TestMethod]
    public void TheHost_ReadsThePlayersTeamRatioFromTheBoard_AndWritesNothingToIt()
    {
        var host = RepoPaths.ReadSource(HostPath, stripComments: true);

        StringAssert.Contains(host, "runtime.Board.RatioOf(team.TeamIndex)");
        StringAssert.Contains(host, "_mission.PlayerTeam");
        foreach (var write in new[] { ".Publish(", ".MarkLeaderDead(", ".ApplyPending(", ".EndTick(", ".Clear(" })
            Assert.IsFalse(host.Contains(write), "the trial reads the board and never writes it: " + write);
    }

    [TestMethod]
    public void TheBoardsRatioRead_IsTheReadersOwn_NotAWriter()
    {
        var board = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TeamBattleBoard.cs", stripComments: true);

        StringAssert.Contains(board, "public float RatioOf(int teamIndex) => Read(teamIndex).Ratio;");
    }

    [TestMethod]
    public void TheRun_SetsTheRolesSwitchAtArm_AndClearsItAtCloseAndReset()
    {
        var run = RepoPaths.ReadSource(RunPath, stripComments: true);

        StringAssert.Contains(run, "TroopRoleSettingsProvider.TrialOn = RolesTrialRows.NamedIn(options.Steps) && !TroopRoleSettingsProvider.TrialOff;");
        StringAssert.Contains(run, "internal static void Close()");
        Assert.AreEqual(2, System.Text.RegularExpressions.Regex.Matches(run, @"TroopRoleSettingsProvider\.TrialOn = false;").Count, "Close and Reset");
    }

    [TestMethod]
    public void TheLauncher_OpensEachSideWithTheCultureOfTheStepList()
    {
        var launcher = RepoPaths.ReadSource("Client/Features/SeatOfSeeing/Trial/CommandTrialLauncher.cs", stripComments: true);

        StringAssert.Contains(launcher, "GetObject<BasicCultureObject>(SeatTrialRoster.PlayerCultureFor(_options.Steps))");
        StringAssert.Contains(launcher, "GetObject<BasicCultureObject>(SeatTrialRoster.EnemyCultureFor(_options.Steps))");
        StringAssert.Contains(launcher, "SeatTrialRoster.Missing(");
    }

    [TestMethod]
    public void TheHostsRoleCount_DelegatesToTheStaminaCountOfLiveSoldiers()
    {
        var host = RepoPaths.ReadSource(HostPath, stripComments: true);

        StringAssert.Contains(host, "public int CountRoleSoldiers(bool enemies) => CountStaminaSoldiers(enemies);");
    }
}
