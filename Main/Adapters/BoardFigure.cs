using System;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TAOM.Core.Logging;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Adapters;

/// <summary>
/// One soldier of a squad on the field. He stands and walks by scripted positions with no formation, and the engine's own blows cannot wound him: his side and the enemy's are
/// neutral to each other and he is invulnerable until a die fells him. Main thread only.
/// </summary>
internal sealed class BoardFigure
{
    private const float NearEnough = 0.7f;
    private const float PassingNear = 1.9f;
    private const float MountedSlack = 0.8f;

    private readonly Agent _agent;

    public BoardFigure(Agent agent, int index)
    {
        _agent = agent;
        Index = index;
        Target = new GroundPoint(agent.Position.x, agent.Position.y);
    }

    /// <summary>His number in the squad, which is his place in it.</summary>
    public int Index { get; }

    public GroundPoint Target { get; private set; }

    public Agent Agent => _agent;

    public bool IsStanding => _agent.IsActive() && AgentSlotIdentity.IsCurrentOccupant(_agent);

    public bool IsMounted => _agent.HasMount;

    public bool HasShield => _agent.HasShieldCached;

    public Vec3 Position => _agent.Position;

    /// <summary>The horse under him while he stands; null on foot and after he falls.</summary>
    public Agent? Mount => IsStanding ? _agent.MountAgent : null;

    public void Ready()
    {
        _agent.SetMortalityState(Agent.MortalityState.Invulnerable);
        _agent.MountAgent?.SetMortalityState(Agent.MortalityState.Invulnerable);
        _agent.SetAutomaticTargetSelection(false);
    }

    public void WalkTo(GroundPoint to, float angle, bool halt)
    {
        Target = to;
        var scene = _agent.Mission.Scene;
        var spot = new WorldPosition(scene, UIntPtr.Zero, new Vec3(to.X, to.Y, FordsEngine.GroundAt(scene, to.X, to.Y), -1f), false);
        var flags = Agent.AIScriptedFrameFlags.NoAttack | (halt ? Agent.AIScriptedFrameFlags.ConsiderRotation : Agent.AIScriptedFrameFlags.NeverSlowDown);
        _agent.SetScriptedPositionAndDirection(ref spot, Direction(angle).RotationInRadians, false, flags);
    }

    public bool IsThere(bool halt)
    {
        var near = (halt ? NearEnough : PassingNear) + (IsMounted ? MountedSlack : 0f);
        return Target.DistanceSquaredTo(new GroundPoint(_agent.Position.x, _agent.Position.y)) <= near * near;
    }

    public void PutAt(GroundPoint to, float angle)
    {
        var scene = _agent.Mission.Scene;
        _agent.TeleportToPosition(new Vec3(to.X, to.Y, FordsEngine.GroundAt(scene, to.X, to.Y), -1f));
        var direction = Direction(angle);
        _agent.SetMovementDirection(in direction);
        WalkTo(to, angle, true);
    }

    /// <summary>Plays the first clip of the list his action set has. False when it has none, or the engine refused it.</summary>
    public bool Play(string[] names, int channel, float speed = 1f)
    {
        if (!IsStanding)
            return false;

        var action = BoardClips.Choose(_agent, names);
        return action is { } clip && _agent.SetActionChannel(channel, clip, true, 0UL, 0f, speed, -0.2f, 0.4f, 0f, false, -0.2f, 0, true);
    }

