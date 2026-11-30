namespace TAOM.Features.TroopRoles.Domain;

/// <summary>What an aura gives an ally in its radius (#1652 slice 7). Attack speed is not here on purpose: its stat refresh is not measured yet.</summary>
public enum AuraKind
{
    /// <summary>Morale a second, up to a ceiling.</summary>
    Morale,

    /// <summary>Percent more melee damage.</summary>
    Melee,

    /// <summary>Percent added to the charge-impact damage percent of an ally that has a charge trait.</summary>
    Charge,

    /// <summary>Percent faster stamina recovery.</summary>
    StaminaRegen,
}

/// <summary>The names the data uses for the aura kinds. A name is exact: no case folding.</summary>
public static class AuraNames
{
    /// <summary>The kind slice 7 keeps out on purpose; the loader names it in its message instead of calling it unknown.</summary>
    public const string AttackSpeed = "attackSpeed";

    public static bool TryKind(string? name, out AuraKind kind)
    {
        switch (name)
        {
            case "morale":
                kind = AuraKind.Morale;
                return true;
            case "melee":
                kind = AuraKind.Melee;
                return true;
            case "charge":
                kind = AuraKind.Charge;
                return true;
            case "staminaRegen":
                kind = AuraKind.StaminaRegen;
                return true;
            default:
                kind = AuraKind.Morale;
                return false;
        }
    }

    public static string NameOf(AuraKind kind)
    {
        switch (kind)
        {
            case AuraKind.Melee:
                return "melee";
            case AuraKind.Charge:
                return "charge";
            case AuraKind.StaminaRegen:
                return "staminaRegen";
            default:
                return "morale";
        }
    }
}
