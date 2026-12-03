using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.Diplomacy.WarVotes;
using TAOM.Features.Diplomacy.WarVotes.Hooks;
using TAOM.Tests.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Election;

namespace TAOM.Tests.Features.Diplomacy;

[TestClass]
public class WarVoteQueueTests
{
    private readonly WarVoteQueue _sut = new WarVoteQueue();
    private readonly List<string> _ran = new List<string>();

    private bool Defer(string vote, Func<bool>? isAllowed = null, Action? run = null) =>
        _sut.Defer(vote, () => isAllowed == null || isAllowed() ? vote : null, _ => (run ?? (() => _ran.Add(vote)))());

    [TestMethod]
    public void Defer_WithNoCampaignThatRunsTheQueue_LeavesTheVoteToTheEngine()
    {
        Assert.IsFalse(Defer("a"), "a vote that nothing would ever run must not be taken from the engine");
        Assert.IsFalse(_sut.RunNext());
    }

    [TestMethod]
    public void RunNext_RunsOneVote_OldestFirst()
    {
        _sut.BeginCampaign();
        Assert.IsTrue(Defer("a"));
        Assert.IsTrue(Defer("b"));
        Assert.AreEqual(0, _ran.Count, "a deferred vote does not run inside the declaration");

        Assert.IsTrue(_sut.RunNext());
        CollectionAssert.AreEqual(new[] { "a" }, _ran);
        Assert.IsTrue(_sut.RunNext());
        CollectionAssert.AreEqual(new[] { "a", "b" }, _ran);
        Assert.IsFalse(_sut.RunNext());
    }

    [TestMethod]
    public void RunNext_DropsAVoteThatIsNoLongerAllowed_AndRunsTheNextInTheSameTick()
    {
        _sut.BeginCampaign();
        Defer("gone", isAllowed: () => false);
        Defer("b");

        Assert.IsTrue(_sut.RunNext());
        CollectionAssert.AreEqual(new[] { "b" }, _ran);
        Assert.AreEqual(0, _sut.Count);
    }

    [TestMethod]
    public void AVoteOnItsTurn_PassesToTheEngine_AndTheVotesOfItsWarGoToTheEnd()
    {
        _sut.BeginCampaign();
        Defer("a", run: () =>
        {
            Assert.IsFalse(Defer("a"), "the engine's own method must run for the vote whose turn it is");
            Assert.IsTrue(Defer("c"), "a vote that this one starts waits for its own turn");
            _ran.Add("a");
        });
        Defer("b");

        _sut.RunNext();
        CollectionAssert.AreEqual(new[] { "a" }, _ran);
        _sut.RunNext();
        _sut.RunNext();
        CollectionAssert.AreEqual(new[] { "a", "b", "c" }, _ran);
    }

    [TestMethod]
    public void AVoteIsMadeNewOnItsTurn_AndTheNewOnePassesToTheEngine()
    {
        _sut.BeginCampaign();
        _sut.Defer("old", () => "new", vote =>
        {
            _ran.Add((string)vote);
            Assert.IsFalse(Defer("new"), "the vote whose turn it is");
        });

        Assert.IsTrue(_sut.RunNext());

        CollectionAssert.AreEqual(new[] { "new" }, _ran);
        Assert.AreEqual(0, _sut.Count);
    }

    [TestMethod]
    public void TheBehavior_RunsOneVoteForEachTick_AndAllBeforeASave()
    {
        var src = RepoPaths.ReadSource("Main/Features/Diplomacy/WarVotes/Hooks/WarVotesBehavior.cs", stripComments: true);

        StringAssert.Contains(src, "CampaignEvents.TickEvent.AddNonSerializedListener(this, _ => RunOne());");
        StringAssert.Contains(src, "CampaignEvents.OnBeforeSaveEvent.AddNonSerializedListener(this, RunAll);");
    }

    [TestMethod]
    public void BeforeASave_EveryVoteRuns_TheVotesThatItStartsIncluded_AndOneLineCountsThem()
    {
        var logger = Substitute.For<IModLogger>();
        var behavior = new WarVotesBehavior(_sut, logger);
        Defer("a", run: () => { _ran.Add("a"); Defer("c"); });
        Defer("b");

        behavior.RunAll();

        CollectionAssert.AreEqual(new[] { "a", "b", "c" }, _ran);
        Assert.AreEqual(0, _sut.Count);
        logger.Received(1).LogInfo(Arg.Is<string>(s => s == "[WarVotes] 3 call-to-war vote(s) ran before a save"));
    }

