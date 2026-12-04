using System;
using System.Collections.Generic;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles.Report;

/// <summary>
/// Pure builder for the battle board role report. Aggregates merged troops, role functions, weight classes and landed effect uses per side,
/// computes the shrunk performance score <c>100 * (K + 0.25 * S + 25 * a) / (N + 25)</c> in exact decimal arithmetic, and picks best role,
/// best weight, best troop and most used effect.
/// </summary>
public static class BattleRoleReportBuilder
{
    private const int MinMenForBest = 5;
    private const int PriorMen = 25;
    private const int MaxTopRolesPerMark = 5;
    private static readonly int WeightCount = Enum.GetValues(typeof(TroopRoleWeight)).Length;

    public static BattleRoleReport Build(IReadOnlyList<ReportTroop> troops, RoleUseTable? uses)
    {
        var defender = BuildSide(BattleRoleReport.DefenderSide, troops, uses);
        var attacker = BuildSide(BattleRoleReport.AttackerSide, troops, uses);
        return new BattleRoleReport(defender, attacker);
    }

    private static SideReport BuildSide(int side, IReadOnlyList<ReportTroop> troops, RoleUseTable? uses)
    {
        var roleBuckets = new Bucket[RoleUseTable.Roles];
        var noRole = default(Bucket);
        var weightBuckets = new Bucket[WeightCount];
        var mergedTroops = new Dictionary<TroopKey, Bucket>(TroopKeyComparer.Instance);

        int sideStanding = 0;
        int sideKills = 0;
        int sideMen = 0;

        for (var i = 0; i < troops.Count; i++)
        {
            var troop = troops[i];
            if (troop.Side != side)
                continue;
            var standing = Math.Max(0, troop.Standing);
            var kills = Math.Max(0, troop.Kills);
            var dead = Math.Max(0, troop.Dead);
            var wounded = Math.Max(0, troop.Wounded);
            var routed = Math.Max(0, troop.Routed);
            var men = standing + dead + wounded + routed;
            if (men <= 0)
                continue;

            sideStanding += standing;
            sideKills += kills;
            sideMen += men;

            var isHero = troop.IsHero || (troop.HasRole && IsHeroRole(troop.Function));
            if (troop.HasRole && (uint)troop.Function < (uint)RoleUseTable.Roles)
            {
                roleBuckets[(int)troop.Function].Add(standing, kills, dead, wounded, routed, !isHero);
                if (!isHero)
                {
                    if ((uint)troop.Weight < (uint)WeightCount)
                        weightBuckets[(int)troop.Weight].Add(standing, kills, dead, wounded, routed, hasNonHero: true);
                    var key = new TroopKey(troop.Name, troop.Function);
                    mergedTroops.TryGetValue(key, out var existing);
                    existing.Add(standing, kills, dead, wounded, routed, hasNonHero: true);
                    mergedTroops[key] = existing;
                }
            }
            else
            {
                noRole.Add(standing, kills, dead, wounded, routed, hasNonHero: false);
            }
        }

        var marks = BuildMarks(side, uses, out var mostUsed);
        if (sideMen <= 0)
            return new SideReport(side, 0, Array.Empty<RoleReportEntry>(), Array.Empty<WeightReportEntry>(), marks, null, null, null, mostUsed);

        var roleList = new List<(RoleReportEntry Entry, Bucket Totals)>(RoleUseTable.Roles);
        for (var r = 0; r < RoleUseTable.Roles; r++)
        {
            var bucket = roleBuckets[r];
            if (bucket.Men <= 0)
                continue;
            var function = (TroopRoleFunction)r;
            var eligible = !IsHeroRole(function) && bucket.HasNonHero && IsEligible(in bucket);
            var roleUses = uses?.Total(side, function) ?? 0;
            var score = RoundedScore(in bucket, sideKills, sideStanding, sideMen);
            var entry = new RoleReportEntry(true, function, bucket.Standing, bucket.Kills, roleUses, bucket.Dead, bucket.Wounded, bucket.Routed, score, eligible);
            roleList.Add((entry, bucket));
        }

        roleList.Sort((a, b) => CompareCandidates(in a.Totals, (int)a.Entry.Function, in b.Totals, (int)b.Entry.Function, sideKills, sideStanding, sideMen));

        RoleReportEntry? bestRole = null;
        var roles = new List<RoleReportEntry>(roleList.Count + (noRole.Men > 0 ? 1 : 0));
        for (var i = 0; i < roleList.Count; i++)
        {
            var entry = roleList[i].Entry;
            roles.Add(entry);
            if (bestRole == null && entry.IsBestEligible)
                bestRole = entry;
        }

        if (noRole.Men > 0)
        {
            var noRoleScore = RoundedScore(in noRole, sideKills, sideStanding, sideMen);
            roles.Add(new RoleReportEntry(false, TroopRoleFunction.Line, noRole.Standing, noRole.Kills, 0, noRole.Dead, noRole.Wounded, noRole.Routed, noRoleScore, false));
        }

        var weights = new List<WeightReportEntry>(WeightCount);
        WeightReportEntry? bestWeight = null;
        var bestWeightTotals = default(Bucket);
        for (var w = 0; w < WeightCount; w++)
        {
            var bucket = weightBuckets[w];
            if (bucket.Men <= 0)
                continue;
            var weight = (TroopRoleWeight)w;
            var eligible = IsEligible(in bucket);
            var score = RoundedScore(in bucket, sideKills, sideStanding, sideMen);
            var entry = new WeightReportEntry(weight, bucket.Standing, bucket.Kills, bucket.Dead, bucket.Wounded, bucket.Routed, score, eligible);
            weights.Add(entry);
            if (eligible && (bestWeight == null || CompareCandidates(in bucket, w, in bestWeightTotals, (int)bestWeight.Weight, sideKills, sideStanding, sideMen) < 0))
            {
                bestWeight = entry;
                bestWeightTotals = bucket;
            }
        }

        TroopReportBest? bestTroop = null;
        var bestTroopTotals = default(Bucket);
        foreach (var pair in mergedTroops)
        {
            var bucket = pair.Value;
            if (!IsEligible(in bucket))
                continue;
            var candidateName = pair.Key.Name;
            if (bestTroop == null || CompareTroopCandidates(in bucket, candidateName, in bestTroopTotals, bestTroop.Name, sideKills, sideStanding, sideMen) < 0)
            {
                var score = RoundedScore(in bucket, sideKills, sideStanding, sideMen);
                bestTroop = new TroopReportBest(candidateName, pair.Key.Function, bucket.Men, bucket.Kills, score);
                bestTroopTotals = bucket;
            }
        }

        return new SideReport(side, sideMen, roles, weights, marks, bestRole, bestWeight, bestTroop, mostUsed);
    }

