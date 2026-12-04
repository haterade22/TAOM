using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.UIExtenderEx.ViewModels;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Generic;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace TAOM.Features.TroopRoles.UI;

/// <summary>
/// Shared base for the role code, assassin mark, lazy hover and effect marks (#1671 B6, #1722,
/// docs/features/troop-roles.md) on troop cards and party rows. The concrete mixin supplies the
/// character and its own site name for <see cref="Outcomes.Swallowed"/>. The words come from
/// <see cref="TroopRoleDescriber"/>, so every surface agrees with the troop page. The hover is a lazy
/// <see cref="BasicTooltipViewModel"/>: the role name, tier lines and trait lines are built at hover.
/// Only the code, the mark and the list of effect marks are built for each card or row. With the switch off, or for a troop with no role, no code shows and the
/// engine's type icon stays. A throw hides the codes and marks and leaves the type icon.
/// A window whose engine prefab draws the icon itself passes <c>hideTypeIcon</c>, which empties it last, once everything else of the card is built.
/// </summary>
internal abstract class TroopRoleCardMixin<TViewModel> : BaseViewModelMixin<TViewModel>
    where TViewModel : ViewModel
{
    /// <summary>The 174 units of a card hold four marks of 24 beside the special-resource badge at the lower right.</summary>
    internal const int MaxMarks = 4;

    private readonly string _siteName;
    private TroopRoleDescriber? _describer;
    private TroopRoleSubject? _troop;

    protected TroopRoleCardMixin(TViewModel viewModel, Func<TViewModel, BasicCharacterObject?> readCharacter, string siteName,
        Action<TViewModel>? hideTypeIcon = null) : base(viewModel)
    {
        _siteName = siteName;
        RoleCodeHint = new BasicTooltipViewModel(BuildTooltip);
        ShowTypeIcon = true;
        RoleMarks = new MBBindingList<TroopMarkVM>();
        RoleCode = "";
        AssassinCode = "";
        RoleCodeColor = TroopRoleDescriber.TierColor(TroopRoleTier.None);
        AssassinCodeColor = TroopRoleDescriber.TierColor(TroopRoleTier.None);
        try
        {
            var describer = TAOM.IoC.Resolve<TroopRoleDescriber>();
            _describer = describer;
            var character = readCharacter(viewModel);
            if (character == null)
                return;
            var troop = TroopRoleWords.SubjectOf(character);
            var code = describer.RoleCode(troop);
            if (code == null)
                return;
            _troop = troop;
            RoleCode = code.ToString();
            RoleCodeWidth = WidthOf(RoleCode);
            RoleCodeColor = describer.RoleCodeColor(troop);
            HasRoleCode = true;
            ShowTypeIcon = false;
            foreach (var effect in describer.Marks(troop).Select(pair => pair.Key).Take(MaxMarks))
                RoleMarks.Add(new TroopMarkVM(TroopMarkLook.IconOf(effect), null));
            HasRoleMarks = RoleMarks.Count > 0;
            RoleMarksWidth = MarksWidth(RoleMarks.Count, WideMark);
            RoleMarksSmallWidth = MarksWidth(RoleMarks.Count, SmallMark);
            var mark = describer.AssassinCode(troop);
            if (mark != null)
            {
                AssassinCode = mark.ToString();
                AssassinCodeWidth = WidthOf(AssassinCode);
                AssassinCodeColor = describer.AssassinCodeColor(troop);
                HasAssassinCode = true;
            }
            hideTypeIcon?.Invoke(viewModel);
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("TroopRoles", _siteName, ex);
            _troop = null;
            HasRoleCode = false;
            HasAssassinCode = false;
            HasRoleMarks = false;
            RoleMarks.Clear();
            ShowTypeIcon = true;
        }
    }

    [DataSourceProperty]
    public bool HasRoleCode { get; private set; }

    [DataSourceProperty]
    public bool HasAssassinCode { get; private set; }

    [DataSourceProperty]
    public bool HasRoleMarks { get; private set; }

    /// <summary>The effect marks of the troop, picture ids only. On the tree cards they share the role code's hover, on a party row they have none.</summary>
    [DataSourceProperty]
    public MBBindingList<TroopMarkVM> RoleMarks { get; }

    /// <summary>The holder's width for marks of 24 units (the 174 x 110 card): a hint widget inside a cover-children parent would stretch it (GauntletStretchInCoverRatchetTests).</summary>
    [DataSourceProperty]
    public float RoleMarksWidth { get; private set; }

    /// <summary>The holder's width for marks of 18 units (the 110 x 80 card of the tree node item and the 130 x 63 party row portrait).</summary>
    [DataSourceProperty]
    public float RoleMarksSmallWidth { get; private set; }

    /// <summary>True when the card has no role code, so the engine's type icon stays.</summary>
    [DataSourceProperty]
    public bool ShowTypeIcon { get; private set; }

    /// <summary>The holder's width: a text widget inside a cover-children parent would stretch it to the whole card (GauntletStretchInCoverRatchetTests).</summary>
    [DataSourceProperty]
    public float RoleCodeWidth { get; private set; }

    [DataSourceProperty]
    public float AssassinCodeWidth { get; private set; }

    [DataSourceProperty]
    public string RoleCode { get; private set; }

    [DataSourceProperty]
    public string RoleCodeColor { get; private set; }

    [DataSourceProperty]
    public string AssassinCode { get; private set; }

    [DataSourceProperty]
    public string AssassinCodeColor { get; private set; }

    /// <summary>The full role name, the assassin line of a marked troop, then the tier lines and the trait lines of the troop page's hover.</summary>
    [DataSourceProperty]
    public BasicTooltipViewModel RoleCodeHint { get; }

    internal const float WideMark = 24f;
    internal const float SmallMark = 18f;

    /// <summary>A mark and the 2 units after it, for each mark.</summary>
    internal static float MarksWidth(int count, float size) => count * (size + 2f);

    /// <summary>The widest code of two capitals (DW) is 27 units at font size 16. A box that is too narrow makes the engine draw that code smaller.</summary>
    internal static float WidthOf(string code) => code.Length * 13f + 2f;

    /// <summary>What the engine's icon widget draws nothing for.</summary>
    protected static StringItemWithHintVM NoIcon() => new StringItemWithHintVM("", TextObject.GetEmpty());

    private List<TooltipProperty> BuildTooltip()
    {
        var result = new List<TooltipProperty>(8);
        try
        {
            if (_troop == null || _describer == null)
                return result;
            var troop = _troop.Value;
            var name = _describer.RoleName(troop);
            if (name == null)
                return result;
            result.Add(new TooltipProperty(name.ToString(), "", 0, onlyShowWhenExtended: false, TooltipProperty.TooltipPropertyFlags.Title));
            var assassin = _describer.AssassinLine(troop);
            if (assassin != null)
                result.Add(new TooltipProperty("", assassin.ToString(), 0, onlyShowWhenExtended: false, TooltipProperty.TooltipPropertyFlags.MultiLine));
            foreach (var line in _describer.TierLines(troop).Concat(_describer.TraitLines(troop)))
                result.Add(new TooltipProperty("", line.ToString(), 0, onlyShowWhenExtended: false, TooltipProperty.TooltipPropertyFlags.MultiLine));
        }
        catch (Exception ex)
        {
            result.Clear();
            Outcomes.Swallowed("TroopRoles", _siteName, ex);
        }
        return result;
    }
}
