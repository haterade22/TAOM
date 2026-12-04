using HarmonyLib;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ViewModelCollection;
using TaleWorlds.MountAndBlade.ViewModelCollection.Missions.Interaction;
using TAOM.Features.SeatOfSeeing;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.BattleHud.UI;

/// <summary>
/// The role and the marks of the soldier at the crosshair (#1722), drawn by <see cref="CrosshairRolePrefab"/>. The soldier is the one whose name the engine shows:
/// <c>AgentInteractionInterfaceVM</c> keeps him in a private field and shows his name while <c>IsActive</c> is true. A part of this mixin and not a mixin of its own,
/// because UIExtenderEx reads an attribute by reflection for each mixin at each refresh, and that allocates each frame (the effect bar's mixin is the one more that pays it).
/// </summary>
internal partial class MissionAgentStatusBattleHudMixin
{
    private static readonly AccessTools.FieldRef<AgentInteractionInterfaceVM, IFocusable>? FocusedObject = BindFocusedObject();

    private readonly CrosshairRoleLine _targetLine = new CrosshairRoleLine();
    private readonly TroopMarkBook _markBook;

    private bool _hudTargetShown;
    private int _hudTargetRole;
    private string _hudTargetRoleName = "";
    private float _hudTargetOffset = CrosshairRoleLine.RowOffset;
    private bool _hudTargetBleed;
    private bool _hudTargetPuncture;
    private bool _hudTargetPoison;
    private bool _hudTargetSunder;
    private bool _hudTargetStun;
    private bool _hudTargetSlow;
    private bool _hudTargetSuppress;
    private bool _hudTargetDemoralize;
    private bool _hudTargetKnockdown;
    private bool _hudTargetUnsteady;

    /// <summary>The field is the engine's private one: a game build without it leaves this line off and the rest of the HUD as it is.</summary>
    internal static AccessTools.FieldRef<AgentInteractionInterfaceVM, IFocusable>? BindFocusedObject()
    {
        var field = AccessTools.Field(typeof(AgentInteractionInterfaceVM), "_currentFocusedObject");
        return field?.FieldType == typeof(IFocusable) ? AccessTools.FieldRefAccess<AgentInteractionInterfaceVM, IFocusable>(field) : null;
    }

    private void RefreshTarget(MissionAgentStatusVM vm)
    {
        var focus = vm.InteractionInterface;
        var named = focus != null && FocusedObject != null && focus.IsActive && !SeatPresence.IsSeated && Mission.Current?.MainAgent != null;
        var target = named ? FocusedObject!(focus!) : null;
        if (_targetLine.IsNewTarget(target))
            ShowTarget(target as Agent);
        if (_targetLine.Shown)
            HudTargetOffset = CrosshairRoleLine.OffsetFor(focus!.PrimaryInteractionMessages[1].Message);
    }

    private void ShowTarget(Agent? agent)
    {
        var man = agent != null && agent.IsHuman ? agent.Character : null;
        _targetLine.Show(man == null ? null : _markBook.Of(man));
        if (_targetLine.Shown)
        {
            HudTargetRole = _targetLine.Role;
            HudTargetRoleName = _targetLine.RoleName;
            HudTargetBleed = _targetLine.Has(EffectMark.Bleed);
            HudTargetPuncture = _targetLine.Has(EffectMark.Puncture);
            HudTargetPoison = _targetLine.Has(EffectMark.Poison);
            HudTargetSunder = _targetLine.Has(EffectMark.Sunder);
            HudTargetStun = _targetLine.Has(EffectMark.Stun);
            HudTargetSlow = _targetLine.Has(EffectMark.Slow);
            HudTargetSuppress = _targetLine.Has(EffectMark.Suppress);
            HudTargetDemoralize = _targetLine.Has(EffectMark.Demoralize);
            HudTargetKnockdown = _targetLine.Has(EffectMark.Knockdown);
            HudTargetUnsteady = _targetLine.Has(EffectMark.Unsteady);
        }

        HudTargetShown = _targetLine.Shown;
    }

    [DataSourceProperty]
    public bool HudTargetShown { get => _hudTargetShown; set => SetField(ref _hudTargetShown, value, nameof(HudTargetShown)); }

    /// <summary>A <see cref="TroopRoleFunction"/> as a number, for <c>TaomTroopRoleWidget.Role</c>.</summary>
    [DataSourceProperty]
    public int HudTargetRole { get => _hudTargetRole; set => SetField(ref _hudTargetRole, value, nameof(HudTargetRole)); }

    [DataSourceProperty]
    public string HudTargetRoleName { get => _hudTargetRoleName; set => SetField(ref _hudTargetRoleName, value, nameof(HudTargetRoleName)); }

    [DataSourceProperty]
    public float HudTargetOffset { get => _hudTargetOffset; set => SetField(ref _hudTargetOffset, value, nameof(HudTargetOffset)); }

    [DataSourceProperty]
    public bool HudTargetBleed { get => _hudTargetBleed; set => SetField(ref _hudTargetBleed, value, nameof(HudTargetBleed)); }

    [DataSourceProperty]
    public bool HudTargetPuncture { get => _hudTargetPuncture; set => SetField(ref _hudTargetPuncture, value, nameof(HudTargetPuncture)); }

    [DataSourceProperty]
    public bool HudTargetPoison { get => _hudTargetPoison; set => SetField(ref _hudTargetPoison, value, nameof(HudTargetPoison)); }

    [DataSourceProperty]
    public bool HudTargetSunder { get => _hudTargetSunder; set => SetField(ref _hudTargetSunder, value, nameof(HudTargetSunder)); }

    [DataSourceProperty]
    public bool HudTargetStun { get => _hudTargetStun; set => SetField(ref _hudTargetStun, value, nameof(HudTargetStun)); }

    [DataSourceProperty]
    public bool HudTargetSlow { get => _hudTargetSlow; set => SetField(ref _hudTargetSlow, value, nameof(HudTargetSlow)); }

    [DataSourceProperty]
    public bool HudTargetSuppress { get => _hudTargetSuppress; set => SetField(ref _hudTargetSuppress, value, nameof(HudTargetSuppress)); }

    [DataSourceProperty]
    public bool HudTargetDemoralize { get => _hudTargetDemoralize; set => SetField(ref _hudTargetDemoralize, value, nameof(HudTargetDemoralize)); }

    [DataSourceProperty]
    public bool HudTargetKnockdown { get => _hudTargetKnockdown; set => SetField(ref _hudTargetKnockdown, value, nameof(HudTargetKnockdown)); }

    [DataSourceProperty]
    public bool HudTargetUnsteady { get => _hudTargetUnsteady; set => SetField(ref _hudTargetUnsteady, value, nameof(HudTargetUnsteady)); }
}
