using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Features.Autorun.Scenario;
using TAOM.Features.StoryMissions.Domain;

namespace TAOM.Tests.Features.Autorun.Scenario;

/// <summary>A hand-written host: tests set the screen and the clock, and read back what the driver asked for.</summary>
internal sealed class FakeCampaignAutorunHost : ICampaignAutorunHost
{
    public AutorunScreen ScreenValue = AutorunScreen.MainMenu;
    public string? InquiryTitle;
    public bool NoticeOpen;
    /// <summary>Another notice follows each one that is hidden.</summary>
    public bool NoticeStays;
    public bool StartResult = true;
    public bool LoadResult = true;
    public string LoadMessage = "save='TAOMAutorun_load_1' appVersion='v1.5.7' taom='v2.0.43' taomBuild='2.0.43.0'";
    public bool CreationReady = true;
    public string? CreationProblem;
    public bool FastForwardChanged;
    public bool WaitMenuActive;
    public double DaysPerFastForwardTick;
    public bool TimeLockedValue;
    public double Days = double.NaN;
    public string? ActiveStateNameValue;
    public string Prepared = "autosave off, holding";
    public bool RestoreThrows;
    public bool WriteThrows;
    public bool ScreenThrows;

    public int Starts;
    public int Loads;
    public string? LastSaveName;
    public int VideoFinishes;
    public int CreationCalls;
    public int PrepareCalls;
    public int Restores;
    public int Ends;
    public int Quits;
    public int InquiriesHidden;
    public int NoticesHidden;
    public string? CreationCulture;
    public float LastSpeed;
    public int FastForwardCalls;
    public Action? OnStart;
    public Action? OnLoad;
    public readonly Dictionary<string, string> Files = new();
    public readonly List<string> Order = new();

    public AutorunScreen Screen => ScreenThrows ? throw new InvalidOperationException("screen") : ScreenValue;

    public string? ActiveStateName => ActiveStateNameValue;

    public bool TimeLocked => TimeLockedValue;

    public double ElapsedDays => Days;

    public string? HideInquiry()
    {
        if (InquiryTitle == null)
            return null;

        var title = InquiryTitle;
        InquiryTitle = null;
        InquiryActiveValue = false;
        InquiriesHidden++;
        return title;
    }

    public bool SceneNotificationActive => NoticeOpen;

    public void HideSceneNotification()
    {
        NoticesHidden++;
        NoticeOpen = NoticeStays;
    }

    public bool EventWindowOpen;
    public int EventWindowsClosed;

    public bool CloseEventWindow()
    {
        if (!EventWindowOpen)
            return false;

        EventWindowsClosed++;
        EventWindowOpen = false;
        return true;
    }

    public bool StartNewCampaign()
    {
        Starts++;
        if (StartResult)
            OnStart?.Invoke();
        return StartResult;
    }

    public bool LoadCampaign(string saveName, out string message)
    {
        Loads++;
        LastSaveName = saveName;
        message = LoadMessage;
        OnLoad?.Invoke();
        return LoadResult;
    }

    public bool FinishVideo()
    {
        VideoFinishes++;
        return true;
    }

    public bool TryFinishCreation(string cultureId, out string? problem)
    {
        CreationCalls++;
        CreationCulture = cultureId;
        problem = CreationProblem;
        return CreationReady && CreationProblem == null;
    }

    public string PrepareMap()
    {
        PrepareCalls++;
        return Prepared;
    }

    public bool KeepFastForward(float speedUpMultiplier)
    {
        FastForwardCalls++;
        LastSpeed = speedUpMultiplier;
        if (ScreenValue == AutorunScreen.MapMenu && !WaitMenuActive)
            return false;

        if (DaysPerFastForwardTick > 0.0 && !TimeLockedValue && !double.IsNaN(Days)
            && (ScreenValue == AutorunScreen.Map || (ScreenValue == AutorunScreen.MapMenu && WaitMenuActive)))
            Days += DaysPerFastForwardTick;

        return FastForwardChanged;
    }

    public void RestoreFocusSetting()
    {
        Order.Add("restore");
        Restores++;
        if (RestoreThrows)
            throw new InvalidOperationException("restore");
    }

    public void EndCampaign()
    {
        Order.Add("end");
        Ends++;
    }

