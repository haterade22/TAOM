namespace TAOM.Adapters;

/// <summary>The engine reads and the one write the Character map badge fix needs (#1685).</summary>
public interface ICharacterAlertAdapter
{
    /// <summary>Perks the hero may pick now (vanilla PerkHelper.AvailablePerkCountOfHero); 0 for an unknown id.</summary>
    int OpenPerkCount(string heroStringId);

    /// <summary>The campaign option under which vanilla picks clan members' perks on its daily tick.</summary>
    bool AutoAllocatesClanPerks { get; }

    /// <summary>Turns the vanilla Character map badge on, with the count its tooltip shows; false when nothing was written.</summary>
    bool RaiseCharacterNotification(int openPerkCount);
}
