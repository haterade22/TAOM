using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace TAOM.Tests.Migration;

/// <summary>
/// `Mission.OnAgentRemoved` loops over every behavior with no catch (v1.5.7 Mission.cs:3011-3014), then clears
/// `MainAgent`, drops the agent from the active list and runs `Agent.OnRemove`. A throw from one TAOM override skips
/// all of that and every later behavior. So each `OnAgentRemoved` override must hold a try block or hand its work to
/// a `Guarded` helper such as `GuardedRemoval.Run`. An override that only parks its work with `RunOrDefer` or catches per listener is on the list
/// below with the reason; a new override fails here until it is guarded or listed.
/// Source-text gate, like the other architecture gates: it reads `Main/**/*.cs`.
/// </summary>
[TestClass]
public class AgentRemovedGuardGateTests
{
    private static readonly Dictionary<string, string> NotTried = new Dictionary<string, string>
    {
        ["BehaviorTreeMissionLogic.cs"] = "NotifyAll catches per listener",
        ["HeroKillCounterMissionLogic.cs"] = "managed identity checks and one atomic add",
        ["CreatureBanditDiagnosticsBehavior.cs"] = "diagnostic capture only, runs behind Ledger.AnyRegistered",
        ["HeroAbilitiesMissionLogic.cs"] = "only parks one call with RunOrDefer",
        ["HeroCombatLogic.cs"] = "reads then parks the work with RunOrDefer",
        ["LongDefeatMissionLogic.cs"] = "host calls are fault-budgeted inside LongDefeatRunHost",
        ["MissionDiagnosticBehavior.cs"] = "only parks one call with RemoveOrDefer",
        ["MountDespawnMissionBehavior.cs"] = "identity reads then RunOrDefer",
        ["RaceAbilitiesMissionLogic.cs"] = "reads then parks the work with RunOrDefer",
    };

    [TestMethod]
    public void EveryOnAgentRemovedOverride_HoldsATryOrDelegatesToGuarded_OrIsListedWithAReason()
    {
        var main = Path.Combine(FindRepoRoot(), "Main");
        var bad = new List<string>();
        var found = 0;
        foreach (var file in Directory.EnumerateFiles(main, "*.cs", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(file);
            foreach (Match m in Regex.Matches(text, @"override\s+void\s+OnAgentRemoved\s*\("))
            {
                found++;
                var body = BodyAfter(text, m.Index + m.Length);
                var name = Path.GetFileName(file);
                var guarded = Regex.IsMatch(body, @"\btry\b|\bGuarded\w*\s*[.(]");
                if (!guarded && !NotTried.ContainsKey(name)) bad.Add(name);
                if (guarded && NotTried.ContainsKey(name)) bad.Add(name + " (now guarded: drop it from the list)");
            }
        }
        Assert.IsTrue(found >= 10, $"only {found} overrides found: the scan is broken");
        Assert.AreEqual(0, bad.Count,
            "OnAgentRemoved override without try or Guarded (Mission.OnAgentRemoved has no catch): " + string.Join(", ", bad));
    }

    private static string BodyAfter(string text, int from)
    {
        var i = from;
        while (i < text.Length && text[i] != '{' && !(text[i] == '=' && i + 1 < text.Length && text[i + 1] == '>')) i++;
        if (i >= text.Length) return "";
        if (text[i] == '=') return text.Substring(i, text.IndexOf(';', i) - i);
        var depth = 0;
        for (var j = i; j < text.Length; j++)
        {
            if (text[j] == '{') depth++;
            else if (text[j] == '}' && --depth == 0) return text.Substring(i, j - i + 1);
        }
        return text.Substring(i);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TAOM.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new FileNotFoundException("TAOM.sln not found walking upward from cwd");
    }
}