    public void WriteFile(string name, string text)
    {
        Order.Add("write:" + name);
        if (WriteThrows)
            throw new InvalidOperationException("write");

        Files[name] = text;
    }

    public void Quit()
    {
        Order.Add("quit");
        Quits++;
    }

    /// <summary>A window queued behind <see cref="EventWindowOpen"/>: counts as open or waiting, and closing the open one leaves it.</summary>
    public bool EventWindowWaiting;

    public bool EventWindowOpenOrWaiting => EventWindowOpen || EventWindowWaiting;

    public bool StoryMenuOpens = true;
    public string StoryMenuMessage = "The story menu is open for 'helms_deep_defend'. Choose \"Open the mission\".";
    public bool StoryMenuShownValue;
    public string? OpenMenuIdValue;
    public bool OpenChoiceResult = true;
    public bool BackChoiceResult = true;
    public StoryOutcome? Verdict;

    public int StoryMenuCalls;
    public int OpenChoices;
    public int BackChoices;
    public string? LastMissionId;

    public bool OpenStoryMenu(string missionId, out string message)
    {
        StoryMenuCalls++;
        LastMissionId = missionId;
        message = StoryMenuMessage;
        return StoryMenuOpens;
    }

    public bool StoryMenuShown => StoryMenuShownValue;

    public string? OpenMenuId => OpenMenuIdValue;

    public bool ChooseOpenMission()
    {
        OpenChoices++;
        return OpenChoiceResult;
    }

    public bool ChooseBackToMap()
    {
        BackChoices++;
        return BackChoiceResult;
    }

    public StoryOutcome? StoryVerdict => Verdict;

    public readonly List<string> CommandsRun = new();
    public Func<string, string> CommandResult = c => "out of " + c;

    public string RunConsoleCommand(string commandLine)
    {
        CommandsRun.Add(commandLine);
        return CommandResult(commandLine);
    }

    public string? PendingOfferEventValue;
    public string PendingOfferChoicesValue = "Defend";
    public bool InquiryActiveValue;
    public bool AcceptResult = true;
    public string AcceptedTitle = "The Hornburg is besieged";
    public bool OfferMenuShownValue;
    public List<string> OfferedOptions = new() { "taom_story_offer_defend", "taom_story_offer_stand", "taom_story_offer_continue" };
    public int Accepts;
    public bool AcceptOpensMenu = true;
    public readonly List<(string Ids, bool Bot)> OfferChoices = new();

    public string? PendingOfferEvent => PendingOfferEventValue;

    public string PendingOfferChoices => PendingOfferChoicesValue;

    public bool InquiryActive => InquiryActiveValue;

    public bool AcceptOfferPopup(out string title)
    {
        Accepts++;
        title = AcceptedTitle;
        if (AcceptResult)
        {
            OfferMenuShownValue = AcceptOpensMenu;
            InquiryActiveValue = false;
            InquiryTitle = null;
        }

        return AcceptResult;
    }

    public bool OfferMenuShown => OfferMenuShownValue;

    public string? ChooseOfferOption(IReadOnlyList<string> optionIds, bool botPlays)
    {
        OfferChoices.Add((string.Join("|", optionIds), botPlays));
        return OfferedOptions.FirstOrDefault(optionIds.Contains);
    }

    public int OptionOffers = 1;
    public readonly List<string> OptionsSet = new();
    public int CreationCallsWhenOptionSet = -1;
    public LifeDeathFacts LifeDeathFactsValue = new(false, 0, 0, 0);

    public int SetCreationOption(string optionId, float value)
    {
        OptionsSet.Add(optionId + "=" + value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        CreationCallsWhenOptionSet = CreationCalls;
        return OptionOffers;
    }

    public bool MapTourStarts = true;
    public string MapTourMessage = "the tour runs";
    public string? MapTourEndValue;
    public readonly List<string> MapToursStarted = new();

    public bool StartMapTour(string planJson, out string message)
    {
        MapToursStarted.Add(planJson);
        message = MapTourMessage;
        return MapTourStarts;
    }

    public string? MapTourEnd => MapTourEndValue;

    public LifeDeathFacts LifeDeathFacts => LifeDeathFactsValue;
}
