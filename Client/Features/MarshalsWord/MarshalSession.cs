using System;
using System.Collections.Generic;
using TAOM.Adapters;
using TAOM.Client.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.MarshalsWord;
using TAOM.Features.MarshalsWord.Domain;
using TAOM.Features.SeatOfSeeing;
using TAOM.Features.OrderFlagColour;

namespace TAOM.Client.Features.MarshalsWord;

/// <summary>
/// Marshal's Word for one mission (build-spec section 2), built once by <see cref="MarshalView"/> and finished by both teardown paths, where
/// the screen tick, the mission tick and the capture run in a try whose throw latches <see cref="MarshalHooks.IsLive"/> off, clears the hooks,
/// writes one fail line and makes a capture answer "not queued" so vanilla runs the order.
/// </summary>
internal sealed class MarshalSession : IMarshalHookSink
{
    private const float FlagRefreshSeconds = 0.25f;

    private readonly IMarshalOrderAdapter _orders;
    private readonly IMarshalOutlines _outlines;
    private readonly IMarshalScreenAdapter _screen;
    private readonly IMarshalSettingsProvider _settings;
    private readonly Func<bool> _mayRun;
    private readonly IOutcomeLog _outcomes;
    private readonly IModLogger _logger;
    private readonly string _key;
    private readonly MarshalQueueDriver _queue;
    private readonly MarshalMarchDriver _march;
    private readonly MarshalFireDriver _fire;
    private readonly MarshalThrowerDriver _throwers;
    private readonly MarshalStanceDriver? _stances;
    private readonly MarshalMarkWatch _marks;
    private readonly MarshalProofWatch _proofs;
    private readonly OutcomeCounter _arrowRefreshes;
    private readonly MarshalRangeArcs _ranges;

    private bool _answerYes;
    private bool _live;
    private bool _finished;
    private bool _flagsShown;
    private bool _arrowsShown;
    private bool _arrowsPassed;
    private int _flagVersion = -1;
    private float _flagDue;
    private bool _showOutlines;
    private bool _showHover;
    private double _realTime;

    private bool _agentCleanupOwed;

    // Raised from an engine callback that may not run on the thread that reads it, so it is one volatile bool.
    private volatile bool _decisionDue = true;

    internal MarshalSession(IMarshalOrderAdapter orders, IMarshalFireAdapter fire, IMarshalThrowerAdapter throwers, IMarshalOutlines outlines, IMarshalScreenAdapter screen,
        IMarshalSettingsProvider settings, Func<bool> mayRun, IOutcomeLog outcomes, IModLogger logger, string missionKey, IMarshalStanceAdapter? stances = null)
    {
        _orders = orders;
        _outlines = outlines;
        _screen = screen;
        _settings = settings;
        _mayRun = mayRun;
        _outcomes = outcomes;
        _logger = logger;
        _key = missionKey;
        _queue = new MarshalQueueDriver(orders, outcomes, missionKey);
        _march = new MarshalMarchDriver(orders, outcomes, missionKey);
        _fire = new MarshalFireDriver(orders, fire, outcomes, logger, _screen.Say, missionKey);
        _throwers = new MarshalThrowerDriver(throwers, outcomes, logger, missionKey);
        _stances = stances == null ? null : new MarshalStanceDriver(orders, stances, settings, outcomes, _screen.SayCount, missionKey);
        if (_stances != null)
            _queue.Engaged = _march.Engaged = _stances.IsEngaged;
        _marks = new MarshalMarkWatch(orders, outcomes, logger, missionKey);
        _proofs = new MarshalProofWatch(orders, outcomes, logger, missionKey);
        _arrowRefreshes = outcomes.Counter(MarshalChecks.ArrowRefreshCounterId);
        _ranges = new MarshalRangeArcs(orders, screen, outcomes, missionKey);
    }

    internal bool IsLive => _live;

    internal bool Faulted { get; private set; }

    internal MarshalOrderQueue Queue => _queue.Queue;

    /// <summary>Field trial: the archers' driver, for the verdicts it judged and the companies' holding counts.</summary>
    internal MarshalFireDriver Fire => _fire;

    /// <summary>Field trial: the throwers' driver, for the runs it holds and the table it publishes.</summary>
    internal MarshalThrowerDriver Throwers => _throwers;