    /// <summary>
    /// A blow a die decided: the sound, the blood and the flinch of it, and the fall when it fells. A blow that does not fell takes 1 health, because Invulnerable
    /// does not stop a wound from RegisterBlow (only Immortal does, Agent.cs:5504); the squad's hit points are the rules' own.
    /// </summary>
    public void TakeBlow(Agent? from, DamageTypes kind, bool fells)
    {
        if (!IsStanding)
            return;

        if (from != null && !(from.IsActive() && AgentSlotIdentity.IsCurrentOccupant(from)))
            from = null;
        if (fells)
            _agent.SetMortalityState(Agent.MortalityState.Mortal);
        var damage = fells ? (int)_agent.Health + 1 : 1;
        var direction = from != null && from.IsActive() ? (_agent.Position - from.Position).NormalizedCopy() : _agent.LookDirection * -1f;
        var blow = new Blow(from?.Index ?? _agent.Index)
        {
            DamageType = kind,
            BoneIndex = _agent.Monster.SpineUpperBoneIndex,
            GlobalPosition = _agent.GetChestGlobalPosition(),
            BaseMagnitude = fells ? 90f : 25f,
            InflictedDamage = damage,
            SwingDirection = direction,
            Direction = direction,
            DamageCalculated = true,
        };
        var weapon = from == null ? MissionWeapon.Invalid : from.WieldedWeapon;
        if (weapon.IsEmpty)
            blow.WeaponRecord.FillAsMeleeBlow(null, null, -1, -1);
        else
            blow.WeaponRecord.FillAsMeleeBlow(weapon.Item, weapon.CurrentUsageItem, (int)from!.GetPrimaryWieldedItemIndex(), from.Monster.MainHandItemBoneIndex);

        var collision = AttackCollisionData.GetAttackCollisionDataForDebugPurpose(
            _attackBlockedWithShield: false, _correctSideShieldBlock: false, _isAlternativeAttack: false, _isColliderAgent: true, _collidedWithShieldOnBack: false, _isMissile: false,
            _isMissileBlockedWithWeapon: false, _missileHasPhysics: false, _entityExists: false, _thrustTipHit: false, _missileGoneUnderWater: false, _missileGoneOutOfBorder: false,
            CombatCollisionResult.StrikeAgent, -1, 0, 2, blow.BoneIndex, BoneBodyPartType.Chest, (from ?? _agent).Monster.MainHandItemBoneIndex, Agent.UsageDirection.AttackLeft, -1,
            CombatHitResultFlags.NormalHit, 0.5f, 1f, 0f, 0f, 0f, 0f, 0f, 0f, Vec3.Up, blow.Direction, blow.GlobalPosition, Vec3.Zero, Vec3.Zero, _agent.Velocity, Vec3.Up);
        _agent.RegisterBlow(blow, in collision);
    }

    /// <summary>Takes the weapon of the family in hand; keeps what he has when he carries none. Unarmed asks for nothing: an empty slot, a quiver and a shield all read as Unarmed.</summary>
    public void Wield(WeaponFamily family)
    {
        if (family == WeaponFamily.Unarmed || !IsStanding || FamilyOf(_agent.WieldedWeapon) == family)
            return;

        for (var slot = EquipmentIndex.WeaponItemBeginSlot; slot < EquipmentIndex.NumAllWeaponSlots; slot++)
            if (FamilyOf(_agent.Equipment[slot]) == family)
            {
                _agent.TryToWieldWeaponInSlot(slot, Agent.WeaponWieldActionType.WithAnimation, false);
                return;
            }
    }

    /// <summary>The item a shot sends: the arrow or bolt of his quiver, or the thrown weapon itself.</summary>
    public ItemObject? MissileItem()
    {
        for (var slot = EquipmentIndex.WeaponItemBeginSlot; slot < EquipmentIndex.NumAllWeaponSlots; slot++)
        {
            var weapon = _agent.Equipment[slot];
            if (!weapon.IsEmpty && weapon.IsAnyConsumable())
                return weapon.Item;
        }

        return null;
    }

    public void Shout(bool horse)
    {
        if (IsStanding)
            _agent.MakeVoice(horse && IsMounted ? SkinVoiceManager.VoiceType.HorseRally : SkinVoiceManager.VoiceType.Yell, SkinVoiceManager.CombatVoiceNetworkPredictionType.NoPrediction);
    }

    public void Vanish(bool atOnce)
    {
        if (IsStanding)
            _agent.FadeOut(atOnce, true);
    }

    /// <summary>
    /// Takes the horse of a fallen rider off the field; true when it went. Ready made it invulnerable, so without this it stays and the engine's AI drives it.
    /// The engine clears the horse's rider at his death, so a horse that still has one carries a rider the blow did not kill: it stays, as does a horse whose
    /// slot holds another agent. The dead rider still holds the horse, but the engine reads no inactive holder. Fords' RiderlessMountRule waits 20 s for a
    /// living soldier who mounts or dismounts; no board soldier mounts, dismounts or claims a horse, so 3 s is safe here. Change that, and wait as Fords does.
    /// </summary>
    public static bool SendAway(Agent horse)
    {
        if (!AgentSlotIdentity.IsCurrentOccupant(horse) || !horse.IsActive() || horse.RiderAgent != null)
            return false;
        horse.FadeOut(false, false);
        return true;
    }

    internal static WeaponFamily FamilyOf(in MissionWeapon weapon) =>
        weapon.IsEmpty || weapon.CurrentUsageItem == null ? WeaponFamily.Unarmed : BoardTroopAdapter.FamilyOf(weapon.CurrentUsageItem.WeaponClass);

    private static Vec2 Direction(float angle) => new((float)Math.Cos(angle), (float)Math.Sin(angle));
}
