using System.Collections.Generic;
using Newtonsoft.Json;

namespace TAOM.Features.TrollSkills;

/// <summary>
/// Troll Skills (docs/features/troll-skills.md): the Stomp on the kick, the Roar and the three Ground Slams. The compiled
/// values must match the shipped <c>troll_skills/troll_skills_config.json</c> (<c>ShippedTrollSkillsConfigTests</c>). Distances
/// are metres; the impact progresses were measured on the clips' Blender finals on 2026-11-23. A section the JSON names is
/// filled into the compiled one, so a slam that sets only its damage keeps its own offsets; the two lists are replaced
/// (Json.NET would otherwise append to the compiled entries).
/// </summary>
public class TrollSkillsConfig
{
    public bool Enabled { get; set; } = true;

    /// <summary>Monster ids, not races. A troll whose action set binds no clip to a skill's action simply lacks that skill.</summary>
    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<string> MonsterIds { get; set; } = new List<string> { "cave_troll", "hill_troll" };

    /// <summary>Victims an area blow hurts but never throws.</summary>
    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<string> KnockdownImmuneMonsterIds { get; set; } = new List<string>
    {
        "cave_troll", "hill_troll", "taom_war_elephant", "taom_mumakil", "spider", "sauron",
    };

    /// <summary>After any skill, the same troll starts no other skill for this long.</summary>
    public float SharedCooldownSeconds { get; set; } = 4f;

    /// <summary>An enemy this far above or below the troll's feet is out of an area blow's reach.</summary>
    public float VerticalReachMeters { get; set; } = 2.5f;

    public TrollStompConfig Stomp { get; set; } = new TrollStompConfig();
    public TrollRoarConfig Roar { get; set; } = new TrollRoarConfig();

    public TrollSlamConfig SlamOverhead { get; set; } = new TrollSlamConfig
    {
        Action = "act_troll_ground_slam_overhead", CooldownSeconds = 30f, ImpactProgress = 0.59f,
        ForwardOffset = 1.4f, SideOffset = 0f, Radius = 3.5f, Damage = 45, MaxTargets = 10,
    };

    public TrollSlamConfig SlamLeft { get; set; } = new TrollSlamConfig
    {
        Action = "act_troll_ground_slam_left", CooldownSeconds = 20f, ImpactProgress = 0.42f,
        ForwardOffset = 1.1f, SideOffset = -0.2f, Radius = 2.5f, Damage = 35, MaxTargets = 6,
    };

    public TrollSlamConfig SlamRight { get; set; } = new TrollSlamConfig
    {
        Action = "act_troll_ground_slam_right", CooldownSeconds = 20f, ImpactProgress = 0.36f,
        ForwardOffset = 1f, SideOffset = 0.2f, Radius = 2.5f, Damage = 35, MaxTargets = 6,
    };

    public TrollSkillAiConfig Ai { get; set; } = new TrollSkillAiConfig();
}

/// <summary>The kick as an area attack: at the stomp's impact every enemy in the ring is hurt and floored.</summary>
public class TrollStompConfig
{
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// The action that replaces the engine's kick the moment it starts, so the whole stomp clip plays. A troll whose action
    /// set binds no clip to it keeps the engine's kick and the stomp rides that.
    /// </summary>
    public string Action { get; set; } = "act_troll_stomp";

    /// <summary>Once the stomp action plays, whatever replaces it before the clip's end is replaced by the stomp again, at the progress it had reached.</summary>
    public bool Uninterruptible { get; set; } = true;

    /// <summary>Progress of the stomp action (or, without one, of the kick action) at which the foot lands (frame 44 of 104).</summary>
    public float ImpactProgress { get; set; } = 0.42f;
    public float Radius { get; set; } = 3f;

    /// <summary>The ring's centre, ahead of the troll: where the foot lands.</summary>
    public float ForwardOffset { get; set; } = 0.7f;
    public int Damage { get; set; } = 30;
    public bool KnockDown { get; set; } = true;

    /// <summary>The nearest this many are struck; 0 means everyone in the ring.</summary>
    public int MaxTargets { get; set; } = 0;
}

/// <summary>Fear: enemies around the troll lose morale, and the nearest are staggered.</summary>
public class TrollRoarConfig
{
    public bool Enabled { get; set; } = true;
    public string Action { get; set; } = "act_troll_roar";
    public float CooldownSeconds { get; set; } = 60f;
    public float ImpactProgress { get; set; } = 0.45f;
    public float Radius { get; set; } = 12f;

    /// <summary>Morale taken at the troll's feet, falling to half at the edge; the Dread rules scale it per victim.</summary>
    public float FearMorale { get; set; } = 30f;

    /// <summary>Enemies this near are knocked back by a blow of <see cref="StaggerDamage"/>; 0 staggers nobody.</summary>
    public float StaggerRadius { get; set; } = 4f;
    public int StaggerDamage { get; set; } = 1;
}

/// <summary>One fist or both on the ground: an area blow ahead of the troll.</summary>
public class TrollSlamConfig
{
    public bool Enabled { get; set; } = true;
    public string Action { get; set; } = "";
    public float CooldownSeconds { get; set; } = 20f;
    public float ImpactProgress { get; set; } = 0.4f;
    public float ForwardOffset { get; set; } = 1f;

    /// <summary>To the troll's right; negative is left.</summary>
    public float SideOffset { get; set; } = 0f;
    public float Radius { get; set; } = 2.5f;
    public int Damage { get; set; } = 35;
    public bool KnockDown { get; set; } = true;
    public int MaxTargets { get; set; } = 6;
}

/// <summary>When an AI troll uses a skill by itself.</summary>
public class TrollSkillAiConfig
{
    public bool Enabled { get; set; } = true;
    public float DecisionIntervalSeconds { get; set; } = 0.5f;

    /// <summary>A slam starts with at least this many enemies inside its ring.</summary>
    public int SlamMinEnemies { get; set; } = 2;

    /// <summary>The roar starts with at least this many enemies within <see cref="RoarTriggerRadius"/>.</summary>
    public int RoarMinEnemies { get; set; } = 5;
    public float RoarTriggerRadius { get; set; } = 8f;
}
