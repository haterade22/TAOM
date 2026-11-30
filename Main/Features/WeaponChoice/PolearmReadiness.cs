using TAOM.Core.Validation;

namespace TAOM.Features.WeaponChoice;

/// <summary>What one of a soldier's four weapon slots holds, as the wield rule reads it.</summary>
public enum CarriedKind : byte
{
    None = 0,

    /// <summary>A melee polearm a shield carrier can use.</summary>
    Polearm,

    /// <summary>A melee polearm whose usage needs no shield (a pike, a two-handed glaive).</summary>
    PolearmNoShield,

    /// <summary>A one or two handed melee weapon that is not a polearm.</summary>
    OtherMelee,

    /// <summary>A bow or a crossbow.</summary>
    Launcher,

    /// <summary>Anything else: ammunition, a thrown weapon, a shield, a wide-grip axe.</summary>
    Other,
}

/// <summary>What a tick did to one formation's charge state.</summary>
public enum ChargeChange : byte
{
    None = 0,

    /// <summary>Cavalry started to ride at the formation: raise the favour, give the wield order.</summary>
    Onset,

    /// <summary>The threat is over and stayed over for the hold time: back to the ordinary favour.</summary>
    Release,
}

/// <summary>One formation's charge state between ticks. The zero value is "no threat seen".</summary>
public struct ChargeWatch
{
    public bool Charged;
    public float Quiet;
}

/// <summary>
/// Polearms against a charge (#1666, docs/features/weapon-choice.md): which slot a foot soldier
/// draws when enemy cavalry rides at his formation, when a formation's charge state starts and
/// ends, and which soldiers may get the order. Pure: slot kinds, flags and a clock in, a verdict out.
/// </summary>
public static class PolearmReadiness
{
    public const int NoSlot = -1;
    private const int SlotCount = 4;

    /// <summary>
    /// The slot to wield, or <see cref="NoSlot"/>. Only a soldier with a one or two handed weapon
    /// in the main hand is moved: an archer keeps his bow, a spearman already holds his spear, a
    /// banner bearer (main hand in the extra slot) keeps the banner. A shield carrier takes only a
    /// polearm he can use beside the shield; a soldier with no shield prefers the one that needs
    /// both hands.
    /// </summary>
    public static int PickSlot(int mainHandSlot, bool holdsShield, CarriedKind slot0, CarriedKind slot1, CarriedKind slot2, CarriedKind slot3)
    {
        if (mainHandSlot < 0 || mainHandSlot >= SlotCount)
            return NoSlot;
        if (KindAt(mainHandSlot, slot0, slot1, slot2, slot3) != CarriedKind.OtherMelee)
            return NoSlot;
        var oneHand = NoSlot;
        var bothHands = NoSlot;
        for (var i = 0; i < SlotCount; i++)
        {
            var kind = KindAt(i, slot0, slot1, slot2, slot3);
            if (kind == CarriedKind.Polearm && oneHand == NoSlot)
                oneHand = i;
            else if (kind == CarriedKind.PolearmNoShield && bothHands == NoSlot)
                bothHands = i;
        }
        if (holdsShield)
            return oneHand;
        return bothHands != NoSlot ? bothHands : oneHand;
    }

    /// <summary>
    /// Moves one formation's charge state by one tick. The state starts on the first tick with a
    /// threat and ends when no threat was seen for <paramref name="holdSeconds"/>, so horse that
    /// wheel and come again do not give a second order. A time step or hold that is not a positive
    /// finite number adds no quiet time: a bad clock keeps the state, it never flips it.
    /// </summary>
    public static ChargeChange Step(ref ChargeWatch watch, bool threatened, float dt, float holdSeconds)
    {
        if (threatened)
        {
            watch.Quiet = 0f;
            if (watch.Charged)
                return ChargeChange.None;
            watch.Charged = true;
            return ChargeChange.Onset;
        }
        if (!watch.Charged)
            return ChargeChange.None;
        if (!(dt > 0f) || !FiniteFloatValidator.IsFinite(dt) || !FiniteFloatValidator.IsFiniteAtLeast(holdSeconds, 0f))
            return ChargeChange.None;
        watch.Quiet += dt;
        if (!(watch.Quiet >= holdSeconds))
            return ChargeChange.None;
        watch = default;
        return ChargeChange.Release;
    }

    /// <summary>
    /// May this soldier get the wield order now? Every clause is a soldier the order would harm or
    /// that is not ours to move: one a player controls, a rider, a man who flees, a man away from
    /// the formation or at a machine or ladder, a man who may not wield or attack (a horn blower
    /// playing, a held shield line), a banner carrier (a weapon change drops the banner), and a
    /// man whose weapon arm is not at rest. A soldier in a formation the player commands is
    /// AI-controlled and is included.
    /// </summary>
    public static bool MayOrder(bool live, bool human, bool aiControlled, bool mounted, bool fleeing,
        bool detached, bool usingObject, bool mayWieldAndAttack, bool carriesBanner, bool armIdle)
        => live && human && aiControlled && !mounted && !fleeing && !detached && !usingObject
           && mayWieldAndAttack && !carriesBanner && armIdle;

    private static CarriedKind KindAt(int slot, CarriedKind slot0, CarriedKind slot1, CarriedKind slot2, CarriedKind slot3)
        => slot == 0 ? slot0 : slot == 1 ? slot1 : slot == 2 ? slot2 : slot3;
}
