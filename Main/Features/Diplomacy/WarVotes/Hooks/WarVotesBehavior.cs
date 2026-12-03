using TaleWorlds.CampaignSystem;
using TAOM.Core.Logging;

namespace TAOM.Features.Diplomacy.WarVotes.Hooks;

/// <summary>Runs one waiting call-to-war vote for each campaign tick, and all of them before a save, so a save never holds one (#1697).</summary>
public sealed class WarVotesBehavior : CampaignBehaviorBase
{
    private readonly WarVoteQueue _queue;
    private readonly IModLogger _logger;
    private int _ran;

    public WarVotesBehavior(WarVoteQueue queue, IModLogger logger)
    {
        _queue = queue;
        _logger = logger;
        _queue.BeginCampaign();
    }

    public override void RegisterEvents()
    {
        CampaignEvents.TickEvent.AddNonSerializedListener(this, _ => RunOne());
        CampaignEvents.OnBeforeSaveEvent.AddNonSerializedListener(this, RunAll);
    }

    public override void SyncData(IDataStore dataStore)
    {
    }

    internal void RunAll()
    {
        var ran = 0;
        while (_queue.RunNext())
            ran++;
        if (ran > 0)
            _logger.LogInfo($"[WarVotes] {ran} call-to-war vote(s) ran before a save");
    }

    private void RunOne()
    {
        if (_queue.RunNext())
            _ran++;
        if (_ran == 0 || _queue.Count > 0)
            return;
        _logger.LogInfo($"[WarVotes] {_ran} call-to-war vote(s) ran, one for each tick");
        _ran = 0;
    }
}
