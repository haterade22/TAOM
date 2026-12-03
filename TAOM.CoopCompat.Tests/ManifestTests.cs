using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace TAOM.CoopCompat.Tests;

[TestClass]
public class ManifestTests
{
    private static XElement Root(string path) => XDocument.Load(RepoFiles.Path(path)).Root!;

    private static string? Value(XElement parent, string element) =>
        (string?)parent.Element(element)?.Attribute("value");

    [TestMethod]
    public void IdAndName_AreTaomCoopCompat()
    {
        var root = Root("CoopCompat/_Module/SubModule.xml");

        Assert.AreEqual("TAOM.CoopCompat", Value(root, "Id"));
        Assert.AreEqual("TAOM.CoopCompat", Value(root, "Name"));
    }

    [TestMethod]
    public void SubModule_HasNoTagsAndNamesItsClassAndDll()
    {
        var subs = Root("CoopCompat/_Module/SubModule.xml").Element("SubModules")!.Elements("SubModule").ToList();

        Assert.AreEqual(1, subs.Count);
        Assert.IsNull(subs[0].Element("Tags"), "An untagged submodule loads on a client and on a dedicated server.");
        var type = typeof(CoopCompatSubModule);
        Assert.AreEqual(type.FullName, Value(subs[0], "SubModuleClassType"));
        Assert.AreEqual(type.Assembly.GetName().Name + ".dll", Value(subs[0], "DLLName"));
    }

    [TestMethod]
    public void DependedModules_NameTaomAndCoop()
    {
        var root = Root("CoopCompat/_Module/SubModule.xml");

        var ids = root.Element("DependedModules")!.Elements("DependedModule")
            .Select(e => (string?)e.Attribute("Id")).ToList();
        CollectionAssert.AreEqual(
            new[] { "TAOM.Dependencies", "Native", "SandBoxCore", "Sandbox", "TAOM", "Coop" }, ids);

        var metadata = root.Element("DependedModuleMetadatas")!.Elements("DependedModuleMetadata")
            .ToDictionary(e => (string)e.Attribute("id")!, e => (string?)e.Attribute("order"));
        Assert.AreEqual("LoadBeforeThis", metadata["TAOM"]);
        Assert.AreEqual("LoadBeforeThis", metadata["Coop"]);
    }

    /// <summary>
    /// The co-op tools take the Coop version from this manifest (external-mod-couplings.md, "The TAOM co-op tools"). The
    /// public and the supporters can run TAOM builds with different Coops, so a wrong value sends players to the wrong Coop.
    /// </summary>
    [TestMethod]
    public void CoopMetadata_NamesTheCoopThisBuildIsCompiledAgainst()
    {
        var named = NamedCoop();
        StringAssert.Matches(named, new Regex(@"^v\d+(\.\d+){1,3}$"), "The tools read a plain version only.");

        var bin = typeof(ManifestTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(a => a.Key == "CoopBinDir").Value!;
        var coop = Path.Combine(bin, "..", "..", "SubModule.xml");
        if (!File.Exists(coop))
            Assert.Inconclusive("The Coop at " + bin + " has no SubModule.xml, so its version is not known.");

        Assert.AreEqual(Value(XDocument.Load(coop).Root!, "Version"), named,
            "TAOM.CoopCompat is compiled against the Coop at " + bin + ". Either put that version in CoopCompat/_Module/SubModule.xml, "
            + "or set CoopBinDir to the Coop this TAOM ships for.");
    }

    /// <summary>The README ships in the module, so its download steps must lead to the same Coop. It names no TAOM version,
    /// because it would be out of date at the next release.</summary>
    [TestMethod]
    public void Readme_NamesTheManifestsCoopAndNoTaomVersion()
    {
        var text = File.ReadAllText(RepoFiles.Path("CoopCompat/_Module/README.txt"));

        var coops = Regex.Matches(text, @"\bv0(\.\d+)+").Cast<Match>().Select(m => m.Value).Distinct().ToList();
        CollectionAssert.AreEqual(new[] { NamedCoop() }, coops);
        Assert.AreEqual("", Regex.Match(text, @"\bv2\.0\.\d+").Value, "The README names a TAOM version.");
    }

    private static string? NamedCoop() =>
        (string?)Root("CoopCompat/_Module/SubModule.xml").Descendants("DependedModuleMetadata")
            .Single(e => (string?)e.Attribute("id") == "Coop").Attribute("version");
}
