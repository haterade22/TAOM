using System;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Domain;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.CharacterCreation;
using TAOM.Features.FactionMap;
using TAOM.Features.FactionMap.Hooks;
using TAOM.Features.FactionUI;
using TAOM.Features.FactionUI.CharacterCreation;
using TAOM.Features.FactionUI.FactionScreen;
using TAOM.Features.FactionUI.Menus;
using TAOM.Features.FactionUI.Presets;
using TAOM.Features.FactionUI.Resources;
using TAOM.Features.FactionUI.UI;
using TAOM.Features.PlayerSwitcher;
using TAOM.Features.TroopRoles;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.FactionUI;

/// <summary>
/// Issue #704. Resolves the feature through a real DryIoc container (the PlayerSwitcherWiringTests
/// precedent). SubModule resolves these services inside a try block that keeps the vanilla menus, so
/// a registration gap would not crash anything: it would quietly switch the whole front end off. The
/// engine adapters are substitutes; this test is about the container, not the engine.
/// </summary>
[TestClass]
public class FactionUIWiringTests
{
    internal static IContainer NewContainer()
    {
        var container = new Container();
        FactionUIIoC.RegisterFactionUIFeature(container);

        // Registrations other features own.
        container.RegisterInstance(Substitute.For<IModLogger>());
        container.RegisterInstance(Substitute.For<IPathService>());
        container.RegisterInstance(Substitute.For<IFactionSelectionService>());
        // TroopRoles' describer belongs to another feature's registration (the whole game has it, this container does not).
        container.RegisterInstance(Substitute.For<IFactionTroopRoles>(), IfAlreadyRegistered.Replace);
        container.RegisterInstance(Substitute.For<IPlayerSwitchPolicyProvider>());
        container.RegisterInstance(Substitute.For<IHeroPickerService>());
        container.RegisterInstance(Substitute.For<IPlayerSwitchSessionWriter>());
        container.RegisterInstance(Substitute.For<IPlayerIdentityAdapter>());
        container.RegisterInstance(Substitute.For<INarrativeDataProvider>());
        container.RegisterInstance(Substitute.For<TAOM.Features.BattleShaderNotice.IScreenShaderNotice>());

        container.RegisterInstance(Substitute.For<IFrontEndResourceAdapter>(), IfAlreadyRegistered.Replace);
        container.RegisterInstance(Substitute.For<IMenuMusicAdapter>(), IfAlreadyRegistered.Replace);
        container.RegisterInstance(Substitute.For<IFrontEndStateAdapter>(), IfAlreadyRegistered.Replace);
        container.RegisterInstance(Substitute.For<ITextLocalizerAdapter>(), IfAlreadyRegistered.Replace);
        container.RegisterInstance(Substitute.For<IPresetAppearanceAdapter>(), IfAlreadyRegistered.Replace);
        container.RegisterInstance(Substitute.For<IFactionRosterAdapter>(), IfAlreadyRegistered.Replace);
        return container;
    }

    [TestMethod]
    public void TheFeatureRegistration_RegistersEveryAdapterItsServicesTake()
    {
        // NewContainer replaces the adapters with substitutes, which would hide a missing registration.
        var container = new Container();
        FactionUIIoC.RegisterFactionUIFeature(container);

        foreach (var adapter in new[]
                 {
                     typeof(IFrontEndResourceAdapter), typeof(IMenuMusicAdapter), typeof(IFrontEndStateAdapter),
                     typeof(ITextLocalizerAdapter), typeof(IPresetAppearanceAdapter), typeof(IFactionRosterAdapter),
                     typeof(IFrontEndSpriteTableAdapter), typeof(IFactionTroopRoles),
                 })
        {
            Assert.IsTrue(container.IsRegistered(adapter),
                adapter.Name + " is not registered: SubModule's FactionUI init would throw and keep the vanilla menus");
        }
    }

    [TestMethod]
    public void TheTroopRolesSeam_ResolvesFromTheRealFactionUIAndTroopRolesRegistrations()
    {
        // No substitute stands in for IFactionTroopRoles here: deleting its registration in FactionUIIoC, or the describer's in TroopRolesModule, fails this.
        using var container = new Container();
        FactionUIIoC.RegisterFactionUIFeature(container);
        new TroopRolesModule().RegisterServices(container);
        container.RegisterInstance(Substitute.For<IModLogger>());
        container.RegisterInstance(Substitute.For<IPathService>());
        container.RegisterInstance(Substitute.For<IRaceManager>());
        container.RegisterInstance(Substitute.For<IFactionSelectionService>());
        container.RegisterInstance(Substitute.For<TAOM.Features.CoopInterop.ICoopSessionProvider>());
        container.RegisterInstance(Substitute.For<TAOM.Features.CoopInterop.IDedicatedServerProvider>());
        container.RegisterInstance(Substitute.For<IFrontEndResourceAdapter>(), IfAlreadyRegistered.Replace);
        container.RegisterInstance(Substitute.For<ITextLocalizerAdapter>(), IfAlreadyRegistered.Replace);

        Assert.IsInstanceOfType(container.Resolve<IFactionTroopRoles>(), typeof(FactionTroopRoles));
        Assert.IsNotNull(container.Resolve<FactionScreenCatalog>());
    }

