using System;
using System.Collections.Generic;
using TAOM.Adapters;
using TAOM.Core.Collections;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade.ViewModelCollection.Scoreboard;

namespace TAOM.Features.TroopRoles.Report;

/// <summary>Localized labels and cached role, weight and effect names built once per scoreboard panel.</summary>
internal sealed class RoleReportTexts
{
    public RoleReportTexts(TroopRoleDescriber describer)
    {
        Roles = new TextObject("{=taom_troop_role_report_roles}Roles").ToString();
        Troops = new TextObject("{=taom_troop_role_report_troops}Troops").ToString();
        BestRole = new TextObject("{=taom_troop_role_report_best_role}Best role").ToString();
        BestWeight = new TextObject("{=taom_troop_role_report_best_weight}Best weight").ToString();
        BestTroop = new TextObject("{=taom_troop_role_report_best_troop}Best troop").ToString();
        MostUsed = new TextObject("{=taom_troop_role_report_most_used}Most used").ToString();
        Weight = new TextObject("{=taom_troop_role_report_weight}Weight").ToString();
        NoRole = new TextObject("{=taom_troop_role_report_no_role}No role").ToString();
        Uses = new TextObject("{=taom_troop_role_report_uses}Uses").ToString();
        Score = new TextObject("{=taom_troop_role_report_score}Score").ToString();
        UsesHint = new TextObject("{=taom_troop_role_report_uses_hint}How often the hits of these men left an effect. A hit that renews an effect counts too.").ToString();
        ScoreHint = new TextObject("{=taom_troop_role_report_score_hint}Kills, and a quarter for each man who still stands, for 100 men of the group. A small group is pulled toward the average of its side.").ToString();
        CoopNotice = new TextObject("{=taom_troop_role_report_coop_notice}Counted on this machine only.").ToString();

        RoleNames = new string[RoleUseTable.Roles];
        for (var r = 0; r < RoleUseTable.Roles; r++)
            RoleNames[r] = describer.FunctionText((TroopRoleFunction)r).ToString();

        var weightCount = Enum.GetValues(typeof(TroopRoleWeight)).Length;
        WeightNames = new string[weightCount];
        for (var w = 0; w < weightCount; w++)
            WeightNames[w] = describer.WeightText((TroopRoleWeight)w).ToString();

        MarkNames = new string[RoleUseTable.Marks];
        for (var m = 0; m < RoleUseTable.Marks; m++)
            MarkNames[m] = describer.EffectMarkName((EffectMark)m);
    }

    public string Roles { get; }
    public string Troops { get; }
    public string BestRole { get; }
    public string BestWeight { get; }
    public string BestTroop { get; }
    public string MostUsed { get; }
    public string Weight { get; }
    public string NoRole { get; }
    public string Uses { get; }
    public string Score { get; }
    public string UsesHint { get; }
    public string ScoreHint { get; }
    public string CoopNotice { get; }
    public string[] RoleNames { get; }
    public string[] WeightNames { get; }
    public string[] MarkNames { get; }

    public string RoleNameOf(TroopRoleFunction function) =>
        (uint)function < (uint)RoleNames.Length ? RoleNames[(int)function] : NoRole;

    public string WeightNameOf(TroopRoleWeight weight) =>
        (uint)weight < (uint)WeightNames.Length ? WeightNames[(int)weight] : string.Empty;

    public string MarkNameOf(EffectMark mark) =>
        (uint)mark < (uint)MarkNames.Length ? MarkNames[(int)mark] : string.Empty;
}

/// <summary>
/// Shared state and refresh controller for the role report on both <c>SPScoreboardVM</c> and <c>CustomBattleScoreboardVM</c>.
/// Does zero work while closed, refreshes at most once per real-time second while open and visible, and caches character profiles for
/// the panel's lifetime. Effects show only for a battle on the field whose troop roles are live.
/// </summary>
internal sealed class RoleReportPanel : ViewModel
{
    private const uint RefreshIntervalMs = 1000;

    private readonly Func<bool> _isBoardVisible;
    private readonly Func<bool> _isOver;
    private readonly Func<bool> _isSimulation;
    private readonly Action<List<ReportTroop>> _readTroops;
    private readonly TroopRoleSettingsProvider _settings;
    private readonly TroopRoleResolver? _resolver;
    private readonly TroopRoleRuntime _runtime;
    private readonly ICoopSessionProvider? _coopSession;
    private readonly Func<int> _tickCountProvider;
    private readonly Func<IReadOnlyList<ReportTroop>, RoleUseTable?, BattleRoleReport> _buildReport;
    private readonly RoleReportTexts _texts;
    private readonly Dictionary<BasicCharacterObject, TroopRoleProfile> _profiles = new Dictionary<BasicCharacterObject, TroopRoleProfile>(ReferenceIdentity.Instance);
    private readonly List<ReportTroop> _troopBuffer = new List<ReportTroop>(64);

    private bool _isOpen;
    private bool _wasOver;
    private bool _hasBuiltOnce;
    private int _lastBuildTick;
    private int _profileEpoch = -1;

