using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.RaceAbilities.Hooks;

// The spark effect hero abilities play on cast is checked against the particle files each module's
// project.mbproj registers (Native's folder also holds two that never load): at run time an unknown name
// only logs a warning and the sparks stay off.

namespace TAOM.Tests.Features.RaceAbilities;

[TestClass]
[TestCategory("LiveInstall")]
public class RaceAbilitiesLiveKeyTests
{
    private const string Modules = @"E:\Steam\steamapps\common\Mount & Blade II Bannerlord\Modules";

    // The modules a TAOM game loads; another mod in the install folder registers nothing for this game.
    private static readonly string[] TaomGameModules =
        { "Native", "SandBoxCore", "SandBox", "CustomBattle", "StoryMode", "TAOM", "TAOM_Map", "LOTRLOME_Armory" };

    [TestMethod]
    public void ShippedBurst_IsAParticleEffectTheGameLoads()
    {
        var files = TaomGameModules.Select(module => Path.Combine(Modules, module))
            .SelectMany(RegisteredParticleFiles).Where(File.Exists).ToArray();
        if (files.Length == 0)
            Assert.Inconclusive("Bannerlord install not found; particle effects cannot be checked here.");
        var declared = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in files)
            foreach (Match m in Regex.Matches(File.ReadAllText(file), @"<effect\b[^>]*?\bname\s*=\s*""([^""]+)""", RegexOptions.Singleline))
                declared.Add(m.Groups[1].Value);

        var burst = RaceAbilityVisuals.BurstEffectName;

        Assert.IsTrue(declared.Contains(burst), $"RaceAbilityVisuals.BurstEffectName '{burst}' is no <effect> in the particle files the game loads");
    }

    // <file ... name="ModuleData/particle_systems_general.xml" type="particle_system" /> rows of a module's project.mbproj.
    private static IEnumerable<string> RegisteredParticleFiles(string module)
    {
        var mbproj = Path.Combine(module, "ModuleData", "project.mbproj");
        if (!File.Exists(mbproj))
            yield break;
        foreach (Match tag in Regex.Matches(File.ReadAllText(mbproj), @"<file\b[^>]*>"))
        {
            var name = Regex.Match(tag.Value, @"\bname\s*=\s*""([^""]+)""");
            if (name.Success && Regex.IsMatch(tag.Value, @"\btype\s*=\s*""particle_system"""))
                yield return Path.Combine(module, name.Groups[1].Value.Replace('/', Path.DirectorySeparatorChar));
        }
    }
}
