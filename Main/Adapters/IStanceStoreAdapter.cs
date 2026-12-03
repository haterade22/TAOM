using System;

namespace TAOM.Adapters;

/// <summary>
/// One link between two factions as the save rule reads it (#1713): every field the engine saves, so that no saved value can be dropped
/// unseen. The date flags are true when the date is not the engine's default.
/// </summary>
public interface IStanceView
{
    /// <summary>The link has two sides and they are different factions.</summary>
    bool IsPair { get; }

    bool BothKingdoms { get; }

    bool IsNeutral { get; }

    int BehaviorPriority { get; }

    bool HasWarStartDate { get; }

    bool HasPeaceDeclarationDate { get; }

    int TroopCasualties1 { get; }

    int TroopCasualties2 { get; }

    int ShipCasualties1 { get; }

    int ShipCasualties2 { get; }

    int SuccessfulSieges1 { get; }

    int SuccessfulSieges2 { get; }

    int SuccessfulRaids1 { get; }

    int SuccessfulRaids2 { get; }

    int SuccessfulTownSieges1 { get; }

    int SuccessfulTownSieges2 { get; }

    int TotalTribute { get; }

    int DailyTribute { get; }

    int DailyTributeInstallments { get; }

    /// <summary>The diplomacy model would make this pair's missing link a war. Asks the model, so it is read last.</summary>
    bool DefaultIsWar { get; }
}

/// <summary>The links of one campaign: the engine's own table and a copy without the empty links.</summary>
public sealed class FilteredStances
{
    public FilteredStances(object owner, object original, object copy, int kept, int leftOut)
    {
        Owner = owner;
        Original = original;
        Copy = copy;
        Kept = kept;
        LeftOut = leftOut;
    }

    public int Kept { get; }

    public int LeftOut { get; }

    internal object Owner { get; }

    internal object Original { get; }

    internal object Copy { get; }
}

/// <summary>The engine's table of links between factions (<c>FactionManagerStancesData._stances</c>) and the war state it answers for. Game thread only.</summary>
public interface IStanceStoreAdapter
{
    /// <summary>Why the table cannot be filtered with this engine build, or null: a member that is missing, or a saved member of a link the rule does not know.</summary>
    string? Problem { get; }

    /// <summary>How many links the running campaign holds; 0 with no campaign.</summary>
    int LinkCount { get; }

    /// <summary>Waits for the party AI task, then copies the links for which <paramref name="isEmpty"/> is false. Changes nothing. Null with no campaign.</summary>
    FilteredStances? Filter(Func<IStanceView, bool> isEmpty);

    /// <summary>Puts the copy in place of the original table: one field write.</summary>
    void Install(FilteredStances stances);

    /// <summary>Puts the original table back: one field write, safe to repeat.</summary>
    void Restore(FilteredStances stances);

    /// <summary>Waits for async tasks, then asks the engine about war for every pair of living factions. The engine makes each missing link while it answers.</summary>
    WarStateSum ReadWarState();
}