    public RoleReportPanel(
        ScoreboardBaseVM scoreboard,
        TroopRoleSettingsProvider settings,
        TroopRoleResolver resolver,
        TroopRoleDescriber describer,
        TroopRoleRuntime runtime,
        ICoopSessionProvider? coopSession = null)
    {
        _settings = settings;
        _resolver = resolver;
        _runtime = runtime;
        _coopSession = coopSession;
        _tickCountProvider = () => Environment.TickCount;
        _buildReport = BattleRoleReportBuilder.Build;
        _texts = new RoleReportTexts(describer);
        _isBoardVisible = () => scoreboard.ShowScoreboard;
        _isOver = () => scoreboard.IsOver;
        _isSimulation = () => scoreboard.IsSimulation;
        _readTroops = into =>
        {
            ReadSide(scoreboard.Attackers, BattleRoleReport.AttackerSide, into);
            ReadSide(scoreboard.Defenders, BattleRoleReport.DefenderSide, into);
        };
        Attackers = new RoleReportSideVM(_texts);
        Defenders = new RoleReportSideVM(_texts);
    }

    internal RoleReportPanel(
        Func<bool> isBoardVisible,
        Func<bool> isOver,
        Func<bool> isSimulation,
        Action<List<ReportTroop>> readTroops,
        TroopRoleSettingsProvider settings,
        TroopRoleDescriber describer,
        TroopRoleRuntime runtime,
        ICoopSessionProvider? coopSession = null,
        Func<int>? tickCountProvider = null,
        Func<IReadOnlyList<ReportTroop>, RoleUseTable?, BattleRoleReport>? buildReport = null)
    {
        _isBoardVisible = isBoardVisible;
        _isOver = isOver;
        _isSimulation = isSimulation;
        _readTroops = readTroops;
        _settings = settings;
        _runtime = runtime;
        _coopSession = coopSession;
        _tickCountProvider = tickCountProvider ?? (() => Environment.TickCount);
        _buildReport = buildReport ?? BattleRoleReportBuilder.Build;
        _texts = new RoleReportTexts(describer);
        Attackers = new RoleReportSideVM(_texts);
        Defenders = new RoleReportSideVM(_texts);
    }

    public bool IsAvailable => _settings.Enabled;

    [DataSourceProperty]
    public bool IsOpen => _isOpen;

    public string ButtonText => _isOpen ? _texts.Troops : _texts.Roles;

    [DataSourceProperty]
    public RoleReportSideVM Attackers { get; }

    [DataSourceProperty]
    public RoleReportSideVM Defenders { get; }

    public void Toggle()
    {
        if (!_isOpen && !IsAvailable)
            return;
        _isOpen = !_isOpen;
        OnPropertyChangedWithValue(_isOpen, nameof(IsOpen));
        if (_isOpen)
            Rebuild(reorder: true, _tickCountProvider());
    }

    public void Tick()
    {
        if (!_isOpen || !_isBoardVisible())
            return;
        var isOver = _isOver();
        var becameOver = isOver && !_wasOver;
        var now = _tickCountProvider();
        if (!becameOver && _hasBuiltOnce && unchecked((uint)(now - _lastBuildTick)) < RefreshIntervalMs)
            return;
        Rebuild(reorder: becameOver, now);
    }

    private void Rebuild(bool reorder, int now)
    {
        try
        {
            _wasOver = _isOver();
            _lastBuildTick = now;
            _hasBuiltOnce = true;
            _troopBuffer.Clear();
            _readTroops(_troopBuffer);

            var uses = !_isSimulation() && _runtime.Live ? _runtime.Uses : null;
            var report = _buildReport(_troopBuffer, uses);
            var isCoop = _coopSession?.IsSessionActive ?? false;
            Attackers.Apply(report.Attackers, reorder, isCoop);
            Defenders.Apply(report.Defenders, reorder, isCoop);
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("TroopRoles", "RoleReportPanel.Rebuild", ex);
        }
    }

    private void ReadSide(SPScoreboardSideVM? sideVm, int side, List<ReportTroop> into)
    {
        var parties = sideVm?.Parties;
        if (parties == null)
            return;
        for (var p = 0; p < parties.Count; p++)
        {
            var members = parties[p]?.Members;
            if (members == null)
                continue;
            for (var m = 0; m < members.Count; m++)
            {
                var unit = members[m];
                var score = unit?.Score;
                if (unit == null || score == null)
                    continue;
                var character = unit.Character;
                var isHero = unit.IsHero || (character != null && character.IsHero);
                var profile = ProfileOf(character, isHero);
                var name = !string.IsNullOrEmpty(score.NameText) ? score.NameText : (character?.Name?.ToString() ?? string.Empty);
                into.Add(new ReportTroop(side, name, profile.HasRole, profile.Function, profile.Weight, isHero,
                    score.Remaining, score.Kill, score.Dead, score.Wounded, score.Routed));
            }
        }
    }

    private TroopRoleProfile ProfileOf(BasicCharacterObject? character, bool isHero)
    {
        if (character == null)
            return TroopRoleProfile.None;
        if (_runtime.Live)
        {
            if (_profileEpoch != _runtime.Epoch)
            {
                _profiles.Clear();
                _profileEpoch = _runtime.Epoch;
            }
            if (!isHero && _profiles.TryGetValue(character, out var cached))
                return cached;
            var live = _runtime.ProfileOf(character);
            if (!isHero)
                _profiles[character] = live;
            return live;
        }
        if (_profiles.TryGetValue(character, out var resolved))
            return resolved;
        if (_resolver == null)
            return TroopRoleProfile.None;
        resolved = isHero
            ? _resolver.ResolveHero(character.StringId, CharacterCulture.IdOf(character), character.Race, false, MissionConditions.Neutral)
            : _resolver.Resolve(character.StringId, CharacterCulture.IdOf(character), character.Race, MissionConditions.Neutral);
        _profiles[character] = resolved;
        return resolved;
    }
}
