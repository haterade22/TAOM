using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Engine;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.GauntletUI;
using TaleWorlds.MountAndBlade.View.Screens;
using TaleWorlds.ObjectSystem;
using TaleWorlds.TwoDimension;
using TAOM.Client.Features.SeatOfSeeing.CompanyCards;
using TAOM.Core.Logging;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.BattleHud.UI;
using TAOM.Features.FordsOfWar;
using TAOM.Features.SeatOfSeeing;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Client.Adapters;

/// <summary>
/// <see cref="ICompanyCardsAdapter"/> over the live mission, built once per mission by <c>CompanyCardsView</c>. The soldiers who joined a company
/// or moved between companies come from comparing the soldiers each read finds with the last read's, by reference, so no engine callback is
/// needed and a soldier is never counted twice.
/// </summary>
internal sealed class CompanyCardsAdapter : ICompanyCardsAdapter
{
    internal const string PrefabName = "SeatCompanyCards";
    internal const int LayerOrder = 31;

    private readonly MissionScreen _screen;
    private readonly Mission _mission;
    private readonly IModLogger _logger;
    private readonly Func<bool> _networkSession;
    private readonly Dictionary<Agent, int> _previous = new();
    private readonly Dictionary<Agent, int> _now = new();
    private readonly List<CharacterImageIdentifierVM> _portraits = new();
    private GauntletOrderUIHandler? _handler;
    private bool _handlerSearched;
    private CompanyCardsLayer? _layer;
    private bool _layerFailed;
    private bool _primed;
    private bool _hidVanilla;
    private float _networkCheckedAt = float.NaN;
    private bool _network;

    internal CompanyCardsAdapter(MissionScreen screen, Mission mission, IModLogger logger, Func<bool> networkSession)
    {
        _screen = screen;
        _mission = mission;
        _logger = logger;
        _networkSession = networkSession;
    }

    private OrderController? Controller => _mission.PlayerTeam?.PlayerOrderController;

    public CardFacts ReadFacts(bool settingOn) => new(settingOn, SeatPresence.IsSeated, FordsOfWarMission.IsActive(_mission), NetworkNow(),
        _mission.Mode == MissionMode.Deployment, OrderHandler() != null, BannerlordConfig.HideBattleUI, SeatPresence.CursorShown, SeatScreenAdapter.UiHiddenNow());

    public CardsPage ReadPage()
    {
        var context = _layer?.UIContext;
        return context == null ? new CardsPage(Screen.RealScreenResolutionWidth, 1f) : new CardsPage(context.EventManager.PageSize.X, context.CustomScale);
    }

    public float MissionSeconds() => _mission.CurrentTime;

    public float RealSeconds() => Time.ApplicationTime;

    public IReadOnlyList<CompanyRead> ReadCompanies(bool detail)
    {
        var team = _mission.PlayerTeam;
        var reads = new List<CompanyRead>(CompanyCardRules.MaxCards);
        if (team == null)
            return reads;

        var controller = team.PlayerOrderController;
        var joined = new int[CompanyCardRules.MaxCards];
        var movedIn = new int[CompanyCardRules.MaxCards];
        var movedOut = new int[CompanyCardRules.MaxCards];
        _now.Clear();
        var unitsOf = new Dictionary<string, (int Count, int Tier)>();

        foreach (var formation in team.FormationsIncludingSpecialAndEmpty)
        {
            var index = formation.Index;
            if (index < 0)
                continue;

            var regular = index < CompanyCardRules.MaxCards;
            var ammo = 0;
            var maxAmmo = 0;
            unitsOf.Clear();
            var ranged = detail && regular && (formation.QuerySystem.RangedUnitRatio > 0f || formation.QuerySystem.RangedCavalryUnitRatio > 0f);
            formation.ApplyActionOnEachUnit(agent =>
            {
                if (agent.IsMainAgent)
                    return;

                _now[agent] = index;
                if (_previous.TryGetValue(agent, out var was))
                {
                    if (was != index)
                    {
                        if (was < CompanyCardRules.MaxCards)
                            movedOut[was]++;
                        if (regular)
                            movedIn[index]++;
                    }
                }
                else if (_primed && regular)
                {
                    joined[index]++;
                }

                if (!detail || !regular)
                    return;
                var id = agent.Character?.StringId;
                if (id != null)
                {
                    unitsOf.TryGetValue(id, out var seen);
                    unitsOf[id] = (seen.Count + 1, seen.Count == 0 ? agent.Character!.GetBattleTier() : seen.Tier);
                }

                if (ranged)
                    AddAmmo(agent, ref ammo, ref maxAmmo);
            });

            if (!regular)
                continue;

            var troops = new List<TroopCount>(unitsOf.Count);
            foreach (var pair in unitsOf)
                troops.Add(new TroopCount(pair.Key, pair.Value.Count, pair.Value.Tier));

            var morale = detail && formation.CountOfUnits > 0 && _mission.Mode != MissionMode.Deployment
                ? MissionGameModels.Current.BattleMoraleModel.GetAverageMorale(formation)
                : 0f;
            var role = detail ? (int)formation.QuerySystem.MainClass : 0;
            reads.Add(new CompanyRead(index, CompanyCardRules.PanelCount(formation.CountOfUnits, formation.IsPlayerTroopInFormation), controller != null && controller.IsFormationSelectable(formation), role, morale,
                maxAmmo > 0, maxAmmo > 0 ? (float)ammo / maxAmmo : 0f, troops, joined[index], 0));
        }

        for (var i = 0; i < reads.Count; i++)
        {
            var read = reads[i];
            if (movedIn[read.Index] != 0 || movedOut[read.Index] != 0)
                reads[i] = read with { Moved = movedIn[read.Index] - movedOut[read.Index] };
        }

        _previous.Clear();
        foreach (var pair in _now)
            _previous[pair.Key] = pair.Value;
        _primed = true;
        return reads;
    }

