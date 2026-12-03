using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Threading.Tasks;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.Library;
using TaleWorlds.ObjectSystem;
using TaleWorlds.SaveSystem;
using TaleWorlds.SaveSystem.Definition;
using TaleWorlds.SaveSystem.Save;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.SaveSlimming;
using TAOM.Features.SaveSlimming.Hooks;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.SaveSlimming;

/// <summary>
/// #1713 against the installed engine: a campaign made of real factions, the real <c>FactionManager</c> and the vanilla diplomacy model, so
/// the tests see which links the engine itself makes when one is missing.
/// </summary>
[TestClass]
[DoNotParallelize]
[TestCategory("RequiresGame")]
public class StanceStoreAdapterTests
{
    private const string HarmonyId = "taom.tests.save-slimming";
    private static readonly FieldInfo CurrentCampaign = AccessTools.Field(typeof(Campaign), "<Current>k__BackingField");

    private readonly StanceStoreAdapter _adapter = new StanceStoreAdapter();
    private object? _campaignBefore;
    private Campaign _campaign = null!;
    private Kingdom _gondor = null!, _mordor = null!;
    private Clan _clanA = null!, _clanB = null!, _outlaws = null!, _bandits = null!;
    private CultureObject _gondorCulture = null!;

    [TestInitialize]
    public void Setup()
    {
        if (!GameAssemblies.EnsureLoaded())
            Assert.Inconclusive("Game assemblies not loaded: " + string.Join("; ", GameAssemblies.Diagnostics));

        _campaignBefore = CurrentCampaign.GetValue(null);
        _gondorCulture = Raw<CultureObject>();
        _gondor = Faction<Kingdom>("gondor", 1, _gondorCulture);
        _mordor = Faction<Kingdom>("mordor", 2, Raw<CultureObject>());
        _clanA = Faction<Clan>("clan_a", 3, _gondorCulture);
        _clanB = Faction<Clan>("clan_b", 4, _gondorCulture);
        _outlaws = Faction<Clan>("outlaws", 5, _gondorCulture);
        Set(_outlaws, "IsOutlaw", true);
        Set(_outlaws, "IsMinorFaction", true);
        _bandits = Faction<Clan>("bandits", 6, Raw<CultureObject>());
        Set(_bandits, "IsBanditFaction", true);

        var objects = Raw<CampaignObjectManager>();
        AccessTools.Field(typeof(CampaignObjectManager), "_kingdoms").SetValue(objects, new MBList<Kingdom> { _gondor, _mordor });
        AccessTools.Field(typeof(CampaignObjectManager), "_clans").SetValue(objects, new MBList<Clan> { _clanA, _clanB, _outlaws, _bandits });
        var models = Raw<GameModels>();
        Set(models, "DiplomacyModel", new DefaultDiplomacyModel());
        _campaign = Raw<Campaign>();
        Set(_campaign, "CampaignObjectManager", objects);
        Set(_campaign, "FactionManager", new FactionManager());
        AccessTools.Field(typeof(Campaign), "_gameModels").SetValue(_campaign, models);
        CurrentCampaign.SetValue(null, _campaign);
        _adapter.ReadWarState();
    }

    [TestCleanup]
    public void Cleanup()
    {
        new Harmony(HarmonyId).UnpatchAll(HarmonyId);
        Patch190_SaveSlimming.Initialize(null, null);
        CurrentCampaign.SetValue(null, _campaignBefore);
    }

    private static T Raw<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    private static void Set(object target, string property, object value) =>
        AccessTools.Field(target.GetType(), $"<{property}>k__BackingField").SetValue(target, value);

    private static T Faction<T>(string id, uint number, CultureObject culture) where T : MBObjectBase
    {
        var faction = Raw<T>();
        faction.StringId = id;
        faction.Id = new MBGUID(18, number);
        Set(faction, "Culture", culture);
        AccessTools.Field(typeof(T), "_factionsAtWarWith").SetValue(faction, new MBList<IFaction>());
        return faction;
    }

    private static Dictionary<(IFaction, IFaction), StanceLink> Table(Campaign campaign)
    {
        var data = AccessTools.Field(typeof(FactionManager), "_stances").GetValue(campaign.FactionManager);
        return (Dictionary<(IFaction, IFaction), StanceLink>)AccessTools.Field(data.GetType(), "_stances").GetValue(data);
    }