    [TestMethod]
    public void EveryServiceSubModuleResolves_IsBuiltFromTheFeatureRegistration()
    {
        var container = NewContainer();

        // The Patch95 initialization in SubModule.OnSubModuleLoad, and its OnGameEnd reset.
        Assert.IsNotNull(container.Resolve<FrontEndMovieService>());
        Assert.IsNotNull(container.Resolve<FrontEndSpriteService>());
        Assert.IsNotNull(container.Resolve<MenuMediaService>());
        Assert.IsNotNull(container.Resolve<LoadingImageService>());
        Assert.IsNotNull(container.Resolve<FrontEndScreenEffects>());
        Assert.IsNotNull(container.Resolve<FaceGenCameraService>());
        Assert.IsNotNull(container.Resolve<FactionPresetService>());
        Assert.IsNotNull(container.Resolve<FactionPickService>());
        Assert.IsNotNull(container.Resolve<NarrativeThemeIconMap>());
        Assert.IsNotNull(container.Resolve<FactionUITicker>());
        Assert.IsNotNull(container.Resolve<FactionScreenLauncher>());
    }

    [TestMethod]
    public void TheCultureStageSeamAndTheGameEndReset_ShareOneLauncher()
    {
        var container = NewContainer();

        Assert.AreSame<object>(container.Resolve<FactionScreenLauncher>(), container.Resolve<ICultureStageMovieOverride>(),
            "the culture stage opens the screen through the seam and OnGameEnd resets the launcher directly; " +
            "two instances means the reset clears a launcher nobody showed");
    }

    [TestMethod]
    public void ThePatchesAndTheTicker_ShareOneSpriteService()
    {
        // The movie service holds an image group and the ticker releases it: on two sprite services the
        // release would run against a service that never loaded anything.
        var container = NewContainer();

        Assert.AreSame(container.Resolve<FrontEndSpriteService>(), container.Resolve<FrontEndSpriteService>());
        Assert.AreSame(container.Resolve<FactionPresetService>(), container.Resolve<FactionPresetService>(),
            "the faction screen records the pick and the face generator applies it: one service");
        Assert.AreSame(container.Resolve<FactionPickService>(), container.Resolve<FactionPickService>(),
            "the faction screen records a takeover and the culture stage's completion acts on it: one service");
    }

    [TestMethod]
    public void TheLauncher_ResolvesWithoutTheUncapturableRegistry_BuildsNoHeroPickerGraph()
    {
        // The launcher and its pick service build without UncapturableHeroes registered (its registry is
        // what Player Switcher's hero adapter takes), so the pick service must take the hero picker
        // lazily: an eager one would drag that graph into every launcher construction.
        var container = new Container();
        PlayerSwitcherIoC.RegisterPlayerSwitcherFeature(container);
        FactionUIIoC.RegisterFactionUIFeature(container);
        container.RegisterInstance(Substitute.For<IModLogger>());
        container.RegisterInstance(Substitute.For<IPathService>());
        container.RegisterInstance(Substitute.For<IFactionSelectionService>());
        // TroopRoles' describer belongs to another feature's registration (the whole game has it, this container does not).
        container.RegisterInstance(Substitute.For<IFactionTroopRoles>(), IfAlreadyRegistered.Replace);
        container.RegisterInstance(Substitute.For<INarrativeDataProvider>());
        container.RegisterInstance(Substitute.For<TAOM.Features.BattleShaderNotice.IScreenShaderNotice>());
        container.RegisterInstance(Substitute.For<IPlayerIdentityAdapter>(), IfAlreadyRegistered.Replace);

        Assert.IsNotNull(container.Resolve<FactionScreenLauncher>());
    }

    [TestMethod]
    public void ThePickService_IsBuiltFromPlayerSwitchersOwnRegistrations()
    {
        // A takeover reaches Player Switcher's 1100 handover only through Player Switcher's own session
        // store, eligibility rules and identity adapter, so they must come from its registration (whose
        // reader and writer are one store: PlayerSwitcherWiringTests), not from anything FactionUI adds.
        var container = new Container();
        PlayerSwitcherIoC.RegisterPlayerSwitcherFeature(container);
        FactionUIIoC.RegisterFactionUIFeature(container);
        container.RegisterInstance(Substitute.For<IModLogger>());
        container.RegisterInstance(Substitute.For<IPathService>());
        container.RegisterInstance(Substitute.For<IFactionSelectionService>());
        // TroopRoles' describer belongs to another feature's registration (the whole game has it, this container does not).
        container.RegisterInstance(Substitute.For<IFactionTroopRoles>(), IfAlreadyRegistered.Replace);
        container.RegisterInstance(Substitute.For<INarrativeDataProvider>());
        container.RegisterInstance(Substitute.For<TAOM.Features.BattleShaderNotice.IScreenShaderNotice>());
        container.RegisterInstance(Substitute.For<TAOM.Features.UncapturableHeroes.IUncapturableRegistry>());
        // The real identity adapter probes Campaign.PlayerDefaultFaction by reflection in its constructor,
        // which needs the engine assemblies; this test is about the container, not the engine.
        container.RegisterInstance(Substitute.For<IPlayerIdentityAdapter>(), IfAlreadyRegistered.Replace);

        Assert.IsNotNull(container.Resolve<FactionPickService>());
    }
}
