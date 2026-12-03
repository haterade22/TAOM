using System;
using System.Collections.Generic;
using TAOM.Client.Adapters;
using TAOM.Client.Features.SeatOfSeeing.CompanyCards;
using TAOM.Features.BattleHud.UI;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Tests.Features.SeatOfSeeing;

/// <summary>A scripted engine for the company cards session: facts, the companies and the clocks are fields, every write is recorded.</summary>
internal sealed class FakeCompanyCardsAdapter : ICompanyCardsAdapter
{
    internal CardFacts Facts = new(SettingOn: true, Seated: true, FordsOfWar: false, NetworkSession: false, Deployment: false, OrderUiPresent: true,
        HideBattleUi: false, CursorShown: true, UiHidden: false);

    internal CardsPage Page = new(1920f, 1f);
    internal float Real;
    internal float Mission;
    internal List<CompanyRead> Companies = new();
    internal readonly HashSet<int> Selected = new();
    internal bool Panel;
    internal CardKeys Keys;
    internal Exception? ReadThrows;
    internal bool StripBuilds = true;
    internal (float X, float Y)? Centre = (10f, 20f);

    internal readonly List<(bool Shown, bool Clickable)> Strips = new();
    internal readonly List<bool> VanillaWrites = new();
    internal readonly List<(int Index, SeatSelectAction Action)> Selects = new();
    internal readonly List<int[]> SelectRanges = new();
    internal readonly List<bool> PollDetails = new();
    internal readonly List<string> PortraitAsks = new();
    internal int Drops;
    internal int FactReads;

    public CardFacts ReadFacts(bool settingOn)
    {
        FactReads++;
        if (ReadThrows != null)
            throw ReadThrows;
        return Facts with { SettingOn = settingOn };
    }

    public CardsPage ReadPage() => Page;

    public float MissionSeconds() => Mission;

    public float RealSeconds() => Real;

    public IReadOnlyList<CompanyRead> ReadCompanies(bool detail)
    {
        PollDetails.Add(detail);
        return Companies;
    }

    public bool IsSelected(int index) => Selected.Contains(index);

    public int SelectedCount => Selected.Count;

    public bool PanelOpen() => Panel;

    public CardKeys KeysDown() => Keys;

    public void Select(int index, SeatSelectAction action) => Selects.Add((index, action));

    public void SelectRange(IReadOnlyList<int> indices)
    {
        var copy = new int[indices.Count];
        for (var i = 0; i < indices.Count; i++)
            copy[i] = indices[i];
        SelectRanges.Add(copy);
    }

    public bool TryCentre(int index, out float x, out float y)
    {
        x = Centre?.X ?? 0f;
        y = Centre?.Y ?? 0f;
        return Centre.HasValue;
    }

    public void SetPortrait(CompanyCardVM card, string troopId) => PortraitAsks.Add(troopId);

    public Dictionary<int, CompanyMarksVM> Marks { get; } = new();

    public CompanyMarksVM MarksOf(int index) => Marks.TryGetValue(index, out var marks) ? marks : Marks[index] = new CompanyMarksVM();

    public bool ShowStrip(CompanyCardsVM vm, bool shown, bool clickable)
    {
        Strips.Add((shown, clickable));
        return shown && StripBuilds;
    }

    public void HideVanillaCards(bool hide) => VanillaWrites.Add(hide);

    public void Drop() => Drops++;
}
