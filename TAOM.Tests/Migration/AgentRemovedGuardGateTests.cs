using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace TAOM.Tests.Migration;

/// <summary>
/// `Mission.OnAgentRemoved` loops over every behavior with no catch (v1.5.7 Mission.cs:3011-3014), then clears
/// `MainAgent`, drops the agent from the active list and runs `Agent.OnRemove`. A throw from one TAOM override skips
/// all of that and every later behavior. So the whole body of each `OnAgentRemoved` override (after an optional
/// `base.OnAgentRemoved(...)` call, comments stripped) must be one `GuardedRemoval.Run(...)` call or one try
/// statement with its catch. `RunOrDefer` is no guard: it runs the work inline on the main thread.
/// Source-text gate: it reads `Main/**/*.cs`.
/// </summary>
[TestClass]
public class AgentRemovedGuardGateTests
{
    [TestMethod]
    public void EveryOnAgentRemovedOverride_IsWhollyEnclosedInATryOrGuardedRemovalRun()
    {
        var main = Path.Combine(FindRepoRoot(), "Main");
        var bad = new List<string>();
        var found = 0;
        foreach (var file in Directory.EnumerateFiles(main, "*.cs", SearchOption.AllDirectories))
        {
            var text = StripComments(File.ReadAllText(file));
            foreach (Match m in Regex.Matches(text, @"override\s+void\s+OnAgentRemoved\s*\("))
            {
                found++;
                if (!IsEnclosed(BodyAfter(text, m.Index + m.Length)))
                    bad.Add(Path.GetFileName(file));
            }
        }
        Assert.IsTrue(found >= 10, $"only {found} overrides found: the scan is broken");
        Assert.AreEqual(0, bad.Count,
            "OnAgentRemoved body not wholly in one try or GuardedRemoval.Run (Mission.OnAgentRemoved has no catch): "
            + string.Join(", ", bad));
    }

    [TestMethod]
    public void TheEnclosureRule_RejectsAPartlyWrappedBody()
    {
        Assert.IsTrue(IsEnclosed("{ base.OnAgentRemoved(a); GuardedRemoval.Run(\"F\", \"S\", () => { x(); }); }"));
        Assert.IsTrue(IsEnclosed("{ try { x(); } catch (Exception ex) { y(ex); } }"));
        Assert.IsTrue(IsEnclosed("=> TAOM.Core.Logging.GuardedRemoval.Run(\"F\", \"S\", () => { x(); });"));
        Assert.IsFalse(IsEnclosed("{ Guarded(() => a()); b(); }"));
        Assert.IsFalse(IsEnclosed("{ try { x(); } catch (Exception) { } z(); }"));
        Assert.IsFalse(IsEnclosed("{ z(); try { x(); } catch (Exception) { } }"));
        Assert.IsFalse(IsEnclosed("=> Drop(\"site\", agent);"));
    }

    [TestMethod]
    public void TheEnclosureRule_RequiresAnUnfilteredExceptionCatch()
    {
        Assert.IsTrue(IsEnclosed("{ try { x(); } catch { y(); } }"));
        Assert.IsTrue(IsEnclosed("{ try { x(); } catch (System.Exception ex) { y(ex); } }"));
        Assert.IsTrue(IsEnclosed("{ try { x(); } catch (InvalidOperationException) { } catch (Exception ex) { y(ex); } finally { z(); } }"));
        Assert.IsFalse(IsEnclosed("{ try { x(); } finally { y(); } }"));
        Assert.IsFalse(IsEnclosed("{ try { x(); } catch (InvalidOperationException ex) { y(ex); } }"));
        Assert.IsFalse(IsEnclosed("{ try { x(); } catch (Exception ex) when (ok) { y(ex); } }"));
        Assert.IsFalse(IsEnclosed("{ try { x(); } catch (Exception ex) when (IsOk(ex)) { y(ex); } }"));
    }