    /// <summary>The stance driver (Ride to Ruin, Keep Watch), or null when the session was built with no stance adapter.</summary>
    internal MarshalStanceDriver? Stances => _stances;

    /// <summary>Field trial: the queue driver's counters of finished steps, of steps that patience ended and of steps that ended by arrival.</summary>
    internal (int Finished, int ByPatience, int ByArrival) StepsFinished => (_queue.Finished, _queue.EndedByPatience, _queue.EndedByArrival);

    /// <summary>Field trial: steps the capture stored.</summary>
    internal int StepsCaptured => _queue.Captured;

    /// <summary>Field trial: how the latest march ended, or "none" when none has.</summary>
    internal string MarchConclusion => _march.Conclusion;

    /// <summary>Field trial: how many marches have ended.</summary>
    internal int MarchesConcluded => _march.Concluded;

    /// <summary>Field trial: array commits the takeover laid out (a click or a drag), counted by the commit and not the preview.</summary>
    internal int ArraysSolved { get; private set; }

    /// <summary>Field trial: the latest mark-effect read of a company, or null.</summary>
    internal MarkSample? MarkReadOf(int company) => _marks.LatestOf(company);

    /// <summary>Field trial: the latest mark-effect verdict of a company, the one its check line carries, or null.</summary>
    internal MarkVerdict? MarkJudgedOf(int company) => _marks.JudgedOf(company);

    /// <summary>Field trial: the latest square line written, or null.</summary>
    internal SquareRead? LatestSquare => _proofs.LatestSquare;

    /// <summary>Field trial: how the spacing proof read the company with one rider, or null while it has not.</summary>
    internal SpacingReading? SpacingVerdict => _proofs.SpacingVerdict;

    /// <summary>Field trial: units that wear an outline this session painted.</summary>
    internal int OutlinesPainted => _outlines.PaintedCount;

    /// <summary>The mission changed mode. The kind of mission depends on the mode, so the answer is asked again until it is yes (section 2).</summary>
    internal void OnModeChange() => _decisionDue = true;

    /// <summary>
    /// Once per real frame, from <c>OnMissionScreenTick</c>, while live. The held keys only count with the order panel open. Writes the statics
    /// the patches read, and draws or hides the flags of the road ahead.
    /// </summary>
    internal void OnScreenTick(MarshalScreenInput input)
    {
        if (!_live)
            return;
        try
        {
            MarshalHooks.Arm(input.QueueKeyDown && input.PanelOpen, input.WidthsKeyDown && input.PanelOpen, _settings.KeepArray, _settings.ArriveTogether,
                input.MarkKeyDown && input.PanelOpen, _settings.HollowSquare, _settings.ThrowersFirst && !MarshalHooks.TrialThrowersOff, _settings.KeepShape,
                StanceHeldBy(input));
            if (!float.IsNaN(input.RealTime) && !float.IsInfinity(input.RealTime))
                _realTime = input.RealTime;
            _showOutlines = MarshalOutlineRule.Show(_settings.Outlines, input.PanelOpen, input.IndicatorsDown, SeatPresence.CommandMouse);
            _showHover = HoverOutlineRule.Show(_settings.HoverOutline, input.PointerOverUi);
            if (input.FirePressed)
                _fire.PressFire();
            if (input.WordPressed)
                _fire.PressWord();
            if (input.HoldPressed)
                _fire.HoldLine.Press();
            RefreshFlags(input);
        }
        catch (Exception ex)
        {
            Fault(ex);
        }
    }

    /// <summary>From <c>OnMissionTick</c>: pays what a fault owes, goes live when the answer is yes, then runs the queue, march, archers', mark and outline passes (section 2).</summary>
    internal void OnMissionTick()
    {
        if (_agentCleanupOwed)
            PayAgentCleanup();
        if (_finished || Faulted)
            return;
        try
        {
            if (!_live)
                TryBegin();
            if (!_live)
                return;
            _queue.Pass();
            _march.Pass(MarshalHooks.ArriveTogether);
            _throwers.Pass(MarshalHooks.ThrowersFirst);
            _fire.Pass();
            _stances?.Pass();
            _marks.Pass();
            _proofs.Pass();
            _outlines.Pass(_realTime, _showOutlines, _showHover);
            if (_rangeCompanies != null)
                _ranges.ReadCensus((float)_realTime, _rangeCompanies);
        }
        catch (Exception ex)
        {
            Fault(ex);
            PayAgentCleanup();
        }
    }

