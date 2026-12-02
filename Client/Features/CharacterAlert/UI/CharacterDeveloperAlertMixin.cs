using System;
using System.Collections.Generic;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.CharacterDeveloper;
using TaleWorlds.Core;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;

namespace TAOM.Features.CharacterAlert.UI;

/// <summary>
/// Recounts open perks when the character screen closes (#1685). OnFinalize runs after Done applies the choices
/// and after Cancel or Escape drops them, so the heroes' engine state is final here. UIExtenderEx may call it twice
/// for one close (also from the base ViewModel.OnFinalize), so only the first call recounts.
/// </summary>
[ViewModelMixin]
[CoopSuppressedUi("In co-op a client's perk choices may reach the hero only after the host confirms, so a recount at close could read stale state")]
internal sealed class CharacterDeveloperAlertMixin : BaseViewModelMixin<CharacterDeveloperVM>
{
    private readonly CharacterAlertService _service;
    private readonly IModLogger _logger;
    private bool _recounted;

    public CharacterDeveloperAlertMixin(CharacterDeveloperVM viewModel) : base(viewModel)
    {
        _service = IoC.Resolve<CharacterAlertService>();
        _logger = IoC.Resolve<IModLogger>();
    }

    public override void OnFinalize()
    {
        if (_recounted)
            return;
        _recounted = true;
        try
        {
            if (Game.Current == null || Game.Current.CurrentState != Game.State.Running || Campaign.Current == null)
                return;

            var mainHero = Hero.MainHero;
            var listedHeroIds = new List<string?>();
            var heroList = ViewModel?.HeroList;
            if (heroList != null)
            {
                foreach (var item in heroList)
                {
                    var hero = item?.Hero;
                    if (hero != null && hero != mainHero)
                        listedHeroIds.Add(hero.StringId);
                }
            }

            _service.RefreshAfterClose(mainHero?.StringId, listedHeroIds);
        }
        catch (Exception ex)
        {
            _logger.LogError($"[CharacterAlert] character screen close recount threw: {ex}");
        }
    }
}