    private StanceLink Link(IFaction a, IFaction b) =>
        Table(_campaign).Values.Single(l => (l.Faction1 == a && l.Faction2 == b) || (l.Faction1 == b && l.Faction2 == a));

    private void SetWar(IFaction a, IFaction b)
    {
        var type = AccessTools.Field(typeof(StanceLink), "_stanceType");
        type.SetValue(Link(a, b), Enum.Parse(type.FieldType, "War"));
    }

    private static void SetLink(StanceLink link, string member, object value) => AccessTools.Field(typeof(StanceLink), member).SetValue(link, value);

    [TestMethod]
    public void Problem_ThisEngineBuild_IsNull() => Assert.IsNull(_adapter.Problem);

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void TheSavedMembersOfALink_AreExactlyTheOnesTheRuleReads() =>
        CollectionAssert.AreEquivalent(StanceStoreAdapter.KnownMembers, StanceStoreAdapter.SavedMembers(typeof(StanceLink)).ToArray());

    [TestMethod]
    public void FindProblem_NamesEachThingThatIsMissing()
    {
        var stances = AccessTools.Field(typeof(FactionManager), "_stances");
        var links = AccessTools.Field(stances.FieldType, "_stances");
        var daily = AccessTools.Field(typeof(StanceLink), "_dailyTributeFrom1To2");
        var known = StanceStoreAdapter.KnownMembers;

        Assert.IsNull(StanceStoreAdapter.FindProblem(stances, links, daily, known));
        StringAssert.Contains(StanceStoreAdapter.FindProblem(null, links, daily, known), "FactionManager._stances");
        StringAssert.Contains(StanceStoreAdapter.FindProblem(stances, null, daily, known), "FactionManagerStancesData._stances");
        StringAssert.Contains(StanceStoreAdapter.FindProblem(stances, stances, daily, known), "FactionManagerStancesData._stances");
        StringAssert.Contains(StanceStoreAdapter.FindProblem(stances, links, null, known), "_dailyTributeFrom1To2");
        StringAssert.Contains(StanceStoreAdapter.FindProblem(stances, links, daily, known.Concat(new[] { "_newField" })), "_newField");
    }

    [TestMethod]
    public void Filter_FreshCampaign_LeavesOutEveryLinkButTheOneBetweenKingdoms()
    {
        var filtered = _adapter.Filter(EmptyStanceRule.IsEmpty)!;

        var kept = ((Dictionary<(IFaction, IFaction), StanceLink>)filtered.Copy).Values.Select(Names).OrderBy(n => n, StringComparer.Ordinal).ToList();
        CollectionAssert.AreEqual(new[] { "gondor mordor" }, kept);
        Assert.AreEqual((1, 8), (filtered.Kept, filtered.LeftOut));
        Assert.AreEqual(9, Table(_campaign).Count, "10 pairs of five factions: none with the bandits, and a constant war is answered without a link");
    }

    [TestMethod]
    public void Filter_ANeutralLinkWhosePairIsNowInAConstantWar_IsKept()
    {
        Set(_clanA, "IsOutlaw", true);
        Set(_clanA, "IsMinorFaction", true);
        Assert.IsTrue(Link(_clanA, _gondor).IsNeutral, "the premise: the engine would make this missing link as a war");

        AssertKept(_clanA, _gondor);
    }

    private static string Names(StanceLink link) =>
        string.Join(" ", new[] { link.Faction1.StringId, link.Faction2.StringId }.OrderBy(n => n, StringComparer.Ordinal));

    [DataTestMethod]
    [DataRow("BehaviorPriority", 1)]
    [DataRow("_troopCasualties1", 1)]
    [DataRow("_troopCasualties2", 1)]
    [DataRow("<ShipCasualties1>k__BackingField", 1)]
    [DataRow("<ShipCasualties2>k__BackingField", 1)]
    [DataRow("_successfulSieges1", 1)]
    [DataRow("_successfulSieges2", 1)]
    [DataRow("_successfulRaids1", 1)]
    [DataRow("_successfulRaids2", 1)]
    [DataRow("_totalTributePaidFrom1To2", -5)]
    [DataRow("_dailyTributeFrom1To2", -5)]
    [DataRow("_dailyTributeInstallments", 1)]
    [DataRow("_successfulTownSieges1", 1)]
    [DataRow("_successfulTownSieges2", 1)]
    public void Filter_ALinkWithOneSavedNumber_IsKept(string field, int value)
    {
        SetLink(Link(_clanA, _clanB), field, value);

        AssertKept(_clanA, _clanB);
    }