    /// <summary>
    /// Hands the capture an order of the player's own controller. True means it was stored (or swallowed because the queue is full) and
    /// vanilla must not run it. Any fault answers false, so the order runs.
    /// </summary>
    public bool TryCapture(MarshalOrderPayload payload)
    {
        if (!_live)
            return false;
        try
        {
            if (MarshalHooks.MarkArmed && payload.CanMark)
                return CaptureMark(payload);
            if (!MarshalHooks.QueueArmed && MarshalHooks.MarkArmed)
                return false;
            var result = _queue.Capture(payload.End, payload, payload.Describe());
            if (result == CaptureResult.Full)
                _screen.Say(MarshalMessage.QueueFull);
            return result != CaptureResult.Declined;
        }
        catch (Exception ex)
        {
            Fault(ex);
            return false;
        }
    }

    private bool CaptureMark(MarshalOrderPayload payload)
    {
        var mark = MarshalOrderPayload.ForMark(payload.Target!);
        var result = MarshalHooks.QueueArmed ? _queue.Capture(StepEnd.AtOnce, mark, mark.Describe()) : _queue.CaptureMark(mark);
        if (result == CaptureResult.Declined && MarshalHooks.QueueArmed)
            result = _queue.CaptureMark(mark);
        if (result == CaptureResult.Full)
            _screen.Say(MarshalMessage.QueueFull);
        return result != CaptureResult.Declined;
    }

    public void PanelPress(PanelAction action, IReadOnlyList<int> companies)
    {
        if (!_live)
            return;
        try
        {
            switch (action)
            {
                case PanelAction.Fire:
                    _fire.PressFire(companies);
                    break;
                case PanelAction.Word:
                    _fire.PressWord(companies);
                    break;
                default:
                    _fire.HoldLine.Press(companies);
                    break;
            }
        }
        catch (Exception ex)
        {
            Fault(ex);
        }
    }

