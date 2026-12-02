using System;
using HarmonyLib;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TAOM.Core.Logging;

namespace TAOM.Adapters;

public sealed class CharacterAlertAdapter : ICharacterAlertAdapter
{
    private readonly AccessTools.FieldRef<ViewDataTrackerCampaignBehavior, bool>? _isNotificationActive;
    private readonly AccessTools.FieldRef<ViewDataTrackerCampaignBehavior, int>? _numOfPerks;

    public CharacterAlertAdapter(IModLogger logger)
    {
        _isNotificationActive = BindField<bool>("_isCharacterNotificationActive", logger);
        _numOfPerks = BindField<int>("_numOfPerks", logger);
    }

    public int OpenPerkCount(string heroStringId)
    {
        var hero = Hero.Find(heroStringId);
        return hero == null ? 0 : PerkHelper.AvailablePerkCountOfHero(hero);
    }

    public bool AutoAllocatesClanPerks => CampaignOptions.AutoAllocateClanMemberPerks;

    public bool RaiseCharacterNotification(int openPerkCount)
    {
        var behavior = Campaign.Current?.GetCampaignBehavior<IViewDataTracker>() as ViewDataTrackerCampaignBehavior;
        if (behavior == null || _isNotificationActive == null || _numOfPerks == null)
            return false;

        _isNotificationActive(behavior) = true;
        _numOfPerks(behavior) = openPerkCount;
        return true;
    }

    private static AccessTools.FieldRef<ViewDataTrackerCampaignBehavior, T>? BindField<T>(string fieldName, IModLogger logger)
    {
        try
        {
            return AccessTools.FieldRefAccess<ViewDataTrackerCampaignBehavior, T>(fieldName);
        }
        catch (Exception ex)
        {
            logger.LogWarning("[CharacterAlert] ViewDataTrackerCampaignBehavior." + fieldName
                + " did not bind; the Character badge stays vanilla: " + ex.Message);
            return null;
        }
    }
}
