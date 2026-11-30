using System.Collections.Generic;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TAOM.Features.MarshalsWord.Domain;

namespace TAOM.Client.Adapters;

/// <summary>
/// <see cref="IMarshalScreenAdapter"/> over the live mission. Its flags come from an <see cref="OrderFlagPool"/>, built as
/// <c>OrderTroopPlacer.AddOrderPositionEntity</c> builds one flag.
/// </summary>
internal sealed class MarshalScreenAdapter : IMarshalScreenAdapter
{
    private readonly Mission _mission;
    private readonly OrderFlagPool _flags;
    private readonly OrderArrowPool _arrows;
    private readonly RangeArcPool _ranges;

    internal MarshalScreenAdapter(Mission mission)
    {
        _mission = mission;
        _flags = new OrderFlagPool(mission);
        _arrows = new OrderArrowPool(mission);
        _ranges = new RangeArcPool(mission);
    }

    public bool PlayerTeamExists => _mission.PlayerTeam != null;

    public void Say(MarshalMessage message) => InformationManager.DisplayMessage(new InformationMessage(TextFor(message).ToString()));

    public void SayCount(MarshalMessage message, int count) =>
        InformationManager.DisplayMessage(new InformationMessage(TextFor(message).SetTextVariable("COUNT", count).ToString()));

    public void ShowFlags(IReadOnlyList<MarshalFlagPoint> points)
    {
        var at = new List<Vec3>(points.Count);
        var facings = new List<Vec2>(points.Count);
        foreach (var point in points)
        {
            at.Add(new Vec3(point.X, point.Y, point.Z));
            facings.Add(new Vec2(point.DirX, point.DirY));
        }

        _flags.Show(at, facings, OrderMarkerSizing.FromTopScreen(formations: null));
    }

    public void HideFlags() => _flags.Hide();

    public void DropFlags() => _flags.Drop();

    public void ShowArrows(IReadOnlyList<ArrowPiece> pieces) => _arrows.Show(pieces);

    public void HideArrows() => _arrows.Hide();

    public void DropArrows() => _arrows.Drop();

    public void ShowRangeDashes(IReadOnlyList<RangeDash> dashes) => _ranges.Show(dashes);

    public void HideRangeDashes() => _ranges.Hide();

    public void DropRangeDashes() => _ranges.Drop();

    public float GroundZ(float x, float y, float z) => _ranges.GroundZ(x, y, z);

    private static TextObject TextFor(MarshalMessage message) => message switch
    {
        MarshalMessage.QueueFull => new TextObject("{=taom_marshal_queue_full}A selected company already has twelve orders waiting. The order was not given."),
        MarshalMessage.FireFree => new TextObject("{=taom_marshal_fire_free}The archers fire at will."),
        MarshalMessage.FireOnWord => new TextObject("{=taom_marshal_fire_on_word}The archers draw and hold until you give the word, or for 14 seconds at most."),
        MarshalMessage.FireMassed => new TextObject("{=taom_marshal_fire_massed}The archers draw and hold, and the word is given for you once most of them are ready. A bow is held for 14 seconds at most."),
        MarshalMessage.HoldOn => new TextObject("{=taom_marshal_hold_on}The selected companies hold the line: shielded foot soldiers in a shield wall, circle or square stop attacking until you press Hold the Line again or order a charge."),
        MarshalMessage.HoldOff => new TextObject("{=taom_marshal_hold_off}The selected companies fight again."),
        MarshalMessage.MarchAndFight => new TextObject("{=taom_marshal_msg_march_and_fight}{COUNT} companies ride to ruin."),
        MarshalMessage.Guard => new TextObject("{=taom_marshal_msg_guard}{COUNT} companies keep watch."),
        MarshalMessage.WordGiven => new TextObject("{=taom_marshal_word_given}The word is given."),
        _ => new TextObject("{=taom_marshal_fault}Marshal's Word failed and is off until this scene ends. Your orders work as before."),
    };
}
