using System;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.BattleHud.UI;

/// <summary>
/// What the plate under the name of the soldier at the crosshair shows (#1722): his role, its words and the marks of what his hits leave. The owner asks
/// <see cref="IsNewTarget"/> each frame and builds only on a true answer, so a frame on the same soldier costs one reference compare. The target is compared
/// and never read, so a soldier who is gone does no harm here.
/// </summary>
internal sealed class CrosshairRoleLine
{
    /// <summary>How many marks fit beside the words; a troop with more shows its first ones, in the order of <see cref="EffectMark"/>.</summary>
    public const int MostMarks = 4;

    /// <summary>The role row's height; it fits the engine's action row and the space below it. The effects row adds <see cref="EffectsRowHeight"/> under it.</summary>
    public const float PlateHeight = 36f;

    /// <summary>The height of the active-effects row under the role row when the target carries lasting effects.</summary>
    public const float EffectsRowHeight = 28f;

    /// <summary>In the row under the name. The engine keeps that row for an action ("Talk") and it is empty in a battle.</summary>
    public const float RowOffset = -43f;

    /// <summary>Below that row, for a soldier with an action.</summary>
    public const float BelowOffset = -3f;

    /// <summary>How many roles there are: the values of <see cref="TroopRoleFunction"/>, which run from 0 without a gap.</summary>
    public static readonly int Roles = Enum.GetValues(typeof(TroopRoleFunction)).Length;

    private object? _target;
    private int _marks;

    public bool Shown { get; private set; }

    /// <summary>The <see cref="TroopRoleFunction"/> as a number: the place of its picture.</summary>
    public int Role { get; private set; }

    public string RoleName { get; private set; } = "";

    /// <summary>True when the target is another one than at the last question, or none any more.</summary>
    public bool IsNewTarget(object? target)
    {
        if (ReferenceEquals(_target, target))
            return false;
        _target = target;
        return true;
    }

    /// <summary>Null hides the line and keeps its words, so the next soldier of the same troop changes nothing but the visibility.</summary>
    public void Show(TroopMarkCard? card)
    {
        Shown = card != null;
        if (card == null)
            return;

        Role = (int)card.Function;
        RoleName = card.RoleName;
        _marks = 0;
        for (var i = 0; i < card.Marks.Count && i < MostMarks; i++)
            _marks |= 1 << (int)card.Marks[i];
    }

    public bool Has(EffectMark mark) => (_marks & (1 << (int)mark)) != 0;

    /// <summary>Where the plate stands for the text of the engine's action row and whether the target shows active effects.</summary>
    public static float OffsetFor(string? action, bool hasEffects) =>
        (string.IsNullOrEmpty(action) ? RowOffset : BelowOffset) + (hasEffects ? EffectsRowHeight : 0f);
}
