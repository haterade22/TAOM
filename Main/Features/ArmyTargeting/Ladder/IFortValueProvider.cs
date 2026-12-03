namespace TAOM.Features.ArmyTargeting.Ladder;

public interface IFortValueProvider
{
    FortValue Get(string? fortId);
}
