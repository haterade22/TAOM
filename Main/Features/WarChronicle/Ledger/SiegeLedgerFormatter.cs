using System;
using TAOM.Adapters;
using TAOM.Core.Validation;
using Culture = System.Globalization.CultureInfo;

namespace TAOM.Features.WarChronicle.Ledger;

/// <summary>
/// The <c>t=siege</c> lines of the war ledger (start, storm, battle, end) and the <c>t=army</c> line, in the key order the
/// analyzer reads (docs/features/war-chronicle.md). Anything the engine did not give is written <c>na</c>.
/// </summary>
internal static class SiegeLedgerFormatter
{
    private const string Na = "na";

    internal static string Start(string campaignId, int day, SiegeLedgerFacts f) =>
        string.Concat(
            Head(campaignId, day, "start", f),
            " camp=", Whole(f.CampStrength), " def=", Count(f.Defenders), " men=", Count(f.GarrisonMen),
            " cap=", Count(f.GarrisonCap), " food=", Whole(f.Food), " dstr=", Whole(f.DefenderStrength),
            " walls=", TwoDecimals(f.WallsLeft));

    internal static string Battle(string campaignId, int day, SiegeLedgerFacts f) =>
        string.Concat(
            Head(campaignId, day, "battle", f),
            " type=", BattleName(f.Battle), " win=", Winner(f.BesiegerWon), " walls=", TwoDecimals(f.WallsLeft));

    internal static string End(string campaignId, int day, SiegeLedgerFacts f, bool taken) =>
        string.Concat(
            Head(campaignId, day, "end", f),
            " days=", OneDecimal(f.LengthDays), " out=", taken ? "taken" : "lifted",
            " men=", Count(f.GarrisonMen), " food=", Whole(f.Food), " starved=", OneDecimal(f.DaysStarving),
            " walls=", TwoDecimals(f.WallsLeft));

    internal static string Storm(string campaignId, int day, SiegeLedgerFacts f) =>
        string.Concat(
            Head(campaignId, day, "storm", f),
            " days=", OneDecimal(f.LengthDays), " camp=", Whole(f.CampStrength), " dstr=", Whole(f.DefenderStrength),
            " men=", Count(f.GarrisonMen), " food=", Whole(f.Food), " walls=", TwoDecimals(f.WallsLeft),
            " rel=", Whole(f.ReliefStrength));

    internal static string Army(string campaignId, int day, ArmyLedgerFacts f) =>
        string.Concat(
            WarLedgerFormatter.Head, " t=army cid=", WarLedgerFormatter.Token(campaignId),
            " day=", day.ToString(Culture.InvariantCulture), " ev=end k=", Id(f.Kingdom), " reason=", Id(f.Reason),
            " n=", Count(f.Parties), " coh=", Whole(f.Cohesion), " infl=", Signed(f.LeaderClanInfluence),
            " f=", Id(f.FortId), " days=", OneDecimal(f.SiegeDays));

    private static string Head(string campaignId, int day, string ev, SiegeLedgerFacts f) =>
        string.Concat(
            WarLedgerFormatter.Head, " t=siege cid=", WarLedgerFormatter.Token(campaignId),
            " day=", day.ToString(Culture.InvariantCulture), " ev=", ev,
            " f=", Id(f.FortId), " kind=", KindName(f.Kind), " by=", Id(f.Besieger), " of=", Id(f.Holder));

    private static string Id(string? id) => string.IsNullOrEmpty(id) ? Na : WarLedgerFormatter.Token(id);

    private static string KindName(SiegeFortKind kind)
    {
        switch (kind)
        {
            case SiegeFortKind.Town: return "town";
            case SiegeFortKind.Castle: return "castle";
            default: return Na;
        }
    }

    private static string BattleName(SiegeBattleKind kind)
    {
        switch (kind)
        {
            case SiegeBattleKind.Assault: return "assault";
            case SiegeBattleKind.Sally: return "sally";
            case SiegeBattleKind.Relief: return "relief";
            default: return Na;
        }
    }

    private static string Winner(bool? besiegerWon) => besiegerWon.HasValue ? (besiegerWon.Value ? "att" : "def") : Na;

    private static string Count(int? value) =>
        value.HasValue ? Math.Max(0, value.Value).ToString(Culture.InvariantCulture) : Na;

    private static string Whole(float? value) => Rounded(value, 0d);

    private static string Signed(float? value) => Rounded(value, int.MinValue);

    private static string Rounded(float? value, double min)
    {
        if (!value.HasValue || !FiniteFloatValidator.IsFiniteInRange((double)value.Value, min, int.MaxValue))
            return Na;
        return ((int)Math.Round((double)value.Value, MidpointRounding.AwayFromZero)).ToString(Culture.InvariantCulture);
    }

    private static string OneDecimal(float? value)
    {
        if (!value.HasValue || !FiniteFloatValidator.IsFiniteInRange((double)value.Value, 0d, int.MaxValue))
            return Na;
        return value.Value.ToString("0.0", Culture.InvariantCulture);
    }

    private static string TwoDecimals(float? value) =>
        value.HasValue && FiniteFloatValidator.IsFiniteInRange(value.Value, 0f, 1f)
            ? value.Value.ToString("0.00", Culture.InvariantCulture)
            : Na;
}
