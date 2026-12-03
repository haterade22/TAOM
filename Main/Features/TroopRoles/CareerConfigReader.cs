using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using TAOM.Features.CareerSystem.Domain;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// Reads the careers block (#1690 slice 5) from troop_roles.json: <c>themes</c> (a name to a <c>hero</c> row and a <c>troops</c> row), and the maps <c>byArchetype</c>, <c>troopsByCulture</c>
/// and <c>heroByCareer</c> (a key to a theme name). A JSON null block is no block. A key that starts with an underscore is a note in the block, in a theme and in a map, but not in a hero or troops row. A block that is not an object, or a member it does not
/// know (a typo), skips the whole block with one count, so a typo never loads half. A theme needs both rows and nothing else, and each row is read and validated as a function row is, by
/// <c>readTraits</c> (member name, row), which counts its own skip. A row may hold only stack effects, because the hit hook reads nothing else (a stun would do nothing), and must hold one. A theme
/// that fails skips itself only, and so does a map row that names no loaded theme; a key of <c>byArchetype</c> must be a <see cref="CareerArchetype"/> name. Whether a career or a culture exists is
/// the data gate's (ShippedCareerEffectsTests).
/// </summary>
internal static class CareerConfigReader
{
    internal const string Section = "careers";
    private const string ThemesMember = "themes";
    private const string ByArchetypeMember = "byArchetype";
    private const string TroopsByCultureMember = "troopsByCulture";
    private const string HeroByCareerMember = "heroByCareer";
    private const string HeroMember = "hero";
    private const string TroopsMember = "troops";

    private static readonly IReadOnlyDictionary<string, int> NoRaces = new Dictionary<string, int>();
    private static readonly PropertyInfo[] TraitProperties = typeof(TraitSet).GetProperties();

    internal static void Read(JObject hand, CareerEffectsConfig into, Func<string, JToken, TraitSet?> readTraits, Action<string, string, string> skip)
    {
        var token = hand[Section];
        if (token == null || token.Type == JTokenType.Null)
            return;
        if (!(token is JObject block))
        {
            skip(Section, "", "the block must be an object with themes and maps");
            return;
        }
        foreach (var member in block.Properties())
        {
            if (!member.Name.StartsWith("_", StringComparison.Ordinal) && member.Name != ThemesMember && member.Name != ByArchetypeMember
                && member.Name != TroopsByCultureMember && member.Name != HeroByCareerMember)
            {
                skip(Section, member.Name, "not a member of the block (themes, byArchetype, troopsByCulture, heroByCareer)");
                return;
            }
        }
        if (block[ThemesMember] is { } themes && themes.Type != JTokenType.Null && !(themes is JObject))
        {
            skip(Section, ThemesMember, "themes must be an object");
            return;
        }
        if (block[ThemesMember] is JObject themeRows)
            ReadThemes(themeRows, into, readTraits, skip);
        var archetypes = Enum.GetNames(typeof(CareerArchetype));
        ReadMap(block, ByArchetypeMember, into.ByArchetype, into, skip, key => archetypes.Contains(key, StringComparer.Ordinal) ? null : "not a career archetype (" + string.Join(", ", archetypes) + ")");
        ReadMap(block, TroopsByCultureMember, into.TroopsByCulture, into, skip, null);
        ReadMap(block, HeroByCareerMember, into.HeroByCareer, into, skip, null);
    }

    private static void ReadThemes(JObject rows, CareerEffectsConfig into, Func<string, JToken, TraitSet?> readTraits, Action<string, string, string> skip)
    {
        foreach (var row in rows.Properties())
        {
            if (row.Name.StartsWith("_", StringComparison.Ordinal))
                continue;
            if (ReadTheme(row, readTraits, skip) is { } theme)
                into.Themes[row.Name] = theme;
        }
    }

    private static CareerTheme? ReadTheme(JProperty row, Func<string, JToken, TraitSet?> readTraits, Action<string, string, string> skip)
    {
        var name = row.Name;
        var where = Section + "." + ThemesMember;
        if (!(row.Value is JObject body))
        {
            skip(where, name, "a theme must be an object with a hero row and a troops row");
            return null;
        }
        foreach (var member in body.Properties())
        {
            if (!member.Name.StartsWith("_", StringComparison.Ordinal) && member.Name != HeroMember && member.Name != TroopsMember)
            {
                skip(where, name, "'" + member.Name + "' is not a member of a theme (hero, troops)");
                return null;
            }
        }
        var heroToken = body[HeroMember];
        var troopsToken = body[TroopsMember];
        if (heroToken == null || heroToken.Type == JTokenType.Null || troopsToken == null || troopsToken.Type == JTokenType.Null)
        {
            skip(where, name, "a theme needs both a hero row and a troops row");
            return null;
        }
        var hero = ReadSide(name + "." + HeroMember, heroToken, readTraits, skip);
        var troops = hero == null ? null : ReadSide(name + "." + TroopsMember, troopsToken, readTraits, skip);
        return hero == null || troops == null ? null : new CareerTheme(name, hero, troops);
    }

    private static TroopTraits? ReadSide(string member, JToken token, Func<string, JToken, TraitSet?> readTraits, Action<string, string, string> skip)
    {
        if (!(readTraits(member, token) is { } set))
            return null;
        var any = false;
        foreach (var property in TraitProperties)
        {
            var value = property.GetValue(set);
            if (value == null)
                continue;
            if (!(value is StackRow) || property.Name == nameof(TraitSet.Slow) || property.Name == nameof(TraitSet.Puncture))
            {
                skip(Section + "." + ThemesMember, member, "'" + property.Name + "' is not an effect of a career: only bleed, sunder, suppress and demoralize");
                return null;
            }
            any = true;
        }
        if (!any)
        {
            skip(Section + "." + ThemesMember, member, "the row holds no effect");
            return null;
        }
        return TroopTraitsBuilder.Build(set, NoRaces);
    }

    private static void ReadMap(JObject block, string member, Dictionary<string, CareerTheme> into, CareerEffectsConfig config, Action<string, string, string> skip, Func<string, string?>? keyProblem)
    {
        var token = block[member];
        if (token == null || token.Type == JTokenType.Null)
            return;
        var where = Section + "." + member;
        if (!(token is JObject rows))
        {
            skip(where, "", "must be an object of names to theme names");
            return;
        }
        foreach (var row in rows.Properties())
        {
            if (row.Name.StartsWith("_", StringComparison.Ordinal))
                continue;
            var problem = keyProblem?.Invoke(row.Name);
            var themeName = row.Value.Type == JTokenType.String ? row.Value.Value<string>() : null;
            if (problem != null)
                skip(where, row.Name, problem);
            else if (themeName == null || !config.Themes.TryGetValue(themeName, out var theme))
                skip(where, row.Name, "'" + row.Value + "' names no loaded theme");
            else
                into[row.Name] = theme;
        }
    }
}