    public void ArraySolved(bool click, int companies)
    {
        if (!_live)
            return;
        ArraysSolved++;
        if (companies == 1)
            return;
        var kind = click ? "click" : "drag";
        _outcomes.Pass(MarshalChecks.ArrayId, _key + ":" + kind,
            "mission=" + _key + " kind=" + kind + " companies=" + companies.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    public void ShapeKept(float widthBefore, float widthAsked, int spacingReduction = 0)
    {
        if (!_live)
            return;
        var before = widthBefore.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
        var asked = widthAsked.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
        _logger.LogInfo("[Marshal] shape-kept mission=" + _key + " width before=" + before + " asked=" + asked);
        var detail = "mission=" + _key + " kind=drag companies=1 before=" + before + " asked=" + asked;
        if (spacingReduction > 0)
            _outcomes.Skip(MarshalChecks.ShapeKeptId, _key + ":ground-reduced", detail + " reason=ground-reduced");
        else if (MarshalShapeRules.WidthKept(widthBefore, widthAsked))
            _outcomes.Pass(MarshalChecks.ShapeKeptId, _key + ":drag", detail);
        else
            _outcomes.Fail(MarshalChecks.ShapeKeptId, _key + ":drag", detail);
    }

    public void ArrayFault(Exception exception)
    {
        _outcomes.Fail(MarshalChecks.ArrayId, _key + ":fault", "mission=" + _key + " reason=fault error=" + exception.GetType().Name);
        _logger.LogError($"[MarshalsWord] the array layout failed and is off for this mission, vanilla lays out orders: {exception}");
    }

    public void MarchRequested(IReadOnlyList<MarchTarget> targets)
    {
        if (_live)
            _march.Request(targets);
    }

    /// <summary>Both teardown paths call this: it unsubscribes, clears the statics and drops the flags, and makes no native call; whatever a fault still owed is forgotten with the mission.</summary>
    internal void Finish()
    {
        if (_finished)
            return;
        _finished = true;
        _live = false;
        _agentCleanupOwed = false;
        Teardown();
    }

    // Asked at the first tick and again after each mode change until the answer is yes. A mission can make its player team after the first
    // tick with no mode change, so while the answer is yes the player team is tested on every tick.
    private void TryBegin()
    {
        if (_decisionDue)
        {
            _decisionDue = false;
            var enabled = _settings.Enabled;
            _answerYes = enabled && _mayRun();
            if (!_answerYes)
                SkipWhyNotLive(enabled);
        }

        if (_answerYes && _screen.PlayerTeamExists)
            Begin();
    }

    private void SkipWhyNotLive(bool enabled)
    {
        var why = enabled ? "mission-refused" : "setting-off";
        _outcomes.Skip(MarshalChecks.CapturedId, _key + ":" + why, "mission=" + _key + " reason=" + why);
    }

    private void Begin()
    {
        _orders.DirectOrder += _queue.OnDirectOrder;
        _orders.AdvanceGiven += _throwers.OnAdvanceGiven;
        _orders.PlayerTeamChanged += OnPlayerTeamChanged;
        SubscribeStances();
        _orders.Attach();
        MarshalHooks.Begin(this);
        MarshalHooks.Arm(queue: false, keepWidths: false, _settings.KeepArray, _settings.ArriveTogether, hollowSquare: _settings.HollowSquare,
            throwersFirst: _settings.ThrowersFirst && !MarshalHooks.TrialThrowersOff, keepShape: _settings.KeepShape);
        _live = true;
    }

    private void SubscribeStances()
    {
        if (_stances == null)
            return;
        _orders.DirectOrder += _stances.OnDirectOrder;
        _orders.MoveGiven += _stances.OnMoveGiven;
        _queue.StepIssued += _stances.OnStepIssued;
    }

    private void UnsubscribeStances()
    {
        if (_stances == null)
            return;
        _orders.DirectOrder -= _stances.OnDirectOrder;
        _orders.MoveGiven -= _stances.OnMoveGiven;
        _queue.StepIssued -= _stances.OnStepIssued;
    }

    private StanceKind StanceHeldBy(MarshalScreenInput input)
    {
        if (!_settings.Stances || !input.PanelOpen)
            return StanceKind.None;
        return input.MarchKeyDown ? StanceKind.MarchAndFight : input.GuardKeyDown ? StanceKind.Guard : StanceKind.None;
    }

    private void OnPlayerTeamChanged()
    {
        _stances?.OnPlayerTeamChanged();
        _queue.OnPlayerTeamChanged();
        _march.OnPlayerTeamChanged();
        _fire.OnPlayerTeamChanged();
        _marks.OnPlayerTeamChanged();
        _proofs.OnPlayerTeamChanged();
        _throwers.OnPlayerTeamChanged();
        HideRanges();
    }

    private bool _allRoutes;

    /// <summary>The companies the arcs were last shown for, or null while they are hidden: the mission tick counts their soldiers (the screen tick must not).</summary>
    private int[]? _rangeCompanies;

    private void RefreshFlags(MarshalScreenInput input)
    {
        if (!input.PanelOpen)
        {
            if (_flagsShown)
                _screen.HideFlags();
            _flagsShown = false;
            HideArrows();
            HideRanges();
            return;
        }

        var version = _queue.Queue.Version;
        var changed = version != _flagVersion;
        var viewChanged = input.AllRoutesDown != _allRoutes;
        if (!changed && !viewChanged && input.RealTime < _flagDue)
            return;
        _flagDue = input.RealTime + FlagRefreshSeconds;
        if (changed || !_queue.Queue.IsEmpty)
        {
            _flagVersion = version;
            DrawFlags();
        }

        _allRoutes = input.AllRoutesDown;
        RefreshArrows(input.AllRoutesDown);
        RefreshRanges(input.RealTime);
    }

    private void DrawFlags()
    {
        var points = new List<MarshalFlagPoint>();
        var seen = new HashSet<long>();
        var route = new List<(float X, float Y)>();
        var heights = new List<float>();
        var ids = new List<long>();
        foreach (var company in _orders.SelectedCompanies())
        {
            route.Clear();
            heights.Clear();
            ids.Clear();
            foreach (var step in _queue.Queue.StepsOf(company))
            {
                if (step.Payload == null || !_orders.TryPoint(step.Payload, out var x, out var y, out var z))
                    continue;
                route.Add((x, y));
                heights.Add(z);
                ids.Add(step.Id);
            }

            for (var i = 0; i < route.Count; i++)
            {
                if (!seen.Add(ids[i]))
                    continue;
                OrderArrowhead.RouteHeading(route, i, out var dirX, out var dirY);
                points.Add(new MarshalFlagPoint(route[i].X, route[i].Y, heights[i], dirX, dirY));
            }
        }

        _screen.ShowFlags(points);
        _flagsShown = true;
    }

    private void HideArrows()
    {
        if (_arrowsShown)
            _screen.HideArrows();
        _arrowsShown = false;
    }

    private void RefreshArrows(bool all)
    {
        if (!_settings.OrderArrows || _orders.IsDeployment)
        {
            HideArrows();
            return;
        }

        var legs = new List<RouteLeg>();
        var companies = new List<int>(_orders.SelectedCompanies());
        if (all)
        {
            foreach (var own in _orders.OwnCompanies())
            {
                if (!companies.Contains(own))
                    companies.Add(own);
            }
        }

        foreach (var company in companies)
            legs.AddRange(MarshalRouteRules.Legs(_orders.ReadRoute(company), QueuedPoints(company)));
        var pieces = MarshalRouteRules.Pieces(legs, MarshalRouteRules.ShaftSegmentMetres, MarshalRouteRules.HeadMetres, MarshalRouteRules.ArrowBudget);
        _screen.ShowArrows(pieces);
        _arrowsShown = true;
        _arrowRefreshes.Pass();
        var arrows = 0;
        foreach (var piece in pieces)
            arrows += piece.IsHead ? 1 : 0;
        if (arrows > 0 && !_arrowsPassed)
        {
            _arrowsPassed = true;
            _outcomes.Pass(MarshalChecks.ArrowsId, _key, "mission=" + _key + " arrows=" + arrows.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    /// <summary>Unlike the arrows, the arcs show in a deployment too: where a company of archers is placed is where its range matters.</summary>
    private void RefreshRanges(float now)
    {
        if (!_settings.RangeArcs)
        {
            HideRanges();
            return;
        }

        var selected = _orders.SelectedCompanies();
        _rangeCompanies = new List<int>(selected).ToArray();
        _ranges.Refresh(now, selected);
    }

    private void HideRanges()
    {
        _rangeCompanies = null;
        _ranges.Hide();
    }

    private List<RoutePoint> QueuedPoints(int company)
    {
        var points = new List<RoutePoint>();
        foreach (var step in _queue.Queue.StepsOf(company))
        {
            if (!step.Started && step.Payload != null && _orders.TryPoint(step.Payload, out var x, out var y, out var z))
                points.Add(new RoutePoint(x, y, z));
        }

        return points;
    }

    private void Fault(Exception ex)
    {
        if (Faulted)
            return;
        Faulted = true;
        _live = false;
        Swallow(_screen.HideArrows);
        Swallow(_screen.HideRangeDashes);
        Swallow(_screen.HideFlags);
        _agentCleanupOwed = true;
        Swallow(Teardown);
        Swallow(() => _logger.LogError($"[MarshalsWord] Marshal's Word failed and is off for this mission, orders run as in the base game: {ex}"));
        Swallow(() => _outcomes.Fail(MarshalChecks.FaultId, _key, "mission=" + _key + " error=" + ex.GetType().Name));
        Swallow(() => _screen.Say(MarshalMessage.Faulted));
    }

    private void Teardown()
    {
        var owner = MarshalHooks.IsOwnedBy(this);
        Swallow(() =>
        {
            _orders.DirectOrder -= _queue.OnDirectOrder;
            _orders.AdvanceGiven -= _throwers.OnAdvanceGiven;
            _orders.PlayerTeamChanged -= OnPlayerTeamChanged;
            UnsubscribeStances();
            _orders.Detach();
        });
        if (owner)
        {
            Swallow(_fire.Summarize);
            Swallow(_throwers.Summarize);
            MarshalHooks.Clear();
        }

        if (!_agentCleanupOwed)
        {
            Swallow(_fire.Drop);
            Swallow(_outlines.Drop);
        }

        Swallow(_screen.DropFlags);
        Swallow(_screen.DropArrows);
        Swallow(_screen.DropRangeDashes);
    }

    /// <summary>What a fault owes the soldiers: every contour cleared and every callback flag turned off. The finish makes no native call, because the scene may be gone by then.</summary>
    private void PayAgentCleanup()
    {
        _agentCleanupOwed = false;
        Swallow(_outlines.ClearAll);
        Swallow(_outlines.Drop);
        Swallow(_fire.ReleaseAll);
        Swallow(_fire.Drop);
    }

    private void Swallow(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            _outcomes.Swallowed("MarshalsWord", "Teardown", ex);
        }
    }
}
