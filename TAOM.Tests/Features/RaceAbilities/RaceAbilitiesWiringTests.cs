using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.RaceAbilities;
using TAOM.Features.RaceAbilities.Hooks;
using TAOM.Tests.Infrastructure;

// The shared combat-effect hooks reach the engine through six models owned by three other features, in both
// the campaign and Custom Battle. Nothing fails at build time if a model loses its call, so each call site
// is pinned here, with the module's registration and mission-end cleanup.

namespace TAOM.Tests.Features.RaceAbilities;

[TestClass]
public class RaceAbilitiesWiringTests
{
    private static void AssertCalls(string path, params string[] calls)
    {
        var source = RepoPaths.ReadSource(path, stripComments: true);
        foreach (var call in calls)
            StringAssert.Contains(source, call, $"{path} must call {call}");
    }

    [TestMethod]
    public void StatModels_ApplyTheStatsAndResistances_InBothModes()
    {
        var calls = new[]
        {
            "RaceAbilityHooks.ApplyStats(agent, agentDrivenProperties)",
            "RaceAbilityHooks.KnockDownResistance(agent, base.GetKnockDownResistance(agent, strikeType))",
            "RaceAbilityHooks.KnockBackResistance(agent, base.GetKnockBackResistance(agent))",
            "RaceAbilityHooks.DismountResistance(agent, base.GetDismountResistance(agent))",
        };
        AssertCalls("Main/Features/CareerSystem/Models/TaomAgentStatCalculateModel.cs", calls);
        AssertCalls("Main/Features/CultureDoctrine/Models/TaomCustomBattleAgentStatCalculateModel.cs", calls);
    }

    [TestMethod]
    public void DamageModels_CarryEveryCombatHook_InBothModes()
    {
        var calls = new[]
        {
            "RaceAbilityHooks.ReduceDamage(in attackInformation, in collisionData,",
            "RaceAbilityHooks.AmplifyDamage(in attackInformation, in collisionData,",
            "RaceAbilityHooks.ShrugsOff(victimAgent)",
        };
        AssertCalls("Main/Features/CombatMechanics/Models/TaomCombatMechanicsModel.cs", calls);
        AssertCalls("Main/Features/CombatMechanics/Models/TaomCustomBattleDamageModel.cs", calls);
    }

    [TestMethod]
    public void MoraleModels_HoldTheNerveOfALiveFloor_InBothModes()
    {
        AssertCalls("Main/Features/CultureDoctrine/Models/TaomBattleMoraleModel.cs", "!RaceAbilityHooks.HoldsNerve(agent)");
        AssertCalls("Main/Features/CultureDoctrine/Models/TaomCustomBattleMoraleModel.cs", "!RaceAbilityHooks.HoldsNerve(agent)");
    }

    [TestMethod]
    public void Module_IsListed_AndAddsNoMissionBehavior()
    {
        Assert.AreEqual(1, FeatureModules.All.OfType<RaceAbilitiesModule>().Count());

        Assert.AreEqual(0, new RaceAbilitiesModule().MissionBehaviors.Count);
    }

    // Building the runtime builds its engine-facing parts, which hold engine lists: on hosted CI's reference
    // assemblies their constructors throw (tests.md "Test categories").
    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Module_RegistersARuntimeTheContainerCanBuild_AsOneInstance()
    {
        using var container = new Container();
        container.RegisterInstance(Substitute.For<IModLogger>());

        new RaceAbilitiesModule().RegisterServices(container);

        var runtime = container.Resolve<RaceAbilityRuntime>();
        Assert.IsNotNull(runtime);
        Assert.AreSame(runtime, container.Resolve<RaceAbilityRuntime>());
        Assert.AreSame(runtime.Service, container.Resolve<RaceAbilityService>());
    }

