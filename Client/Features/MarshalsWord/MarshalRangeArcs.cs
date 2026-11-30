using System;
using System.Collections.Generic;
using TAOM.Adapters;
using TAOM.Client.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.MarshalsWord.Domain;

namespace TAOM.Client.Features.MarshalsWord;

/// <summary>
/// The range arcs of the selected ranged companies (docs/features/range-arc.md): a dashed gold front arc at the engine's missile range, stretched
/// downhill and shortened uphill. The session calls <see cref="Refresh"/> beside the order arrows; each company's soldiers are counted every
/// <see cref="MissileRangeRules.CensusSeconds"/>, and its arc is laid again only when it moved, turned or changed range, at most every
/// <see cref="MissileRangeRules.LaySeconds"/>. Main thread only.
/// </summary>
internal sealed class MarshalRangeArcs
{
    private readonly IMarshalOrderAdapter _orders;
    private readonly IMarshalScreenAdapter _screen;
    private readonly IOutcomeLog _outcomes;
    private readonly string _key;
    private readonly OutcomeCounter _lays;
    private readonly Func<float, float, float, float> _ground;
    private readonly Dictionary<int, CompanyArc> _companies = new();
    private readonly List<int> _gone = new();
    private readonly List<RangeDash> _dashes = new();
    private bool _shown;
    private bool _passed;

    internal MarshalRangeArcs(IMarshalOrderAdapter orders, IMarshalScreenAdapter screen, IOutcomeLog outcomes, string missionKey)
    {
        _orders = orders;
        _screen = screen;
        _outcomes = outcomes;
        _key = missionKey;
        _lays = outcomes.Counter(MarshalChecks.RangeArcLayCounterId);
        _ground = screen.GroundZ;
    }

    /// <summary>Shows the arcs of the <paramref name="selected"/> companies that are ranged, at real time <paramref name="now"/>.</summary>
    internal void Refresh(float now, IReadOnlyList<int> selected)
    {
        var changed = Forget(selected);
        foreach (var company in selected)
        {
            if (!_companies.TryGetValue(company, out var arc))
            {
                arc = new CompanyArc();
                _companies[company] = arc;
            }

            changed |= Update(company, arc, now);
        }

        if (!changed && _shown)
            return;
        _dashes.Clear();
        foreach (var company in selected)
        {
            foreach (var dash in _companies[company].Dashes)
            {
                if (_dashes.Count >= MissileRangeRules.DashBudget)
                    break;
                _dashes.Add(dash);
            }
        }

        _screen.ShowRangeDashes(_dashes);
        _shown = true;
    }

    /// <summary>Hides every arc and forgets the companies, so the next show counts and lays them afresh.</summary>
    internal void Hide()
    {
        if (_shown)
            _screen.HideRangeDashes();
        _shown = false;
        _companies.Clear();
    }

    private bool Forget(IReadOnlyList<int> selected)
    {
        _gone.Clear();
        foreach (var company in _companies.Keys)
        {
            if (!Contains(selected, company))
                _gone.Add(company);
        }

        foreach (var company in _gone)
            _companies.Remove(company);
        return _gone.Count > 0;
    }

    private bool Update(int company, CompanyArc arc, float now)
    {
        if (!arc.Counted || now >= arc.CensusDue)
        {
            arc.Census = _orders.ReadRangeCensus(company);
            arc.CensusDue = now + MissileRangeRules.CensusSeconds;
            arc.Counted = true;
        }

        var census = arc.Census;
        if (!MissileRangeRules.IsRangedCompany(census.Units, census.Armed) || !(census.FlatRange >= MissileRangeRules.MinRangeMetres))
        {
            var had = arc.Laid;
            arc.Laid = false;
            arc.Dashes.Clear();
            return had;
        }

        if (arc.Laid && now < arc.LayDue)
            return false;
        var front = _orders.ReadRangeFront(company);
        var key = new ArcKey(front.Position.X, front.Position.Y, MissileRangeRules.FacingAngle(front), census.FlatRange);
        if (arc.Laid && !MissileRangeRules.NeedsNewArc(arc.Key, key))
            return false;

        arc.Dashes.Clear();
        MissileRangeRules.Dashes(MissileRangeRules.FrontArc(front, census.FlatRange, _ground), _ground, MissileRangeRules.DashBudget, arc.Dashes);
        arc.Key = key;
        arc.Laid = true;
        arc.LayDue = now + MissileRangeRules.LaySeconds;
        _lays.Pass();
        if (!_passed && arc.Dashes.Count > 0)
        {
            _passed = true;
            _outcomes.Pass(MarshalChecks.RangeArcId, _key, Detail(company, census, arc.Dashes.Count));
        }

        return true;
    }

    private string Detail(int company, RangeCensus census, int dashes)
    {
        var up = MissileRangeRules.HeightRange(census.FlatRange, MissileRangeRules.CheckHeightMetres);
        var down = MissileRangeRules.HeightRange(census.FlatRange, -MissileRangeRules.CheckHeightMetres);
        return "mission=" + _key + " company=" + I(company) + " armed=" + I(census.Armed) + "/" + I(census.Units) + " speed=" + F(census.Speed)
            + " flat=" + F(census.FlatRange) + " arc_up10=" + F(up) + " engine_up10=" + F(census.EngineRangeHigher) + " arc_down10=" + F(down)
            + " engine_down10=" + F(census.EngineRangeLower) + " formation_max=" + F(census.FormationMaximum) + " dashes=" + I(dashes);
    }

    private static bool Contains(IReadOnlyList<int> list, int value)
    {
        foreach (var item in list)
        {
            if (item == value)
                return true;
        }

        return false;
    }

    private static string I(int value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static string F(float value) => value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

    private sealed class CompanyArc
    {
        internal bool Counted { get; set; }

        internal float CensusDue { get; set; }

        internal RangeCensus Census { get; set; }

        internal bool Laid { get; set; }

        internal float LayDue { get; set; }

        internal ArcKey Key { get; set; }

        internal List<RangeDash> Dashes { get; } = new();
    }
}
