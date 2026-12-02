using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Adapters;
using TAOM.Features.CharacterAlert;
using TAOM.Tests.Features.LongDefeat;

namespace TAOM.Tests.Features.CharacterAlert;

[TestClass]
public class CharacterAlertServiceTests
{
    [TestMethod]
    public void RefreshAfterClose_NothingOpen_ReturnsZeroWithoutRaising()
    {
        var (service, adapter, outcomes) = Build();

        var result = service.RefreshAfterClose("main", new[] { "main", "companion" });

        Assert.AreEqual(0, result);
        Assert.AreEqual(0, adapter.RaisedPerkCounts.Count);
        Assert.AreEqual(0, outcomes.Lines.Count);
    }

    [TestMethod]
    public void RefreshAfterClose_MainHeroHasOpenPerks_RaisesMainHeroCount()
    {
        var (service, adapter, outcomes) = Build();
        adapter.OpenPerkCounts["main"] = 2;

        var result = service.RefreshAfterClose("main", new string[0]);

        Assert.AreEqual(2, result);
        CollectionAssert.AreEqual(new[] { 2 }, adapter.RaisedPerkCounts);
        CollectionAssert.AreEqual(new[] { "pass taom.character-alert.raised  open_perks=2" }, outcomes.Lines);
    }

    [TestMethod]
    public void RefreshAfterClose_TrackerNotWritten_ReportsFailAndReturnsZero()
    {
        var (service, adapter, outcomes) = Build();
        adapter.OpenPerkCounts["main"] = 2;
        adapter.WriteSucceeds = false;

        var result = service.RefreshAfterClose("main", null);

        Assert.AreEqual(0, result);
        CollectionAssert.AreEqual(new[] { "fail taom.character-alert.raised  reason=tracker-not-written open_perks=2" }, outcomes.Lines);
    }

    [TestMethod]
    public void RefreshAfterClose_AutoAllocateOff_CountsListedClanHeroes()
    {
        var (service, adapter, _) = Build();
        adapter.OpenPerkCounts["main"] = 1;
        adapter.OpenPerkCounts["companion"] = 2;
        adapter.OpenPerkCounts["clan"] = 3;

        var result = service.RefreshAfterClose("main", new[] { "companion", "clan" });

        Assert.AreEqual(6, result);
        CollectionAssert.AreEqual(new[] { "main", "companion", "clan" }, adapter.RequestedHeroIds);
        CollectionAssert.AreEqual(new[] { 6 }, adapter.RaisedPerkCounts);
    }

    [TestMethod]
    public void RefreshAfterClose_AutoAllocateOn_IgnoresListedClanHeroes()
    {
        var (service, adapter, _) = Build();
        adapter.AutoAllocatesClanPerks = true;
        adapter.OpenPerkCounts["main"] = 2;
        adapter.OpenPerkCounts["companion"] = 4;

        var result = service.RefreshAfterClose("main", new[] { "companion" });

        Assert.AreEqual(2, result);
        CollectionAssert.AreEqual(new[] { "main" }, adapter.RequestedHeroIds);
        CollectionAssert.AreEqual(new[] { 2 }, adapter.RaisedPerkCounts);
    }

    [TestMethod]
    public void RefreshAfterClose_AutoAllocateOn_OnlyCompanionOpen_DoesNotRaise()
    {
        var (service, adapter, _) = Build();
        adapter.AutoAllocatesClanPerks = true;
        adapter.OpenPerkCounts["companion"] = 4;

        var result = service.RefreshAfterClose("main", new[] { "companion" });

        Assert.AreEqual(0, result);
        Assert.AreEqual(0, adapter.RaisedPerkCounts.Count);
    }

    [TestMethod]
    public void RefreshAfterClose_MainHeroAlsoListed_CountsMainHeroOnce()
    {
        var (service, adapter, _) = Build();
        adapter.OpenPerkCounts["main"] = 2;

        var result = service.RefreshAfterClose("main", new[] { "main", "main" });

        Assert.AreEqual(2, result);
        CollectionAssert.AreEqual(new[] { "main" }, adapter.RequestedHeroIds);
        CollectionAssert.AreEqual(new[] { 2 }, adapter.RaisedPerkCounts);
    }

    [TestMethod]
    public void RefreshAfterClose_NullOrEmptyMainHeroId_SkipsMainHero()
    {
        var (service, adapter, _) = Build();

        Assert.AreEqual(0, service.RefreshAfterClose(null, new string[0]));
        Assert.AreEqual(0, service.RefreshAfterClose("", new string[0]));
        Assert.AreEqual(0, adapter.RequestedHeroIds.Count);
        Assert.AreEqual(0, adapter.RaisedPerkCounts.Count);
    }

    [TestMethod]
    public void RefreshAfterClose_NullOrEmptyListedHeroId_SkipsListedHero()
    {
        var (service, adapter, _) = Build();
        adapter.OpenPerkCounts["main"] = 1;

        var result = service.RefreshAfterClose("main", new[] { null, "" });

        Assert.AreEqual(1, result);
        CollectionAssert.AreEqual(new[] { "main" }, adapter.RequestedHeroIds);
    }

    [TestMethod]
    public void RefreshAfterClose_NullListedHeroIds_CountsOnlyMainHero()
    {
        var (service, adapter, _) = Build();
        adapter.OpenPerkCounts["main"] = 2;

        var result = service.RefreshAfterClose("main", null);

        Assert.AreEqual(2, result);
        CollectionAssert.AreEqual(new[] { "main" }, adapter.RequestedHeroIds);
        CollectionAssert.AreEqual(new[] { 2 }, adapter.RaisedPerkCounts);
    }

    [TestMethod]
    public void RefreshAfterClose_RunTwice_RaisesTheSameCountEachTime()
    {
        // UIExtenderEx can call the mixin's OnFinalize twice for one close.
        var (service, adapter, _) = Build();
        adapter.OpenPerkCounts["main"] = 3;

        service.RefreshAfterClose("main", null);
        service.RefreshAfterClose("main", null);

        CollectionAssert.AreEqual(new[] { 3, 3 }, adapter.RaisedPerkCounts);
    }

    private static (CharacterAlertService, FakeCharacterAlertAdapter, RecordingOutcomeLog) Build()
    {
        var adapter = new FakeCharacterAlertAdapter();
        var outcomes = new RecordingOutcomeLog();
        return (new CharacterAlertService(adapter, outcomes), adapter, outcomes);
    }

    private sealed class FakeCharacterAlertAdapter : ICharacterAlertAdapter
    {
        public Dictionary<string, int> OpenPerkCounts { get; } = new Dictionary<string, int>();

        public List<string> RequestedHeroIds { get; } = new List<string>();

        public List<int> RaisedPerkCounts { get; } = new List<int>();

        public bool AutoAllocatesClanPerks { get; set; }

        public bool WriteSucceeds { get; set; } = true;

        public int OpenPerkCount(string heroStringId)
        {
            RequestedHeroIds.Add(heroStringId);
            return OpenPerkCounts.TryGetValue(heroStringId, out var count) ? count : 0;
        }

        public bool RaiseCharacterNotification(int openPerkCount)
        {
            RaisedPerkCounts.Add(openPerkCount);
            return WriteSucceeds;
        }
    }
}
