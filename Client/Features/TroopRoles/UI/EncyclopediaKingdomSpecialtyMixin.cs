using System;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using TAOM.Core.Logging;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Pages;
using TaleWorlds.Library;

namespace TAOM.Features.TroopRoles.UI;

/// <summary>
/// The "Specialist roles" section of the encyclopedia kingdom page (#1670, docs/features/troop-roles.md): one row for each tier the kingdom's culture
/// gives its roles, highest first, in the tier's colour, above the description. The words come from <see cref="TroopRoleDescriber.SpecialtyLines"/>,
/// which reads the same lookup the battle scales by. The culture is the page's own kingdom's (<c>EncyclopediaPageVM.Obj</c>), read when the page
/// refreshes, which UIExtenderEx replays on the mixin from the view model's constructor: a few small objects, never per frame. The getters resolve on
/// first use as well, as on the troop page. A refresh notifies with <c>OnPropertyChanged(name)</c> only (see <see cref="EncyclopediaTroopRoleMixin"/>).
/// A culture with no specialty, the switch off, or a throw hides the section. The <c>TroopRole</c> prefix keeps the names apart from the other
/// mixins on this view model.
/// </summary>
[ViewModelMixin(nameof(EncyclopediaFactionPageVM.Refresh))]
internal sealed class EncyclopediaKingdomSpecialtyMixin : BaseViewModelMixin<EncyclopediaFactionPageVM>
{
    private readonly TroopRoleDescriber _describer;
    private readonly MBBindingList<TroopRoleSpecialtyRowVM> _rows = new MBBindingList<TroopRoleSpecialtyRowVM>();
    private bool _resolved;
    private bool _hasSpecialties;
    private string _title = "";

    public EncyclopediaKingdomSpecialtyMixin(EncyclopediaFactionPageVM page) : base(page)
    {
        _describer = TAOM.IoC.Resolve<TroopRoleDescriber>();
    }

    [DataSourceProperty]
    public bool HasTroopRoleSpecialties
    {
        get
        {
            Resolve();
            return _hasSpecialties;
        }
    }

    [DataSourceProperty]
    public string TroopRoleSpecialtiesTitle
    {
        get
        {
            Resolve();
            return _title;
        }
    }

    [DataSourceProperty]
    public MBBindingList<TroopRoleSpecialtyRowVM> TroopRoleSpecialties
    {
        get
        {
            Resolve();
            return _rows;
        }
    }

    public override void OnRefresh()
    {
        _resolved = false;
        Resolve();
        OnPropertyChanged(nameof(HasTroopRoleSpecialties));
        OnPropertyChanged(nameof(TroopRoleSpecialtiesTitle));
        OnPropertyChanged(nameof(TroopRoleSpecialties));
    }

    private void Resolve()
    {
        if (_resolved)
            return;
        _resolved = true;
        try
        {
            var cultureId = (ViewModel?.Obj as Kingdom)?.Culture?.StringId;
            _rows.Clear();
            foreach (var line in _describer.SpecialtyLines(cultureId))
                _rows.Add(new TroopRoleSpecialtyRowVM(line.Text.ToString(), line.Color));
            _title = _describer.SpecialtiesTitle().ToString();
            _hasSpecialties = _rows.Count > 0;
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("TroopRoles", "EncyclopediaKingdomSpecialtyMixin", ex);
            Hide();
        }
    }

    private void Hide()
    {
        _hasSpecialties = false;
        _title = "";
        _rows.Clear();
    }
}
