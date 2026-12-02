using System;
using SandBox.GauntletUI.Tutorial;
using SandBox.ViewModelCollection.Tutorial;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Tutorial;
using TaleWorlds.MountAndBlade;
using TAOM.Core.Logging;
using TAOM.Features.CareerSystem;
using TAOM.Features.CareerSystem.Abilities;
using TAOM.Features.CareerSystem.UI;
using TAOM.Features.FirstUseHints;

namespace TAOM.Client.Features.FirstUseHints;

/// <summary>
/// The interface tour's career stop (#882): the button, the page, the ability key. GauntletTutorialSystem builds one of
/// each step with its public parameterless constructor when it starts, shows a step while FirstUseHintsBehavior lists
/// its id and its activation test holds, and completes it on its completion test. The system calls both tests from its
/// own frame tick with no try, so every test goes through <see cref="CareerHintState.Safe"/>. Constructors resolve
/// nothing: a throw there fails the construction of the whole tutorial system, vanilla's steps included. The two screen
/// steps set MouseRequired, as vanilla's screen steps do: the bubble shows its close button and hint check box only then.
/// The button step clears its highlight when the character page closes, while the page's view model still listens: the
/// system resets the step only on its next tick, after the page has unregistered, and the bubble's arrow would keep the
/// dead frame. A mission bubble has no close button, so the ability step also completes
/// <see cref="CareerAbilityHint.ShownSeconds"/> after it first shows in a battle. The tests are cached delegates: the
/// system calls them every frame, and C# 10 builds a new delegate from a method group at each call. A completed step is
/// removed with no OnDeactivate, so each completion resets its own state.
/// </summary>
[Tutorial(HintIds.CareerButton)]
internal sealed class CareerButtonHint : TutorialItemBase
{
    public CareerButtonHint()
    {
        Placement = TutorialItemVM.ItemPlacements.Right;
        MouseRequired = true;
        HighlightedVisualElementID = HintIds.CareerButtonWidgetId;
    }

    public override TutorialContexts GetTutorialsRelevantContext() => TutorialContexts.CharacterScreen;

    public override bool IsConditionsMetForActivation() =>
        CareerHintState.Safe("button-activation", static () => CareerHintState.CareerHero() != null);

    public override bool IsConditionsMetForCompletion() =>
        CareerHintState.Safe("button-completion", static () => CareerHintState.IsCareerPageOpen);

    public override void OnTutorialContextChanged(TutorialContextChangedEvent obj)
    {
        if (obj.NewContext != TutorialContexts.CharacterScreen)
            CareerHintState.Safe("button-highlight-clear", ClearHighlight);
    }

    private static bool ClearHighlight()
    {
        Game.Current?.EventManager.TriggerEvent(new TutorialNotificationElementChangeEvent(string.Empty));
        return true;
    }
}

[Tutorial(HintIds.CareerPage)]
internal sealed class CareerPageHint : TutorialItemBase
{
    private readonly SeenThenGoneLatch _latch = new();
    private readonly Func<bool> _completion;

    public CareerPageHint()
    {
        Placement = TutorialItemVM.ItemPlacements.BottomLeft;
        MouseRequired = true;
        _completion = ClosedAfterSeen;
    }

    public override TutorialContexts GetTutorialsRelevantContext() => TutorialContexts.None;

    public override bool IsConditionsMetForActivation() =>
        CareerHintState.Safe("page-activation", static () => CareerHintState.IsCareerPageOpen);

    public override bool IsConditionsMetForCompletion() => CareerHintState.Safe("page-completion", _completion);

    public override void OnDeactivate() => _latch.Reset();

    private bool ClosedAfterSeen()
    {
        if (!_latch.Update(CareerHintState.IsCareerPageOpen))
            return false;

        _latch.Reset();
        return true;
    }
}

[Tutorial(HintIds.CareerAbility)]
internal sealed class CareerAbilityHint : TutorialItemBase
{
    internal const string KeyVariable = "TAOM_CAREER_ABILITY_KEY";
    internal const float ShownSeconds = 60f;

    private readonly OnScreenTimer _onScreen = new();
    private readonly Func<bool> _activation;
    private readonly Func<bool> _completion;
    private string _shownKey = "";

    public CareerAbilityHint()
    {
        Placement = TutorialItemVM.ItemPlacements.Left;
        MouseRequired = false;
        _activation = KeyIsBoundForACareerHero;
        _completion = UsedOrShownLongEnough;
    }

    public override TutorialContexts GetTutorialsRelevantContext() => TutorialContexts.Mission;

    public override bool IsConditionsMetForActivation() => CareerHintState.Safe("ability-activation", _activation);

    public override bool IsConditionsMetForCompletion() => CareerHintState.Safe("ability-completion", _completion);

    public override void OnDeactivate() => _onScreen.Reset();

    private bool UsedOrShownLongEnough()
    {
        if (_onScreen.Seconds < ShownSeconds && !CareerHintState.AbilityWasUsed())
            return false;

        _onScreen.Reset();
        return true;
    }

    private bool KeyIsBoundForACareerHero()
    {
        if (Mission.Current?.Mode != MissionMode.Battle || CareerHintState.Ability() == null)
            return false;

        string key = CareerHintState.AbilityKeyName();
        if (string.IsNullOrEmpty(key))
            return false;

        if (key != _shownKey)
        {
            GameTexts.SetVariable(KeyVariable, key);
            _shownKey = key;
        }

        _onScreen.Mark(Mission.Current!, Mission.Current!.CurrentTime);
        return true;
    }
}

/// <summary>What the career steps read from the game. Services resolve on first use, never in a step's constructor.</summary>
internal static class CareerHintState
{
    private static ICareerDataService? _careers;
    private static ICareerRegistry? _registry;
    private static ICareerAbilityService? _abilities;
    private static IAbilityInputAdapter? _input;

    internal static bool IsCareerPageOpen =>
        GameStateManager.Current?.ActiveState is CareerScreenGameState { IsSwitchMode: false };

    internal static Hero? CareerHero()
    {
        var hero = Campaign.Current != null ? CharacterObject.PlayerCharacter?.HeroObject : null;
        if (hero == null)
            return null;

        _careers ??= IoC.Resolve<ICareerDataService>();
        return _careers.HasCareer(hero.StringId) ? hero : null;
    }

    internal static CareerAbility? Ability()
    {
        var hero = CareerHero();
        var agent = Mission.Current?.MainAgent;
        if (hero == null || agent == null || !CareerHeroIdentityGate.IsCareerHeroAgent(agent, hero))
            return null;

        _registry ??= IoC.Resolve<ICareerRegistry>();
        _abilities ??= IoC.Resolve<ICareerAbilityService>();
        return _abilities.GetOrCreateAbility(hero.StringId, _registry, _careers!);
    }

    internal static string AbilityKeyName()
    {
        _input ??= IoC.Resolve<IAbilityInputAdapter>();
        return _input.ActivationKeyName ?? "";
    }

    internal static bool AbilityWasUsed()
    {
        var ability = Ability();
        if (ability == null)
            return false;

        var state = CareerEnergyBarStateMapper.Map(ability);
        return state.IsActive || state.IsCooldown;
    }

    internal static bool Safe(string site, Func<bool> test)
    {
        try
        {
            return test();
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("FirstUseHints", site, ex);
            return false;
        }
    }
}
