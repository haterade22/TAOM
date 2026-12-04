using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.CareerSystem.Hooks.Patch27_CareerSystem;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors.AiBehaviors;
using TaleWorlds.CampaignSystem.Party;

namespace TAOM.Tests.Features.CareerSystem;

/// <summary>
/// #614: the career StealthBonus postfix on AiEngagePartyBehavior.AiHourlyTick. Pins the seam in the installed engine
/// (the private (MobileParty, PartyThinkParams) tick, its parameter name, its GoAroundParty scores), that the
/// Patch27_CareerSystem category attaches exactly this postfix and the JIT accepts it, and the check line's format.
/// </summary>
[TestClass]
public class StealthHuntBindingTests
{
    private const string Category = "Patch27_CareerSystem";
    private static bool _gameLoaded;

    [ClassInitialize]
    public static void Init(TestContext _) => _gameLoaded = GameAssemblies.EnsureLoaded();

    private static MethodInfo? Tick() =>
        AccessTools.Method(typeof(AiEngagePartyBehavior), "AiHourlyTick", new[] { typeof(MobileParty), typeof(PartyThinkParams) });

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void Target_ResolvesWithTheThinkParamsNamedP_InInstalledEngine()
    {
        if (!_gameLoaded) Assert.Inconclusive("Game assemblies unavailable.");

        var tick = Tick();

        Assert.IsNotNull(tick, "AiEngagePartyBehavior.AiHourlyTick(MobileParty, PartyThinkParams) did not resolve.");
        Assert.AreEqual("p", tick!.GetParameters()[1].Name, "Harmony binds the postfix's 'p' by name");
        Assert.AreEqual("p", typeof(AiEngagePartyBehavior_AiHourlyTick_Stealth_Patch).GetMethod("Postfix")!.GetParameters()[0].Name);
    }

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void AiHourlyTick_StillAddsGoAroundPartyScores_InInstalledEngine()
    {
        if (!_gameLoaded) Assert.Inconclusive("Game assemblies unavailable.");

        var il = PatchProcessor.GetOriginalInstructions(Tick()!).ToList();

        Assert.IsTrue(il.Any(ci => ci.operand is MethodInfo mi && mi.Name == nameof(PartyThinkParams.AddBehaviorScore)),
            "AiHourlyTick no longer adds behaviour scores: the #614 postfix would be inert.");
        Assert.IsTrue(il.Any(ci => ci.opcode.Name.StartsWith("ldc.i4") && ci.operand is not null && System.Convert.ToInt32(ci.operand) == (int)AiBehavior.GoAroundParty)
                      || il.Any(ci => ci.opcode.Name == "ldc.i4." + (int)AiBehavior.GoAroundParty),
            "AiHourlyTick no longer loads AiBehavior.GoAroundParty.");
    }

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void PatchCategory_AppliedToTheInstalledEngine_AttachesThisPostfixAndTheJitAccepts()
    {
        if (!_gameLoaded) Assert.Inconclusive("Game assemblies unavailable.");
        const string id = "taom.tests.careersystem.stealthhunt";
        var tick = Tick();
        Assert.IsNotNull(tick);
        var harmony = new Harmony(id);
        try
        {
            PatchCategoryIndex.Build(typeof(AiEngagePartyBehavior_AiHourlyTick_Stealth_Patch).Assembly).Apply(harmony, Category);
            var info = Harmony.GetPatchInfo(tick);
            Assert.IsNotNull(info, "applying the category patched nothing: the class is not in it");
            var postfixes = info!.Postfixes.Where(p => p.owner == id).ToList();
            Assert.AreEqual(1, postfixes.Count, "exactly one postfix is attached");
            Assert.AreEqual(typeof(AiEngagePartyBehavior_AiHourlyTick_Stealth_Patch), postfixes[0].PatchMethod.DeclaringType);
            Assert.AreEqual(0, info.Prefixes.Count(p => p.owner == id), "no prefix is attached");
            RuntimeHelpers.PrepareMethod(tick!.MethodHandle);
        }
        finally
        {
            harmony.UnpatchAll(id);
        }
    }

    [TestMethod]
    public void Postfix_ScalesOnlyHuntScoresForAPartyLedByAHero()
    {
        // The filter decides which scores stealth touches: only GoAroundParty entries, only for a party with a hero
        // leader. A wider filter would lower patrol, siege or raid scores too.
        var src = RepoPaths.ReadSource(
            "Main/Features/CareerSystem/Hooks/Patch27_CareerSystem/AiEngagePartyBehavior_AiHourlyTick_Stealth_Patch.cs", stripComments: true);

        StringAssert.Contains(src, "data.AiBehavior != AiBehavior.GoAroundParty || data.Party is not MobileParty target) continue;");
        StringAssert.Contains(src, "var heroId = target.LeaderHero?.StringId;");
        StringAssert.Contains(src, "if (heroId == null) continue;");
        StringAssert.Contains(src, "if (scaled == score) continue;");
    }

    [TestMethod]
    public void CheckId_IsValid()
    {
        Assert.IsTrue(OutcomeLog.IsValidId(AiEngagePartyBehavior_AiHourlyTick_Stealth_Patch.CheckId));
    }

    [TestMethod]
    public void Detail_SwedishCulture_WritesInvariantNumbers()
    {
        var saved = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("sv-SE");
            Assert.AreEqual("stealth=0.1 before=1.25 after=1.125",
                AiEngagePartyBehavior_AiHourlyTick_Stealth_Patch.Detail(0.1f, 1.25f, 1.125f));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = saved;
        }
    }
}
