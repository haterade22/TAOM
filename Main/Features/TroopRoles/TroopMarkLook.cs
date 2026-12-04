using System.Text;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// The picture and the colour of an effect mark and the picture of a role (#1722), the same on the troop page, in the tree and in battle. The pictures are loose files in
/// <c>GUI/SpriteData/FactionMap</c> and drawn by <c>FactionImageWidget</c>. A colour is never the only sign: each mark has its own shape.
/// </summary>
public static class TroopMarkLook
{
    /// <summary>How many marks there are: the values of <see cref="EffectMark"/>.</summary>
    public const int Marks = 10;

    private static readonly string[] Icons = { "effect_bleed", "effect_puncture", "effect_poison", "effect_sunder", "effect_stun", "effect_slow", "effect_suppress", "effect_demoralize", "effect_knockdown", "effect_unsteady" };

    private static readonly string[] Colors = { "#FF9C86FF", "#FFB796FF", "#C8E68AFF", "#DBE3EEFF", "#FFD27AFF", "#9FE4D0FF", "#AED2FBFF", "#D6B4FFFF", "#CF9332FF", "#E3CB94FF" };

    /// <summary>The picture of a mark, 96 x 96, in its own colour: draw it untinted.</summary>
    public static string IconOf(EffectMark mark) => Icons[(int)mark];

    /// <summary>The colour of a mark's words, readable on a dark ground.</summary>
    public static string ColorOf(EffectMark mark) => Colors[(int)mark];

    /// <summary>The picture of a role, 64 x 64, white: tint it where it is drawn. The file's name is the function's id in <c>troop_roles.json</c>: "role_shock_cavalry".</summary>
    public static string IconOf(TroopRoleFunction function)
    {
        var name = function.ToString();
        var id = new StringBuilder("role", name.Length + 8);
        foreach (var letter in name)
        {
            if (char.IsUpper(letter))
                id.Append('_');
            id.Append(char.ToLowerInvariant(letter));
        }

        return id.ToString();
    }
}
