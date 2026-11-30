using System.Collections.Generic;
using TAOM.Features.AdvancedCombat;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TrollSkills.Hooks;

internal readonly record struct TrollAreaResult(int Hit, int KnockedDown, int InRange);

/// <summary>
/// A ring of blows around a point: the stomp's and the ground slams'. Every enemy soldier inside the ring and within the
/// vertical reach takes a Blunt blow thrown away from the troll, floored unless his Monster is immune (a rider is unhorsed
/// instead: CustomAttacksUtils.ComposeBlowFlags). A raised shield does not help against the ground shaking. The victim filter
/// is the Brute Force ring's; the blows go through <see cref="CustomAttacksUtils"/>, the troll owning them. Main thread only.
/// </summary>
internal static class TrollAreaBlow
{
    private static readonly MBList<Agent> Buffer = new();

    internal static TrollAreaResult Deliver(Mission mission, Agent troll, TrollSkillService service, Vec2 centre, float radius, int damage, bool knockDown, int maxTargets)
    {
        if (damage <= 0 || troll.Team == null)
            return default;

        var victims = Gather(mission, troll, centre, radius, service.Config.VerticalReachMeters, out var distances);
        int hit = 0, knockedDown = 0;
        foreach (int i in service.RingVictims(distances, radius, maxTargets))
        {
            Agent victim = victims[i];
            bool floors = knockDown && !service.IsKnockdownImmune(victim.Monster?.StringId);
            Vec3 away = victim.Position - troll.Position;
            away.z = 0f;
            CustomAttacksUtils.TakeDirectedDamage(victim, troll, damage, away, knockDown: floors,
                extraFlags: floors ? BlowFlags.KnockBack : BlowFlags.None, damageType: DamageTypes.Blunt, chargeImpactSound: true);
            hit++;
            if (floors) knockedDown++;
        }

        return new TrollAreaResult(hit, knockedDown, victims.Count);
    }

    /// <summary>
    /// The enemy soldiers a ring could strike, each with its flat distance from the centre. The engine's nearby query is flat,
    /// so the height test against the troll's feet is made here.
    /// </summary>
    internal static List<Agent> Gather(Mission mission, Agent troll, Vec2 centre, float radius, float verticalReach, out List<float> distances)
    {
        Buffer.Clear();
        mission.GetNearbyEnemyAgents(centre, radius, troll.Team, Buffer);

        var victims = new List<Agent>(Buffer.Count);
        distances = new List<float>(Buffer.Count);
        float trollZ = troll.Position.z;
        foreach (Agent victim in Buffer)
        {
            bool eligible = victim != null
                && !ReferenceEquals(victim, troll)
                && victim.IsActive()
                && !victim.IsFadingOut()
                && victim.CurrentMortalityState != Agent.MortalityState.Invulnerable
                && !victim.IsMount
                && victim.IsEnemyOf(troll);
            if (!eligible || MathF.Abs(victim!.Position.z - trollZ) > verticalReach)
                continue;

            victims.Add(victim);
            distances.Add((victim.Position.AsVec2 - centre).Length);
        }

        return victims;
    }
}
