using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.MarshalsWord.Domain;

namespace TAOM.Features.MarshalsWord;

/// <summary>
/// Ride to Ruin, and keep watch (docs/features/marshal-stances.md): the table of companies on a stance and its 4 Hz pass in mission
/// time. Begins arrive from the engine's own order event (a Move given with a stance key held) or from a queued step that has just been
/// issued, and are applied at the next mission tick (the pass applies them first), because one line order raises its events in an order that ends with a clearing order for
/// every company. A direct order then ends a stance; the driver's own orders go through the master controller and raise none.
/// </summary>
internal sealed class MarshalStanceDriver
{
    private readonly IMarshalOrderAdapter _orders;
    private readonly IMarshalStanceAdapter _field;
    private readonly IMarshalSettingsProvider _settings;
    private readonly IOutcomeLog _outcomes;
    private readonly Action<MarshalMessage, int> _say;
    private readonly string _key;
    private readonly Dictionary<int, StanceEntry> _entries = new();
    private readonly List<(int Company, StanceKind Kind, float X, float Y, float Z)> _pending = new();
    private double _nextPass = double.NegativeInfinity;

    internal MarshalStanceDriver(IMarshalOrderAdapter orders, IMarshalStanceAdapter field, IMarshalSettingsProvider settings, IOutcomeLog outcomes,
        Action<MarshalMessage, int> say, string missionKey)
    {
        _orders = orders;
        _field = field;
        _settings = settings;
        _outcomes = outcomes;
        _say = say;
        _key = missionKey;
    }

    /// <summary>Companies on a stance now.</summary>
    internal int Count => _entries.Count;

    /// <summary>The company's stance, or null when it has none.</summary>
    internal StanceEntry? EntryOf(int company) => _entries.TryGetValue(company, out var entry) ? entry : null;

    /// <summary>The company is charging or halted to shoot on its stance, so the order point it holds is not where its road ends.</summary>
    internal bool IsEngaged(int company) => _settings.Stances && _entries.TryGetValue(company, out var entry) && entry.State == StanceState.Engaging;

    /// <summary>A Move was given with a stance key held (height last, NaN when unknown): remember it until the next tick.</summary>
    internal void OnMoveGiven(IReadOnlyList<int> companies, float x, float y, StanceKind kind, float z = float.NaN)
    {
        foreach (var company in companies)
            _pending.Add((company, kind, x, y, z));
    }

    /// <summary>
    /// A queued step was issued. A Move given with a stance key held starts the stance (its order point is read from the company at the next pass);
    /// any other step that is a new movement order (a mark too) ends the stance it had, as a direct one does.
    /// </summary>
    internal void OnStepIssued(IReadOnlyList<int> companies, StanceKind kind)
    {
        OnDirectOrder(companies);
        if (kind != StanceKind.None)
            OnMoveGiven(companies, float.NaN, float.NaN, kind);
    }

    /// <summary>A direct player order reached these companies: their stance ends.</summary>
    internal void OnDirectOrder(IReadOnlyList<int> companies)
    {
        foreach (var company in companies)
            _entries.Remove(company);
    }

    /// <summary>Each stored company number named a formation of the old team.</summary>
    internal void OnPlayerTeamChanged()
    {
        _pending.Clear();
        _entries.Clear();
    }

    /// <summary>Starts what the last orders asked, then every 0.25 s of mission time reads the field once and moves each company along its stance.</summary>
    internal void Pass()
    {
        ApplyPending();
        if (!_settings.Stances)
        {
            _entries.Clear();
            _nextPass = double.NegativeInfinity;
            return;
        }
        var now = _orders.Now;
        if (now < _nextPass)
            return;
        _nextPass = now + MarshalTuning.StancePassSeconds;
        if (_entries.Count == 0)
            return;

        var enemies = _field.ReadEnemies();
        var radius = _settings.GuardRadius;
        foreach (var company in _entries.Keys.ToList())
            PassOne(company, enemies, now, radius);
    }

    private void ApplyPending()
    {
        if (_pending.Count == 0)
            return;
        var requests = _pending.ToList();
        _pending.Clear();
        if (!_settings.Stances || _orders.IsDeployment)
        {
            _outcomes.Skip(MarshalChecks.StanceId, _key + ":not-started", "mission=" + _key + " reason=" + (_orders.IsDeployment ? "deployment" : "setting-off"));
            return;
        }

        var marching = 0;
        var guarding = 0;
        foreach (var (company, kind, askedX, askedY, askedZ) in requests)
        {
            var x = askedX;
            var y = askedY;
            var z = askedZ;
            if (!_orders.IsControllable(company) || (!(MarshalRouteRules.IsFinite(x) && MarshalRouteRules.IsFinite(y)) && !TryOrderPoint(company, out x, out y, out z)))
                continue;
            _entries[company] = StanceEntry.Begin(kind, x, y, z);
            if (kind == StanceKind.Guard)
                guarding++;
            else
                marching++;
        }

        if (marching > 0)
            _say(MarshalMessage.MarchAndFight, marching);
        if (guarding > 0)
            _say(MarshalMessage.Guard, guarding);
    }

    private bool TryOrderPoint(int company, out float x, out float y, out float z)
    {
        var route = _orders.ReadRoute(company);
        x = route.OrderPoint.X;
        y = route.OrderPoint.Y;
        z = route.OrderPoint.Z;
        return route.Position.IsFinite && MarshalRouteRules.IsFinite(x) && MarshalRouteRules.IsFinite(y);
    }

    private void PassOne(int company, IReadOnlyList<EnemyRead> enemies, double now, float radius)
    {
        if (!_orders.IsControllable(company))
        {
            Remove(company, "lost-control");
            return;
        }

        var read = _field.ReadCompany(company);
        if (read == null)
        {
            Remove(company, "unreadable");
            return;
        }

        var entry = _entries[company];
        var outcome = MarshalStanceRules.Transition(entry, read.Value with { Arrived = _orders.Arrived(company) }, enemies, now, radius);
        if (outcome.Entry.State == StanceState.Done)
        {
            _entries.Remove(company);
            _outcomes.Pass(MarshalChecks.StanceId, _key + ":" + KindName(entry.Kind) + ":arrived", Detail(entry.Kind, "arrived", company));
            return;
        }

        if (!Give(company, outcome.Step))
        {
            _outcomes.Skip(MarshalChecks.StanceId, _key + ":not-applied", "mission=" + _key + " reason=not-applied company=" + Number(company));
            return;
        }

        _entries[company] = outcome.Entry;

        if (outcome.Event != StanceEvent.None)
        {
            var name = outcome.Event.ToString().ToLowerInvariant();
            _outcomes.Pass(MarshalChecks.StanceId, _key + ":" + KindName(entry.Kind) + ":" + name, Detail(entry.Kind, name, company));
        }
    }

    private bool Give(int company, StanceStep step) => step.Act switch
    {
        StanceAct.Charge => _field.Charge(company, step.Target),
        StanceAct.MoveTo => _field.MoveTo(company, step.X, step.Y, step.Z),
        _ => true,
    };

    private void Remove(int company, string reason)
    {
        _entries.Remove(company);
        _outcomes.Skip(MarshalChecks.StanceId, _key + ":" + reason, "mission=" + _key + " reason=" + reason + " company=" + Number(company));
    }

    private string Detail(StanceKind kind, string what, int company) =>
        "mission=" + _key + " stance=" + KindName(kind) + " event=" + what + " company=" + Number(company);

    private static string KindName(StanceKind kind) => kind == StanceKind.Guard ? "guard" : "march";

    private static string Number(int value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