    private static bool IsEnclosed(string body)
    {
        var s = body.Trim();
        if (s.StartsWith("{"))
            s = s.Substring(1, s.Length - 2).Trim();
        else if (s.StartsWith("=>"))
            s = s.Substring(2).Trim().TrimEnd(';').Trim() + ";";
        s = Regex.Replace(s, @"^base\.OnAgentRemoved\([^;]*\)\s*;\s*", "");
        var run = Regex.Match(s, @"^(TAOM\.Core\.Logging\.)?GuardedRemoval\.Run\s*\(");
        if (run.Success)
        {
            var close = MatchClose(s, run.Length - 1);
            return close > 0 && s.Substring(close + 1).Trim() == ";";
        }
        if (!Regex.IsMatch(s, @"^try\s*\{")) return false;
        var i = MatchClose(s, s.IndexOf('{'));
        var sawCatchAll = false;
        while (i > 0)
        {
            var kw = Regex.Match(s.Substring(i + 1), @"^\s*(catch|finally)\b");
            if (!kw.Success) break;
            var pos = i + 1 + kw.Length;
            if (kw.Groups[1].Value == "finally")
            {
                var brace = Regex.Match(s.Substring(pos), @"^\s*\{");
                if (!brace.Success) return false;
                i = MatchClose(s, pos + brace.Length - 1);
                continue;
            }
            var spec = "";
            var openParen = Regex.Match(s.Substring(pos), @"^\s*\(");
            if (openParen.Success)
            {
                var closeParen = MatchClose(s, pos + openParen.Length - 1);
                if (closeParen < 0) return false;
                spec = s.Substring(pos + openParen.Length, closeParen - (pos + openParen.Length)).Trim();
                pos = closeParen + 1;
            }
            var filtered = false;
            var whenClause = Regex.Match(s.Substring(pos), @"^\s*when\s*\(");
            if (whenClause.Success)
            {
                var closeWhen = MatchClose(s, pos + whenClause.Length - 1);
                if (closeWhen < 0) return false;
                filtered = true;
                pos = closeWhen + 1;
            }
            var catchBrace = Regex.Match(s.Substring(pos), @"^\s*\{");
            if (!catchBrace.Success) return false;
            if (!filtered && (spec.Length == 0 || Regex.IsMatch(spec, @"^(global::)?(System\.)?Exception(\s+@?[A-Za-z_]\w*)?$")))
                sawCatchAll = true;
            i = MatchClose(s, pos + catchBrace.Length - 1);
        }
        return sawCatchAll && i > 0 && s.Substring(i + 1).Trim().Length == 0;
    }

    private static int MatchClose(string s, int open)
    {
        char o = s[open], c = o == '(' ? ')' : '}';
        var depth = 0;
        for (var j = open; j < s.Length; j++)
        {
            if (s[j] == o) depth++;
            else if (s[j] == c && --depth == 0) return j;
        }
        return -1;
    }

    private static string BodyAfter(string text, int from)
    {
        var i = from;
        while (i < text.Length && text[i] != '{' && !(text[i] == '=' && i + 1 < text.Length && text[i + 1] == '>')) i++;
        if (i >= text.Length) return "";
        if (text[i] == '{') return text.Substring(i, MatchClose(text, i) - i + 1);
        var depth = 0;
        for (var j = i + 2; j < text.Length; j++)
        {
            if (text[j] == '(' || text[j] == '{') depth++;
            else if (text[j] == ')' || text[j] == '}') depth--;
            else if (text[j] == ';' && depth == 0) return text.Substring(i, j - i + 1);
        }
        return text.Substring(i);
    }

    private static string StripComments(string text) =>
        Regex.Replace(text, @"/\*.*?\*/|//[^\r\n]*", "", RegexOptions.Singleline);

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TAOM.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new FileNotFoundException("TAOM.sln not found walking upward from cwd");
    }
}