    private static IReadOnlyList<MarkReportEntry> BuildMarks(int side, RoleUseTable? uses, out MarkReportEntry? mostUsed)
    {
        var marks = new MarkReportEntry[RoleUseTable.Marks];
        mostUsed = null;
        for (var m = 0; m < RoleUseTable.Marks; m++)
        {
            var mark = (EffectMark)m;
            if (uses == null)
            {
                marks[m] = new MarkReportEntry(mark, 0, Array.Empty<RoleUseCount>());
                continue;
            }
            long total = 0;
            var contributors = new List<RoleUseCount>(8);
            for (var r = 0; r < RoleUseTable.Roles; r++)
            {
                var count = uses.ReadAt(side, r, m);
                if (count <= 0)
                    continue;
                total += count;
                contributors.Add(new RoleUseCount((TroopRoleFunction)r, count));
            }
            contributors.Sort((a, b) =>
            {
                var byCount = b.Count.CompareTo(a.Count);
                return byCount != 0 ? byCount : a.Function.CompareTo(b.Function);
            });
            if (contributors.Count > MaxTopRolesPerMark)
                contributors.RemoveRange(MaxTopRolesPerMark, contributors.Count - MaxTopRolesPerMark);
            var entry = new MarkReportEntry(mark, total, contributors);
            marks[m] = entry;
            if (total > 0 && (mostUsed == null || total > mostUsed.Total))
                mostUsed = entry;
        }
        return marks;
    }

