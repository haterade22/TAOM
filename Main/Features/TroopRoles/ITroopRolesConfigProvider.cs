using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>Faked by the resolver's tests.</summary>
public interface ITroopRolesConfigProvider
{
    TroopRolesConfig GetConfig();
}