    [TestMethod]
    public void RuntimeClear_EmptiesEveryEngineFacingPart()
    {
        // Their buffers hold agents, and through their teams the ended mission, until cleared.
        AssertCalls("Main/Features/RaceAbilities/Hooks/RaceAbilityRuntime.cs",
            "Sensor.Clear();", "Visuals.Clear();");
        AssertCalls("Main/Features/HeroAbilities/Hooks/HeroAbilityHost.cs", "_runtime.RaceAbilities.Clear();");
    }

    [TestMethod]
    public void Visuals_RunOnlyFromMainThreadSteps()
    {
        // The outline and the sparks never run off the main thread (#634). In Main/Features only the runtime, the caster
        // and the host may call them, each on the main thread.
        AssertCalls("Main/Features/HeroAbilities/Hooks/HeroAbilityCaster.cs", "visuals.Burst(hero);", "visuals.Outline(hero, glow);");
        AssertCalls("Main/Features/HeroAbilities/Hooks/HeroAbilityHost.cs", "_runtime.RaceAbilities.Visuals.Outline(");

        var allowed = new System.Collections.Generic.Dictionary<string, string[]>
        {
            ["RaceAbilityRuntime.cs"] = new[] { "Clear" },
            ["HeroAbilityCaster.cs"] = new[] { "Burst", "Outline" },
            ["HeroAbilityHost.cs"] = new[] { "Outline" },
        };
        var call = new Regex(@"\b[Vv]isuals\.(Burst|Outline|Clear)\(");
        var root = RepoPaths.RepoPath("Main", "Features");
        foreach (var file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            foreach (Match match in call.Matches(RepoPaths.StripComments(File.ReadAllText(file))))
            {
                var name = Path.GetFileName(file);
                Assert.IsTrue(allowed.TryGetValue(name, out var calls) && calls.Contains(match.Groups[1].Value),
                    $"{name} must not call Visuals.{match.Groups[1].Value}");
            }
    }

    [TestMethod]
    public void Visuals_GuardEveryHandle_BeforeANativeWrite()
    {
        // The engine's outline setters check nothing, so a deleted or recycled handle's visuals fault natively.
        // One write site, Paint, behind vanilla's own guard (not deleted, valid visuals) plus slot identity (#592);
        // and the mission-end Clear makes no native call, because the agents are being torn down.
        var source = RepoPaths.ReadSource("Main/Features/RaceAbilities/Hooks/RaceAbilityVisuals.cs", stripComments: true);

        Assert.AreEqual(1, Regex.Matches(source, @"SetContourColor\(").Count, "one outline write site");
        Assert.AreEqual(1, Regex.Matches(source, @"CreateBurstParticle\(").Count, "one burst site");
        var paint = Body(source, "private static void Paint(");
        var write = paint.IndexOf("SetContourColor(", System.StringComparison.Ordinal);
        Assert.IsTrue(write >= 0, "Paint must make the outline write");
        foreach (var guard in new[] { "AgentSlotIdentity.IsCurrentOccupant(agent)", "AgentState.Deleted", ".IsValid()" })
        {
            var at = paint.IndexOf(guard, System.StringComparison.Ordinal);
            Assert.IsTrue(at >= 0 && at < write, "Paint must check " + guard + " before the write");
        }
        StringAssert.Contains(source, "MissionThreadGuard.NoteCall(");
        Assert.IsFalse(Body(source, "public void Clear()").Contains("Paint("), "Clear must make no native call");
    }

    // The block body of the member whose declaration starts with the signature, braces matched.
    private static string Body(string source, string signature)
    {
        var start = source.IndexOf(signature, System.StringComparison.Ordinal);
        Assert.IsTrue(start >= 0, "not found: " + signature);
        var open = source.IndexOf('{', start);
        var depth = 0;
        for (var i = open; i < source.Length; i++)
        {
            depth += source[i] == '{' ? 1 : source[i] == '}' ? -1 : 0;
            if (depth == 0)
                return source.Substring(open, i - open + 1);
        }
        Assert.Fail("unbalanced braces after " + signature);
        return "";
    }
}
