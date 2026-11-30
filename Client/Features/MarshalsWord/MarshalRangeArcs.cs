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
/// <see cref="MissileRangeRules.CensusSeconds"/> by <see cref="ReadCensus"/> in the mission tick, and its arc is laid again only when it moved,
/// turned or changed range, at most every <see cref="MissileRangeRules.LaySeconds"/>. Main thread only.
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

    /// <summary>
    /// Shows the arcs of the <paramref name="selected"/> companies that are ranged, at real time <paramref name="now"/>. Every ranged company gets
    /// an equal share of <see cref="MissileRangeRules.DashBudget"/>, and its dash and gap grow so the whole arc fits that share; a company that
    /// joins or leaves the share lays the others again.
    /// </summary>
    internal void Refresh(float now, IReadOnlyList<int> selected)
    {
        var changed = Forget(selected);
        var ranged = 0;
        foreach (var company in selected)
        {
            var arc = ArcOf(company);
            changed |= Count(arc);
            if (arc.Ranged)
                ranged++;
        }

        var share = ranged > 0 ? MissileRangeRules.DashBudget / ranged : 0;
        foreach (var company in selected)
            changed |= Update(company, _companies[company], now, share);

        if (!changed && _shown)
            return;
        _dashes.Clear();
        foreach (var company in selected)
            _dashes.AddRange(_companies[company].Dashes);

        _screen.ShowRangeDashes(_dashes);
        _shown = true;
    }

    /// <summary>
    /// Mission tick: counts the soldiers of each <paramref name="selected"/> company whose census is due, at real time <paramref name="now"/>.
    /// The walk over a formation's units must not run in the screen tick, where the engine's agent tick can change the unit lists. A read that
    /// throws is logged once, leaves that company with no arc until the next census, and never reaches the session's fault latch.
    /// </summary>
    internal void ReadCensus(float now, IReadOnlyList<int> selected)
    {
        foreach (var company in selected)
        {
            var arc = ArcOf(company);
            if (arc.Counted && now < arc.CensusDue)
                continue;
            try
            {
                arc.Census = _orders.ReadRangeCensus(company);
            }
            catch (Exception ex)
            {
                arc.Census = default;
                _outcomes.Swallowed("MarshalsWord", "RangeCensus", ex);
            }

            arc.CensusDue = now + MissileRangeRules.CensusSeconds;
            arc.Counted = true;
        }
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

    private CompanyArc ArcOf(int company)
    {
        if (!_companies.TryGetValue(company, out var arc))
        {
            arc = new CompanyArc { Company = company };
            _companies[company] = arc;
        }

        return arc;
    }

    /// <summary>Judges the census the mission tick read (none yet: not ranged). True when the company stopped being ranged.</summary>
    private bool Count(CompanyArc arc)
    {
        var census = arc.Census;
        arc.Ranged = arc.Counted && MissileRangeRules.IsRangedCompany(census.Units, census.Armed) && census.FlatRange >= MissileRangeRules.MinRangeMetres;
        if (arc.Ranged)
            return false;
        var had = arc.Laid;
        arc.Laid = false;
        arc.Dashes.Clear();
        return had;
    }

    private bool Update(int company, CompanyArc arc, float now, int share)
    {
        if (!arc.Ranged)
            return false;
        var census = arc.Census;
        var reshare = arc.Laid && arc.Share != share;
        if (arc.Laid && !reshare && now < arc.LayDue)
            return false;
        var front = _orders.ReadRangeFront(company);
        var key = new ArcKey(front.Position.X, front.Position.Y, MissileRangeRules.FacingAngle(front), census.FlatRange);
        if (arc.Laid && !reshare && !MissileRangeRules.NeedsNewArc(arc.Key, key))
            return false;

        arc.Dashes.Clear();
        var line = MissileRangeRules.FrontArc(front, census.FlatRange, _ground);
        var scale = MissileRangeRules.FitScale(line, share);
        MissileRangeRules.Dashes(line, _ground, share, arc.Dashes, MissileRangeRules.DashMetres * scale, MissileRangeRules.GapMetres * scale);
        arc.Key = key;
        arc.Share = share;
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
        internal int Company { get; set; }

        internal bool Ranged { get; set; }

        internal int Share { get; set; }

        internal bool Counted { get; set; }

        internal float CensusDue { get; set; }

        internal RangeCensus Census { get; set; }

        internal bool Laid { get; set; }

        internal float LayDue { get; set; }

        internal ArcKey Key { get; set; }

        internal List<RangeDash> Dashes { get; } = new();
    }
}
