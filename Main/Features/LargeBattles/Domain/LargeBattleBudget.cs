using System;
using TAOM.Core.Validation;

namespace TAOM.Features.LargeBattles.Domain;

/// <summary>One side of a battle: how many troops it will spawn in total and how many of those cost a horse slot.</summary>
public readonly struct SideForces
{
    public SideForces(int troops, int mounted)
    {
        Troops = Math.Max(0, troops);
        Mounted = Math.Min(Math.Max(0, mounted), Troops);
    }

    public int Troops { get; }

    /// <summary>Troops that spawn on a horse, so they hold two engine agent slots instead of one.</summary>
    public int Mounted { get; }
}

/// <summary>The initial spawn the vanilla split produces for one battle size, and the engine slots it holds.</summary>
public readonly struct BattleSplit
{
    public BattleSplit(int battleSize, int defenderInitial, int attackerInitial, int slotCost)
    {
        BattleSize = battleSize;
        DefenderInitial = defenderInitial;
        AttackerInitial = attackerInitial;
        SlotCost = slotCost;
    }

    public int BattleSize { get; }
    public int DefenderInitial { get; }
    public int AttackerInitial { get; }
    public int SlotCost { get; }
}

/// <summary>What the spawn logic hands the initial split: both sides, the totals it was given and its two ratio settings.</summary>
public readonly struct SplitInput
{
    public SplitInput(SideForces defender, SideForces attacker, int defenderIncomingInitial, int attackerIncomingInitial,
        float maxSideRatio, float defenderAdvantage)
    {
        Defender = defender;
        Attacker = attacker;
        DefenderIncomingInitial = defenderIncomingInitial;
        AttackerIncomingInitial = attackerIncomingInitial;
        MaxSideRatio = maxSideRatio;
        DefenderAdvantage = defenderAdvantage;
    }

    public SideForces Defender { get; }
    public SideForces Attacker { get; }

    /// <summary>The initial spawn the caller asked for, before the battle size caps it.</summary>
    public int DefenderIncomingInitial { get; }

    public int AttackerIncomingInitial { get; }
    public float MaxSideRatio { get; }
    public float DefenderAdvantage { get; }
}

/// <summary>
/// Pure arithmetic of Large Battles (docs/features/large-battles.md). The engine holds a fixed number of agent slots and
/// a horse is an agent, so a battle of N riders needs 2N slots. Vanilla counts every troop as mounted when it clamps the
/// battle size; this counts a foot soldier as one slot and a mounted one as two, and finds the largest battle size whose
/// initial spawn still fits the slot budget. <see cref="Split"/> repeats the initial split of
/// <c>DefaultBattleMissionAgentSpawnLogic.Init</c> (v1.5.7, BattleSizeAllocating branch) in the same float arithmetic.
/// </summary>
public static class LargeBattleBudget
{
    public const int FootSlots = 1;
    public const int MountedSlots = 2;

    /// <summary>Engine slots kept back for the player, hero mounts and TAOM crews. A guess: to be measured in game.</summary>
    public const int ReserveSlots = 40;

    /// <summary>The slot cap of a battle: the setting, held under the engine capacity less the reserve.</summary>
    public static int EffectiveSlotCap(int settingSlots, int engineSlots, int reserve) =>
        Math.Max(0, Math.Min(settingSlots, engineSlots - reserve));

    /// <summary>
    /// Slots held by <paramref name="initial"/> troops of a side, worst case. Vanilla spawns the initial troops by rank
    /// (heroes first, then highest level), not at random, and riders are mostly the high tiers, so the first
    /// <paramref name="initial"/> troops may hold every rider the side has: the cost is n plus Min(n, riders).
    /// </summary>
    public static int SlotCost(SideForces side, int initial)
    {
        int n = Math.Max(0, initial);
        return n * FootSlots + Math.Min(n, side.Mounted) * (MountedSlots - FootSlots);
    }

    /// <summary>The initial spawn of both sides for one battle size, or null when no troops spawn at all.</summary>
    public static BattleSplit? Split(int battleSize, SplitInput input)
    {
        if (battleSize < 0
            || !FiniteFloatValidator.IsFinite(input.MaxSideRatio)
            || input.MaxSideRatio < 0f
            || input.MaxSideRatio > 1f
            || !FiniteFloatValidator.IsFinite(input.DefenderAdvantage))
            return null;

        int defTotal = input.Defender.Troops;
        int attTotal = input.Attacker.Troops;
        int sum = defTotal + attTotal;
        if (sum <= 0)
            return null;

        float defShare = Math.Min(input.MaxSideRatio, (float)defTotal / (float)sum * input.DefenderAdvantage);
        float attShare = 1f - defShare;
        bool defenderIsLarger = !(defShare < attShare);
        int larger = defenderIsLarger ? 0 : 1;
        int smaller = defenderIsLarger ? 1 : 0;
        float[] shares = { defShare, attShare };
        if (shares[larger] > input.MaxSideRatio)
        {
            shares[larger] = input.MaxSideRatio;
            shares[smaller] = 1f - input.MaxSideRatio;
        }

        int[] totals = { defTotal, attTotal };
        int[] split = new int[2];
        double scaled = Math.Ceiling((double)(shares[smaller] * (float)battleSize));
        if (!FiniteFloatValidator.IsFinite(scaled) || scaled < 0d || scaled > int.MaxValue)
            return null;
        int val = (int)scaled;
        split[smaller] = Math.Min(val, totals[smaller]);
        split[larger] = battleSize - split[smaller];

        int defInitial = Math.Min(input.DefenderIncomingInitial, split[0]);
        int attInitial = Math.Min(input.AttackerIncomingInitial, split[1]);
        int cost = SlotCost(input.Defender, defInitial) + SlotCost(input.Attacker, attInitial);
        return new BattleSplit(battleSize, defInitial, attInitial, cost);
    }

    /// <summary>
    /// The largest battle size, above <paramref name="currentBattleSize"/>, whose initial spawn costs at most
    /// <paramref name="slotBudget"/> slots; null when none is larger than the current one. A size past the sum of both
    /// sides' troops adds nothing, so the search stops there.
    /// </summary>
    public static BattleSplit? Largest(int slotBudget, int currentBattleSize, SplitInput input)
    {
        int upper = input.Defender.Troops + input.Attacker.Troops;
        if (slotBudget <= 0 || upper <= currentBattleSize)
            return null;

        int fits = 0;
        int lo = 0;
        int hi = upper;
        BattleSplit? best = null;
        while (lo < hi)
        {
            int mid = lo + (hi - lo + 1) / 2;
            var split = Split(mid, input);
            if (split != null && split.Value.SlotCost <= slotBudget)
            {
                lo = mid;
                best = split;
                fits = mid;
            }
            else
            {
                hi = mid - 1;
            }
        }

        return fits > currentBattleSize ? best : null;
    }
}
