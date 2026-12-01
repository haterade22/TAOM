namespace TAOM.Features.TroopRoles.Domain;

public enum TroopRoleFunction
{
    Line,
    Shock,
    Spear,
    Skirmisher,
    Berserker,
    Guard,
    Bowman,
    Crossbowman,
    MeleeCavalry,
    ShockCavalry,
    HorseArcher,

    /// <summary>A function only the data gives, by an override (#1652 slice 7): a drummer, a horn-blower, a standard guard. No kit shows it; it stands with the line and carries aura rows.</summary>
    Support,

    /// <summary>A hero function: the general of a side. A hero has no weight and no generated row.</summary>
    Commander,

    /// <summary>A hero function: every hero who is not the general of a side.</summary>
    Captain,

    /// <summary>A troll (#1649, #1671): given by the classifier's <c>raceRoles</c>, never read from a kit. A rider on a war beast is a <see cref="BeastRider"/>.</summary>
    Beast,

    /// <summary>A war machine (#1670 slice 3): a troop whose mount is a machine of war, given by the classifier's <c>mountRoles</c>; its weight is its kit's. Shown as "Machinery". No troop has it since the chariots became <see cref="Charioteer"/> (#1671): it waits for machine crews. A <see cref="Charioteer"/> is a war machine too.</summary>
    Machinery,

    /// <summary>A troop whose mount is a war beast (#1671): given by the classifier's <c>mountRoles</c> (a warg, a mumak, a ram, a spider), never read from a kit. In the player's field table it has the HeavyCavalry slot and no siege row; a rider of the horse archer class keeps the engine's formation (<c>SpawnAssignmentRules.SlotFor</c>).</summary>
    BeastRider,

    /// <summary>A mounted scout (#1671): given by a hand override only; no kit shows it.</summary>
    Outrider,

    /// <summary>An armoured lancer (#1671): given by a hand override only; no kit shows it.</summary>
    Cataphract,

    /// <summary>A mounted thrower of javelins (#1671): given by a hand override only; it shoots, so the assassin mark gives it the ranged row.</summary>
    MountedSkirmisher,

    /// <summary>A foot troop with a polearm in every set (#1671): given by a hand override only.</summary>
    Pike,

    /// <summary>A foot troop with a shield in every set (#1671): given by a hand override only.</summary>
    Shieldbearer,

    /// <summary>A foot troop who fights with a weapon in each hand (#1671): given by a hand override only.</summary>
    DualWielder,

    /// <summary>A foot troop with a bow or a crossbow in every set who also fights in melee (#1671): given by a hand override only; it shoots.</summary>
    HybridArcher,

    /// <summary>A foot troop with a bow in every set (#1671): given by a hand override only; it shoots.</summary>
    Longbowman,

    /// <summary>A troop whose mount is a chariot (#1671 slice 2): given by the classifier's <c>mountRoles</c> (the chariots of Rhun and the ram chariots of the Iron Hills); its weight is its kit's unless an override names one. A war machine like <see cref="Machinery"/>. Appended last so no stored number moves.</summary>
    Charioteer,
}
