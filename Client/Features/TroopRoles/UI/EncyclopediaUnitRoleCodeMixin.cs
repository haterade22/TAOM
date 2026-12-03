using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using HarmonyLib;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Items;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;

namespace TAOM.Features.TroopRoles.UI;

/// <summary>
/// The role code on a card of the encyclopedia troop tree (#1671 B6, docs/features/troop-roles.md): "MI", "SI", "AR" at the top left of the card in
/// place of the engine's type icon, in the colour of the tier the kingdom gives the role, and a second code "A" for a marked assassin. Bound by two widgets and a wrapper around the type icon, copied into both card templates that bind this VM as <c>{Unit}</c>: the clone
/// of <c>EncyclopediaUnitTreeNodeItem.xml</c> and the inline card of <c>TAOMEncyclopediaUnitPage.xml</c>, the page the game loads for a troop.
/// The words come from <see cref="TroopRoleDescriber"/>, so the card cannot disagree with the troop page. The unit VM keeps its troop only in the
/// private <c>_character</c> field (pinned in <c>ReflectionSiteBindingTests</c>), read once at construction. The hover is a lazy
/// <see cref="BasicTooltipViewModel"/>: the role name, the tier lines and the trait lines are built at hover, never per card. With the switch off, or for
/// a troop with no role, no code shows and the engine's type icon stays. A throw hides the codes and leaves the type icon.
/// The effect marks of the troop (#1722) stand at the lower left of the card: at most <see cref="MaxMarks"/>, built once here from the keys of <see cref="TroopRoleDescriber.Marks"/> (no text is made
/// for a card), with the one hover of the role code over the row. The row's holder has a fixed width from the mixin, as the code holders do.
/// </summary>
[ViewModelMixin]
internal sealed class EncyclopediaUnitRoleCodeMixin : BaseViewModelMixin<EncyclopediaUnitVM>
{
    /// <summary>The 174 units of a card hold four marks of 24 beside the special-resource badge at the lower right.</summary>
    internal const int MaxMarks = 4;

    private static readonly FieldInfo CharacterField = AccessTools.Field(typeof(EncyclopediaUnitVM), "_character");

    private TroopRoleDescriber? _describer;
    private TroopRoleSubject? _troop;

    public EncyclopediaUnitRoleCodeMixin(EncyclopediaUnitVM viewModel) : base(viewModel)
    {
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
            var character = CharacterField?.GetValue(viewModel) as BasicCharacterObject;
            if (character == null)
                return;
            var troop = new TroopRoleSubject(character.StringId, CharacterCulture.IdOf(character), character.Race, character.IsHero, CharacterWeaponClasses.MaskOf(character));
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
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("TroopRoles", "EncyclopediaUnitRoleCodeMixin", ex);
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

    /// <summary>The effect marks of the troop, picture ids only; they share the role code's hover.</summary>
    [DataSourceProperty]
    public MBBindingList<TroopMarkVM> RoleMarks { get; }

    /// <summary>The holder's width for marks of 24 units (the 174 x 110 card): a hint widget inside a cover-children parent would stretch it (GauntletStretchInCoverRatchetTests).</summary>
    [DataSourceProperty]
    public float RoleMarksWidth { get; private set; }

    /// <summary>The holder's width for marks of 18 units (the 110 x 80 card of the tree node item).</summary>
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

    /// <summary>About 11 px a capital at font size 16, and 2 over: the codes are two or three capitals.</summary>
    internal static float WidthOf(string code) => code.Length * 11f + 2f;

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
            Outcomes.Swallowed("TroopRoles", "EncyclopediaUnitRoleCodeMixin", ex);
        }
        return result;
    }
}
