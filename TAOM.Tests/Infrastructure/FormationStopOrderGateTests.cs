using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace TAOM.Tests.Infrastructure;

/// <summary>
/// No TAOM block gives a formation a stop order beside an arrangement or a positioning call. Under a stop order each man's target is his
/// own position (<c>Formation.GetOrderPositionOfUnit</c>, the <c>StandGround</c> case, v1.5.7), so the slots that the arrangement or the
/// positioning lays out are never walked to and the shape never forms. The engine's own orders cancel a stop with a move to the
/// formation's order place first (<c>OrderController.TryCancelStopOrder</c>). SmartCavalry froze its riders this way (#586), and the duel
/// wall of the command trial did it again (#1738 review): docs/reviews/rca-duel-wall-2026-12-04.md.
/// </summary>
[TestClass]
public class FormationStopOrderGateTests
{
    private const string Stop = "MovementOrder.MovementOrderStop";

    /// <summary>The sites that were there when the gate came, each with why it stays. A new entry needs Mike's word (a looser gate).</summary>
    private static readonly Dictionary<string, string> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Client/Features/TroopRoles/Trial/CommandTrialHost.Brace.cs"] =
            "the brace probe holds its line with a stop, which BraceProbeWiringTests pins (\"the line holds\"); whether its Line order forms from another shape is not proved",
    };

    [TestMethod]
    public void NoBlock_GivesAStopOrder_BesideAnArrangementOrAPositioning()
    {
        var repo = RepoPaths.RepoPath();
        var found = RepoPaths.CSharpFiles()
            .Where(f => ShapesAndStops(RepoPaths.StripComments(RepoPaths.Text(f).Replace("\r\n", "\n"))))
            .Select(f => f.Substring(repo.Length).TrimStart('\\', '/').Replace('\\', '/'))
            .ToList();

        var fresh = found.Where(f => !Known.ContainsKey(f)).ToList();
        Assert.AreEqual(0, fresh.Count, "a stop order beside an arrangement or positioning call: the shape never forms; give a move to "
            + "formation.CreateNewOrderWorldPosition(...) first, as OrderController.TryCancelStopOrder does: " + string.Join(", ", fresh));
        var gone = Known.Keys.Where(k => !found.Contains(k, StringComparer.OrdinalIgnoreCase)).ToList();
        Assert.AreEqual(0, gone.Count, "a known site no longer matches: remove it from Known: " + string.Join(", ", gone));
    }

    [TestMethod]
    public void TheScan_FindsAStopBesideAShape_AndNotAStopAlone()
    {
        Assert.IsTrue(ShapesAndStops("void A() { foreach (var f in fs) { f.SetArrangementOrder(x); f.SetMovementOrder(MovementOrder.MovementOrderStop); } }"));
        Assert.IsTrue(ShapesAndStops("void A() { f.SetMovementOrder(MovementOrder.MovementOrderStop); f.SetPositioning(p, d, s); }"));
        Assert.IsFalse(ShapesAndStops("void A() { if (x) { f.SetMovementOrder(MovementOrder.MovementOrderStop); return; } f.SetArrangementOrder(y); }"));
        Assert.IsFalse(ShapesAndStops("void A() { f.SetMovementOrder(MovementOrder.MovementOrderMove(p)); f.SetArrangementOrder(y); }"));
        Assert.IsFalse(ShapesAndStops("void A() { Order(MovementOrder.MovementOrderStop); }"));
    }

    /// <summary>True when the innermost block around any stop order also holds an arrangement or a positioning call.</summary>
    internal static bool ShapesAndStops(string source)
    {
        for (var at = source.IndexOf(Stop, StringComparison.Ordinal); at >= 0; at = source.IndexOf(Stop, at + Stop.Length, StringComparison.Ordinal))
        {
            var block = InnermostBlock(source, at);
            if (block.Contains("SetArrangementOrder(") || block.Contains("SetPositioning("))
                return true;
        }

        return false;
    }

    private static string InnermostBlock(string source, int at)
    {
        int depth = 0, open = -1;
        for (var i = at; i >= 0; i--)
        {
            if (source[i] == '}')
                depth++;
            else if (source[i] == '{' && depth-- == 0)
            {
                open = i;
                break;
            }
        }

        if (open < 0)
            return source;
        depth = 0;
        for (var i = open; i < source.Length; i++)
        {
            if (source[i] == '{')
                depth++;
            else if (source[i] == '}' && --depth == 0)
                return source.Substring(open, i - open + 1);
        }

        return source.Substring(open);
    }
}
