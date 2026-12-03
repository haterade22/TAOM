using System;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// What one company shows (#1722): the role that at least half of its men have, and the marks that at least three in ten of them have, the greatest share first. The one home
/// of these limits, for every marker and card. One object counts one company after another, so a count allocates nothing.
/// </summary>
public sealed class CompanyMarkCount
{
    /// <summary>Per cent of the men who must have a role before the company shows its picture.</summary>
    public const int RoleShare = 50;

    /// <summary>Per cent of the men who must have a mark before the company shows it.</summary>
    public const int MarkShare = 30;

    /// <summary>The most marks on a marker or a card.</summary>
    public const int MaxMarks = 3;

    private static readonly int Roles = Enum.GetValues(typeof(TroopRoleFunction)).Length;

    private readonly int[] _withRole = new int[Roles];
    private readonly string[] _roleIcons = new string[Roles];
    private readonly int[] _withMark = new int[TroopMarkLook.Marks];
    private readonly EffectMark[] _marks = new EffectMark[MaxMarks];
    private int _men;

    /// <summary>The picture of the company's role; null for a mixed company.</summary>
    public string? RoleIcon { get; private set; }

    /// <summary>How many marks the company shows, 0 to <see cref="MaxMarks"/>.</summary>
    public int Marks { get; private set; }

    public EffectMark MarkAt(int place) => _marks[place];

    /// <summary>Forgets the last company.</summary>
    public void Begin()
    {
        Array.Clear(_withRole, 0, _withRole.Length);
        Array.Clear(_withMark, 0, _withMark.Length);
        _men = 0;
        RoleIcon = null;
        Marks = 0;
    }

    /// <summary>One living man. A man with no card (a troop without a role) still counts as a man, so the shares stay honest.</summary>
    public void Add(TroopMarkCard? card)
    {
        _men++;
        if (card == null)
            return;
        _withRole[(int)card.Function]++;
        _roleIcons[(int)card.Function] = card.RoleIcon;
        var marks = card.Marks;
        for (var i = 0; i < marks.Count; i++)
            _withMark[(int)marks[i]]++;
    }

    /// <summary>Takes the result after the last man.</summary>
    public void End()
    {
        var role = Greatest(_withRole, RoleShare);
        RoleIcon = role < 0 ? null : _roleIcons[role];
        while (Marks < MaxMarks)
        {
            var mark = Greatest(_withMark, MarkShare);
            if (mark < 0)
                return;
            _marks[Marks++] = (EffectMark)mark;
            _withMark[mark] = 0;
        }
    }

    /// <summary>The place of the greatest number that reaches the share, the first one of equals; -1 for none.</summary>
    private int Greatest(int[] numbers, int share)
    {
        var best = -1;
        for (var i = 0; i < numbers.Length; i++)
        {
            if (numbers[i] > 0 && numbers[i] * 100 >= _men * share && (best < 0 || numbers[i] > numbers[best]))
                best = i;
        }

        return best;
    }
}