    [TestMethod]
    public void BeginCampaign_ForgetsTheVotesOfTheCampaignBefore()
    {
        _sut.BeginCampaign();
        Defer("old");

        _sut.BeginCampaign();

        Assert.IsFalse(_sut.RunNext());
        Assert.AreEqual(0, _ran.Count);
    }

    [TestMethod]
    public void AVoteThatThrows_IsGone_AndTheSameVoteCanWaitAgain()
    {
        _sut.BeginCampaign();
        Defer("a", run: () => throw new InvalidOperationException("engine"));

        Assert.ThrowsException<InvalidOperationException>(() => _sut.RunNext());

        Assert.AreEqual(0, _sut.Count);
        Assert.IsTrue(Defer("a"), "the turn ended with the exception");
    }

    [TestMethod]
    public void Module_IsListed_AndDeclaresTheCategoryAndTheBehavior()
    {
        var module = FeatureModules.All.OfType<WarVotesModule>().Single();

        Assert.AreEqual(Patch187_WarVotes.Category, module.PatchCategories.Single().Category);
        Assert.AreEqual(ApplyPhase.GameInit, module.PatchCategories.Single().Phase);
        Assert.AreEqual(typeof(WarVotesBehavior), module.CampaignBehaviors.Single().BehaviorType);
        Assert.IsFalse(module.OwnsSaveData, "the queue runs empty before a save");
    }

    [TestMethod]
    [DataRow("vote", true)]
    [DataRow("other decision", false)]
    [DataRow("session", false)]
    [DataRow("guest", false)]
    [DataRow("player kingdom", false)]
    [DataRow("war against the player kingdom", false)]
    [DataRow("no campaign", false)]
    public void Prefix_HoldsBackOnlyTheWarVoteOfAnAiKingdomInSinglePlayer(string state, bool waits)
    {
        var coop = Substitute.For<ICoopSessionProvider>();
        coop.IsSessionActive.Returns(state == "session");
        coop.ShouldDeferToHost.Returns(state == "guest");
        if (state != "no campaign")
            _sut.BeginCampaign();
        var kingdom = (Kingdom)FormatterServices.GetUninitializedObject(typeof(Kingdom));
        var vote = (KingdomDecision)FormatterServices.GetUninitializedObject(
            state == "other decision" ? typeof(DeclareWarDecision) : typeof(ProposeCallToWarAgreementDecision));
        var isPlayerKingdom = Patch187_WarVotes.IsPlayerKingdom;
        Patch187_WarVotes.IsPlayerKingdom = k => state == (k == kingdom ? "player kingdom" : "war against the player kingdom");
        Patch187_WarVotes.Initialize(_sut, coop);
        try
        {
            Assert.AreEqual(!waits, Patch187_WarVotes.Prefix(kingdom, vote, true), "true: the engine runs the vote now");
            Assert.AreEqual(waits ? 1 : 0, _sut.Count);
        }
        finally
        {
            Patch187_WarVotes.Initialize(null, null);
            Patch187_WarVotes.IsPlayerKingdom = isPlayerKingdom;
        }
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void Engine_StillStartsTheVotesOfAWarThroughAddDecision()
    {
        var addDecision = AccessTools.Method(typeof(Kingdom), nameof(Kingdom.AddDecision));
        CollectionAssert.AreEqual(new[] { "kingdomDecision", "ignoreInfluenceCost" },
            addDecision.GetParameters().Select(p => p.Name).ToArray(), "Harmony binds the prefix arguments by name");

        var onWarDeclared = AccessTools.Method(typeof(AllianceCampaignBehavior), "OnWarDeclared");
        Assert.IsNotNull(onWarDeclared, "AllianceCampaignBehavior.OnWarDeclared is gone: read again where the votes start");
        var body = PatchProcessor.ReadMethodBody(onWarDeclared).Select(i => i.Value).ToList();
        Assert.IsTrue(body.Any(o => Equals(o, addDecision)), "the votes of a war no longer go through Kingdom.AddDecision");
        Assert.IsTrue(body.Any(o => Equals(o, AccessTools.GetDeclaredConstructors(typeof(ProposeCallToWarAgreementDecision)).First(c => !c.IsStatic))),
            "the decision of a call to war is no longer ProposeCallToWarAgreementDecision");
    }
}