    [DataTestMethod]
    [DataRow("_warStartDate")]
    [DataRow("_peaceDeclarationDate")]
    public void Filter_ALinkWithADate_IsKept(string field)
    {
        SetLink(Link(_clanA, _clanB), field, CampaignTime.Never);

        AssertKept(_clanA, _clanB);
    }

    [TestMethod]
    public void Filter_AWar_IsKept()
    {
        SetWar(_clanA, _clanB);

        AssertKept(_clanA, _clanB);
    }

    private void AssertKept(IFaction a, IFaction b)
    {
        var copy = (Dictionary<(IFaction, IFaction), StanceLink>)_adapter.Filter(EmptyStanceRule.IsEmpty)!.Copy;

        Assert.IsTrue(copy.Values.Contains(Link(a, b)));
    }

    [TestMethod]
    public void FilteredTable_RebuiltInMemoryByVanillaRefresh_HasTheSameWarsAndTheSameLinks()
    {
        SetWar(_clanA, _mordor);
        var before = _adapter.ReadWarState().ToString();
        var linksBefore = Table(_campaign).Count;
        var filtered = _adapter.Filter(EmptyStanceRule.IsEmpty)!;

        // The load: a new manager that holds only the saved links. The engine's own refresh on OnGameLoaded asks for every pair.
        Set(_campaign, "FactionManager", new FactionManager());
        var loaded = Table(_campaign);
        foreach (var pair in (Dictionary<(IFaction, IFaction), StanceLink>)filtered.Copy)
            loaded.Add(pair.Key, pair.Value);
        Assert.AreEqual(2, _adapter.LinkCount);

        foreach (var kingdom in Kingdom.All)
            kingdom.UpdateFactionsAtWarWith();
        foreach (var clan in Clan.All)
            clan.UpdateFactionsAtWarWith();

        Assert.AreEqual(linksBefore, _adapter.LinkCount);
        Assert.AreEqual(before, _adapter.ReadWarState().ToString());
        Assert.AreEqual(linksBefore - 2, Table(_campaign).Values.Count(l => IsDefault(l) && !(l.Faction1 is Kingdom && l.Faction2 is Kingdom)));
    }

    private static bool IsDefault(StanceLink link) =>
        link.IsNeutral && link.WarStartDate == default && link.PeaceDeclarationDate == default && link.GetCasualties(link.Faction1) == 0;

    [TestMethod]
    public void ReadWarState_CountsTheWarsTheModelAnswers()
    {
        var text = _adapter.ReadWarState().ToString();

        // Six factions: the bandits are at war with the other five, the outlaws with the kingdom of their culture.
        StringAssert.StartsWith(text, "pairs=15 wars=6 ");
        SetWar(_clanA, _clanB);
        StringAssert.StartsWith(_adapter.ReadWarState().ToString(), "pairs=15 wars=7 ");
    }

    [TestMethod]
    public void NoCampaign_HasNoLinksAndNothingToFilter()
    {
        CurrentCampaign.SetValue(null, null);

        Assert.AreEqual(0, _adapter.LinkCount);
        Assert.IsNull(_adapter.Filter(_ => true));
    }

    [TestMethod]
    public void InstallThenRestore_PutsTheSameTableObjectBack()
    {
        var original = Table(_campaign);
        var filtered = _adapter.Filter(EmptyStanceRule.IsEmpty)!;
        Assert.AreSame(original, Table(_campaign), "filtering changes nothing");

        _adapter.Install(filtered);
        Assert.AreSame(filtered.Copy, Table(_campaign));
        _adapter.Restore(filtered);
        _adapter.Restore(filtered);

        Assert.AreSame(original, Table(_campaign));
        Assert.AreEqual(9, original.Count);
    }

