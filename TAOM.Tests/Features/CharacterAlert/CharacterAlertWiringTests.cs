using System;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Adapters;
using TAOM.Features.CharacterAlert;
using static TAOM.Tests.Infrastructure.RepoPaths;

namespace TAOM.Tests.Features.CharacterAlert;

/// <summary>Wiring pins for the character screen close hook (#1685); the decision is in CharacterAlertServiceTests.</summary>
[TestClass]
public class CharacterAlertWiringTests
{
    private const string MixinFile = "Client/Features/CharacterAlert/UI/CharacterDeveloperAlertMixin.cs";
    private const string GameGuard = "if (Game.Current == null || Game.Current.CurrentState != Game.State.Running || Campaign.Current == null)";
    private const string ServiceCall = "_service.RefreshAfterClose(mainHero?.StringId, listedHeroIds);";

    [TestMethod]
    public void Mixin_OnFinalize_LatchesThenGuardsThenRecounts()
    {
        var body = OnFinalizeBody();

        int latch = body.IndexOf("if (_recounted)", StringComparison.Ordinal);
        int guard = body.IndexOf(GameGuard, StringComparison.Ordinal);
        int call = body.IndexOf(ServiceCall, StringComparison.Ordinal);

        Assert.IsTrue(latch >= 0 && guard > latch && call > guard,
            $"OnFinalize must run the once-only latch, then the game-state guard, then the recount (latch={latch}, guard={guard}, call={call}).");
        StringAssert.StartsWith(Collapse(body.Substring(latch)), "if (_recounted) return; _recounted = true;");
        StringAssert.StartsWith(Collapse(body.Substring(guard + GameGuard.Length)), "return;");
    }

    [TestMethod]
    public void Mixin_DeclaresNoRefreshMethod_AndIsSuppressedInCoop()
    {
        var source = ReadSource(MixinFile, stripComments: true);

        StringAssert.Contains(source, "[ViewModelMixin]");
        Assert.IsFalse(source.Contains("[ViewModelMixin("), "A refresh method name makes UIExtenderEx patch that method; this mixin needs only OnFinalize.");
        StringAssert.Contains(source, "[CoopSuppressedUi(");
    }

    [TestMethod]
    public void Feature_RegistersServiceAndAdapter_AndIoCCallsIt()
    {
        var container = new Container();
        CharacterAlertIoC.RegisterCharacterAlertFeature(container);

        Assert.IsTrue(container.IsRegistered<CharacterAlertService>());
        Assert.IsTrue(container.IsRegistered<ICharacterAlertAdapter>());
        StringAssert.Contains(ReadSource("Main/IoC.cs", stripComments: true),
            "Features.CharacterAlert.CharacterAlertIoC.RegisterCharacterAlertFeature(container);");
    }

    private static string OnFinalizeBody()
    {
        var source = ReadSource(MixinFile, stripComments: true);
        int start = source.IndexOf("public override void OnFinalize()", StringComparison.Ordinal);
        Assert.IsTrue(start >= 0, "the mixin overrides OnFinalize");
        return source.Substring(start);
    }

    private static string Collapse(string text) =>
        System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ").Trim();
}
