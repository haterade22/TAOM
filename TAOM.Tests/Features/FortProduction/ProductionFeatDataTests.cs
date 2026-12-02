using System.IO;
using System.Linq;
using System.Xml.Linq;
using System.Xml.Xsl;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Core;

namespace TAOM.Tests.Features.FortProduction;

[TestClass]
public class ProductionFeatDataTests
{
    private static string ModuleData() => CultureDataFixture.ModuleDataPath();

    private static string[] FeatIds(XDocument doc, string cultureId) =>
        doc.Descendants("Culture")
            .Where(c => c.Attribute("id")?.Value == cultureId)
            .SelectMany(c => c.Elements("cultural_feats").Elements("feat"))
            .Select(f => f.Attribute("id")!.Value)
            .ToArray();

    [TestMethod]
    [DataRow("gondor", "taom_gondor_food_production")]
    [DataRow("isengard", "taom_isengard_war_production")]
    [DataRow("mordor", "taom_mordor_food_war_production")]
    public void TaomCultureXml_CarriesTheProductionFeat(string cultureId, string featId)
    {
        var doc = XDocument.Load(Path.Combine(ModuleData(), "taom_spcultures.xml"));

        CollectionAssert.Contains(FeatIds(doc, cultureId), featId);
    }

    [TestMethod]
    public void TaomCultureXml_NoLongerCarriesTheNurnFarmlandsGrainFeat()
    {
        var text = File.ReadAllText(Path.Combine(ModuleData(), "taom_spcultures.xml"));

        Assert.IsFalse(text.Contains("taom_mordor_grain_production"));
    }

    [TestMethod]
    public void RohanTransform_EmitsTheHorseFeat_AndKhuzaitKeepsItsVanillaAnimalFeat()
    {
        var transform = CompiledXslt.Get(Path.Combine(ModuleData(), "spcultures.xslt"), XsltLoadStyle.FrameworkDefaults);
        var input = new XDocument(new XElement("SPCultures",
            new XElement("Culture", new XAttribute("id", "vlandia"),
                new XElement("cultural_feats", new XElement("feat", new XAttribute("id", "vlandia_cavalry_cost")))),
            new XElement("Culture", new XAttribute("id", "khuzait"),
                new XElement("cultural_feats", new XElement("feat", new XAttribute("id", "khuzait_increased_animal_production"))))));

        var output = new XDocument();
        using (var writer = output.CreateWriter())
            transform.Transform(input.CreateReader(), null, writer);

        CollectionAssert.Contains(FeatIds(output, "vlandia"), "taom_rohan_horse_production");
        CollectionAssert.Contains(FeatIds(output, "khuzait"), "khuzait_increased_animal_production");
    }
}
