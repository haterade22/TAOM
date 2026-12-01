using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static TAOM.Tests.Infrastructure.RepoPaths;

namespace TAOM.Tests.Features.FactionUI;

/// <summary>
/// #1671 deep review, UI2 and UI3. The two columns of the faction screen scroll: choosing a kingdom puts both back at the top, and the left column
/// stops above the Home button. Read from the prefab and the widget source, because the widgets need a running screen.
/// </summary>
[TestClass]
public class FactionScreenColumnTests
{
    private const string PrefabPath = "Main/_Module/GUI/PreFabs/FactionUI/TAOMFactionScreen.xml";
    private const string WidgetsPath = "Main/Features/FactionUI/UI/FactionScreenWidgets.cs";
    private const string VmPath = "Main/Features/FactionUI/UI/FactionScreen/FactionScreenVM.cs";

    private static string ResetMethodBody()
    {
        var source = ReadSource(WidgetsPath, stripComments: true);
        var match = Regex.Match(source, @"public void ResetColumnsToTop\(\)\s*\{(?<body>.*?)\n    \}", RegexOptions.Singleline);
        Assert.IsTrue(match.Success, "FactionScreenWidgets has no ResetColumnsToTop method");
        return match.Groups["body"].Value;
    }

    [TestMethod]
    public void ResetColumnsToTop_NamesEveryScrollablePanelOfTheScreen()
    {
        var root = XDocument.Parse(ReadSource(PrefabPath)).Root!;
        var ids = root.Descendants("ScrollablePanel").Select(e => (string?)e.Attribute("Id")).ToList();
        var source = ReadSource(WidgetsPath, stripComments: true);
        var declaration = System.Text.RegularExpressions.Regex.Match(source, @"ColumnScrollIds\s*=\s*\{(?<ids>[^}]*)\}");
        Assert.IsTrue(declaration.Success, "the widgets class declares ColumnScrollIds");
        var declared = declaration.Groups["ids"].Value;
        StringAssert.Contains(ResetMethodBody(), "ColumnScrollIds", "the method walks the list of column ids");

        Assert.IsTrue(ids.Count >= 2, "the screen has a left and a right scrolling column");
        foreach (var id in ids)
        {
            Assert.IsNotNull(id, "a ScrollablePanel with no Id cannot be reset");
            StringAssert.Contains(declared, "\"" + id + "\"", id + " is not in ColumnScrollIds, so it is not put back at the top when a kingdom is chosen");
        }
    }

    [TestMethod]
    public void SelectFaction_PutsBothColumnsBackAtTheTop()
    {
        var vm = ReadSource(VmPath, stripComments: true);

        StringAssert.Contains(vm, "_services.Widgets.ResetColumnsToTop();");
        Assert.IsFalse(vm.Contains("ResetRightColumnToTop"), "the old name reset one column only");
    }

    [TestMethod]
    public void LeftColumn_StopsAboveTheHomeButton()
    {
        var root = XDocument.Parse(ReadSource(PrefabPath)).Root!;
        var scroll = root.Descendants("ScrollablePanel").First(e => (string?)e.Attribute("Id") == "LeftColumnScroll");
        var column = scroll.Parent!.Parent!;

        Assert.AreEqual("128", (string?)column.Attribute("MarginBottom"), "the Home button reaches 120 px up from the bottom edge");
        Assert.AreEqual("322", (string?)column.Attribute("MarginTop"));
    }
}
