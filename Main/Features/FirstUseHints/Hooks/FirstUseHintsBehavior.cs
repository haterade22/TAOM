using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TAOM.Core.Logging;

namespace TAOM.Features.FirstUseHints.Hooks;

/// <summary>
/// The interface tour's campaign entry point (#882). Built with <c>new</c> by <see cref="FirstUseHintsModule"/> for
/// every campaign, before any event and before a load's SyncData, so its constructor is the per-campaign reset of the
/// tour (pinned by FirstUseHintsWiringTests). It saves the accept, the decline and the completed hints, lists the pending hints for
/// the vanilla tutorial system and records each one the system completes. Every listener body is inside a try: an event
/// invokes its listeners with no try, and a hint must never fault a load or a frame.
/// </summary>
internal sealed class FirstUseHintsBehavior : CampaignBehaviorBase
{
    private const int TutorialPriority = 100;

    private readonly FirstUseHintsService _service;
    private readonly IModLogger _logger;
    private readonly Dictionary<string, CampaignTutorial> _tutorials = new(StringComparer.Ordinal);
    private bool _offerAbandoned;
    private bool _listingAbandoned;

    public FirstUseHintsBehavior(FirstUseHintsService service, IModLogger logger)
    {
        _service = service;
        _logger = logger;
        _service.ResetForNewSession();
    }

    public override void RegisterEvents()
    {
        CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
        CampaignEvents.TickEvent.AddNonSerializedListener(this, OnCampaignTick);
        CampaignEvents.CollectAvailableTutorialsEvent.AddNonSerializedListener(this, OnCollect);
        CampaignEvents.OnTutorialCompletedEvent.AddNonSerializedListener(this, OnTutorialCompleted);
    }

    public override void SyncData(IDataStore dataStore)
    {
        bool accepted = dataStore.IsSaving && _service.TourAccepted;
        bool declined = dataStore.IsSaving && _service.TourDeclined;
        List<string>? completed = dataStore.IsSaving ? new List<string>(_service.Completed) : null;
        dataStore.SyncData("_taomTourAccepted", ref accepted);
        dataStore.SyncData("_taomTourDeclined", ref declined);
        dataStore.SyncData("_taomHintsCompleted", ref completed);
        if (dataStore.IsLoading)
            _service.LoadFrom(accepted, completed, declined);
    }

    internal void OnSessionLaunched(CampaignGameStarter? starter)
    {
        try
        {
            _service.OnSessionLaunched();
        }
        catch (Exception ex)
        {
            _logger.LogError($"[FirstUseHints] the tutorial system did not start: {ex}");
        }
    }

    private void OnCampaignTick(float dt) => OnTick();

    internal void OnTick()
    {
        if (_offerAbandoned)
            return;

        try
        {
            _service.Tick();
        }
        catch (Exception ex)
        {
            _offerAbandoned = true;
            _logger.LogError($"[FirstUseHints] the tour offer failed, given up for this session: {ex}");
        }
    }

    internal void OnCollect(List<CampaignTutorial> tutorials)
    {
        if (_listingAbandoned)
            return;

        try
        {
            var pending = _service.PendingHints;
            for (int i = 0; i < pending.Count; i++)
            {
                if (!_tutorials.TryGetValue(pending[i], out var tutorial))
                {
                    tutorial = new CampaignTutorial(pending[i], TutorialPriority);
                    _tutorials[pending[i]] = tutorial;
                }

                tutorials.Add(tutorial);
            }
        }
        catch (Exception ex)
        {
            _listingAbandoned = true;
            _logger.LogError($"[FirstUseHints] listing the hints failed, given up for this session: {ex}");
        }
    }

    internal void OnTutorialCompleted(string tutorialTypeId)
    {
        try
        {
            _service.OnTutorialCompleted(tutorialTypeId);
        }
        catch (Exception ex)
        {
            _logger.LogError($"[FirstUseHints] recording the completed hint failed: {ex}");
        }
    }
}
