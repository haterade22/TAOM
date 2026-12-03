using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TAOM.Core.Validation;

namespace TAOM.Features.LightenTheHost;

/// <summary>
/// The pure rules of Lighten the Host (docs/features/lighten-the-host.md): when a battle is big, which
/// options go down and to what, what a restore writes back, and the crash file's text. A value is only
/// ever lowered. A restore writes the old value only when the option still holds the value the battle
/// set, so a change the player makes in Options during the battle is kept.
/// </summary>
public static class LightenTheHostRules
{
    /// <summary>A target or restore value that means "write nothing for this option".</summary>
    public const int LeaveAsIs = -1;

    public const int DefaultAgentThreshold = 1500;

    public const int MinAgentThreshold = 500;

    public const int MaxAgentThreshold = 20000;

    public const string Tag = "[BigBattleGraphics]";

    public static readonly IReadOnlyList<HostGraphicsOption> Options =
        (HostGraphicsOption[])Enum.GetValues(typeof(HostGraphicsOption));

    /// <summary>
    /// The top option index: <c>NativeSelectionOptionData.GetOptionsLimit</c> less one (v1.5.7:
    /// CharacterDetail 5, ParticleDetail 3, NumberOfRagDolls 6, AnimationSamplingQuality 2,
    /// ShadowmapType 3), and 1 for ClothSimulation, a boolean option (<c>NativeOptions.GraphicsOptions</c>).
    /// </summary>
    public static int MaxLevel(HostGraphicsOption option) => option switch
    {
        HostGraphicsOption.AnimationSampling => 1,
        HostGraphicsOption.CharacterDetail => 4,
        HostGraphicsOption.ClothSimulation => 1,
        HostGraphicsOption.Ragdolls => 5,
        HostGraphicsOption.ParticleDetail => 2,
        HostGraphicsOption.ShadowType => 2,
        _ => throw new ArgumentOutOfRangeException(nameof(option), option, null),
    };

    public static int ResolveThreshold(int raw) =>
        raw >= MinAgentThreshold && raw <= MaxAgentThreshold ? raw : DefaultAgentThreshold;

    public static bool ReachesThreshold(int agentCount, int threshold) => agentCount >= ResolveThreshold(threshold);

    /// <summary>Dropdown index to option level: 0 and anything off the list mean leave the option as is.</summary>
    public static int TargetFromChoice(HostGraphicsOption option, int choice) =>
        choice >= 1 && choice < LightenTheHostChoices.For(option).Count ? choice - 1 : LeaveAsIs;

    /// <summary>
    /// The options to lower, in enum order: those whose target is a real level and whose current value
    /// is readable and above it. An unreadable value is never touched.
    /// </summary>
    public static IReadOnlyList<HostGraphicsChange> Plan(Func<HostGraphicsOption, int> current, Func<HostGraphicsOption, int> target)
    {
        var plan = new List<HostGraphicsChange>();
        foreach (var option in Options)
        {
            var to = target(option);
            if (!IsLevel(option, to)) continue;
            var now = current(option);
            if (!IsLevel(option, now) || now <= to) continue;
            plan.Add(new HostGraphicsChange(option, now, to));
        }

        return plan;
    }

    /// <summary>The value to write back: the old value while the option still holds the battle's, else leave it.</summary>
    public static int RestoreValue(HostGraphicsChange change, int currentNow) =>
        currentNow == change.After ? change.Before : LeaveAsIs;

    /// <summary>One line per change: "Option before after".</summary>
    public static string Serialize(IReadOnlyList<HostGraphicsChange> changes)
    {
        var sb = new StringBuilder();
        foreach (var c in changes)
            sb.Append(c.Option).Append(' ').Append(I(c.Before)).Append(' ').Append(I(c.After)).Append('\n');
        return sb.ToString();
    }

    /// <summary>The changes in a crash file. A line that is not exactly a known option and two levels in range is skipped.</summary>
    public static IReadOnlyList<HostGraphicsChange> Parse(string? text)
    {
        var changes = new List<HostGraphicsChange>();
        if (string.IsNullOrEmpty(text)) return changes;

        foreach (var raw in text!.Split('\n'))
        {
            var parts = raw.Trim().Split(' ');
            if (parts.Length != 3) continue;
            if (!Enum.TryParse(parts[0], out HostGraphicsOption option) || !Enum.IsDefined(typeof(HostGraphicsOption), option)) continue;
            if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var before)) continue;
            if (!int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var after)) continue;
            if (!IsLevel(option, before) || !IsLevel(option, after)) continue;
            changes.Add(new HostGraphicsChange(option, before, after));
        }

        return changes;
    }

    public static string DescribeLowered(int agentCount, int threshold, IReadOnlyList<HostGraphicsChange> changes) =>
        $"{Tag} lowered for a battle of {I(agentCount)} agents (threshold {I(ResolveThreshold(threshold))}): " +
        string.Join(", ", changes.Select(c => $"{c.Option} {I(c.Before)} -> {I(c.After)}")) +
        ". Restored when the battle ends.";

    public static string DescribeRestored(string reason, IReadOnlyList<HostGraphicsChange> restored,
        IReadOnlyList<HostGraphicsOption> kept, bool saved) =>
        $"{Tag} restored ({reason}): " +
        (restored.Count == 0 ? "nothing to write" : string.Join(", ", restored.Select(c => $"{c.Option} {I(c.Before)} -> {I(c.After)}"))) +
        (kept.Count == 0 ? string.Empty : $"; kept the player's own change to {string.Join(", ", kept)}") +
        (saved ? "." : "; the engine config save failed.");

    public static bool AdvanceCheckClock(ref float accumulator, float dt, float interval)
    {
        if (FiniteFloatValidator.IsFinite(dt) && dt > 0f)
            accumulator += dt;
        if (!(accumulator >= interval)) return false;
        accumulator = 0f;
        return true;
    }

    private static bool IsLevel(HostGraphicsOption option, int level) => level >= 0 && level <= MaxLevel(option);

    private static string I(int value) => value.ToString(CultureInfo.InvariantCulture);
}
