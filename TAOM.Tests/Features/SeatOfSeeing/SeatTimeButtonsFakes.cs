using System;
using System.Collections.Generic;
using TAOM.Client.Adapters;
using TAOM.Client.Features.SeatOfSeeing.TimeButtons;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Tests.Features.SeatOfSeeing;

/// <summary>A scripted engine for the time buttons session: the facts are a field, every write is recorded.</summary>
internal sealed class FakeSeatTimeButtonsAdapter : ISeatTimeButtonsAdapter
{
    internal TimeButtonFacts Facts = new(SettingOn: true, Seated: true, Allowed: true, BattleMode: true, HideBattleUi: false, UiHidden: false,
        CursorShown: true, Paused: false, Index: SeatTimeLadder.Normal, Ceiling: SeatTimeLadder.Fastest);

    internal Exception? ReadThrows;
    internal Exception? ShowThrows;
    internal bool ShowSucceeds = true;
    internal readonly List<(bool Shown, bool Clickable)> Shows = new();
    internal readonly List<TimeButtonLabel> Labels = new();
    internal int HintReads;
    internal int Drops;

    public TimeButtonFacts ReadFacts(bool settingOn)
    {
        if (ReadThrows != null)
            throw ReadThrows;
        return Facts with { SettingOn = settingOn };
    }

    public string LabelText(TimeButtonLabel label)
    {
        Labels.Add(label);
        return label.Paused ? "Paused" : label.Level + "x";
    }

    public TimeButtonHints ReadHints()
    {
        HintReads++;
        return new TimeButtonHints("Slower (PageDown)", "Pause or resume (Home)", "Faster (PageUp)");
    }

    public bool Show(SeatTimeButtonsVM vm, bool shown, bool clickable)
    {
        Shows.Add((shown, clickable));
        if (shown && ShowThrows != null)
            throw ShowThrows;
        return shown && ShowSucceeds;
    }

    public void Drop() => Drops++;
}