    /// <summary>
    /// The vanilla read (MissionOrderTroopControllerVM.GetMaxAndCurrentAmmoOfAgent, v1.5.7): the first ranged weapon in the weapon slots.
    /// </summary>
    private static void AddAmmo(Agent agent, ref int current, ref int max)
    {
        for (var slot = EquipmentIndex.WeaponItemBeginSlot; slot < EquipmentIndex.ExtraWeaponSlot; slot++)
        {
            if (agent.Equipment[slot].IsEmpty || !agent.Equipment[slot].CurrentUsageItem.IsRangedWeapon)
                continue;
            current += agent.Equipment.GetAmmoAmount(slot);
            max += agent.Equipment.GetMaxAmmo(slot);
            return;
        }
    }

    public bool IsSelected(int index) => FormationAt(index) is { } formation && Controller is { } controller && controller.SelectedFormations.Contains(formation);

    public int SelectedCount => Controller?.SelectedFormations.Count ?? 0;

    public bool PanelOpen() => _mission.IsOrderMenuOpen;

    public CardKeys KeysDown()
    {
        if (TaleWorlds.InputSystem.Input.IsKeyDown(InputKey.LeftControl) || TaleWorlds.InputSystem.Input.IsKeyDown(InputKey.RightControl))
            return CardKeys.Ctrl;
        return TaleWorlds.InputSystem.Input.IsKeyDown(InputKey.LeftShift) || TaleWorlds.InputSystem.Input.IsKeyDown(InputKey.RightShift) ? CardKeys.Shift : CardKeys.None;
    }

    /// <summary>
    /// The same writes as SeatCommandAdapter.Select (v1.5.7 OrderController: ClearSelectedFormations, SelectFormation, DeselectFormation).
    /// </summary>
    public void Select(int index, SeatSelectAction action)
    {
        MissionThreadGuard.NoteCall("CompanyCardsAdapter.Select", _logger.LogError);
        var controller = Controller;
        var formation = FormationAt(index);
        if (controller == null || formation == null)
            return;

        switch (action)
        {
            case SeatSelectAction.ReplaceWith:
                controller.ClearSelectedFormations();
                if (controller.IsFormationSelectable(formation))
                    controller.SelectFormation(formation);
                break;
            case SeatSelectAction.Add:
                if (!controller.SelectedFormations.Contains(formation) && controller.IsFormationSelectable(formation))
                    controller.SelectFormation(formation);
                break;
            case SeatSelectAction.Remove:
                if (controller.SelectedFormations.Contains(formation))
                    controller.DeselectFormation(formation);
                break;
            case SeatSelectAction.ClearAll:
                controller.ClearSelectedFormations();
                break;
        }
    }

    public void SelectRange(IReadOnlyList<int> indices)
    {
        MissionThreadGuard.NoteCall("CompanyCardsAdapter.SelectRange", _logger.LogError);
        var controller = Controller;
        if (controller == null)
            return;

        var targets = new List<Formation>(indices.Count);
        for (var i = 0; i < indices.Count; i++)
        {
            var formation = FormationAt(indices[i]);
            if (formation != null && controller.IsFormationSelectable(formation) && !targets.Contains(formation))
                targets.Add(formation);
        }

        if (targets.Count == 0)
            return;
        foreach (var formation in targets)
            if (!controller.SelectedFormations.Contains(formation))
                controller.SelectFormation(formation);
        foreach (var kept in controller.SelectedFormations.ToList())
            if (!targets.Contains(kept))
                controller.DeselectFormation(kept);
    }

