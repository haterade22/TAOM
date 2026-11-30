namespace TAOM.Features.Autorun.Scenario;

/// <summary>
/// What the campaign shows about birth and aging, read by the host. <see cref="Disabled"/> is <c>CampaignOptions.IsLifeDeathCycleDisabled</c>.
/// No age is read: while the switch is off, <c>Hero.Age</c> returns the hero's fixed default age (Hero.cs <c>Age</c>), so it cannot change.
/// The counts carry the signal: <see cref="Births"/> counts <c>CampaignEvents.HeroCreated</c> with <c>isBornNaturally</c> and
/// <see cref="OldAgeDeaths"/> counts <c>HeroKilledEvent</c> with <c>DiedOfOldAge</c>, both since the map was prepared; <see cref="Pregnant"/>
/// counts the living heroes whose <c>IsPregnant</c> field is set.
/// </summary>
internal readonly record struct LifeDeathFacts(bool Disabled, int Births, int OldAgeDeaths, int Pregnant);

/// <summary>
/// The judge of the autorun's birth and aging check (<c>life_death=</c> in the arm file). The run must end with reason ok (all its days run),
/// and one box must be offered at character creation. With the box set off, the switch must read off at the end, and no hero may be born,
/// die of old age or carry a child. With the box left on, the switch must read on.
/// </summary>
internal static class LifeDeathCheck
{
    internal static (bool Pass, string Detail) Judge(int wanted, int offered, string reason, LifeDeathFacts end)
    {
        var pass = reason == ScenarioAutorunDone.ReasonOk && offered == 1
            && (wanted == 0 ? end.Disabled && end.Births == 0 && end.OldAgeDeaths == 0 && end.Pregnant == 0 : !end.Disabled);
        var detail = "wanted=" + wanted + " offered=" + offered + " disabled=" + (end.Disabled ? 1 : 0) + " reason=" + reason + " births=" + end.Births
            + " old_age_deaths=" + end.OldAgeDeaths + " pregnant=" + end.Pregnant;
        return (pass, detail);
    }
}
