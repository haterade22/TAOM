namespace TAOM.Features.TroopRoles.Domain;

/// <summary>A troop of a culture's <c>uniqueTroops</c> list (#1716) and the function its generated row gives it: the kingdom pages name the troop, or its function when the character is not loaded.</summary>
public sealed class UniqueTroopRef
{
    public UniqueTroopRef(string id, TroopRoleFunction function)
    {
        Id = id;
        Function = function;
    }

    public string Id { get; }

    public TroopRoleFunction Function { get; }
}
