namespace TAOM.Adapters;

/// <summary>What the spawn logic knows at the start of a battle, read for Large Battles.</summary>
public readonly struct LargeBattleFacts
{
    public LargeBattleFacts(int agentsNow, int battleSize, int defenderTroops, int defenderMounted, int attackerTroops,
        int attackerMounted, float maxSideRatio, float defenderAdvantage)
    {
        AgentsNow = agentsNow;
        BattleSize = battleSize;
        DefenderTroops = defenderTroops;
        DefenderMounted = defenderMounted;
        AttackerTroops = attackerTroops;
        AttackerMounted = attackerMounted;
        MaxSideRatio = maxSideRatio;
        DefenderAdvantage = defenderAdvantage;
    }

    /// <summary>Agents already in the mission.</summary>
    public int AgentsNow { get; }

    /// <summary>The spawn logic's current battle size, in troops.</summary>
    public int BattleSize { get; }

    /// <summary>Troops the supplier holds for the side, counted from its own list.</summary>
    public int DefenderTroops { get; }

    /// <summary>Of those, the troops that will spawn on a horse (none when the side spawns without horses).</summary>
    public int DefenderMounted { get; }

    public int AttackerTroops { get; }
    public int AttackerMounted { get; }
    public float MaxSideRatio { get; }
    public float DefenderAdvantage { get; }
}

/// <summary>The engine side of Large Battles: the spawn logic's battle size and the engine's agent capacity.</summary>
public interface ILargeBattleAdapter
{
    /// <summary>The engine's agent slot count (<c>MaxNumberOfAgentsForMission</c>); it follows any later engine raise.</summary>
    int EngineSlots { get; }

    /// <summary>
    /// Reads the facts of one battle, or returns false when it is not a plain field or Custom Battle that the initial
    /// split can size: another mission type, a subclassed spawn logic, or spawn settings that do not allocate by size.
    /// <paramref name="spawnLogic"/> is a <c>DefaultBattleMissionAgentSpawnLogic</c>, <paramref name="spawnSettings"/> a boxed
    /// <c>MissionSpawnSettings</c>.
    /// </summary>
    bool TryRead(object spawnLogic, object spawnSettings, out LargeBattleFacts facts);

    /// <summary>Writes the spawn logic's private battle size.</summary>
    void SetBattleSize(object spawnLogic, int battleSize);
}
