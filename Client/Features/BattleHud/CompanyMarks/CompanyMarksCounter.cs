using System;
using System.Collections.Generic;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TAOM.Features.TroopRoles;

namespace TAOM.Features.BattleHud.UI;

/// <summary>
/// Counts the living men of each company in turn (#1722) and writes the result to the company's <see cref="CompanyMarksVM"/>. From the
/// mission tick only (<see cref="CompanyMarksView"/> says why), one company at a time and at most <see cref="MenPerFrame"/> men in a frame, so a company of a thousand costs a
/// frame no more than a small one. A man who changes his place in the list between two frames may be counted twice or not at all; the next count, a second later, corrects it.
/// </summary>
internal sealed class CompanyMarksCounter
{
    internal const int MenPerFrame = 256;

    private readonly Mission _mission;
    private readonly TroopMarkBook _book;
    private readonly CompanyMarkRound _round = new();
    private readonly CompanyMarkCount _count = new();
    private readonly List<Formation> _companies = new();
    private Formation? _company;
    private int _man;

    internal CompanyMarksCounter(Mission mission, TroopMarkBook book)
    {
        _mission = mission;
        _book = book;
    }

    /// <summary>A company has shown something: the pictures are needed.</summary>
    internal bool HasShown { get; private set; }

    internal void Tick(float dt)
    {
        _round.Pass(dt);
        if (_company == null && !Next())
            return;
        Count(_company!);
    }

    private bool Next()
    {
        if (_round.IsOver)
        {
            if (!_round.IsDue)
                return false;
            Gather();
            _round.Begin(_companies.Count);
            if (_round.IsOver)
                return false;
        }

        var company = _companies[_round.Place];
        if (!_round.IsDue && CompanyMarksVM.Of(company).IsCounted)
            return false;
        _round.Take();
        _company = company;
        _man = 0;
        _count.Begin();
        return true;
    }

    /// <summary>
    /// The companies with men on every team, as the engine's markers list them (MissionFormationMarkerVM.RefreshFormationMarkers), and the general's and the bodyguard's, which
    /// the Seat's standards show too.
    /// </summary>
    private void Gather()
    {
        _companies.Clear();
        var teams = _mission.Teams;
        for (var t = 0; t < teams.Count; t++)
        {
            var formations = teams[t].FormationsIncludingSpecialAndEmpty;
            for (var i = 0; i < formations.Count; i++)
            {
                if (formations[i].CountOfUnits > 0)
                    _companies.Add(formations[i]);
                else
                    CompanyMarksVM.Of(formations[i]).Empty();
            }
        }
    }

    /// <summary>The men that Formation.ApplyActionOnEachUnit walks: the arrangement's, then the detached. They are the men of the engine's own count on the marker.</summary>
    private void Count(Formation company)
    {
        var placed = company.UnitsWithoutLooseDetachedOnes;
        var detached = company.DetachedUnits;
        var men = placed.Count + detached.Count;
        var end = Math.Min(men, _man + MenPerFrame);
        BasicCharacterObject? last = null;
        TroopMarkCard? card = null;
        for (; _man < end; _man++)
        {
            var character = ((_man < placed.Count ? placed[_man] : detached[_man - placed.Count]) as Agent)?.Character;
            if (!ReferenceEquals(character, last))
            {
                last = character;
                card = _book.Of(character);
            }

            _count.Add(card);
        }

        if (_man < men)
            return;
        _count.End();
        var marks = CompanyMarksVM.Of(company);
        marks.Show(_count);
        HasShown |= marks.IsShown;
        _company = null;
    }
}