    public bool TryCentre(int index, out float x, out float y)
    {
        x = 0f;
        y = 0f;
        var formation = FormationAt(index);
        if (formation == null || formation.CountOfUnits <= 0)
            return false;

        var centre = formation.CachedAveragePosition;
        x = centre.x;
        y = centre.y;
        return true;
    }

    public CompanyMarksVM MarksOf(int index) => CompanyMarksVM.Of(FormationAt(index));

    public void SetPortrait(CompanyCardVM card, string troopId)
    {
        try
        {
            var character = MBObjectManager.Instance?.GetObject<BasicCharacterObject>(troopId);
            if (character == null)
                return;

            var portrait = new CharacterImageIdentifierVM(CharacterCode.CreateFrom(character));
            _portraits.Add(portrait);
            card.Portrait = portrait;
        }
        catch (Exception ex)
        {
            _logger.LogError($"[SeatOfSeeing][Cards] no portrait for {troopId}: {ex.Message}");
        }
    }

    /// <summary>
    /// One layer for the mission, built on the first show and then only toggled, as the Seat's cursor layer is. It is never removed: the screen
    /// finalizes its layers itself at teardown (ScreenBase.cs:60-63), and RemoveLayer would finalize it for good. Its mask names the mouse buttons
    /// only while the strip is clickable; the mouse stays hidden here because the Seat's own cursor layer owns the cursor.
    /// </summary>
    public bool ShowStrip(CompanyCardsVM vm, bool shown, bool clickable)
    {
        if (_layer == null)
        {
            if (!shown || _layerFailed)
                return false;
            Build(vm);
            if (_layer == null)
                return false;
        }

        var take = shown && clickable;
        _layer.InputRestrictions.SetInputRestrictions(false, take ? InputUsageMask.MouseButtons : InputUsageMask.Invalid);
        if (!take)
            _layer.Reset();
        return shown;
    }

    private void Build(CompanyCardsVM vm)
    {
        try
        {
            if (UIResourceManager.WidgetFactory?.IsCustomType(PrefabName) != true)
            {
                _layerFailed = true;
                _logger.LogError("[SeatOfSeeing][Cards] the company cards prefab is missing: the order panel keeps its own cards");
                return;
            }

            var layer = new CompanyCardsLayer(PrefabName, LayerOrder);
            layer.InputRestrictions.SetInputRestrictions(false, InputUsageMask.Invalid);
            _screen.AddLayer(layer);
            layer.LoadMovie(PrefabName, vm);
            _layer = layer;
        }
        catch (Exception ex)
        {
            _layerFailed = true;
            _logger.LogError($"[SeatOfSeeing][Cards] the company cards layer failed to build: {ex.Message}");
        }
    }

    /// <summary>
    /// The panel's troop list widget is shown by IsTroopListShown, which vanilla writes only when the panel opens or closes
    /// (MissionOrderVM.OnOrderShownToggle, v1.5.7 :939); the public setter is used, never the field.
    /// </summary>
    public void HideVanillaCards(bool hide)
    {
        var panel = OrderPanelAccess.Of(OrderHandler());
        if (panel == null)
            return;
        _hidVanilla |= hide;
        panel.IsTroopListShown = hide ? false : panel.IsToggleOrderShown && !panel.IsDeployment;
    }

    public void Drop()
    {
        try
        {
            if (_hidVanilla)
                HideVanillaCards(false);
            _hidVanilla = false;
        }
        catch (Exception ex)
        {
            _logger.LogError($"[SeatOfSeeing][Cards] the order panel's cards could not be restored: {ex.Message}");
        }

        _layer?.Reset();
        foreach (var portrait in _portraits)
            portrait.OnFinalize();
        _portraits.Clear();
        _previous.Clear();
        _now.Clear();
        _handler = null;
    }

    private GauntletOrderUIHandler? OrderHandler()
    {
        if (_handler == null && !_handlerSearched)
        {
            _handlerSearched = true;
            _handler = _mission.GetMissionBehavior<GauntletOrderUIHandler>();
        }

        return _handler;
    }

    private Formation? FormationAt(int index)
    {
        var formations = _mission.PlayerTeam?.FormationsIncludingEmpty;
        return formations != null && index >= 0 && index < formations.Count ? formations[index] : null;
    }

    private bool NetworkNow()
    {
        var now = Time.ApplicationTime;
        if (float.IsNaN(_networkCheckedAt) || now - _networkCheckedAt >= 1f)
        {
            _networkCheckedAt = now;
            _network = _networkSession();
        }

        return _network;
    }
}