    [TestMethod]
    public void Patch_TheSaveThrows_TheOriginalTableIsBackAndTheExceptionGoesOn()
    {
        var logger = Patch(out _);
        var original = Table(_campaign);
        Dictionary<(IFaction, IFaction), StanceLink>? during = null;
        var driver = Substitute.For<ISaveDriver>();
        new Harmony(HarmonyId).Patch(
            AccessTools.Method(typeof(SaveManager), nameof(SaveManager.InitializeGlobalDefinitionContext)),
            prefix: new HarmonyMethod(typeof(StanceStoreAdapterTests), nameof(ThrowInsideTheSave)));
        InsideTheSave = () => during = Table(_campaign);
        var context = AccessTools.Field(typeof(SaveManager), "_definitionContext");
        var contextBefore = context.GetValue(null);
        context.SetValue(null, null);
        try
        {
            var thrown = Assert.ThrowsException<InvalidOperationException>(() => SaveManager.Save(new object(), new MetaData(), "save1", driver));
            StringAssert.Contains(thrown.Message, "inside the save");
        }
        finally
        {
            context.SetValue(null, contextBefore);
        }

        Assert.IsNotNull(during, "the premise: the save got as far as the throw");
        Assert.AreNotSame(original, during);
        Assert.AreEqual(1, during!.Count);
        Assert.AreSame(original, Table(_campaign));
        logger.Received(1).LogInfo(Arg.Is<string>(m => m.Contains("left_out=8") && m.Contains("ok=false")));
    }

    [TestMethod]
    public void Patch_TheEngineReportsAFailedSave_RestoresAndTheNextSaveIsOrdinary()
    {
        var logger = Patch(out var service);
        var original = Table(_campaign);
        var context = AccessTools.Field(typeof(SaveManager), "_definitionContext");
        var contextBefore = context.GetValue(null);
        context.SetValue(null, new DefinitionContext());
        try
        {
            var output = SaveManager.Save(new object(), new MetaData(), "save1", Substitute.For<ISaveDriver>());
            Assert.IsNotNull(output.Errors, "the premise: a context that knows no type cannot save");
        }
        finally
        {
            context.SetValue(null, contextBefore);
        }

        Assert.AreSame(original, Table(_campaign));
        logger.Received(1).LogInfo(Arg.Is<string>(m => m.Contains("ok=false")));
        Assert.IsNull(service.Begin("save2"));
    }

    [DataTestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Finalizer_TheFileIsWrittenOrStillBeingWritten_IsASavedSave(bool finished)
    {
        var logger = Patch(out var service);
        var save = service.Begin("save1");
        var write = new TaskCompletionSource<SaveResultWithMessage>();
        var output = finished
            ? AccessTools.Method(typeof(SaveOutput), "CreateSuccessful").Invoke(null, new object?[] { null })
            : AccessTools.Method(typeof(SaveOutput), "CreateContinuing").Invoke(null, new object[] { write.Task });

        Patch190_SaveSlimming.Finalizer(save, (SaveOutput)output!, null);

        logger.Received(1).LogInfo(Arg.Is<string>(m => m.Contains("ok=true")));
        Assert.IsNotNull(service.Begin("save2"));
    }

    [TestMethod]
    public void Patch_ThePrefixWasStripped_TheFinalizerLeavesTheTableAlone()
    {
        Patch(out var service);
        var original = Table(_campaign);

        Patch190_SaveSlimming.Finalizer(null, null, null);

        Assert.AreSame(original, Table(_campaign));
        Assert.IsNull(service.LastFiltered);
    }

    private static Action? InsideTheSave { get; set; }

    private static void ThrowInsideTheSave()
    {
        InsideTheSave?.Invoke();
        throw new InvalidOperationException("inside the save");
    }

    private IModLogger Patch(out SaveSlimmingService service)
    {
        var logger = Substitute.For<IModLogger>();
        service = new SaveSlimmingService(_adapter, Substitute.For<ICoopPresenceProvider>(), Substitute.For<IOutcomeLog>(), logger) { FilterEverySave = true };
        Patch190_SaveSlimming.Initialize(service, logger);
        new Harmony(HarmonyId).CreateClassProcessor(typeof(Patch190_SaveSlimming)).Patch();
        return logger;
    }
}
