namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// One conditional entry that has a dynamic key, kept on a profile (#1652 slice 3). The entry's static keys were checked when the
/// profile was resolved, so a rule on a profile has passed them. <see cref="Condition"/> is asked at each use. While it holds, the rule's
/// might counts on the attacker's side and its resist on the victim's, added to the percents the profile already has, and
/// <see cref="HoldNerve"/> makes the troop immune to panic from morale. These are the only traits a dynamic entry may carry: the others
/// (charge, ward, rally, stamina, bonus, weakness, piercing) act through a mechanism that does not ask at each use.
/// </summary>
public sealed class DynamicRule
{
    public DynamicRule(DynamicCondition condition, MightTrait? might, ResistTrait? resist, bool holdNerve)
    {
        Condition = condition;
        Might = might;
        Resist = resist;
        HoldNerve = holdNerve;
    }

    public DynamicCondition Condition { get; }

    public MightTrait? Might { get; }

    public ResistTrait? Resist { get; }

    public bool HoldNerve { get; }
}
