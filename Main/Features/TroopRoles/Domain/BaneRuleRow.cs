using System.Collections.Generic;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// One rule of the <c>banes</c> block of troop_roles.json (#1652 slice 8): a weapon deals more damage to a victim of the listed races. It matches a weapon
/// whose item is one of <see cref="Items"/>, or whose item culture is one of <see cref="ItemCultures"/> and whose weapon class is one of
/// <see cref="WeaponClasses"/> (none listed means every class), in the hands of a troop of one of <see cref="WielderCultures"/> (none listed means anyone). <see cref="Races"/> maps a race name to the percent of extra damage, 1 to 300. Ids and names
/// are data: nothing in the code names one.
/// </summary>
public sealed class BaneRuleRow
{
    /// <summary>The item culture ids the culture selector matches.</summary>
    public List<string>? ItemCultures { get; set; }

    /// <summary>The weapon class names the culture selector is limited to; none or an empty list means every class. The item selector is never narrowed by it.</summary>
    public List<string>? WeaponClasses { get; set; }

    /// <summary>The item ids the item selector matches, whatever their weapon class.</summary>
    public List<string>? Items { get; set; }

    /// <summary>
    /// The culture ids of the troops the rule works for; none or an empty list means every wielder. A culture's troops can carry another culture's weapons,
    /// so a rule that selects by the item alone reaches them too.
    /// </summary>
    public List<string>? WielderCultures { get; set; }

    /// <summary>The victim races and the percent more damage each takes.</summary>
    public Dictionary<string, float>? Races { get; set; }
}
