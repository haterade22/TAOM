using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Localization;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>The words for the ground: what a kind is, what it does for a group or for one squad, and which kinds a squad likes. A hex with no special ground is a field.</summary>
internal static class BoardGroundText
{
    private static readonly HexKind[] Kinds = { HexKind.Wood, HexKind.Stony, HexKind.Grass, HexKind.Marsh, HexKind.Barren };

    internal static string Name(HexKind kind) => Line(kind switch
    {
        HexKind.Wood => "{=TAOM_BIS_Ground_Wood}Woods",
        HexKind.Stony => "{=TAOM_BIS_Ground_Stony}Stony ground",
        HexKind.Grass => "{=TAOM_BIS_Ground_Grass}Grassland",
        HexKind.Marsh => "{=TAOM_BIS_Ground_Marsh}Marsh",
        HexKind.Barren => "{=TAOM_BIS_Ground_Barren}Barren ground",
        HexKind.Blocked => "{=TAOM_BIS_Ground_Rocks}Rocks",
        _ => "{=TAOM_BIS_Ground_Open}Field",
    });

    /// <summary>The line under the board for the hex under the pointer: for the chosen squad on special ground, else what the ground is good for.</summary>
    internal static string Hint(HexKind kind, PieceStats? squad) => squad != null && kind is not (HexKind.Open or HexKind.Blocked)
        ? Line("{=TAOM_BIS_Ground_For}{GROUND}, for this squad: {EFFECTS}", ("GROUND", Name(kind)), ("EFFECTS", For(squad, squad.On(kind))))
        : Rule(kind);

    /// <summary>What a kind of ground is good and bad for, in one sentence.</summary>
    internal static string Rule(HexKind kind) => kind switch
    {
        HexKind.Open => Line("{=TAOM_BIS_Ground_FieldRule}Field: open ground. One step for everyone, charges run freely, and no cover from missiles."),
        HexKind.Blocked => Line("{=TAOM_BIS_Hint_Rocks}Rocks: nobody passes, and nobody shoots through."),
        HexKind.Wood => Line("{=TAOM_BIS_Ground_WoodRule}Woods: cover for foot against missiles. Slow, most of all for riders, and no charge."),
        HexKind.Stony => Line("{=TAOM_BIS_Ground_StonyRule}Stony ground: a battle line, spears and pikes hold it well. Slow, and no charge."),
        HexKind.Grass => Line("{=TAOM_BIS_Ground_GrassRule}Grassland: riders and all who charge strike better from it."),
        HexKind.Marsh => Line("{=TAOM_BIS_Ground_MarshRule}Marsh: slow, and hard to defend hand to hand. Skirmishers and outriders do not mind it."),
        _ => Line("{=TAOM_BIS_Ground_BarrenRule}Barren ground: a clear shot for shooters, and no shelter for anyone."),
    };

    /// <summary>The kinds that help a squad, its home first; empty when none does.</summary>
    internal static string Likes(PieceStats stats)
    {
        var good = Kinds.Where(k => stats.On(k).WorthTo(stats) > 0).OrderByDescending(k => stats.On(k).Home).ThenByDescending(k => stats.On(k).WorthTo(stats)).Select(Name).ToList();
        return good.Count == 0 ? "" : Line("{=TAOM_BIS_Ground_Likes}Good ground: {GROUNDS}", ("GROUNDS", string.Join(", ", good)));
    }

    /// <summary>The ground under the attacker in the reasons of a forecast.</summary>
    internal static string Own(int points) => Line("{=TAOM_BIS_Why_GroundOwn}Your ground: {POINTS} attack", ("POINTS", Signed(points)));

    /// <summary>The ground under the target in the reasons of a forecast.</summary>
    internal static string Theirs(int points) => Line("{=TAOM_BIS_Why_GroundTheirs}Their ground: {POINTS} defence", ("POINTS", Signed(points)));

    /// <summary>The names of the groups of one row of the guide to a hex.</summary>
    internal static string Groups(IEnumerable<GroundGroup> groups) => string.Join(", ", groups.Select(group => Line(group switch
    {
        GroundGroup.All => "{=TAOM_BIS_Group_All}Everyone",
        GroundGroup.Others => "{=TAOM_BIS_Group_Others}Everyone else",
        GroundGroup.Foot => "{=TAOM_BIS_Group_Foot}Foot",
        GroundGroup.BattleLine => "{=TAOM_BIS_Group_BattleLine}Lines, shields, spears, pikes",
        GroundGroup.Shooters => "{=TAOM_BIS_Group_Shooters}Shooters",
        GroundGroup.Chargers => "{=TAOM_BIS_Group_Chargers}Foot that charges",
        GroundGroup.Skirmishers => "{=TAOM_BIS_Group_Skirmishers}Skirmishers, outriders",
        GroundGroup.Riders => "{=TAOM_BIS_Group_Riders}Riders",
        _ => "{=TAOM_BIS_Group_Beasts}Beasts",
    })));

    /// <summary>The row of the popup on home ground, for every special kind: the role data gives a kingdom its home.</summary>
    internal static (string Label, string Rule) Home() =>
        (Line("{=TAOM_BIS_Ground_HomeLabel}Home ground"), Line("{=TAOM_BIS_Ground_HomeRule}+1 attack or defence, no penalty and no stop of the charge; the steps stay"));

    /// <summary>What the ground does to a group: steps only where they are more than one.</summary>
    internal static string For(GroundEffect effect) => effect == GroundEffect.None
        ? Line("{=TAOM_BIS_Ground_NoEffect}no effect")
        : string.Join(", ", Lines(effect, shoots: true, charges: true, steps: effect.Steps != 1));

    /// <summary>What the ground does to one squad, its steps always.</summary>
    internal static string For(PieceStats stats, GroundEffect effect) => string.Join(", ", Lines(effect, stats.Missile != null, stats.ChargePercent > 0, steps: true));

    private static IEnumerable<string> Lines(GroundEffect effect, bool shoots, bool charges, bool steps)
    {
        if (steps)
            yield return Line("{=TAOM_BIS_Ground_Steps}steps: {COUNT}", ("COUNT", effect.Steps.ToString()));
        if (effect.MeleeAttack != 0)
            yield return Line("{=TAOM_BIS_Ground_MeleeAttack}{POINTS} attack hand to hand", ("POINTS", Signed(effect.MeleeAttack)));
        if (effect.MissileAttack != 0 && shoots)
            yield return Line("{=TAOM_BIS_Ground_MissileAttack}{POINTS} attack with missiles", ("POINTS", Signed(effect.MissileAttack)));
        if (effect.MeleeDefence != 0)
            yield return Line("{=TAOM_BIS_Ground_MeleeDefence}{POINTS} defence hand to hand", ("POINTS", Signed(effect.MeleeDefence)));
        if (effect.MissileDefence != 0)
            yield return Line("{=TAOM_BIS_Ground_MissileDefence}{POINTS} defence against missiles", ("POINTS", Signed(effect.MissileDefence)));
        if (effect.StopsCharge && charges)
            yield return Line("{=TAOM_BIS_Ground_NoCharge}no charge");
        if (effect.Home)
            yield return Line("{=TAOM_BIS_Ground_Home}home ground");
    }

    private static string Signed(int points) => points > 0 ? "+" + points : points.ToString();

    private static string Line(string text, params (string Key, string Value)[] values)
    {
        var line = new TextObject(text);
        foreach (var (key, value) in values)
            line.SetTextVariable(key, value);
        return line.ToString();
    }
}