    private static bool IsHeroRole(TroopRoleFunction function) =>
        function == TroopRoleFunction.Captain || function == TroopRoleFunction.Commander;

    private static bool IsEligible(in Bucket bucket) =>
        bucket.Men >= MinMenForBest && (bucket.Kills + bucket.Dead + bucket.Wounded + bucket.Routed) >= 1;

    private static int RoundedScore(in Bucket bucket, int sideKills, int sideStanding, int sideMen)
    {
        decimal groupTerm = 4m * bucket.Kills + bucket.Standing;
        decimal sideTerm = 4m * sideKills + sideStanding;
        decimal numerator = 25m * (groupTerm * sideMen + PriorMen * sideTerm);
        decimal denominator = (bucket.Men + (decimal)PriorMen) * sideMen;
        return (int)Math.Round(numerator / denominator, 0, MidpointRounding.AwayFromZero);
    }

    private static int CompareExactScoreDescending(in Bucket left, in Bucket right, int sideKills, int sideStanding, int sideMen)
    {
        decimal sideTerm = 4m * sideKills + sideStanding;
        decimal leftNum = (4m * left.Kills + left.Standing) * sideMen + PriorMen * sideTerm;
        decimal rightNum = (4m * right.Kills + right.Standing) * sideMen + PriorMen * sideTerm;
        decimal leftCross = leftNum * (right.Men + (decimal)PriorMen);
        decimal rightCross = rightNum * (left.Men + (decimal)PriorMen);
        return rightCross.CompareTo(leftCross);
    }

    private static int CompareCandidates(in Bucket left, int leftOrder, in Bucket right, int rightOrder, int sideKills, int sideStanding, int sideMen)
    {
        var byScore = CompareExactScoreDescending(in left, in right, sideKills, sideStanding, sideMen);
        if (byScore != 0)
            return byScore;
        var byKills = right.Kills.CompareTo(left.Kills);
        if (byKills != 0)
            return byKills;
        var byMen = right.Men.CompareTo(left.Men);
        return byMen != 0 ? byMen : leftOrder.CompareTo(rightOrder);
    }

    private static int CompareTroopCandidates(in Bucket left, string leftName, in Bucket right, string rightName, int sideKills, int sideStanding, int sideMen)
    {
        var byScore = CompareExactScoreDescending(in left, in right, sideKills, sideStanding, sideMen);
        if (byScore != 0)
            return byScore;
        var byKills = right.Kills.CompareTo(left.Kills);
        if (byKills != 0)
            return byKills;
        var byMen = right.Men.CompareTo(left.Men);
        return byMen != 0 ? byMen : StringComparer.Ordinal.Compare(leftName, rightName);
    }

    private struct Bucket
    {
        public int Standing;
        public int Kills;
        public int Dead;
        public int Wounded;
        public int Routed;
        public bool HasNonHero;

        public int Men => Standing + Dead + Wounded + Routed;

        public void Add(int standing, int kills, int dead, int wounded, int routed, bool hasNonHero)
        {
            Standing += standing;
            Kills += kills;
            Dead += dead;
            Wounded += wounded;
            Routed += routed;
            if (hasNonHero)
                HasNonHero = true;
        }
    }

    private readonly struct TroopKey
    {
        public TroopKey(string name, TroopRoleFunction function)
        {
            Name = name;
            Function = function;
        }

        public string Name { get; }

        public TroopRoleFunction Function { get; }
    }

    private sealed class TroopKeyComparer : IEqualityComparer<TroopKey>
    {
        public static readonly TroopKeyComparer Instance = new TroopKeyComparer();

        public bool Equals(TroopKey x, TroopKey y) =>
            x.Function == y.Function && StringComparer.Ordinal.Equals(x.Name, y.Name);

        public int GetHashCode(TroopKey obj) =>
            (StringComparer.Ordinal.GetHashCode(obj.Name) * 397) ^ (int)obj.Function;
    }
}
